using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using Xunit;

namespace NovinAccounting.Tests;

public class IntegrationTests : IDisposable
{
    private readonly string _dbPath;

    public IntegrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-test-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, $"{_dbPath}-wal", $"{_dbPath}-shm" })
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    private FiscalYear SetupFiscalYear(decimal openingCash = 0m)
    {
        var svc = new FiscalYearService(_dbPath);
        var fy = svc.Create("سال تست 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403), true, openingCash);
        return fy;
    }

    [Fact]
    public void FiscalYearCreation_SeedsChartOfAccounts()
    {
        SetupFiscalYear();
        var accounts = new AccountService(_dbPath).GetAll(1);
        Assert.Contains(accounts, a => a.Code == "1111");
        Assert.Contains(accounts, a => a.Code == "1112");
        Assert.Contains(accounts, a => a.Code == "1310");
        Assert.Contains(accounts, a => a.Code == "4100");
        Assert.Contains(accounts, a => a.Code == "2111");
    }

    [Fact]
    public void FiscalYearCreation_SeedsTreasuryAccounts()
    {
        SetupFiscalYear(5_000_000m);
        var treasuries = new TreasuryService(_dbPath).GetAccounts();
        Assert.Equal(2, treasuries.Count);
        Assert.Contains(treasuries, t => t.Type == TreasuryAccountType.Cash);
        Assert.Contains(treasuries, t => t.Type == TreasuryAccountType.Bank);
    }

    [Fact]
    public void ManualDocument_MustBalance()
    {
        SetupFiscalYear();
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");

        var doc = docSvc.CreateManual(1, DateTime.Today, "فروش نقدی",
            new List<AccountingEngine.JournalLine>
            {
                new(cash.Id, 1_000_000m, 0m, "debit cash"),
                new(sales.Id, 0m, 1_000_000m, "credit sales"),
            });

        Assert.NotEqual(0, doc.Id);
        Assert.Equal(DocumentStatus.Posted, doc.Status);
    }

    [Fact]
    public void ManualDocument_Unbalanced_Throws()
    {
        SetupFiscalYear();
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");

        Assert.Throws<AccountingEngine.UnbalancedDocumentException>(() =>
            docSvc.CreateManual(1, DateTime.Today, "نامیزان",
                new List<AccountingEngine.JournalLine>
                {
                    new(cash.Id, 500m, 0m, "d"),
                    new(sales.Id, 0m, 400m, "c"),
                }));
    }

    [Fact]
    public void DocumentNumbers_AreUniqueAndSequential()
    {
        SetupFiscalYear();
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");

        for (int i = 0; i < 3; i++)
        {
            docSvc.CreateManual(1, DateTime.Today, $"سند {i}",
                new List<AccountingEngine.JournalLine>
                {
                    new(cash.Id, 100m, 0m, "d"),
                    new(sales.Id, 0m, 100m, "c"),
                });
        }
        var all = docSvc.GetAll(1);
        Assert.Equal(3, all.Count);
        Assert.Equal(new[] { 3, 2, 1 }, all.Select(d => d.DocumentNumber).OrderByDescending(n => n).ToArray());
    }

    [Fact]
    public void ReverseDocument_CreatesBalancedReversal()
    {
        SetupFiscalYear();
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");

        var doc = docSvc.CreateManual(1, DateTime.Today, "اصلی",
            new List<AccountingEngine.JournalLine>
            {
                new(cash.Id, 700m, 0m, "d"),
                new(sales.Id, 0m, 700m, "c"),
            });

        var reversal = docSvc.Reverse(doc.Id, DateTime.Today);
        Assert.True(reversal.IsBalanced);
        Assert.Equal(doc.TotalDebit, reversal.TotalCredit);
    }

    [Fact]
    public void TrialBalance_SumsCorrectly()
    {
        SetupFiscalYear();
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");

        docSvc.CreateManual(1, DateTime.Today, "سند",
            new List<AccountingEngine.JournalLine>
            {
                new(cash.Id, 2_000m, 0m, "d"),
                new(sales.Id, 0m, 2_000m, "c"),
            });

        var rows = docSvc.GetTrialBalance(1);
        Assert.Equal(rows.Sum(r => r.BalanceDebit), rows.Sum(r => r.BalanceCredit));
        var cashRow = rows.First(r => r.AccountCode == "1111");
        Assert.Equal(2_000m, cashRow.BalanceDebit);
    }

    [Fact]
    public void FullSalesFlow_PostsDocumentAndUpdatesInventory()
    {
        SetupFiscalYear(1_000_000m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری تست", "021-1234", null, 0m);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا تست", null, null, "عدد", 50_000m, 0m);

        // Purchase 10 units at 30,000
        var supplierSvc = new CustomerSupplierService(_dbPath);
        supplierSvc.AddSupplier(1, "S1", "تامین‌کننده تست", null, null);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);
        var bank = treasury.First(t => t.Type == TreasuryAccountType.Bank);

        var purchaseSvc = new PurchaseService(_dbPath);
        var purchase = purchaseSvc.Create(1, DateTime.Today, 1, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 30_000m) }, 0m);
        Assert.Equal(InvoiceStatus.Confirmed, purchase.Status);

        // Stock check via movements
        var movements = invSvc.GetMovements(product.Id);
        Assert.Single(movements);
        Assert.Equal(10m, movements[0].Quantity);
        Assert.Equal(InventoryMovementType.Receipt, movements[0].Type);

        // Cash started at 1,000,000 via OpeningBalance document and decreased by 300,000
        var treasury2 = new TreasuryService(_dbPath).GetAccountsWithBalances(1);
        var cashAfter = treasury2.First(t => t.Account.Id == cash.Id);
        Assert.Equal(0m, cashAfter.Account.OpeningBalance);
        Assert.Equal(700_000m, cashAfter.Balance);

        var docSvc = new AccountingDocumentService(_dbPath);
        var docs = docSvc.GetAll(1);
        Assert.Contains(docs, d => d.ReferenceType == "PurchaseInvoice");

        // Sale of 4 units at 50,000
        var salesSvc = new SalesService(_dbPath);
        var invoice = salesSvc.Create(1, DateTime.Today, 1, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 4m, 50_000m) }, 0m, 0m, 0m);
        Assert.Equal(200_000m, invoice.Total);

        var saleMovements = invSvc.GetMovements(product.Id).Where(m => m.Type == InventoryMovementType.Issue).ToList();
        Assert.Single(saleMovements);
        Assert.Equal(4m, saleMovements[0].Quantity);

        var allDocs = docSvc.GetAll(1);
        Assert.Contains(allDocs, d => d.ReferenceType == "SalesInvoice");
    }

    [Fact]
    public void SalesInvoice_InsufficientStock_Throws()
    {
        SetupFiscalYear(1_000_000m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری", null, null, 0m);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا", null, null, "عدد", 10_000m, 0m);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        var salesSvc = new SalesService(_dbPath);
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.Create(1, DateTime.Today, 1, InvoiceType.Cash, cash.Id,
                new List<(int, decimal, decimal)> { (product.Id, 5m, 10_000m) }, 0m, 0m, 0m));
    }

    [Fact]
    public void ReceiptAndPayment_CreateBalancedDocuments()
    {
        SetupFiscalYear(500_000m);
        var treasurySvc = new TreasuryService(_dbPath);
        var accounts = treasurySvc.GetAccounts();
        var cash = accounts.First(t => t.Type == TreasuryAccountType.Cash);

        var receipt = treasurySvc.CreateGeneralReceipt(1, DateTime.Today, cash.Id, 250_000m,
            ReceiptPaymentType.Cash, "دریافت متفرقه", null);
        Assert.Equal(250_000m, receipt.Amount);

        var payment = treasurySvc.CreateGeneralPayment(1, DateTime.Today, cash.Id, 100_000m,
            ReceiptPaymentType.Cash, "پرداخت متفرقه", null);
        Assert.Equal(100_000m, payment.Amount);

        var docSvc = new AccountingDocumentService(_dbPath);
        var rows = docSvc.GetTrialBalance(1);
        Assert.Equal(rows.Sum(r => r.BalanceDebit), rows.Sum(r => r.BalanceCredit));
    }

    [Fact]
    public void Transfer_BetweenAccounts_Balances()
    {
        SetupFiscalYear(1_000_000m);
        var treasurySvc = new TreasuryService(_dbPath);
        var accounts = treasurySvc.GetAccounts();
        var cash = accounts.First(t => t.Type == TreasuryAccountType.Cash);
        var bank = accounts.First(t => t.Type == TreasuryAccountType.Bank);

        treasurySvc.Transfer(1, DateTime.Today, cash.Id, bank.Id, 400_000m, "انتقال به بانک");

        var docSvc = new AccountingDocumentService(_dbPath);
        var rows = docSvc.GetTrialBalance(1);
        Assert.Equal(rows.Sum(r => r.BalanceDebit), rows.Sum(r => r.BalanceCredit));
    }

    [Fact]
    public void Transfer_SameAccount_Throws()
    {
        SetupFiscalYear(1_000_000m);
        var treasurySvc = new TreasuryService(_dbPath);
        var accounts = treasurySvc.GetAccounts();
        var cash = accounts.First(t => t.Type == TreasuryAccountType.Cash);
        Assert.Throws<InvalidOperationException>(() =>
            treasurySvc.Transfer(1, DateTime.Today, cash.Id, cash.Id, 100m, "غیرمجاز"));
    }

    [Fact]
    public void ExpenseAndIncome_CreateBalancedDocuments()
    {
        SetupFiscalYear(2_000_000m);
        var eiSvc = new ExpenseIncomeService(_dbPath);
        var expenseCat = eiSvc.AddExpenseCategory(1, "اجاره");
        var incomeCat = eiSvc.AddIncomeCategory(1, "سایر درآمد");
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        eiSvc.CreateExpense(1, DateTime.Today, expenseCat.Id, cash.Id, 150_000m, "اجاره دفتر");
        eiSvc.CreateIncome(1, DateTime.Today, incomeCat.Id, cash.Id, 80_000m, "درآمد متفرقه");

        var docSvc = new AccountingDocumentService(_dbPath);
        var rows = docSvc.GetTrialBalance(1);
        Assert.Equal(rows.Sum(r => r.BalanceDebit), rows.Sum(r => r.BalanceCredit));
    }

    [Fact]
    public void ProfitAndLoss_ComputesNetProfit()
    {
        SetupFiscalYear(1_000_000m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری", null, null, 0m);
        new CustomerSupplierService(_dbPath).AddSupplier(1, "S1", "تامین‌کننده", null, null);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا", null, null, "عدد", 50_000m, 0m);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        // Buy 10 @ 30k = 300k cash
        new PurchaseService(_dbPath).Create(1, DateTime.Today, 1, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 30_000m) }, 0m);

        // Sell 6 @ 50k = 300k revenue, COGS 180k → profit 120k
        new SalesService(_dbPath).Create(1, DateTime.Today, 1, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 6m, 50_000m) }, 0m, 0m, 0m);

        var pnl = new ReportService(_dbPath).GetProfitAndLoss(1);
        Assert.Equal(300_000m, pnl.First(r => r.Label == "درآمد فروش").Amount);
        Assert.Equal(-180_000m, pnl.First(r => r.Label == "بهای تمام‌شده کالای فروش رفته").Amount);
        Assert.Equal(120_000m, pnl.First(r => r.Label == "سود خالص").Amount);
    }

    [Fact]
    public void BalanceSheet_Balances()
    {
        SetupFiscalYear(1_000_000m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری", null, null, 0m);
        new CustomerSupplierService(_dbPath).AddSupplier(1, "S1", "تامین‌کننده", null, null);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا", null, null, "عدد", 50_000m, 0m);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        new PurchaseService(_dbPath).Create(1, DateTime.Today, 1, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 30_000m) }, 0m);
        new SalesService(_dbPath).Create(1, DateTime.Today, 1, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 6m, 50_000m) }, 0m, 0m, 0m);

        var (assets, liabilities, equity, netProfit) = new ReportService(_dbPath).GetBalanceSheet(1);
        var assetsTotal = assets.Sum(a => a.Amount);
        var liabTotal = liabilities.Sum(l => l.Amount);
        // Cash 700k + inventory 120k + receivable 300k = 1,120k; equity = capital 1,000k + profit 120k
        Assert.Equal(1_120_000m, assetsTotal);
        Assert.Equal(0m, liabTotal);
        Assert.Equal(120_000m, netProfit);
        // accounting identity: assets = liabilities + equity + net profit
        Assert.Equal(liabTotal + equity.Sum(e => e.Amount) + netProfit, assetsTotal);
    }

    [Fact]
    public void CustomerBalance_TracksInvoicesAndReceipts()
    {
        SetupFiscalYear(0m);
        var csSvc = new CustomerSupplierService(_dbPath);
        csSvc.AddCustomer(1, "C1", "مشتری اعتباری", null, null, 0m);
        new CustomerSupplierService(_dbPath).AddSupplier(1, "S1", "تامین‌کننده", null, null);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا", null, null, "عدد", 20_000m, 0m);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        // Buy 10 @ 5k cash (need stock to sell)
        var purchaseSvc = new PurchaseService(_dbPath);
        purchaseSvc.Create(1, DateTime.Today, 1, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 5_000m) }, 0m);

        // Sell 4 @ 20k on credit → customer owes 80k
        var salesSvc = new SalesService(_dbPath);
        var invoice = salesSvc.Create(1, DateTime.Today, 1, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 4m, 20_000m) }, 0m, 0m, 0m);
        Assert.Equal(80_000m, invoice.Total);

        // Partial payment 30k
        salesSvc.AddPayment(invoice.Id, DateTime.Today, cash.Id, 30_000m, ReceiptPaymentType.Cash, "پرداخت جزئی");

        // AR balance: 80k debit - 30k credit = 50k
        var docSvc = new AccountingDocumentService(_dbPath);
        var accounts = new AccountService(_dbPath).GetAll(1);
        var ar = accounts.First(a => a.Code == "1210");
        var ledger = new ReportService(_dbPath).GetGeneralLedger(1, ar.Id, null, null);
        Assert.Equal(50_000m, ledger.Last().Balance);
    }

    [Fact]
    public void SupplierBalance_TracksPurchasesAndPayments()
    {
        SetupFiscalYear(1_000_000m);
        new CustomerSupplierService(_dbPath).AddSupplier(1, "S1", "تامین‌کننده اعتباری", null, null);
        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(1, "P1", "کالا", null, null, "عدد", 10_000m, 0m);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var cash = treasury.First(t => t.Type == TreasuryAccountType.Cash);

        // Credit purchase 10 @ 8k = 80k payable
        var purchaseSvc = new PurchaseService(_dbPath);
        var invoice = purchaseSvc.Create(1, DateTime.Today, 1, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 10m, 8_000m) }, 0m);
        Assert.Equal(80_000m, invoice.Total);

        // Pay 50k
        purchaseSvc.AddPayment(invoice.Id, DateTime.Today, cash.Id, 50_000m, ReceiptPaymentType.Cash, "پرداخت جزئی");

        var accounts = new AccountService(_dbPath).GetAll(1);
        var ap = accounts.First(a => a.Code == "2111");
        var ledger = new ReportService(_dbPath).GetGeneralLedger(1, ap.Id, null, null);
        Assert.Equal(30_000m, ledger.Last().Balance);
    }

    [Fact]
    public void CheckLifecycle_ReceivedCheck()
    {
        SetupFiscalYear(0m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری", null, null, 0m);
        var checkSvc = new CheckService(_dbPath);

        var check = checkSvc.CreateReceived(1, DateTime.Today, DateTime.Today.AddDays(30),
            "CH-100", "بانک ملت", 500_000m, 1, "چک تست");
        Assert.Equal(CheckStatus.InHand, check.Status);

        var treasury = new TreasuryService(_dbPath).GetAccounts();
        var bank = treasury.First(t => t.Type == TreasuryAccountType.Bank);
        checkSvc.Deposit(check.Id, bank.Id);

        var checks = checkSvc.GetAll(1);
        var deposited = checks.First(c => c.Id == check.Id);
        Assert.Equal(CheckStatus.Deposited, deposited.Status);

        checkSvc.MarkCleared(check.Id);
        Assert.Equal(CheckStatus.Cleared, checkSvc.GetAll(1).First(c => c.Id == check.Id).Status);
    }

    [Fact]
    public void CheckLifecycle_PayableCheck()
    {
        SetupFiscalYear(0m);
        new CustomerSupplierService(_dbPath).AddSupplier(1, "S1", "تامین‌کننده", null, null);
        var checkSvc = new CheckService(_dbPath);

        var check = checkSvc.CreatePayable(1, DateTime.Today, DateTime.Today.AddDays(15),
            "CH-200", "بانک ملی", 300_000m, 1, null);
        Assert.Equal(CheckStatus.InHand, check.Status);
        Assert.Equal(CheckType.Payable, check.Type);
    }

    [Fact]
    public void DepositCheck_WhenNotInHand_Throws()
    {
        SetupFiscalYear(0m);
        new CustomerSupplierService(_dbPath).AddCustomer(1, "C1", "مشتری", null, null, 0m);
        var checkSvc = new CheckService(_dbPath);
        var check = checkSvc.CreateReceived(1, DateTime.Today, DateTime.Today.AddDays(10),
            "CH-300", "بانک", 100_000m, 1, null);
        checkSvc.MarkCleared(check.Id);
        var treasury = new TreasuryService(_dbPath).GetAccounts();
        Assert.Throws<InvalidOperationException>(() =>
            checkSvc.Deposit(check.Id, treasury.First(t => t.Type == TreasuryAccountType.Bank).Id));
    }

    [Fact]
    public void Company_SaveAndLoad()
    {
        SetupFiscalYear(0m);
        var companySvc = new CompanyService(_dbPath);
        companySvc.SaveCompany("شرکت نوین", "411223334", "12345678901", "تهران", "021-8888", 100_000_000m);
        var company = companySvc.GetCompany();
        Assert.Equal("شرکت نوین", company.Name);
        Assert.True(company.IsConfigured);
        Assert.Equal(100_000_000m, company.Capital);
    }

    [Fact]
    public void DuplicateCustomerCode_Throws()
    {
        SetupFiscalYear(0m);
        var svc = new CustomerSupplierService(_dbPath);
        svc.AddCustomer(1, "C1", "اول", null, null, 0m);
        Assert.Throws<InvalidOperationException>(() => svc.AddCustomer(1, "C1", "دوم", null, null, 0m));
    }

    [Fact]
    public void DuplicateAccountCode_Throws()
    {
        SetupFiscalYear(0m);
        var svc = new AccountService(_dbPath);
        Assert.Throws<InvalidOperationException>(() => svc.Add(new Account
        {
            Code = "1111", Name = "تکراری", Type = AccountType.Asset, FiscalYearId = 1,
        }));
    }

    [Fact]
    public void ProductDatabase_PersistsAcrossContexts()
    {
        SetupFiscalYear(0m);
        var invSvc = new InventoryItemService(_dbPath);
        invSvc.AddProduct(1, "P1", "کالا ماندگار", null, null, "عدد", 15_000m, 2m);
        var loaded = invSvc.GetProducts();
        Assert.Single(loaded);
        Assert.Equal("کالا ماندگار", loaded[0].Name);
        Assert.Equal("P1", loaded[0].Code);
    }

    [Fact]
    public void PasswordHashing_VerifiesCorrectly()
    {
        var hash = NovinAccounting.Infrastructure.NovinDbContext.HashPassword("MySecret123");
        Assert.True(NovinAccounting.Infrastructure.NovinDbContext.VerifyPassword("MySecret123", hash));
        Assert.False(NovinAccounting.Infrastructure.NovinDbContext.VerifyPassword("WrongPassword", hash));
    }

    [Fact]
    public void DatabaseInitialization_CreatesAdminUser()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"novin-init-{Guid.NewGuid():N}.db");
        try
        {
            var init = new DatabaseInitializationService(dbPath);
            init.Initialize();
            Assert.False(init.HasAdminUser());

            init.CreateDefaultAdmin("admin", "TempPass1!");
            Assert.True(init.HasAdminUser());
            Assert.True(init.RequiresPasswordChange("admin"));
            Assert.True(init.VerifyLogin("admin", "TempPass1!"));
            Assert.False(init.VerifyLogin("admin", "wrong"));

            init.ChangePassword("admin", "TempPass1!", "NewStrongPass#2026");
            Assert.False(init.RequiresPasswordChange("admin"));
            Assert.False(init.VerifyLogin("admin", "TempPass1!"));
            Assert.True(init.VerifyLogin("admin", "NewStrongPass#2026"));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                try { if (File.Exists(dbPath + suffix)) File.Delete(dbPath + suffix); } catch { }
            }
        }
    }
}
