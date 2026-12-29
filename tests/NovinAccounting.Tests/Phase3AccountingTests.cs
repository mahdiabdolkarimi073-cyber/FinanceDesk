using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class Phase3AccountingTests : IDisposable
{
    private readonly string _dbPath;

    public Phase3AccountingTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-p3-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { if (File.Exists(_dbPath + suffix)) File.Delete(_dbPath + suffix); } catch { }
        }
    }

    private FiscalYear SetupFiscalYear(decimal openingCash = 10_000_000m) =>
        new FiscalYearService(_dbPath).Create(
            "سال 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403),
            makeDefault: true,
            openingCashBalance: openingCash);

    private Account AddCustomInventoryAccount(int fyId, string code = "1311")
    {
        using var db = new NovinDbContext(_dbPath);
        var group = db.Accounts.First(a => a.FiscalYearId == fyId && a.Code == "1300");
        var acc = new Account
        {
            Code = code, Name = "موجودی کالای ویژه", Type = AccountType.Asset,
            IsGroup = false, ParentId = group.Id, FiscalYearId = fyId,
        };
        db.Accounts.Add(acc);
        db.SaveChanges();
        return acc;
    }

    private void AssertBalancedTrialBalance(int fyId)
    {
        var tb = new AccountingDocumentService(_dbPath).GetTrialBalance(fyId);
        Assert.Equal(tb.Sum(r => r.BalanceDebit), tb.Sum(r => r.BalanceCredit));
    }

    [Fact]
    public void ChartOfAccounts_HasCorrectNamesAndStandardAccounts()
    {
        var fy = SetupFiscalYear(0m);
        var accounts = new AccountService(_dbPath).GetAll(fy.Id);

        Assert.Equal("حساب‌های دریافتنی مشتریان", accounts.First(a => a.Code == "1210").Name);
        Assert.Equal(AccountType.Asset, accounts.First(a => a.Code == "1211").Type);
        Assert.Equal(AccountType.Asset, accounts.First(a => a.Code == "1212").Type);
        Assert.Equal(AccountType.Liability, accounts.First(a => a.Code == "2113").Type);
        Assert.Equal(AccountType.Liability, accounts.First(a => a.Code == "2114").Type);
        Assert.Equal(AccountType.Revenue, accounts.First(a => a.Code == "4400").Type);
    }

    [Fact]
    public void EnsureStandardAccounts_RenamesLegacy1210AndAddsMissingAccounts_WithoutRewritingOldDocs()
    {
        var fy = SetupFiscalYear(0m);
        using (var db = new NovinDbContext(_dbPath))
        {
            var ar = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1210");
            ar.Name = "پیش‌ دریافت از مشتریان";
            var toRemove = db.Accounts.Where(a => a.FiscalYearId == fy.Id &&
                new[] { "1211", "1212", "2114", "4400" }.Contains(a.Code)).ToList();
            db.Accounts.RemoveRange(toRemove);
            db.SaveChanges();

            // Also record an old document on 5400 to confirm it stays untouched
            var cash = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1111");
            var oldTax = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "5400");
            db.Documents.Add(new AccountingEngine().CreateDocument(1, DateTime.Today, "سند قدیمی مالیات", fy.Id,
                new[]
                {
                    new AccountingEngine.JournalLine(cash.Id, 100m, 0m, "cash"),
                    new AccountingEngine.JournalLine(oldTax.Id, 0m, 100m, "old vat"),
                }));
            db.SaveChanges();
        }

        new DatabaseInitializationService(_dbPath).Initialize();

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.Equal("حساب‌های دریافتنی مشتریان", db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1210").Name);
            Assert.Contains(db.Accounts, a => a.FiscalYearId == fy.Id && a.Code == "1211");
            Assert.Contains(db.Accounts, a => a.FiscalYearId == fy.Id && a.Code == "1212");
            Assert.Contains(db.Accounts, a => a.FiscalYearId == fy.Id && a.Code == "2114" && a.Type == AccountType.Liability);
            Assert.Contains(db.Accounts, a => a.FiscalYearId == fy.Id && a.Code == "4400" && a.Type == AccountType.Revenue);

            // Old document line on 5400 must remain untouched
            var oldDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.Description == "سند قدیمی مالیات");
            Assert.Contains(oldDoc.Lines, l => l.Account!.Code == "5400" && l.Credit == 100m);
        }
    }

    [Fact]
    public void ReceivedCheque_ReceiveDepositClear_PostsExpectedJournalEntries()
    {
        var fy = SetupFiscalYear(0m);
        var csSvc = new CustomerSupplierService(_dbPath);
        var customer = csSvc.AddCustomer(fy.Id, "C1", "مشتری چک", null, null, 0m);
        var bank = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Bank);
        var checkSvc = new CheckService(_dbPath);

        // Receive: Dr 1211 / Cr 1210
        var check = checkSvc.CreateReceived(fy.Id, DateTime.Today, DateTime.Today.AddDays(15), "CH-1", "ملت", 500_000m, customer.Id, "چک");
        // Deposit: Dr 1212 / Cr 1211
        checkSvc.Deposit(check.Id, bank.Id);
        // Clear: Dr Bank (1112) / Cr 1212
        checkSvc.MarkCleared(check.Id);

        using var db = new NovinDbContext(_dbPath);
        var docs = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.ReferenceType == "Check" && d.ReferenceId == check.Id)
            .OrderBy(d => d.DocumentNumber).ToList();
        Assert.Equal(3, docs.Count);

        Assert.Contains(docs[0].Lines, l => l.Account!.Code == "1211" && l.Debit == 500_000m && l.CustomerId == customer.Id);
        Assert.Contains(docs[0].Lines, l => l.Account!.Code == "1210" && l.Credit == 500_000m && l.CustomerId == customer.Id);

        Assert.Contains(docs[1].Lines, l => l.Account!.Code == "1212" && l.Debit == 500_000m && l.CustomerId == customer.Id);
        Assert.Contains(docs[1].Lines, l => l.Account!.Code == "1211" && l.Credit == 500_000m && l.CustomerId == customer.Id);

        Assert.Contains(docs[2].Lines, l => l.Account!.Code == "1112" && l.Debit == 500_000m);
        Assert.Contains(docs[2].Lines, l => l.Account!.Code == "1212" && l.Credit == 500_000m && l.CustomerId == customer.Id);

        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void ReceivedCheque_ClearDirectlyFromInHand_CreditsNotesReceivable1211()
    {
        var fy = SetupFiscalYear(0m);
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var bank = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Bank);
        var checkSvc = new CheckService(_dbPath);

        var check = checkSvc.CreateReceived(fy.Id, DateTime.Today, DateTime.Today.AddDays(5), "CH-2", "ملی", 250_000m, customer.Id, null);
        checkSvc.MarkCleared(check.Id, bank.Id);

        using var db = new NovinDbContext(_dbPath);
        var clearDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.ReferenceType == "Check" && d.ReferenceId == check.Id)
            .OrderByDescending(d => d.DocumentNumber).First();
        Assert.Contains(clearDoc.Lines, l => l.Account!.Code == "1112" && l.Debit == 250_000m);
        Assert.Contains(clearDoc.Lines, l => l.Account!.Code == "1211" && l.Credit == 250_000m && l.CustomerId == customer.Id);
        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void ReceivedCheque_Return_CreditsHoldingAccountAndRestoresReceivable()
    {
        var fy = SetupFiscalYear(0m);
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var bank = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Bank);
        var checkSvc = new CheckService(_dbPath);

        // Return from InHand -> Cr 1211
        var c1 = checkSvc.CreateReceived(fy.Id, DateTime.Today, DateTime.Today.AddDays(5), "CH-R1", "صادرات", 100_000m, customer.Id, null);
        checkSvc.MarkReturned(c1.Id);

        // Return from Deposited -> Cr 1212
        var c2 = checkSvc.CreateReceived(fy.Id, DateTime.Today, DateTime.Today.AddDays(5), "CH-R2", "تجارت", 200_000m, customer.Id, null);
        checkSvc.Deposit(c2.Id, bank.Id);
        checkSvc.MarkReturned(c2.Id);

        using var db = new NovinDbContext(_dbPath);
        var ret1 = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.ReferenceType == "Check" && d.ReferenceId == c1.Id).OrderByDescending(d => d.DocumentNumber).First();
        Assert.Contains(ret1.Lines, l => l.Account!.Code == "1210" && l.Debit == 100_000m && l.CustomerId == customer.Id);
        Assert.Contains(ret1.Lines, l => l.Account!.Code == "1211" && l.Credit == 100_000m && l.CustomerId == customer.Id);

        var ret2 = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.ReferenceType == "Check" && d.ReferenceId == c2.Id).OrderByDescending(d => d.DocumentNumber).First();
        Assert.Contains(ret2.Lines, l => l.Account!.Code == "1210" && l.Debit == 200_000m && l.CustomerId == customer.Id);
        Assert.Contains(ret2.Lines, l => l.Account!.Code == "1212" && l.Credit == 200_000m && l.CustomerId == customer.Id);

        Assert.Equal(0m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));
        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void PayableCheque_IssueAndClear_PostsExpectedJournalEntries()
    {
        var fy = SetupFiscalYear(1_000_000m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var bank = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Bank);
        var checkSvc = new CheckService(_dbPath);

        var check = checkSvc.CreatePayable(fy.Id, DateTime.Today, DateTime.Today.AddDays(10), "CH-P1", "ملت", 400_000m, supplier.Id, null);
        checkSvc.MarkCleared(check.Id, bank.Id);

        using var db = new NovinDbContext(_dbPath);
        var docs = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.ReferenceType == "Check" && d.ReferenceId == check.Id)
            .OrderBy(d => d.DocumentNumber).ToList();
        Assert.Equal(2, docs.Count);

        Assert.Contains(docs[0].Lines, l => l.Account!.Code == "2111" && l.Debit == 400_000m && l.SupplierId == supplier.Id);
        Assert.Contains(docs[0].Lines, l => l.Account!.Code == "2113" && l.Credit == 400_000m && l.SupplierId == supplier.Id);

        Assert.Contains(docs[1].Lines, l => l.Account!.Code == "2113" && l.Debit == 400_000m && l.SupplierId == supplier.Id);
        Assert.Contains(docs[1].Lines, l => l.Account!.Code == "1112" && l.Credit == 400_000m);

        Assert.Throws<InvalidOperationException>(() => checkSvc.MarkReturned(check.Id));
        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void SalesInvoice_PostsVatAfterDiscount_FreightIncome_AndCustomInventoryAccount()
    {
        var fy = SetupFiscalYear(5_000_000m);
        var customInv = AddCustomInventoryAccount(fy.Id, "1311");
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالای ویژه", null, null, "عدد", 100_000m, 0m);
        using (var db = new NovinDbContext(_dbPath))
        {
            var p = db.Products.First(x => x.Id == product.Id);
            p.InventoryAccountId = customInv.Id;
            db.SaveChanges();
        }
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        // Purchase 10 @ 40,000 + freight 10,000 => total inventory cost 410,000 (41,000/unit) debited to 1311
        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 10m, 40_000m) }, shipping: 10_000m);

        // Sell 5 @ 100,000 = 500,000; discount 100,000 => netSales 400,000; VAT 10% after discount = 40,000; freight = 25,000; total = 465,000
        var invoice = new SalesService(_dbPath).Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 5m, 100_000m) }, discount: 100_000m, taxRate: 10m, shipping: 25_000m);

        Assert.Equal(40_000m, invoice.TaxAmount);
        Assert.Equal(465_000m, invoice.Total);

        using (var db = new NovinDbContext(_dbPath))
        {
            var purDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "PurchaseInvoice");
            Assert.Contains(purDoc.Lines, l => l.Account!.Code == "1311" && l.Debit == 410_000m);
            Assert.DoesNotContain(purDoc.Lines, l => l.Account!.Code == "1310");

            var saleDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "SalesInvoice");
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "1210" && l.Debit == 465_000m && l.CustomerId == customer.Id);
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "4100" && l.Credit == 400_000m);
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "2114" && l.Credit == 40_000m);
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "4400" && l.Credit == 25_000m);
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "5100" && l.Debit == 205_000m);
            Assert.Contains(saleDoc.Lines, l => l.Account!.Code == "1311" && l.Credit == 205_000m);
            Assert.DoesNotContain(saleDoc.Lines, l => l.Account!.Code == "1310");
            Assert.DoesNotContain(saleDoc.Lines, l => l.Account!.Code == "5400");
        }

        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void SalesInvoice_DuplicateLinesOversell_AndInvalidDiscount_ThrowWithoutSaving()
    {
        var fy = SetupFiscalYear(5_000_000m);
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 50_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 5m, 10_000m) }, 0m);

        var salesSvc = new SalesService(_dbPath);
        // 3 + 3 = 6 > stock 5 -> must throw
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Cash, cash.Id,
                new[] { (product.Id, 3m, 50_000m), (product.Id, 3m, 50_000m) }, 0m, 0m, 0m));

        // discount > subTotal -> must throw before saving invoice
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Cash, cash.Id,
                new[] { (product.Id, 2m, 50_000m) }, 150_000m, 9m, 0m));

        Assert.Empty(salesSvc.GetAll(fy.Id));
    }

    [Fact]
    public void PurchaseInvoice_DuplicateProductLines_AndFreightAllocation_ComputeExactAverageCost()
    {
        var fy = SetupFiscalYear(10_000_000m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 100_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        // Two lines of same product: 10 @ 10,000 (=100k) and 10 @ 20,000 (=200k), plus 30,000 freight (allocated 10k / 20k)
        // Total cost = 330,000 for 20 units => AverageCost = 16,500
        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 10m, 10_000m), (product.Id, 10m, 20_000m) }, shipping: 30_000m);

        var loaded = new InventoryItemService(_dbPath).GetProductsWithStock().Single(x => x.Product.Id == product.Id);
        Assert.Equal(20m, loaded.Stock);
        Assert.Equal(16_500m, loaded.Product.AverageCost);
        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void SalesCancel_RestoresOriginalIssueCostAndAverageCost_AndMarksDocReversedWithoutDoubleCancelling()
    {
        var fy = SetupFiscalYear(10_000_000m);
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 100_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        var purSvc = new PurchaseService(_dbPath);
        var salesSvc = new SalesService(_dbPath);

        // Buy 10 @ 100 => avg 100, stock 10
        purSvc.Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 10m, 100m) }, 0m);

        // Sell 5 (issued @ 100) => remaining 5 @ 100
        var sale = salesSvc.Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 5m, 200m) }, 0m, 0m, 0m);

        // Intervening purchase: buy 5 @ 200 => remaining 10 units, total cost 1,500 => avg 150
        purSvc.Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 5m, 200m) }, 0m);

        // Cancel the sale: restores 5 units @ ORIGINAL cost 100 (NOT 150!)
        // New stock = 15, total cost = 1,500 + 500 = 2,000 => avg = round(2000/15) = 133
        salesSvc.Cancel(sale.Id);

        var loaded = new InventoryItemService(_dbPath).GetProductsWithStock().Single(x => x.Product.Id == product.Id);
        Assert.Equal(15m, loaded.Stock);
        Assert.Equal(133m, loaded.Product.AverageCost);

        var cancelMove = new InventoryItemService(_dbPath).GetMovements(product.Id)
            .Single(m => m.ReferenceType == "SalesInvoiceCancel");
        Assert.Equal(100m, cancelMove.UnitPrice);

        using (var db = new NovinDbContext(_dbPath))
        {
            var origDoc = db.Documents.Single(d => d.ReferenceType == "SalesInvoice" && d.ReversalOfDocumentId == null);
            Assert.Equal(DocumentStatus.Reversed, origDoc.Status);
        }

        // Cancelled sale must net to 0 in TrialBalance, ProfitAndLoss, and CustomerBalance (not double-cancelled!)
        Assert.Equal(0m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));
        var pnl = new ReportService(_dbPath).GetProfitAndLoss(fy.Id);
        Assert.Equal(0m, pnl.First(r => r.Label == "سود خالص").Amount);
        AssertBalancedTrialBalance(fy.Id);
    }

    [Fact]
    public void PostingGuards_BlockGroupAccountsAndClosedFiscalYear()
    {
        var fy = SetupFiscalYear(1_000_000m);
        var accounts = new AccountService(_dbPath).GetAll(fy.Id);
        var groupAcc = accounts.First(a => a.IsGroup && a.Code == "1110");
        var sales = accounts.First(a => a.Code == "4100");
        var docSvc = new AccountingDocumentService(_dbPath);

        Assert.Throws<InvalidOperationException>(() =>
            docSvc.CreateManual(fy.Id, DateTime.Today, "ثبت روی گروه",
                new[]
                {
                    new AccountingEngine.JournalLine(groupAcc.Id, 100m, 0m, "d"),
                    new AccountingEngine.JournalLine(sales.Id, 0m, 100m, "c"),
                }));

        // Close fiscal year and confirm posting is blocked
        using (var db = new NovinDbContext(_dbPath))
        {
            var fyEntity = db.FiscalYears.First(f => f.Id == fy.Id);
            fyEntity.IsClosed = true;
            db.SaveChanges();
        }

        var cash = accounts.First(a => a.Code == "1111");
        Assert.Throws<InvalidOperationException>(() =>
            docSvc.CreateManual(fy.Id, DateTime.Today, "ثبت در سال بسته",
                new[]
                {
                    new AccountingEngine.JournalLine(cash.Id, 100m, 0m, "d"),
                    new AccountingEngine.JournalLine(sales.Id, 0m, 100m, "c"),
                }));
    }
}
