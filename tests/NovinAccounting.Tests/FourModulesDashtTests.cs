using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class FourModulesDashtTests : IDisposable
{
    private readonly string _dbPath;

    public FourModulesDashtTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-four-modules-{Guid.NewGuid():N}.db");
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

    private (int FyId, TreasuryAccount Cash, TreasuryAccount Bank, Customer Customer, Supplier Supplier, Product Product, int MainWhId) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 100_000_000m);

        var bankSvc = new BankService(_dbPath);
        var melli = bankSvc.GetBanks(includeInactive: true).First(b => b.Code == "017");
        var bank = bankSvc.CreateBankAccount(
            fy.Id, melli.Id, "جاری ملی فروش و خرید", "1122334455",
            "IR060170000000100324200011", "6037991111222233",
            "مرکزی", "شرکت تست", "حساب تست چهار ماژول",
            isDefaultReceipt: true, isDefaultPayment: true,
            openingBalance: 50_000_000m, openingDate: new DateTime(2026, 3, 21));

        TreasuryAccount cash;
        using (var db = new NovinDbContext(_dbPath))
            cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "CUST-D1", "مشتری تست دشت", "09120001111", "تهران", 0m);
        var supplier = cs.AddSupplier(fy.Id, "SUP-D1", "تأمین‌کننده تست دشت", "02155551111", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(fy.Id, "PRD-D1", "کالای تست دشت", "880001", null, "عدد", salesPrice: 1_000_000m, minimumStock: 1m);

        var mainWh = new WarehouseService(_dbPath).GetWarehouses().First(w => !w.IsScrapWarehouse);

        return (fy.Id, cash, bank, customer, supplier, product, mainWh.Id);
    }

    private decimal GetStock(int productId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.InventoryMovements
            .Where(m => m.ProductId == productId)
            .ToList()
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
    }

    [Fact]
    public void SalesDraftAndSuspended_HaveZeroSideEffects_AndConfirmPostsOnce()
    {
        var (fyId, cash, _, customer, supplier, product, mainWhId) = SeedBasic();
        new PurchaseService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 500_000m) }, 0m);

        var salesSvc = new SalesService(_dbPath);
        var draft = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 2), customer.Id, cash.Id,
            new[] { new SalesInvoiceItemInput(product.Id, 3m, 1_000_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 9m, shipping: 50_000m,
            settlements: new[] { new SalesSettlementInput(SettlementMethod.Credit, 3_320_000m) },
            warehouseId: mainWhId, dutiesRate: 0m, otherCharges: 0m, notes: "پیش‌نویس تست",
            confirmImmediately: false, saveAsSuspended: false);

        Assert.Equal(InvoiceStatus.Draft, draft.Status);
        Assert.Equal(10m, GetStock(product.Id));

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.False(db.Documents.Any(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == draft.Id));
            Assert.False(db.InventoryMovements.Any(m => m.ReferenceType == "SalesInvoice" && m.ReferenceId == draft.Id));
            Assert.False(db.Receipts.Any(r => r.SalesInvoiceId == draft.Id));
        }

        salesSvc.Suspend(draft.Id);
        Assert.Equal(InvoiceStatus.Suspended, salesSvc.GetSummaryById(draft.Id)!.Invoice.Status);

        salesSvc.ResumeToDraft(draft.Id);
        Assert.Equal(InvoiceStatus.Draft, salesSvc.GetSummaryById(draft.Id)!.Invoice.Status);

        var confirmed = salesSvc.Confirm(draft.Id);
        Assert.Equal(InvoiceStatus.Confirmed, confirmed.Status);
        Assert.Equal(7m, GetStock(product.Id));
        Assert.NotNull(confirmed.AccountingDocumentId);

        Assert.Throws<InvalidOperationException>(() => salesSvc.Confirm(draft.Id));
    }

    [Fact]
    public void SalesWithBankTransferDutiesAndOtherCharges_CancelSoftCancelsReceiptsAndBankTransactions()
    {
        var (fyId, cash, bank, customer, supplier, product, mainWhId) = SeedBasic();
        new PurchaseService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 500_000m) }, 0m);

        var salesSvc = new SalesService(_dbPath);
        // 2 * 1,000,000 = 2,000,000; tax 9% = 180,000; duties 1% = 20,000; shipping = 50,000; other = 30,000 => 2,280,000
        var inv = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 3), customer.Id, cash.Id,
            new[] { new SalesInvoiceItemInput(product.Id, 2m, 1_000_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 9m, shipping: 50_000m,
            settlements: new[]
            {
                new SalesSettlementInput(SettlementMethod.BankTransfer, 1_280_000m, bank.Id, ReferenceNumber: "TRK-12345"),
                new SalesSettlementInput(SettlementMethod.Credit, 1_000_000m),
            },
            warehouseId: mainWhId, dutiesRate: 1m, otherCharges: 30_000m, notes: "حواله بانکی + عوارض");

        Assert.Equal(2_280_000m, inv.Total);
        Assert.Equal(8m, GetStock(product.Id));

        int receiptId;
        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).Single(d => d.Id == inv.AccountingDocumentId);
            Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));

            var receipt = db.Receipts.Single(r => r.SalesInvoiceId == inv.Id);
            Assert.False(receipt.IsCancelled);
            receiptId = receipt.Id;

            var bt = db.BankTransactions.Single(b => b.ReceiptId == receiptId);
            Assert.False(bt.IsCancelled);
            Assert.Equal(BankTransactionDirection.In, bt.Direction);
        }

        salesSvc.Cancel(inv.Id, "انصراف مشتری");

        Assert.Equal(10m, GetStock(product.Id));
        using (var db = new NovinDbContext(_dbPath))
        {
            var cancelled = db.SalesInvoices.Single(s => s.Id == inv.Id);
            Assert.Equal(InvoiceStatus.Cancelled, cancelled.Status);
            Assert.Equal("انصراف مشتری", cancelled.CancelReason);

            var origDoc = db.Documents.Single(d => d.Id == inv.AccountingDocumentId);
            Assert.Equal(DocumentStatus.Reversed, origDoc.Status);
            Assert.True(db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id));

            // Receipts and bank transactions must be soft-cancelled, never deleted.
            var receipt = db.Receipts.Single(r => r.Id == receiptId);
            Assert.True(receipt.IsCancelled);

            var bt = db.BankTransactions.Single(b => b.ReceiptId == receiptId);
            Assert.True(bt.IsCancelled);
        }
    }

    [Fact]
    public void PurchaseDraftAndConfirm_AllocatesShippingAndOtherChargesIntoAverageCost_WithMixedSettlements()
    {
        var (fyId, cash, bank, _, supplier, product, mainWhId) = SeedBasic();
        var purchaseSvc = new PurchaseService(_dbPath);

        // 10 * 500,000 = 5,000,000; shipping = 300,000; other = 200,000 => landed = 5,500,000 (unit cost = 550,000)
        // tax 9% = 450,000; duties 1% = 50,000 => total = 6,000,000
        var settlements = new[]
        {
            new PurchaseSettlementInput(SettlementMethod.Cash, 1_000_000m, cash.Id),
            new PurchaseSettlementInput(SettlementMethod.BankTransfer, 2_000_000m, bank.Id, ReferenceNumber: "PUR-TRK-99"),
            new PurchaseSettlementInput(SettlementMethod.Check, 1_500_000m, CheckNumber: "CH-9001", BankName: "ملی", CheckDueDate: new DateTime(2026, 6, 1)),
            new PurchaseSettlementInput(SettlementMethod.Credit, 1_500_000m),
        };

        var draft = purchaseSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 5), supplier.Id, InvoiceType.Mixed, cash.Id,
            new[] { new PurchaseInvoiceItemInput(product.Id, 10m, 500_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 9m, shipping: 300_000m,
            warehouseId: mainWhId, supplierInvoiceNumber: "SUP-INV-42", supplierInvoiceDate: new DateTime(2026, 4, 4),
            dutiesRate: 1m, otherCharges: 200_000m, notes: "پیش‌نویس خرید ترکیبی",
            settlements: settlements, confirmImmediately: false);

        Assert.Equal(InvoiceStatus.Draft, draft.Status);
        Assert.Equal(0m, GetStock(product.Id));
        Assert.Null(draft.AccountingDocumentId);

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.False(db.Payments.Any(p => p.PurchaseInvoiceId == draft.Id));
            Assert.False(db.Checks.Any(c => c.CheckNumber == "CH-9001"));
        }

        purchaseSvc.Suspend(draft.Id);
        Assert.Equal(InvoiceStatus.Suspended, purchaseSvc.GetSummaryById(draft.Id)!.Invoice.Status);
        purchaseSvc.ResumeToDraft(draft.Id);

        var confirmed = purchaseSvc.Confirm(draft.Id);
        Assert.Equal(InvoiceStatus.Confirmed, confirmed.Status);
        Assert.Equal(6_000_000m, confirmed.Total);
        Assert.NotNull(confirmed.AccountingDocumentId);
        Assert.Equal(10m, GetStock(product.Id));

        using (var db = new NovinDbContext(_dbPath))
        {
            var prod = db.Products.Single(p => p.Id == product.Id);
            Assert.Equal(550_000m, prod.AverageCost);

            var doc = db.Documents.Include(d => d.Lines).Single(d => d.Id == confirmed.AccountingDocumentId);
            Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));

            Assert.Equal(2, db.Payments.Count(p => p.PurchaseInvoiceId == confirmed.Id && !p.IsCancelled));
            Assert.Single(db.Checks.Where(c => c.Type == CheckType.Payable && c.CheckNumber == "CH-9001"));
            Assert.Single(db.BankTransactions.Where(b => b.Direction == BankTransactionDirection.Out && !b.IsCancelled));
        }

        var summary = purchaseSvc.GetSummaryById(confirmed.Id)!;
        Assert.Equal(4_500_000m, summary.PaidAmount);
        Assert.Equal(1_500_000m, summary.RemainingAmount);
    }

    [Fact]
    public void PurchaseCancel_ReversesDocumentCancelsChecksAndSoftCancelsPayments_AndBlocksInsufficientStock()
    {
        var (fyId, cash, bank, customer, supplier, product, mainWhId) = SeedBasic();
        var purchaseSvc = new PurchaseService(_dbPath);

        var inv = purchaseSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 5), supplier.Id, InvoiceType.Mixed, cash.Id,
            new[] { new PurchaseInvoiceItemInput(product.Id, 5m, 400_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 0m, shipping: 0m,
            warehouseId: mainWhId,
            settlements: new[]
            {
                new PurchaseSettlementInput(SettlementMethod.BankTransfer, 1_000_000m, bank.Id, ReferenceNumber: "PUR-CAN-1"),
                new PurchaseSettlementInput(SettlementMethod.Check, 1_000_000m, CheckNumber: "CH-CAN-1", BankName: "ملت", CheckDueDate: new DateTime(2026, 6, 15)),
            });

        // Sell 2 units so stock drops to 3; cancelling 5-unit purchase must fail.
        new SalesService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 6), customer.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 2m, 800_000m) }, 0m, 0m, 0m);

        Assert.Throws<InvalidOperationException>(() => purchaseSvc.Cancel(inv.Id, "تست کمبود موجودی"));

        // Sell nothing more; restore stock by cancelling the sale, then purchase cancel succeeds.
        var saleId = new SalesService(_dbPath).GetAll(fyId).Single().Id;
        new SalesService(_dbPath).Cancel(saleId, "بازگردانی موجودی");

        purchaseSvc.Cancel(inv.Id, "خطا در ثبت خرید");
        Assert.Equal(0m, GetStock(product.Id));

        using var db = new NovinDbContext(_dbPath);
        var cancelledInv = db.PurchaseInvoices.Single(p => p.Id == inv.Id);
        Assert.Equal(InvoiceStatus.Cancelled, cancelledInv.Status);
        var origDoc = db.Documents.Single(d => d.Id == inv.AccountingDocumentId);
        Assert.Equal(DocumentStatus.Reversed, origDoc.Status);
        Assert.True(db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id));
        Assert.Equal(CheckStatus.Cancelled, db.Checks.Single(c => c.CheckNumber == "CH-CAN-1").Status);
        Assert.True(db.Payments.Single(p => p.PurchaseInvoiceId == inv.Id).IsCancelled);
        Assert.True(db.BankTransactions.Single(b => b.ReferenceNumber == "PUR-CAN-1").IsCancelled);
    }

    [Fact]
    public void GetInvoiceHistory_ReturnsLinkedRecords_ForSalesAndPurchases()
    {
        var (fyId, cash, bank, customer, supplier, product, mainWhId) = SeedBasic();
        var purchaseSvc = new PurchaseService(_dbPath);
        var salesSvc = new SalesService(_dbPath);
        var salesRetSvc = new SalesReturnService(_dbPath);

        var purchase = purchaseSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Mixed, cash.Id,
            new[] { new PurchaseInvoiceItemInput(product.Id, 10m, 500_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 0m, shipping: 0m,
            warehouseId: mainWhId,
            settlements: new[]
            {
                new PurchaseSettlementInput(SettlementMethod.BankTransfer, 3_000_000m, bank.Id),
                new PurchaseSettlementInput(SettlementMethod.Check, 2_000_000m, CheckNumber: "CH-HIST-P", BankName: "ملی", CheckDueDate: new DateTime(2026, 7, 1)),
            });

        var purchaseHistory = purchaseSvc.GetInvoiceHistory(purchase.Id);
        Assert.NotEmpty(purchaseHistory.Documents);
        Assert.Single(purchaseHistory.Payments);
        Assert.Single(purchaseHistory.Checks);
        Assert.NotEmpty(purchaseHistory.InventoryMovements);

        var sale = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 2), customer.Id, cash.Id,
            new[] { new SalesInvoiceItemInput(product.Id, 4m, 1_000_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 0m, shipping: 0m,
            settlements: new[]
            {
                new SalesSettlementInput(SettlementMethod.Cash, 2_000_000m, cash.Id),
                new SalesSettlementInput(SettlementMethod.Check, 2_000_000m, CheckNumber: "CH-HIST-S", BankName: "ملت", CheckDueDate: new DateTime(2026, 7, 10)),
            },
            warehouseId: mainWhId);

        var ctx = salesRetSvc.GetInvoiceReturnContext(sale.Id);
        salesRetSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, sale.Id, mainWhId,
            "مرجوعی بخشی", null,
            new[] { new SalesReturnLineInput(ctx.Lines.Single().SalesInvoiceLineId, product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m,
            new[] { new ReturnSettlementInput(ReturnSettlementMethod.Credit, 1_000_000m) },
            confirmImmediately: true);

        var salesHistory = salesSvc.GetInvoiceHistory(sale.Id);
        Assert.NotEmpty(salesHistory.Documents);
        Assert.Single(salesHistory.Receipts);
        Assert.Single(salesHistory.Checks);
        Assert.NotEmpty(salesHistory.InventoryMovements);
        Assert.Single(salesHistory.SalesReturns);
    }

    [Fact]
    public void ReturnServices_FilterByWarehouseAndSettlement_AndBlockOverReturn()
    {
        var (fyId, cash, _, customer, supplier, product, mainWhId) = SeedBasic();
        var purchaseSvc = new PurchaseService(_dbPath);
        var salesSvc = new SalesService(_dbPath);
        var salesRetSvc = new SalesReturnService(_dbPath);
        var purchaseRetSvc = new PurchaseReturnService(_dbPath);

        var purchase = purchaseSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { new PurchaseInvoiceItemInput(product.Id, 10m, 500_000m) },
            0m, 0m, 0m, 0m, warehouseId: mainWhId);

        var sale = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 2), customer.Id, cash.Id,
            new[] { new SalesInvoiceItemInput(product.Id, 3m, 1_000_000m) },
            0m, 0m, 0m, 0m, warehouseId: mainWhId);

        var sCtx = salesRetSvc.GetInvoiceReturnContext(sale.Id);
        salesRetSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, sale.Id, mainWhId,
            "نقدی", null,
            new[] { new SalesReturnLineInput(sCtx.Lines.Single().SalesInvoiceLineId, product.Id, 2m, 1_000_000m) },
            0m, 0m, 0m, 0m,
            new[] { new ReturnSettlementInput(ReturnSettlementMethod.Cash, 2_000_000m, cash.Id) },
            confirmImmediately: true);

        Assert.Single(salesRetSvc.GetAll(fyId, warehouseId: mainWhId, settlementMethod: ReturnSettlementMethod.Cash));
        Assert.Empty(salesRetSvc.GetAll(fyId, warehouseId: mainWhId, settlementMethod: ReturnSettlementMethod.Check));
        Assert.Empty(salesRetSvc.GetAll(fyId, warehouseId: mainWhId + 999));

        // Only 1 unit remains returnable.
        Assert.Throws<InvalidOperationException>(() =>
            salesRetSvc.Create(
                fyId, new DateTime(2026, 4, 4), customer.Id, sale.Id, mainWhId,
                "برگشت مازاد", null,
                new[] { new SalesReturnLineInput(sCtx.Lines.Single().SalesInvoiceLineId, product.Id, 2m, 1_000_000m) },
                0m, 0m, 0m, 0m,
                new[] { new ReturnSettlementInput(ReturnSettlementMethod.Credit, 2_000_000m) },
                confirmImmediately: true));

        var pCtx = purchaseRetSvc.GetInvoiceReturnContext(purchase.Id);
        purchaseRetSvc.Create(
            fyId, new DateTime(2026, 4, 5), supplier.Id, purchase.Id, mainWhId,
            "برگشت خرید", null,
            new[] { new PurchaseReturnLineInput(pCtx.Lines.Single().PurchaseInvoiceLineId, product.Id, 1m, 500_000m) },
            0m, 0m, 0m, 0m,
            new[] { new ReturnSettlementInput(ReturnSettlementMethod.Credit, 500_000m) },
            confirmImmediately: true);

        Assert.Single(purchaseRetSvc.GetAll(fyId, warehouseId: mainWhId, settlementMethod: ReturnSettlementMethod.Credit));
        Assert.Empty(purchaseRetSvc.GetAll(fyId, warehouseId: mainWhId, settlementMethod: ReturnSettlementMethod.Cash));
    }
}
