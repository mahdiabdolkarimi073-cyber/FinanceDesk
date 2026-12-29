using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class TreasuryVouchersDashtTests : IDisposable
{
    private readonly string _dbPath;

    public TreasuryVouchersDashtTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-treasury-vouchers-{Guid.NewGuid():N}.db");
        new DatabaseInitializationService(_dbPath).Initialize();
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { }
            }
        }
    }

    private (int FyId, TreasuryAccount Cash1, TreasuryAccount Cash2, TreasuryAccount Bank1, TreasuryAccount Bank2,
        Customer Customer, Supplier Supplier, PosTerminal Pos1, PosTerminal Pos2, Product Product, int MainWhId) SeedWorld()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست خزانه 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 50_000_000m);

        TreasuryAccount cash1;
        TreasuryAccount cash2;
        using (var db = new NovinDbContext(_dbPath))
        {
            cash1 = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);

            var parentCash = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1100");
            var cash2Ledger = new Account
            {
                Code = "1102",
                Name = "صندوق صندوقدار شیفت ۱",
                Type = AccountType.Asset,
                ParentId = parentCash.Id,
                IsGroup = false,
                IsActive = true,
                FiscalYearId = fy.Id,
            };
            db.Accounts.Add(cash2Ledger);
            db.SaveChanges();

            cash2 = new TreasuryAccount
            {
                Name = "صندوق صندوقدار ۱",
                Type = TreasuryAccountType.Cash,
                LedgerAccountId = cash2Ledger.Id,
                IsActive = true,
            };
            db.TreasuryAccounts.Add(cash2);
            db.SaveChanges();
        }

        var bankSvc = new BankService(_dbPath);
        var melli = bankSvc.GetBanks(includeInactive: true).First(b => b.Code == "017");
        var mellat = bankSvc.GetBanks(includeInactive: true).First(b => b.Code == "012");

        var bank1 = bankSvc.CreateBankAccount(
            fy.Id, melli.Id, "جاری ملی", "111222333",
            "IR060170000000100324200011", "6037991111111111",
            "مرکزی", "شرکت تست", "حساب بانکی اول",
            isDefaultReceipt: true, isDefaultPayment: true,
            openingBalance: 40_000_000m, openingDate: new DateTime(2026, 3, 21));

        var bank2 = bankSvc.CreateBankAccount(
            fy.Id, mellat.Id, "جاری ملت", "444555666",
            "IR060120000000100324200022", "6104332222222222",
            "ونک", "شرکت تست", "حساب بانکی دوم",
            isDefaultReceipt: false, isDefaultPayment: false,
            openingBalance: 20_000_000m, openingDate: new DateTime(2026, 3, 21));

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "CUST-TV1", "مشتری خزانه", "09121112233", "تهران", 0m);
        var supplier = cs.AddSupplier(fy.Id, "SUP-TV1", "تأمین‌کننده خزانه", "02188889999", "تهران");

        var posSvc = new PosTerminalService(_dbPath);
        var pos1 = posSvc.Save(new PosTerminalUpsertRequest(
            null, "کارتخوان صندوق ۱", PosPspType.BehPardakhtMellat, "Pax", "S915",
            "TRM-1001", "MRC-1001", "SN-1", bank1.Id, PosConnectionType.Lan,
            "192.168.1.50", 9000, null, null, null, null, false, 30, true, true, null));
        var pos2 = posSvc.Save(new PosTerminalUpsertRequest(
            null, "کارتخوان صندوق ۲", PosPspType.SamanSep, "Ingenico", "Move5000",
            "TRM-1002", "MRC-1002", "SN-2", bank2.Id, PosConnectionType.Lan,
            "192.168.1.51", 9000, null, null, null, null, false, 30, true, false, null));

        var product = new InventoryItemService(_dbPath).AddProduct(
            fy.Id, "PRD-TV1", "کالای خزانه", "990001", null, "عدد", salesPrice: 2_000_000m, minimumStock: 1m);
        var mainWh = new WarehouseService(_dbPath).GetWarehouses().First(w => !w.IsScrapWarehouse);

        return (fy.Id, cash1, cash2, bank1, bank2, customer, supplier, pos1, pos2, product, mainWh.Id);
    }

    private static void AssertDocumentBalanced(NovinDbContext db, int docId)
    {
        var lines = db.DocumentLines.Where(l => l.DocumentId == docId).ToList();
        Assert.NotEmpty(lines);
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
    }

    [Fact]
    public void DefaultPaymentAndReceiptTypes_SeedIdempotently_AndEnforceDeleteGuards()
    {
        var world = SeedWorld();
        var svc = new PaymentOperationTypeService(_dbPath);
        svc.EnsureSeeded();
        svc.EnsureSeeded(); // idempotent

        var all = svc.GetAll();
        Assert.Equal(7, all.Count(x => x.Entity.Category is PaymentOperationCategory.Payment or PaymentOperationCategory.Transfer));
        Assert.Equal(4, all.Count(x => x.Entity.Category == PaymentOperationCategory.Receipt));

        var sysType = all.First(x => x.Entity.Code == PaymentOperationCodes.PaySupplier).Entity;
        Assert.Throws<InvalidOperationException>(() => svc.Delete(sysType.Id));

        var custom = svc.Save(new PaymentOperationTypeUpsertRequest(
            null, "CUSTOM_PETTY", "تنخواه سفارشی", PaymentOperationCategory.Payment,
            PaymentAccountingNature.Expense, true, false, null, null, true, 90, "نوع تست"));
        Assert.False(custom.IsSystem);

        // Toggle inactive & back active
        svc.ToggleActive(custom.Id, false);
        Assert.False(svc.GetAll().First(x => x.Entity.Id == custom.Id).Entity.IsActive);
        svc.ToggleActive(custom.Id, true);

        // Delete unused custom type succeeds
        svc.Delete(custom.Id);
        Assert.DoesNotContain(svc.GetAll(), x => x.Entity.Id == custom.Id);

        // Used custom type cannot be deleted
        var customUsed = svc.Save(new PaymentOperationTypeUpsertRequest(
            null, "CUSTOM_USED", "هزینه جاری تست", PaymentOperationCategory.Payment,
            PaymentAccountingNature.Expense, true, false, null, null, true, 91, null));

        var paySvc = new PaymentVoucherService(_dbPath);
        paySvc.Create(new PaymentVoucherRequest(
            world.FyId, new DateTime(2026, 4, 1), customUsed.Id, world.Cash1.Id, null,
            null, null, null, 0m, 0m, "پرداخت تستی", null, null, "tester", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 100_000m, world.Cash1.Id) }));

        Assert.Throws<InvalidOperationException>(() => svc.Delete(customUsed.Id));
    }

    [Fact]
    public void MultiMethodReceiptVoucher_PostsBalancedDoc_BankTxns_AndCheckHistory()
    {
        var w = SeedWorld();
        var opSvc = new PaymentOperationTypeService(_dbPath);
        var recType = opSvc.GetForReceipt().First(t => t.Code == PaymentOperationCodes.ReceiveCustomer);
        var recSvc = new ReceiptVoucherService(_dbPath);

        var receipt = recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), recType.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "دریافت ترکیبی مشتری", "REF-MULTI-1", null, "admin", "idem-rec-1",
            new[]
            {
                new VoucherMethodLineInput(VoucherMethodKind.Cash, 1_000_000m, w.Cash1.Id),
                new VoucherMethodLineInput(VoucherMethodKind.Check, 2_000_000m, CheckNumber: "CHK-5001", BankName: "ملی", BranchName: "مرکزی", DueDate: new DateTime(2026, 5, 10)),
                new VoucherMethodLineInput(VoucherMethodKind.Pos, 1_500_000m, PosTerminalId: w.Pos1.Id, ReferenceNumber: "POS-TR-1"),
                new VoucherMethodLineInput(VoucherMethodKind.Pos, 500_000m, PosTerminalId: w.Pos2.Id, ReferenceNumber: "POS-TR-2"),
                new VoucherMethodLineInput(VoucherMethodKind.DepositSlip, 3_000_000m, TreasuryAccountId: w.Bank1.Id, SlipNumber: "SLP-99"),
            }));

        Assert.Equal(8_000_000m, receipt.Amount);
        Assert.NotNull(receipt.AccountingDocumentId);

        // Idempotency guard
        Assert.Throws<InvalidOperationException>(() => recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), recType.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "تکراری", null, null, "admin", "idem-rec-1",
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 500_000m, w.Cash1.Id) })));

        using (var db = new NovinDbContext(_dbPath))
        {
            AssertDocumentBalanced(db, receipt.AccountingDocumentId!.Value);
            Assert.Equal(5, db.ReceiptVoucherLines.Count(l => l.ReceiptId == receipt.Id));
            // 2 POS + 1 deposit slip => 3 BankTransactions
            Assert.Equal(3, db.BankTransactions.Count(t => t.ReceiptId == receipt.Id && !t.IsCancelled));
            var chk = db.Checks.First(c => c.CheckNumber == "CHK-5001");
            Assert.Equal(CheckStatus.InHand, chk.Status);
            Assert.Equal(receipt.AccountingDocumentId, chk.ReceivableDocumentId);
        }

        // Cancel reverses doc, soft-cancels bank txns, cancels check
        var rev = recSvc.Cancel(receipt.Id, new DateTime(2026, 4, 6), "اشتباه در مبلغ", "admin");
        Assert.NotNull(rev);

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.True(db.Receipts.First(r => r.Id == receipt.Id).IsCancelled);
            Assert.All(db.BankTransactions.Where(t => t.ReceiptId == receipt.Id).ToList(), bt => Assert.True(bt.IsCancelled));
            Assert.Equal(CheckStatus.Cancelled, db.Checks.First(c => c.CheckNumber == "CHK-5001").Status);
        }
    }

    [Fact]
    public void CashChargeMode_EnforcesStrictCashOnlyRules()
    {
        var w = SeedWorld();
        var opSvc = new PaymentOperationTypeService(_dbPath);
        var chargeType = opSvc.GetForReceipt().First(t => t.Code == PaymentOperationCodes.ReceiveCashCharge);
        var recSvc = new ReceiptVoucherService(_dbPath);

        // Reject party
        Assert.Throws<InvalidOperationException>(() => recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), chargeType.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "شارژ نامعتبر", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 500_000m, w.Cash1.Id) })));

        // Reject POS
        Assert.Throws<InvalidOperationException>(() => recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), chargeType.Id, w.Cash1.Id,
            null, null, null, "شارژ نامعتبر", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Pos, 500_000m, PosTerminalId: w.Pos1.Id) })));

        // Reject Bank account target
        Assert.Throws<InvalidOperationException>(() => recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), chargeType.Id, w.Bank1.Id,
            null, null, null, "شارژ نامعتبر", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 500_000m, w.Bank1.Id) })));

        // Valid cash-only cash charge succeeds
        var ok = recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 5), chargeType.Id, w.Cash1.Id,
            null, null, null, "شارژ صندوق مرکزی", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 2_000_000m, w.Cash1.Id) }));
        Assert.Equal(2_000_000m, ok.Amount);
        Assert.Equal(52_000_000m, recSvc.GetTreasuryBalance(w.FyId, w.Cash1.Id));
    }

    [Fact]
    public void PaymentVoucher_EnforcesCashBalance_Discount4210_AndCheckEndorsementRevert()
    {
        var w = SeedWorld();
        var opSvc = new PaymentOperationTypeService(_dbPath);
        var recCust = opSvc.GetForReceipt().First(t => t.Code == PaymentOperationCodes.ReceiveCustomer);
        var paySup = opSvc.GetForPayment().First(t => t.Code == PaymentOperationCodes.PaySupplier);
        var recSvc = new ReceiptVoucherService(_dbPath);
        var paySvc = new PaymentVoucherService(_dbPath);

        // Cash balance guard blocks overdraft
        Assert.Throws<InvalidOperationException>(() => paySvc.Create(new PaymentVoucherRequest(
            w.FyId, new DateTime(2026, 4, 7), paySup.Id, w.Cash1.Id, null,
            null, null, w.Supplier.Id, 0m, 0m, "برداشت بیش از موجودی", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 999_000_000m, w.Cash1.Id) })));

        // First receive a check from customer
        recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 7), recCust.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "دریافت چک مشتری", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Check, 3_000_000m, CheckNumber: "END-777", BankName: "ملت", DueDate: new DateTime(2026, 5, 20)) }));

        int inHandCheckId;
        using (var db = new NovinDbContext(_dbPath))
            inHandCheckId = db.Checks.First(c => c.CheckNumber == "END-777").Id;

        // Endorse that check + cash + received discount (4210)
        var payment = paySvc.Create(new PaymentVoucherRequest(
            w.FyId, new DateTime(2026, 4, 8), paySup.Id, w.Cash1.Id, null,
            null, null, w.Supplier.Id, DiscountAmount: 250_000m, BankFeeAmount: 0m,
            "تسویه با خرج چک و تخفیف دریافتی", "PAY-REF-1", null, "admin", "idem-pay-1",
            new[]
            {
                new VoucherMethodLineInput(VoucherMethodKind.Cash, 1_000_000m, w.Cash1.Id),
                new VoucherMethodLineInput(VoucherMethodKind.Check, 3_000_000m, ExistingCheckId: inHandCheckId, IsEndorsedCheck: true),
            }));

        Assert.Equal(4_000_000m, payment.Amount);
        Assert.Equal(250_000m, payment.DiscountAmount);

        using (var db = new NovinDbContext(_dbPath))
        {
            AssertDocumentBalanced(db, payment.AccountingDocumentId!.Value);
            var discAcc = db.Accounts.First(a => a.FiscalYearId == w.FyId && a.Code == "4210");
            Assert.Contains(db.DocumentLines.Where(l => l.DocumentId == payment.AccountingDocumentId!.Value),
                l => l.AccountId == discAcc.Id && l.Credit == 250_000m);

            var chk = db.Checks.First(c => c.Id == inHandCheckId);
            Assert.Equal(CheckStatus.PassedToSupplier, chk.Status);
            Assert.Equal(payment.Id, chk.PaymentId);
        }

        // Cancel reverts endorsed check back to InHand
        paySvc.Cancel(payment.Id, new DateTime(2026, 4, 9), "انصراف تأمین‌کننده", "admin");
        using (var db = new NovinDbContext(_dbPath))
        {
            var chk = db.Checks.First(c => c.Id == inHandCheckId);
            Assert.Equal(CheckStatus.InHand, chk.Status);
            Assert.Null(chk.PaymentId);
        }
    }

    [Fact]
    public void SalesInvoiceAllocation_GuardsOverSettlement()
    {
        var w = SeedWorld();
        new PurchaseService(_dbPath).Create(
            w.FyId, new DateTime(2026, 4, 1), w.Supplier.Id, InvoiceType.Cash, w.Cash1.Id,
            new List<(int, decimal, decimal)> { (w.Product.Id, 5m, 1_000_000m) }, 0m);

        var inv = new SalesService(_dbPath).CreateAdvanced(
            w.FyId, new DateTime(2026, 4, 2), w.Customer.Id, w.Cash1.Id,
            new[] { new SalesInvoiceItemInput(w.Product.Id, 1m, 2_000_000m) },
            0m, 0m, 0m, 0m,
            new[] { new SalesSettlementInput(SettlementMethod.Credit, 2_000_000m) },
            warehouseId: w.MainWhId, confirmImmediately: true);

        var recType = new PaymentOperationTypeService(_dbPath).GetForReceipt().First(t => t.Code == PaymentOperationCodes.ReceiveCustomer);
        var recSvc = new ReceiptVoucherService(_dbPath);

        // Over-allocation > invoice remaining throws
        Assert.Throws<InvalidOperationException>(() => recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 3), recType.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "تخصیص اضافه", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 3_000_000m, w.Cash1.Id) },
            new[] { new VoucherAllocationInput("SalesInvoice", inv.Id, 2_500_000m) })));

        // Valid partial allocation succeeds
        var partial = recSvc.Create(new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 3), recType.Id, w.Cash1.Id,
            null, w.Customer.Id, null, "تسویه بخشی", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.Cash, 1_200_000m, w.Cash1.Id) },
            new[] { new VoucherAllocationInput("SalesInvoice", inv.Id, 1_200_000m) }));
        Assert.NotNull(partial.AccountingDocumentId);

        var targets = recSvc.GetAllocatableTargets(w.FyId, PaymentOperationCodes.ReceiveCustomer, null, w.Customer.Id, null);
        var target = Assert.Single(targets, t => t.TargetId == inv.Id);
        Assert.Equal(800_000m, target.Remaining);
    }

    [Fact]
    public void FourAtomicTransfers_CreatePairedVouchers_BlockIndependentEdit_AndCancelAtomically()
    {
        var w = SeedWorld();
        var paySvc = new PaymentVoucherService(_dbPath);
        var recSvc = new ReceiptVoucherService(_dbPath);

        // Same account transfer rejected
        Assert.Throws<InvalidOperationException>(() => paySvc.ExecuteTransfer(new TransferOperationRequest(
            w.FyId, new DateTime(2026, 4, 10), PaymentOperationCodes.TransferBankToBank,
            w.Bank1.Id, w.Bank1.Id, 1_000_000m, 0m, null, null, "تست هم‌حساب", null, "admin", null)));

        // 1. Cash -> Bank
        var c2b = paySvc.ExecuteTransfer(new TransferOperationRequest(
            w.FyId, new DateTime(2026, 4, 10), PaymentOperationCodes.TransferCashToBank,
            w.Cash1.Id, w.Bank1.Id, 5_000_000m, 0m, null, "TRF-1", "واریز نقد به بانک", null, "admin", null));

        // 2. Bank -> Cash
        var b2c = paySvc.ExecuteTransfer(new TransferOperationRequest(
            w.FyId, new DateTime(2026, 4, 10), PaymentOperationCodes.TransferBankToCash,
            w.Bank1.Id, w.Cash1.Id, 2_000_000m, 0m, null, "TRF-2", "برداشت از بانک به صندوق", null, "admin", null));

        // 3. Bank -> Bank with bank fee (5210)
        var b2b = paySvc.ExecuteTransfer(new TransferOperationRequest(
            w.FyId, new DateTime(2026, 4, 10), PaymentOperationCodes.TransferBankToBank,
            w.Bank1.Id, w.Bank2.Id, 3_000_000m, 15_000m, null, "TRF-3", "پایا بین‌بانکی", null, "admin", null));

        // 4. Cashier Charge (Cash1 -> Cash2)
        var cc = paySvc.ExecuteTransfer(new TransferOperationRequest(
            w.FyId, new DateTime(2026, 4, 10), PaymentOperationCodes.TransferCashierCharge,
            w.Cash1.Id, w.Cash2.Id, 4_000_000m, 0m, null, "TRF-4", "شارژ صندوق صندوقدار", null, "admin", null));

        Assert.Equal(c2b.OutgoingPayment.TransferGroupId, c2b.IncomingReceipt.TransferGroupId);
        Assert.Equal(b2c.OutgoingPayment.TransferGroupId, b2c.IncomingReceipt.TransferGroupId);
        Assert.Equal(b2b.OutgoingPayment.TransferGroupId, b2b.IncomingReceipt.TransferGroupId);
        Assert.Equal(cc.OutgoingPayment.TransferGroupId, cc.IncomingReceipt.TransferGroupId);

        using (var db = new NovinDbContext(_dbPath))
        {
            AssertDocumentBalanced(db, c2b.Document.Id);
            AssertDocumentBalanced(db, b2c.Document.Id);
            AssertDocumentBalanced(db, b2b.Document.Id);
            AssertDocumentBalanced(db, cc.Document.Id);

            var feeAcc = db.Accounts.First(a => a.FiscalYearId == w.FyId && a.Code == "5210");
            Assert.Contains(db.DocumentLines.Where(l => l.DocumentId == b2b.Document.Id),
                l => l.AccountId == feeAcc.Id && l.Debit == 15_000m);
        }

        // Independent edit of paired transfer receipt/payment blocked
        var payType = new PaymentOperationTypeService(_dbPath).GetForPayment().First(t => t.Code == PaymentOperationCodes.PayOther);
        Assert.Throws<InvalidOperationException>(() => paySvc.Update(b2b.OutgoingPayment.Id, new PaymentVoucherRequest(
            w.FyId, new DateTime(2026, 4, 10), payType.Id, w.Bank1.Id, null, null, null, null, 0m, 0m,
            "ویرایش غیرمجاز", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.BankTransfer, 1_000_000m, w.Bank1.Id) })));

        var recType = new PaymentOperationTypeService(_dbPath).GetForReceipt().First(t => t.Code == PaymentOperationCodes.ReceiveOther);
        Assert.Throws<InvalidOperationException>(() => recSvc.Update(b2b.IncomingReceipt.Id, new ReceiptVoucherRequest(
            w.FyId, new DateTime(2026, 4, 10), recType.Id, w.Bank2.Id, null, null, null,
            "ویرایش غیرمجاز", null, null, "admin", null,
            new[] { new VoucherMethodLineInput(VoucherMethodKind.DepositSlip, 1_000_000m, w.Bank2.Id) })));

        // Cancel reverses entire group atomically
        paySvc.Cancel(b2b.OutgoingPayment.Id, new DateTime(2026, 4, 11), "لغو پایا", "admin");
        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.True(db.Payments.First(p => p.Id == b2b.OutgoingPayment.Id).IsCancelled);
            Assert.True(db.Receipts.First(r => r.Id == b2b.IncomingReceipt.Id).IsCancelled);
            Assert.All(db.BankTransactions.Where(t => t.PaymentId == b2b.OutgoingPayment.Id || t.ReceiptId == b2b.IncomingReceipt.Id).ToList(),
                bt => Assert.True(bt.IsCancelled));
        }

        // Verify all 11 reports execute cleanly
        var repSvc = new TreasuryVoucherReportService(_dbPath);
        var reports = new[]
        {
            repSvc.GetDailyReceipts(w.FyId, null, null),
            repSvc.GetDailyPayments(w.FyId, null, null),
            repSvc.GetCashBoxTurnover(w.FyId, null, null, null),
            repSvc.GetBankTurnover(w.FyId, null, null, null),
            repSvc.GetCustomerReceipts(w.FyId, null, null),
            repSvc.GetSupplierPayments(w.FyId, null, null),
            repSvc.GetOtherReceiptsAndPayments(w.FyId, null, null),
            repSvc.GetAccountTransfers(w.FyId, null, null),
            repSvc.GetCashierPerformance(w.FyId, null, null),
            repSvc.GetCancelledVouchers(w.FyId, null, null),
            repSvc.GetInvoiceLinkedVouchers(w.FyId, null, null),
        };
        Assert.All(reports, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Title));
            Assert.NotEmpty(r.Headers);
        });
    }
}
