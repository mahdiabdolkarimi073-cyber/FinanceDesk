using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class ReceiptPaymentAndUpgradeTests : IDisposable
{
    private readonly string _dbPath;
    private readonly List<string> _extraFiles = new();

    public ReceiptPaymentAndUpgradeTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-rp-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in _extraFiles.Concat(new[] { _dbPath }))
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                try { if (File.Exists(f + suffix)) File.Delete(f + suffix); } catch { }
            }
        }
    }

    private FiscalYear SetupFiscalYear(decimal openingCash = 2_000_000m) =>
        new FiscalYearService(_dbPath).Create(
            "سال 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403),
            makeDefault: true,
            openingCashBalance: openingCash);

    [Fact]
    public void GeneralReceipt_WithCustomer_Credits1210_ReducesBalance_DoesNotChangeProfit()
    {
        var fy = SetupFiscalYear(2_000_000m);
        var csSvc = new CustomerSupplierService(_dbPath);
        var customer = csSvc.AddCustomer(fy.Id, "C1", "مشتری الف", null, null, 0m);
        var supplier = csSvc.AddSupplier(fy.Id, "S1", "تامین‌کننده الف", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 500_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        // Buy 1 @ 200k cash, sell 1 @ 500k credit => AR = 500k, Profit = 300k
        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 1m, 200_000m) }, 0m);
        new SalesService(_dbPath).Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 1m, 500_000m) }, 0m, 0m, 0m);

        var profitBefore = new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount;
        var dashProfitBefore = new DashboardService(_dbPath).Get(fy.Id).NetProfit;
        Assert.Equal(300_000m, profitBefore);
        Assert.Equal(500_000m, csSvc.GetCustomerBalance(customer.Id));

        // Receive 200k from customer via general receipt -> must Dr Cash / Cr 1210 (NOT 4200!)
        var receipt = new TreasuryService(_dbPath).CreateGeneralReceipt(
            fy.Id, DateTime.Today, cash.Id, 200_000m, ReceiptPaymentType.Cash, "دریافت از مشتری", customer.Id);

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "Receipt" && d.ReferenceId == receipt.Id);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "1111" && l.Debit == 200_000m);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "1210" && l.Credit == 200_000m && l.CustomerId == customer.Id);
            Assert.DoesNotContain(doc.Lines, l => l.Account!.Code == "4200");
        }

        Assert.Equal(300_000m, csSvc.GetCustomerBalance(customer.Id));
        Assert.Equal(profitBefore, new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount);
        Assert.Equal(dashProfitBefore, new DashboardService(_dbPath).Get(fy.Id).NetProfit);
    }

    [Fact]
    public void GeneralReceipt_WithoutCustomer_Credits4200_IncreasesProfit()
    {
        var fy = SetupFiscalYear(500_000m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        var receipt = new TreasuryService(_dbPath).CreateGeneralReceipt(
            fy.Id, DateTime.Today, cash.Id, 150_000m, ReceiptPaymentType.Cash, "درآمد متفرقه", null);

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "Receipt" && d.ReferenceId == receipt.Id);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "1111" && l.Debit == 150_000m);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "4200" && l.Credit == 150_000m);
        }

        Assert.Equal(150_000m, new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount);
    }

    [Fact]
    public void GeneralPayment_WithSupplier_Debits2111_ReducesBalance_DoesNotChangeProfit()
    {
        var fy = SetupFiscalYear(2_000_000m);
        var csSvc = new CustomerSupplierService(_dbPath);
        var supplier = csSvc.AddSupplier(fy.Id, "S1", "تامین‌کننده الف", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 500_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        // Credit purchase 400k => AP = 400k, Profit = 0
        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 2m, 200_000m) }, 0m);

        var profitBefore = new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount;
        var dashProfitBefore = new DashboardService(_dbPath).Get(fy.Id).NetProfit;
        Assert.Equal(0m, profitBefore);
        Assert.Equal(400_000m, csSvc.GetSupplierBalance(supplier.Id));

        // Pay 150k to supplier via general payment -> must Dr 2111 / Cr Cash (NOT 5200!)
        var payment = new TreasuryService(_dbPath).CreateGeneralPayment(
            fy.Id, DateTime.Today, cash.Id, 150_000m, ReceiptPaymentType.Cash, "پرداخت به تامین‌کننده", supplier.Id);

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "Payment" && d.ReferenceId == payment.Id);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "2111" && l.Debit == 150_000m && l.SupplierId == supplier.Id);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "1111" && l.Credit == 150_000m);
            Assert.DoesNotContain(doc.Lines, l => l.Account!.Code == "5200");
        }

        Assert.Equal(250_000m, csSvc.GetSupplierBalance(supplier.Id));
        Assert.Equal(profitBefore, new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount);
        Assert.Equal(dashProfitBefore, new DashboardService(_dbPath).Get(fy.Id).NetProfit);
    }

    [Fact]
    public void GeneralPayment_WithoutSupplier_Debits5200_DecreasesProfit()
    {
        var fy = SetupFiscalYear(500_000m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        var payment = new TreasuryService(_dbPath).CreateGeneralPayment(
            fy.Id, DateTime.Today, cash.Id, 75_000m, ReceiptPaymentType.Cash, "هزینه متفرقه", null);

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == "Payment" && d.ReferenceId == payment.Id);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "5200" && l.Debit == 75_000m);
            Assert.Contains(doc.Lines, l => l.Account!.Code == "1111" && l.Credit == 75_000m);
        }

        Assert.Equal(-75_000m, new ReportService(_dbPath).GetProfitAndLoss(fy.Id).First(r => r.Label == "سود خالص").Amount);
    }

    [Fact]
    public void AddPayment_OnCancelledSalesInvoice_Throws()
    {
        var fy = SetupFiscalYear(1_000_000m);
        var customer = new CustomerSupplierService(_dbPath).AddCustomer(fy.Id, "C1", "مشتری", null, null, 0m);
        var supplier = new CustomerSupplierService(_dbPath).AddSupplier(fy.Id, "S1", "تامین‌کننده", null, null);
        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 100_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        new PurchaseService(_dbPath).Create(fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new[] { (product.Id, 1m, 50_000m) }, 0m);
        var sale = new SalesService(_dbPath).Create(fy.Id, DateTime.Today, customer.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 1m, 100_000m) }, 0m, 0m, 0m);
        new SalesService(_dbPath).Cancel(sale.Id);

        Assert.Throws<InvalidOperationException>(() =>
            new SalesService(_dbPath).AddPayment(sale.Id, DateTime.Today, cash.Id, 50_000m, ReceiptPaymentType.Cash, "دریافت"));
    }

    [Fact]
    public void LegacyDatabase_WithCashOpeningBalance1M_ShowsExactly1MEverywhereAfterUpgrade()
    {
        const decimal openingCash = 1_000_000m;
        int fyId, cashAccId;

        // Simulate an old EnsureCreated database created by commit 1da5c8a:
        // OpeningDebit/OpeningCredit set on Account AND OpeningBalance set on TreasuryAccount, NO OpeningBalance doc.
        using (var db = new NovinDbContext(_dbPath))
        {
            var migrator = db.GetService<IMigrator>();
            migrator.Migrate(DatabaseInitializationService.BaselineMigrationId);

            db.Companies.Add(new Company { Name = "شرکت قدیمی", IsConfigured = true });
            var fy = new FiscalYear
            {
                Title = "سال 1403",
                StartDate = PersianCalendarHelper.StartOfJalaliYear(1403),
                EndDate = PersianCalendarHelper.EndOfJalaliYear(1403),
                IsDefault = true,
            };
            db.FiscalYears.Add(fy);
            db.SaveChanges();
            fyId = fy.Id;

            var cashAcc = new Account { Code = "1111", Name = "صندوق", Type = AccountType.Asset, OpeningDebit = openingCash, FiscalYearId = fyId };
            var bankAcc = new Account { Code = "1112", Name = "بانک", Type = AccountType.Asset, FiscalYearId = fyId };
            var arAcc = new Account { Code = "1210", Name = "پیش‌ دریافت از مشتریان", Type = AccountType.Asset, FiscalYearId = fyId };
            var capAcc = new Account { Code = "3100", Name = "سرمایه", Type = AccountType.Equity, OpeningCredit = openingCash, FiscalYearId = fyId };
            db.Accounts.AddRange(cashAcc, bankAcc, arAcc, capAcc);
            db.SaveChanges();
            cashAccId = cashAcc.Id;

            db.TreasuryAccounts.Add(new TreasuryAccount
            {
                Name = "صندوق اصلی", Type = TreasuryAccountType.Cash,
                LedgerAccountId = cashAcc.Id, OpeningBalance = openingCash, IsActive = true,
            });
            db.TreasuryAccounts.Add(new TreasuryAccount
            {
                Name = "حساب بانکی اصلی", Type = TreasuryAccountType.Bank,
                LedgerAccountId = bankAcc.Id, OpeningBalance = 0m, IsActive = true,
            });
            db.SaveChanges();
        }

        // Remove migration history to resemble a real legacy EnsureCreated database.
        SqliteConnection.ClearAllPools();
        using (var conn = new SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"DROP TABLE IF EXISTS ""__EFMigrationsHistory"";";
            cmd.ExecuteNonQuery();
        }

        var init = new DatabaseInitializationService(_dbPath);
        init.Initialize();
        Assert.NotNull(init.LastBackupPath);
        _extraFiles.Add(init.LastBackupPath!);
        Assert.True(File.Exists(init.LastBackupPath));

        // Verify NO OpeningBalance document was created during upgrade (no double counting).
        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.False(db.Documents.Any(d => d.ReferenceType == "OpeningBalance"));
        }

        // ALL 5 read/report surfaces MUST show EXACTLY 1,000,000 (NOT 2,000,000)!
        var dash = new DashboardService(_dbPath).Get(fyId);
        Assert.Equal(openingCash, dash.CashBalance);

        var treasury = new TreasuryService(_dbPath).GetAccountsWithBalances(fyId);
        Assert.Equal(openingCash, treasury.First(t => t.Account.Type == TreasuryAccountType.Cash).Balance);

        var tb = new AccountingDocumentService(_dbPath).GetTrialBalance(fyId);
        Assert.Equal(openingCash, tb.First(r => r.AccountCode == "1111").BalanceDebit);
        Assert.Equal(openingCash, tb.First(r => r.AccountCode == "3100").BalanceCredit);
        Assert.Equal(tb.Sum(r => r.BalanceDebit), tb.Sum(r => r.BalanceCredit));

        var ledgerNoDates = new ReportService(_dbPath).GetGeneralLedger(fyId, cashAccId, null, null);
        Assert.Single(ledgerNoDates);
        Assert.Equal(openingCash, ledgerNoDates.Last().Balance);

        var ledgerWithFrom = new ReportService(_dbPath).GetGeneralLedger(fyId, cashAccId, PersianCalendarHelper.StartOfJalaliYear(1403), null);
        Assert.Single(ledgerWithFrom);
        Assert.Equal(openingCash, ledgerWithFrom.Last().Balance);

        var (assets, liabilities, equity, netProfit) = new ReportService(_dbPath).GetBalanceSheet(fyId);
        Assert.Equal(openingCash, assets.First(a => a.Code == "1111").Amount);
        Assert.Equal(openingCash, equity.First(e => e.Code == "3100").Amount);
        Assert.Equal(0m, liabilities.Sum(l => l.Amount));
        Assert.Equal(0m, netProfit);
    }
}
