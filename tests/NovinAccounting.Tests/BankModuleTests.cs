using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class BankModuleTests : IDisposable
{
    private readonly string _dbPath;

    public BankModuleTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-banks-{Guid.NewGuid():N}.db");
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

    private (int FyId, TreasuryAccount Cash, Bank BankMelli, Bank BankMellat, TreasuryAccount Acc1, TreasuryAccount Acc2, Customer Customer, Supplier Supplier, int PartyCustomerId, int ExpenseCatId) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست بانک 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 20_000_000m);

        var bankSvc = new BankService(_dbPath);
        var banks = bankSvc.GetBanks(includeInactive: true);
        var melli = banks.First(b => b.Code == "017");
        var mellat = banks.First(b => b.Code == "012");

        var acc1 = bankSvc.CreateBankAccount(
            fy.Id, melli.Id, "جاری ملی مرکزی", "0102030405",
            "IR060170000000100324200001", "6037991234567890",
            "شعبه مرکزی", "شرکت نوین", "حساب اصلی دریافت",
            isDefaultReceipt: true, isDefaultPayment: false,
            openingBalance: 10_000_000m, openingDate: new DateTime(2026, 3, 21));

        var acc2 = bankSvc.CreateBankAccount(
            fy.Id, mellat.Id, "جاری ملت بازار", "0908070605",
            "IR120120000000200324200002", "6104331234567890",
            "شعبه بازار", "شرکت نوین", "حساب اصلی پرداخت",
            isDefaultReceipt: false, isDefaultPayment: true,
            openingBalance: 5_000_000m, openingDate: new DateTime(2026, 3, 21));

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "C-BNK-1", "مشتری تست بانکی", "09120001111", "تهران", 0m);
        var supplier = cs.AddSupplier(fy.Id, "S-BNK-1", "تأمین‌کننده تست بانکی", "02133334444", "تهران");

        TreasuryAccount cash;
        int expCatId;
        int partyCustomerId;
        using (var db = new NovinDbContext(_dbPath))
        {
            PartyService.EnsureExistingPartiesSynced(db);
            cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
            partyCustomerId = db.Customers.First(c => c.Id == customer.Id).PartyId!.Value;

            var existingCat = db.ExpenseCategories.FirstOrDefault();
            if (existingCat is not null)
            {
                expCatId = existingCat.Id;
            }
            else
            {
                var expLedger = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "5200");
                var cat = new ExpenseCategory { Name = "کرایه حمل", LedgerAccountId = expLedger.Id };
                db.ExpenseCategories.Add(cat);
                db.SaveChanges();
                expCatId = cat.Id;
            }
        }

        return (fy.Id, cash, melli, mellat, acc1, acc2, customer, supplier, partyCustomerId, expCatId);
    }

    [Fact]
    public void BankAccounts_ManageDefaults_ValidateIbanCard_BlockDeleteWithHistory_AndInactiveGuard()
    {
        var (fyId, _, melli, mellat, acc1, acc2, _, _, _, _) = SeedBasic();
        var bankSvc = new BankService(_dbPath);
        var opSvc = new BankOperationService(_dbPath);

        // Default receipt switches uniquely when a new account claims it
        var acc3 = bankSvc.CreateBankAccount(
            fyId, mellat.Id, "پس‌انداز ملت", "112233", null, null,
            "ونک", "شرکت نوین", null, isDefaultReceipt: true, isDefaultPayment: false, openingBalance: 0m);
        Assert.Equal(acc3.Id, bankSvc.GetDefaultReceiptAccount()!.Id);
        Assert.Equal(acc2.Id, bankSvc.GetDefaultPaymentAccount()!.Id);
        Assert.False(bankSvc.GetBankAccounts().First(a => a.Id == acc1.Id).IsDefaultReceipt);

        // Invalid IBAN and card rejected
        Assert.Throws<InvalidOperationException>(() =>
            bankSvc.CreateBankAccount(fyId, melli.Id, "حساب شبا غلط", "123", "IR12345", null, null, null, null, false, false));
        Assert.Throws<InvalidOperationException>(() =>
            bankSvc.CreateBankAccount(fyId, melli.Id, "حساب کارت غلط", "124", null, "1234", null, null, null, false, false));

        // Account with opening doc history cannot be deleted, but unused account can
        Assert.Throws<InvalidOperationException>(() => bankSvc.DeleteBankAccount(acc1.Id));
        bankSvc.DeleteBankAccount(acc3.Id);
        Assert.DoesNotContain(bankSvc.GetBankAccounts(), a => a.Id == acc3.Id);

        // Deactivated account rejects operations
        bankSvc.ToggleBankAccountActive(acc2.Id, false);
        Assert.Throws<InvalidOperationException>(() =>
            opSvc.Execute(new BankOperationRequest(
                fyId, new DateTime(2026, 4, 1), BankTransactionType.Receipt, acc2.Id, 100_000m, "تست روی حساب غیرفعال")));

        // Updating metadata never alters historical balance
        bankSvc.UpdateBankAccount(acc1.Id, melli.Id, "جاری ملی اصلی (ویرایش‌شده)", "0102030405-NEW",
            "IR060170000000100324200001", "6037991234567890", "شعبه مرکزی جدید", "شرکت نوین", "توضیح", true, false);
        var sum = bankSvc.GetAccountSummary(fyId, acc1.Id);
        Assert.Equal(10_000_000m, sum.CurrentBalance);
        Assert.Equal("جاری ملی اصلی (ویرایش‌شده)", sum.Account.Name);
    }

    [Fact]
    public void AllEightBankOperations_CreateBalancedDocs_AndTransferNeverTouchesRevenueOrExpense()
    {
        var (fyId, cash, _, _, acc1, acc2, _, _, partyCustomerId, expCatId) = SeedBasic();
        var opSvc = new BankOperationService(_dbPath);
        var bankSvc = new BankService(_dbPath);
        var dt = new DateTime(2026, 4, 5);

        // 1. Receipt
        var t1 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.Receipt, acc1.Id, 2_000_000m, "دریافت متفرقه", "REF-1"));
        // 2. Payment
        var t2 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.Payment, acc1.Id, 500_000m, "پرداخت متفرقه", "REF-2"));
        // 3. Cash deposit (Cash -> Bank)
        var t3 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.CashDeposit, acc1.Id, 1_000_000m, "واریز نقدی به ملی", "REF-3", CounterpartyTreasuryAccountId: cash.Id));
        // 4. Cash withdrawal (Bank -> Cash)
        var t4 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.CashWithdrawal, acc1.Id, 400_000m, "برداشت نقدی از ملی", "REF-4", CounterpartyTreasuryAccountId: cash.Id));
        // 5. Inter-bank transfer (Acc1 -> Acc2)
        var t5 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.TransferOut, acc1.Id, 1_500_000m, "انتقال به ملت", "REF-5", CounterpartyTreasuryAccountId: acc2.Id));
        // 6. Expense payment
        var t6 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.ExpensePayment, acc2.Id, 300_000m, "پرداخت هزینه حمل", "REF-6", ExpenseCategoryId: expCatId));
        // 7. Party receipt
        var t7 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.PartyReceipt, acc1.Id, 800_000m, "دریافت از مشتری", "REF-7", PartyId: partyCustomerId));
        // 8. Party payment
        var t8 = opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.PartyPayment, acc2.Id, 200_000m, "پرداخت به طرف حساب", "REF-8", PartyId: partyCustomerId));

        // Unique sequential transaction numbers
        var numbers = new[] { t1, t2, t3, t4, t5, t6, t7, t8 }.Select(x => x.TransactionNumber).ToList();
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        Assert.True(t1.TransactionNumber < t8.TransactionNumber);

        // Same source/dest transfer and non-positive amount blocked
        Assert.Throws<InvalidOperationException>(() =>
            opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.TransferOut, acc1.Id, 100_000m, "نامعتبر", CounterpartyTreasuryAccountId: acc1.Id)));
        Assert.Throws<InvalidOperationException>(() =>
            opSvc.Execute(new BankOperationRequest(fyId, dt, BankTransactionType.Receipt, acc1.Id, 0m, "نامعتبر")));

        // Verify all accounting documents are strictly balanced and transfer doc has NO 4xxx/5xxx lines
        using (var db = new NovinDbContext(_dbPath))
        {
            var docs = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Where(d => d.FiscalYearId == fyId).ToList();
            foreach (var doc in docs)
                Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));

            var transferDoc = docs.First(d => d.Id == t5.AccountingDocumentId);
            Assert.DoesNotContain(transferDoc.Lines, l => l.Account.Code.StartsWith("4") || l.Account.Code.StartsWith("5"));
            Assert.Equal(2, db.BankTransactions.Count(t => t.AccountingDocumentId == t5.AccountingDocumentId));
        }

        // Exact balances:
        // Acc1: 10M + 2M - 0.5M + 1M - 0.4M - 1.5M + 0.8M = 11.4M
        // Acc2: 5M + 1.5M - 0.3M - 0.2M = 6.0M
        var s1 = bankSvc.GetAccountSummary(fyId, acc1.Id);
        var s2 = bankSvc.GetAccountSummary(fyId, acc2.Id);
        Assert.Equal(11_400_000m, s1.CurrentBalance);
        Assert.Equal(6_000_000m, s2.CurrentBalance);

        // Ledger turnover running balance matches account summary
        var turnover1 = bankSvc.GetAccountTurnover(fyId, acc1.Id);
        Assert.Equal(s1.CurrentBalance, turnover1.Last().RunningBalance);
    }

    [Fact]
    public void CancelTransfer_CreatesReversalDoc_CancelsPairedRows_AndRestoresExactBalances()
    {
        var (fyId, _, _, _, acc1, acc2, _, _, _, _) = SeedBasic();
        var opSvc = new BankOperationService(_dbPath);
        var bankSvc = new BankService(_dbPath);

        var tTransfer = opSvc.Execute(new BankOperationRequest(
            fyId, new DateTime(2026, 4, 10), BankTransactionType.TransferOut, acc1.Id,
            2_500_000m, "انتقال تست ابطال", "TR-99", CounterpartyTreasuryAccountId: acc2.Id));

        Assert.Equal(7_500_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).CurrentBalance);
        Assert.Equal(7_500_000m, bankSvc.GetAccountSummary(fyId, acc2.Id).CurrentBalance);

        var reversal = opSvc.Cancel(tTransfer.Id, new DateTime(2026, 4, 11), "اشتباه در مبلغ");
        Assert.NotNull(reversal.ReversalOfDocumentId);
        Assert.Equal(10_000_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).CurrentBalance);
        Assert.Equal(5_000_000m, bankSvc.GetAccountSummary(fyId, acc2.Id).CurrentBalance);

        using var db = new NovinDbContext(_dbPath);
        var pair = db.BankTransactions.Where(t => t.Id == tTransfer.Id || t.RelatedTransactionId == tTransfer.Id).ToList();
        Assert.Equal(2, pair.Count);
        Assert.All(pair, x => Assert.True(x.IsCancelled));

        // Double cancel rejected
        Assert.Throws<InvalidOperationException>(() => opSvc.Cancel(tTransfer.Id, new DateTime(2026, 4, 12), "تکراری"));
    }

    [Fact]
    public void CheckLifecycle_TracksStatusHistory_BlocksDoublePosting_AndUpdatesAvailableBalance()
    {
        var (fyId, _, _, _, acc1, acc2, customer, supplier, _, _) = SeedBasic();
        var checkSvc = new CheckService(_dbPath);
        var bankSvc = new BankService(_dbPath);

        // Received check: Create -> Deposit -> Clear
        var rChk = checkSvc.CreateReceived(fyId, new DateTime(2026, 4, 1), new DateTime(2026, 5, 1), "CHK-1001", "ملی", 3_000_000m, customer.Id, "چک مشتری");
        checkSvc.Deposit(rChk.Id, acc1.Id);
        Assert.Throws<InvalidOperationException>(() => checkSvc.Deposit(rChk.Id, acc1.Id)); // double deposit blocked

        // Deposit alone moves to 1212, does NOT increase bank cash balance yet
        Assert.Equal(10_000_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).CurrentBalance);
        Assert.Equal(3_000_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).InCollectionReceivedChecks);

        checkSvc.MarkCleared(rChk.Id, acc1.Id);
        Assert.Throws<InvalidOperationException>(() => checkSvc.MarkCleared(rChk.Id, acc1.Id)); // double clear blocked
        Assert.Equal(13_000_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).CurrentBalance);

        var rHistory = checkSvc.GetStatusHistory(rChk.Id);
        Assert.Equal(3, rHistory.Count);
        Assert.Equal(CheckStatus.Cleared, rHistory.Last().ToStatus);

        // Received check: Create -> Deposit -> Bounce (Return)
        var bChk = checkSvc.CreateReceived(fyId, new DateTime(2026, 4, 2), new DateTime(2026, 5, 2), "CHK-1002", "ملت", 1_000_000m, customer.Id, "چک برگشتی تست");
        checkSvc.Deposit(bChk.Id, acc1.Id);
        checkSvc.MarkReturned(bChk.Id, "عدم موجودی");
        Assert.Throws<InvalidOperationException>(() => checkSvc.MarkReturned(bChk.Id, "تکراری"));
        Assert.Equal(13_000_000m, bankSvc.GetAccountSummary(fyId, acc1.Id).CurrentBalance);

        // Received check: CashCollect directly
        var cChk = checkSvc.CreateReceived(fyId, new DateTime(2026, 4, 3), new DateTime(2026, 5, 3), "CHK-1003", "صادرات", 500_000m, customer.Id, "وصول نقدی");
        checkSvc.CashCollect(cChk.Id, acc2.Id, "نقد کردن مستقیم");
        Assert.Equal(5_500_000m, bankSvc.GetAccountSummary(fyId, acc2.Id).CurrentBalance);

        // Payable check linked to bank account reduces AvailableBalance until cleared
        var pChk = checkSvc.CreatePayable(fyId, new DateTime(2026, 4, 4), new DateTime(2026, 5, 4), "PAY-2001", "ملت", 1_200_000m, supplier.Id, "چک به تأمین‌کننده", acc2.Id);
        var sBefore = bankSvc.GetAccountSummary(fyId, acc2.Id);
        Assert.Equal(5_500_000m, sBefore.CurrentBalance);
        Assert.Equal(1_200_000m, sBefore.PendingPayableChecks);
        Assert.Equal(4_300_000m, sBefore.AvailableBalance);

        checkSvc.MarkCleared(pChk.Id, acc2.Id);
        var sAfter = bankSvc.GetAccountSummary(fyId, acc2.Id);
        Assert.Equal(4_300_000m, sAfter.CurrentBalance);
        Assert.Equal(0m, sAfter.PendingPayableChecks);
        Assert.Equal(4_300_000m, sAfter.AvailableBalance);
    }

    [Fact]
    public void Reconciliation_NeverPostsAutomatically_OnlyExplicitAdjustmentPostsDoc()
    {
        var (fyId, _, _, _, acc1, _, _, _, _, _) = SeedBasic();
        var opSvc = new BankOperationService(_dbPath);
        var reconSvc = new BankReconciliationService(_dbPath);

        opSvc.Execute(new BankOperationRequest(
            fyId, new DateTime(2026, 4, 15), BankTransactionType.Receipt, acc1.Id, 1_500_000m, "واریز مشتری", "TRACK-777"));

        int docCountBefore;
        using (var db = new NovinDbContext(_dbPath))
            docCountBefore = db.Documents.Count();

        // Add matching statement row + unmatched fee row -> ZERO new documents
        var rowMatch = reconSvc.AddStatementRow(acc1.Id, new DateTime(2026, 4, 15), 1_500_000m, BankTransactionDirection.In, "TRACK-777", "واریز در صورت‌حساب");
        var rowFee = reconSvc.AddStatementRow(acc1.Id, new DateTime(2026, 4, 16), 25_000m, BankTransactionDirection.Out, "FEE-1", "کارمزد بانکی");

        var matched = reconSvc.AutoMatch(fyId, acc1.Id);
        Assert.Equal(1, matched);

        using (var db = new NovinDbContext(_dbPath))
            Assert.Equal(docCountBefore, db.Documents.Count());

        reconSvc.MarkDiscrepancyReviewed(rowFee.Id, "بررسی اولیه کارمزد");
        Assert.Equal(BankReconciliationStatus.ReviewedDiscrepancy, reconSvc.GetEntries(acc1.Id).First(e => e.Id == rowFee.Id).Status);

        // Explicit confirmed adjustment creates 1 balanced document and marks row matched
        var adjTxn = reconSvc.PostConfirmedAdjustment(rowFee.Id, fyId, BankTransactionType.Payment, null, null, "ثبت قطعی کارمزد بانکی");
        Assert.NotNull(adjTxn.AccountingDocumentId);

        using (var db = new NovinDbContext(_dbPath))
            Assert.Equal(docCountBefore + 1, db.Documents.Count());
        Assert.Equal(BankReconciliationStatus.Matched, reconSvc.GetEntries(acc1.Id).First(e => e.Id == rowFee.Id).Status);
        Assert.Equal(BankReconciliationStatus.Matched, reconSvc.GetEntries(acc1.Id).First(e => e.Id == rowMatch.Id).Status);
    }

    [Fact]
    public void ReportsAndExcelCsvExport_ReturnAccurateFigures()
    {
        var (fyId, _, melli, _, acc1, acc2, _, _, partyCustomerId, _) = SeedBasic();
        var opSvc = new BankOperationService(_dbPath);
        var reportSvc = new BankReportService(_dbPath);

        opSvc.Execute(new BankOperationRequest(fyId, new DateTime(2026, 4, 20), BankTransactionType.PartyReceipt, acc1.Id, 700_000m, "دریافت", "R-1", PartyId: partyCustomerId));
        opSvc.Execute(new BankOperationRequest(fyId, new DateTime(2026, 4, 20), BankTransactionType.TransferOut, acc1.Id, 300_000m, "انتقال", "T-1", CounterpartyTreasuryAccountId: acc2.Id));

        Assert.Equal(2, reportSvc.GetAllBankBalancesReport(fyId).Count);
        Assert.NotEmpty(reportSvc.GetAccountTurnoverReport(fyId, acc1.Id, null, null));
        Assert.NotEmpty(reportSvc.GetReceiptsAndPaymentsReport(fyId, melli.Id, acc1.Id, null, null));
        Assert.Single(reportSvc.GetTransfersReport(fyId, null, null, null));
        Assert.NotEmpty(reportSvc.GetDailySummaryReport(fyId));
        Assert.NotEmpty(reportSvc.GetMonthlySummaryReport(fyId));
        Assert.NotEmpty(reportSvc.GetByBankReport(fyId, melli.Id, null, null));
        Assert.Single(reportSvc.GetByPartyReport(fyId, partyCustomerId, null, null));
        Assert.Empty(reportSvc.GetBankChecksReport(fyId));

        var xlsPath = Path.Combine(Path.GetTempPath(), $"bank-report-{Guid.NewGuid():N}.xls");
        var csvPath = Path.Combine(Path.GetTempPath(), $"bank-report-{Guid.NewGuid():N}.csv");
        try
        {
            var headers = new[] { "حساب", "مبلغ" };
            var rows = new List<IReadOnlyList<object?>> { new object?[] { "جاری ملی", 10_400_000m } };
            BankExcelExporter.ExportToExcelXml(xlsPath, "مانده بانک", headers, rows);
            BankExcelExporter.ExportToCsv(csvPath, headers, rows);

            Assert.True(File.Exists(xlsPath));
            Assert.Contains("DisplayRightToLeft", File.ReadAllText(xlsPath));
            Assert.True(File.Exists(csvPath));
            Assert.Contains("جاری ملی", File.ReadAllText(csvPath));
        }
        finally
        {
            if (File.Exists(xlsPath)) File.Delete(xlsPath);
            if (File.Exists(csvPath)) File.Delete(csvPath);
        }
    }
}
