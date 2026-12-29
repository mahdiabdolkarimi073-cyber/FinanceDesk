using Microsoft.Data.Sqlite;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class Phase4ReportsAndSecurityTests : IDisposable
{
    private readonly string _dbPath;

    public Phase4ReportsAndSecurityTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-p4-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { if (File.Exists(_dbPath + suffix)) File.Delete(_dbPath + suffix); } catch { }
        }
    }

    private FiscalYear SetupFiscalYear(decimal openingCash = 1_000_000m) =>
        new FiscalYearService(_dbPath).Create(
            "سال 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403),
            makeDefault: true,
            openingCashBalance: openingCash);

    [Fact]
    public void ProfitAndLoss_IncludesOtherExpensesAndFreightRevenue_AndMatchesDashboard()
    {
        var fy = SetupFiscalYear(5_000_000m);
        var accounts = new AccountService(_dbPath).GetAll(fy.Id);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");
        var freightIncome = accounts.First(a => a.Code == "4400");
        var operating = accounts.First(a => a.Code == "5200");
        var legacyTaxExpense = accounts.First(a => a.Code == "5400");

        var docSvc = new AccountingDocumentService(_dbPath);
        docSvc.CreateManual(fy.Id, DateTime.Today, "فروش و حمل", new[]
        {
            new AccountingEngine.JournalLine(cash.Id, 1_100_000m, 0m, "cash"),
            new AccountingEngine.JournalLine(sales.Id, 0m, 1_000_000m, "sales"),
            new AccountingEngine.JournalLine(freightIncome.Id, 0m, 100_000m, "freight"),
        });
        docSvc.CreateManual(fy.Id, DateTime.Today, "هزینه عملیاتی", new[]
        {
            new AccountingEngine.JournalLine(operating.Id, 200_000m, 0m, "op"),
            new AccountingEngine.JournalLine(cash.Id, 0m, 200_000m, "cash"),
        });
        docSvc.CreateManual(fy.Id, DateTime.Today, "هزینه متفرقه 5400", new[]
        {
            new AccountingEngine.JournalLine(legacyTaxExpense.Id, 50_000m, 0m, "5400"),
            new AccountingEngine.JournalLine(cash.Id, 0m, 50_000m, "cash"),
        });

        var pnl = new ReportService(_dbPath).GetProfitAndLoss(fy.Id);
        var pnlNet = pnl.First(r => r.Label == "سود خالص").Amount;
        var dashNet = new DashboardService(_dbPath).Get(fy.Id).NetProfit;

        Assert.Equal(1_000_000m, pnl.First(r => r.Label == "درآمد فروش").Amount);
        Assert.Equal(100_000m, pnl.First(r => r.Label == "سایر درآمدها").Amount);
        Assert.Equal(-50_000m, pnl.First(r => r.Label == "سایر هزینه‌ها").Amount);
        Assert.Equal(850_000m, pnlNet);
        Assert.Equal(pnlNet, dashNet);
    }

    [Fact]
    public void BalanceSheet_PreservesOverdraftAndIncludesOpeningProfitLossColumns()
    {
        var fy = SetupFiscalYear(100_000m);
        using (var db = new NovinDbContext(_dbPath))
        {
            var sales = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "4100");
            var bank = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1112");
            var capital = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "3100");

            // Simulate bank overdraft (-50,000) against expense, plus opening credit on sales (20,000) & debit on cash/capital
            var exp = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "5200");
            sales.OpeningCredit = 20_000m;
            capital.OpeningDebit = 20_000m;
            db.Documents.Add(new AccountingEngine().CreateDocument(2, DateTime.Today, "برداشت بیش از موجودی بانک", fy.Id, new[]
            {
                new AccountingEngine.JournalLine(exp.Id, 50_000m, 0m, "exp"),
                new AccountingEngine.JournalLine(bank.Id, 0m, 50_000m, "bank overdraft"),
            }));
            db.SaveChanges();
        }

        var (assets, liabilities, equity, netProfit) = new ReportService(_dbPath).GetBalanceSheet(fy.Id);
        // Bank overdraft must NOT be silently dropped!
        Assert.Contains(assets, a => a.Code == "1112" && a.Amount == -50_000m);
        Assert.Equal(-30_000m, netProfit); // 20k opening sales - 50k expense
        Assert.Equal(assets.Sum(a => a.Amount), liabilities.Sum(l => l.Amount) + equity.Sum(e => e.Amount) + netProfit);
    }

    [Fact]
    public void GeneralLedger_WithFromDate_RollsPriorMovementsIntoOpeningBalanceRow()
    {
        var fy = SetupFiscalYear(0m);
        var accounts = new AccountService(_dbPath).GetAll(fy.Id);
        var cash = accounts.First(a => a.Code == "1111");
        var sales = accounts.First(a => a.Code == "4100");
        var docSvc = new AccountingDocumentService(_dbPath);

        var d1 = new DateTime(2024, 4, 1);
        var d2 = new DateTime(2024, 5, 1);
        var d3 = new DateTime(2024, 6, 1);

        docSvc.CreateManual(fy.Id, d1, "سند اول", new[]
        {
            new AccountingEngine.JournalLine(cash.Id, 100_000m, 0m, "in1"),
            new AccountingEngine.JournalLine(sales.Id, 0m, 100_000m, "s1"),
        });
        docSvc.CreateManual(fy.Id, d2, "سند دوم", new[]
        {
            new AccountingEngine.JournalLine(cash.Id, 250_000m, 0m, "in2"),
            new AccountingEngine.JournalLine(sales.Id, 0m, 250_000m, "s2"),
        });
        docSvc.CreateManual(fy.Id, d3, "سند سوم", new[]
        {
            new AccountingEngine.JournalLine(cash.Id, 40_000m, 0m, "in3"),
            new AccountingEngine.JournalLine(sales.Id, 0m, 40_000m, "s3"),
        });

        var rows = new ReportService(_dbPath).GetGeneralLedger(fy.Id, cash.Id, from: d2, to: d2);
        Assert.Equal(2, rows.Count);
        Assert.Equal("مانده از قبل", rows[0].Description);
        Assert.Equal(100_000m, rows[0].Balance);
        Assert.Equal("in2", rows[1].Description);
        Assert.Equal(350_000m, rows[1].Balance);
    }

    [Fact]
    public void VerifyPassword_MalformedHash_ReturnsFalseWithoutThrowing()
    {
        Assert.False(NovinDbContext.VerifyPassword("any", ""));
        Assert.False(NovinDbContext.VerifyPassword("any", "no-colon-here"));
        Assert.False(NovinDbContext.VerifyPassword("any", "!!!not-base64!!!:???also-bad???"));
    }

    [Fact]
    public void ChangePassword_RejectsShortOrIdenticalPassword()
    {
        var init = new DatabaseInitializationService(_dbPath);
        init.Initialize();
        init.CreateDefaultAdmin("admin", "Initial1!");

        Assert.Throws<InvalidOperationException>(() => init.ChangePassword("admin", "Initial1!", "12345"));
        Assert.Throws<InvalidOperationException>(() => init.ChangePassword("admin", "Initial1!", "Initial1!"));
        Assert.True(init.RequiresPasswordChange("admin"));
    }
}
