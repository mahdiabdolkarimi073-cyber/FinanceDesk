using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class MultiFiscalYearTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string _adminUser = "admin";

    public MultiFiscalYearTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-fy-{Guid.NewGuid():N}.db");
        var init = new DatabaseInitializationService(_dbPath);
        init.Initialize();
        init.CreateDefaultAdmin(_adminUser, "StrongPass!123");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { if (File.Exists(_dbPath + suffix)) File.Delete(_dbPath + suffix); } catch { }
        }
        try
        {
            var dir = Path.GetDirectoryName(_dbPath);
            var prefix = Path.GetFileName(_dbPath) + ".backup-";
            if (dir is not null)
            {
                foreach (var bak in Directory.GetFiles(dir, prefix + "*"))
                {
                    try { File.Delete(bak); } catch { }
                }
            }
        }
        catch { }
    }

    private FiscalYear CreateBaseYear1404(decimal openingCash = 10_000_000m) =>
        new FiscalYearService(_dbPath).Create(
            "سال مالی ۱۴۰۴",
            PersianCalendarHelper.StartOfJalaliYear(1404),
            PersianCalendarHelper.EndOfJalaliYear(1404),
            makeDefault: true,
            openingCashBalance: openingCash);

    [Fact]
    public void CreateNewFiscalYear_PreservesAllPriorYearDataUntouched()
    {
        var fy1404 = CreateBaseYear1404(5_000_000m);
        var docSvc = new AccountingDocumentService(_dbPath);
        var acc1404 = new AccountService(_dbPath).GetAll(fy1404.Id);
        var cash1404 = acc1404.First(a => a.Code == "1111");
        var rev1404 = acc1404.First(a => a.Code == "4100");
        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(5), "فروش ۱۴۰۴",
            new[]
            {
                new AccountingEngine.JournalLine(cash1404.Id, 1_500_000m, 0m, "نقد"),
                new AccountingEngine.JournalLine(rev1404.Id, 0m, 1_500_000m, "درآمد"),
            });

        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var res = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405),
            MakeDefault: true,
            CarryForwardMode: CarryForwardMode.None), _adminUser);

        Assert.True(res.FiscalYear.IsDefault);
        var oldDocs = docSvc.GetAll(fy1404.Id);
        Assert.Contains(oldDocs, d => d.Description == "فروش ۱۴۰۴");
        Assert.Empty(docSvc.GetAll(res.FiscalYear.Id));
    }

    [Fact]
    public void CreateNewFiscalYear_BlocksDuplicateTitle()
    {
        CreateBaseYear1404();
        var fyMgmt = new FiscalYearManagementService(_dbPath);

        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
                Title: "سال مالی ۱۴۰۴",
                StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
                EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser));
    }

    [Fact]
    public void CreateNewFiscalYear_BlocksOverlappingDatesAndInvalidRange()
    {
        CreateBaseYear1404();
        var fyMgmt = new FiscalYearManagementService(_dbPath);

        // Overlapping range
        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
                Title: "سال هم‌پوشان",
                StartDate: PersianCalendarHelper.ToGregorian(1404, 10, 1),
                EndDate: PersianCalendarHelper.ToGregorian(1405, 6, 31)), _adminUser));

        // End before start
        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
                Title: "سال نامعتبر",
                StartDate: PersianCalendarHelper.ToGregorian(1405, 6, 1),
                EndDate: PersianCalendarHelper.ToGregorian(1405, 1, 1)), _adminUser));
    }

    [Fact]
    public void ActivateNewYear_StillAllowsViewingPriorYearDocuments()
    {
        var fy1404 = CreateBaseYear1404(1_000_000m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405),
            MakeDefault: true), _adminUser).FiscalYear;

        Assert.Equal(fy1405.Id, new FiscalYearService(_dbPath).GetDefault()!.Id);
        Assert.NotEmpty(new AccountingDocumentService(_dbPath).GetAll(fy1404.Id));
    }

    [Fact]
    public void ClosedFiscalYear_BlocksNewPostingAndActivation()
    {
        var fy1404 = CreateBaseYear1404(2_000_000m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);
        fyMgmt.CloseFiscalYear(fy1404.Id, _adminUser, "بستن پایان سال");

        var acc = new AccountService(_dbPath).GetAll(fy1404.Id);
        var cash = acc.First(a => a.Code == "1111");
        var rev = acc.First(a => a.Code == "4100");

        Assert.Throws<InvalidOperationException>(() =>
            new AccountingDocumentService(_dbPath).CreateManual(fy1404.Id, fy1404.StartDate.AddDays(10), "تلاش ثبت",
                new[]
                {
                    new AccountingEngine.JournalLine(cash.Id, 100_000m, 0m, "d"),
                    new AccountingEngine.JournalLine(rev.Id, 0m, 100_000m, "c"),
                }));

        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.ActivateFiscalYear(fy1404.Id, _adminUser));
    }

    [Fact]
    public void DocumentNumbering_IsIndependentPerFiscalYear()
    {
        var fy1404 = CreateBaseYear1404(0m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser).FiscalYear;

        var docSvc = new AccountingDocumentService(_dbPath);
        var a4 = new AccountService(_dbPath).GetAll(fy1404.Id);
        var a5 = new AccountService(_dbPath).GetAll(fy1405.Id);

        var d4 = docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(1), "سند ۱۴۰۴",
            new[]
            {
                new AccountingEngine.JournalLine(a4.First(a => a.Code == "1111").Id, 500_000m, 0m, "d"),
                new AccountingEngine.JournalLine(a4.First(a => a.Code == "3100").Id, 0m, 500_000m, "c"),
            });
        var d5 = docSvc.CreateManual(fy1405.Id, fy1405.StartDate.AddDays(1), "سند ۱۴۰۵",
            new[]
            {
                new AccountingEngine.JournalLine(a5.First(a => a.Code == "1111").Id, 700_000m, 0m, "d"),
                new AccountingEngine.JournalLine(a5.First(a => a.Code == "3100").Id, 0m, 700_000m, "c"),
            });

        Assert.Equal(1, d4.DocumentNumber);
        Assert.Equal(1, d5.DocumentNumber);
    }

    [Fact]
    public void CarryForward_CreatesBalancedOpeningEntry_AndClosesTempAccountsIntoRetainedEarnings()
    {
        var fy1404 = CreateBaseYear1404(10_000_000m);
        var acc4 = new AccountService(_dbPath).GetAll(fy1404.Id);
        var cash4 = acc4.First(a => a.Code == "1111");
        var rev4 = acc4.First(a => a.Code == "4100");
        var exp4 = acc4.First(a => a.Code == "5200");

        var docSvc = new AccountingDocumentService(_dbPath);
        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(10), "فروش",
            new[]
            {
                new AccountingEngine.JournalLine(cash4.Id, 3_000_000m, 0m, "دریافت فروش"),
                new AccountingEngine.JournalLine(rev4.Id, 0m, 3_000_000m, "درآمد فروش"),
            });
        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(20), "هزینه اجاره",
            new[]
            {
                new AccountingEngine.JournalLine(exp4.Id, 1_000_000m, 0m, "هزینه"),
                new AccountingEngine.JournalLine(cash4.Id, 0m, 1_000_000m, "پرداخت نقد"),
            });

        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser).FiscalYear;

        var preview = fyMgmt.PreviewCarryForward(fy1404.Id, fy1405.Id);
        Assert.True(preview.IsBalanced);
        Assert.Equal(2_000_000m, preview.ProjectedNetProfitToRetainedEarnings);
        Assert.DoesNotContain(preview.OpeningLines, l => l.AccountType is AccountType.Revenue or AccountType.Expense);

        var cf = fyMgmt.ExecuteCarryForward(fy1404.Id, fy1405.Id, _adminUser, autoCloseSourceTemporaryAccounts: true);
        Assert.Equal(cf.TotalDebit, cf.TotalCredit);
        Assert.True(cf.BackupIntegrityOk);

        // In 1405, revenue and expense must start at 0, while 3200 holds the 2,000,000 net profit!
        using var db = new NovinDbContext(_dbPath);
        var openDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Single(d => d.Id == cf.OpeningDocumentId);
        Assert.DoesNotContain(openDoc.Lines, l => l.Account.Type is AccountType.Revenue or AccountType.Expense);
        Assert.Contains(openDoc.Lines, l => l.Account.Code == "3200" && l.Credit == 2_000_000m);
        Assert.Contains(openDoc.Lines, l => l.Account.Code == "1111" && l.Debit == 12_000_000m);
    }

    [Fact]
    public void CarryForward_IsIdempotent_BlocksDoubleOpeningEntry()
    {
        var fy1404 = CreateBaseYear1404(4_000_000m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser).FiscalYear;

        fyMgmt.ExecuteCarryForward(fy1404.Id, fy1405.Id, _adminUser);

        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.ExecuteCarryForward(fy1404.Id, fy1405.Id, _adminUser));
    }

    [Fact]
    public void CarryForward_PreservesCustomerAndSupplierSubLedgersMatchingGL()
    {
        var fy1404 = CreateBaseYear1404(5_000_000m);
        var csSvc = new CustomerSupplierService(_dbPath);
        var cust = csSvc.AddCustomer(fy1404.Id, "C1", "مشتری الف", null, null, 0m);
        var sup = csSvc.AddSupplier(fy1404.Id, "S1", "تأمین‌کننده ب", null, null);
        var acc4 = new AccountService(_dbPath).GetAll(fy1404.Id);

        var docSvc = new AccountingDocumentService(_dbPath);
        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(5), "فروش نسیه",
            new[]
            {
                new AccountingEngine.JournalLine(acc4.First(a => a.Code == "1210").Id, 1_200_000m, 0m, "بدهی مشتری", CustomerId: cust.Id),
                new AccountingEngine.JournalLine(acc4.First(a => a.Code == "4100").Id, 0m, 1_200_000m, "درآمد"),
            });
        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(7), "خرید نسیه",
            new[]
            {
                new AccountingEngine.JournalLine(acc4.First(a => a.Code == "1310").Id, 800_000m, 0m, "کالا"),
                new AccountingEngine.JournalLine(acc4.First(a => a.Code == "2111").Id, 0m, 800_000m, "طلب تأمین‌کننده", SupplierId: sup.Id),
            });

        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser).FiscalYear;

        var cf = fyMgmt.ExecuteCarryForward(fy1404.Id, fy1405.Id, _adminUser);

        using var db = new NovinDbContext(_dbPath);
        var openDoc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Single(d => d.Id == cf.OpeningDocumentId);

        Assert.Contains(openDoc.Lines, l => l.Account.Code == "1210" && l.CustomerId == cust.Id && l.Debit == 1_200_000m);
        Assert.Contains(openDoc.Lines, l => l.Account.Code == "2111" && l.SupplierId == sup.Id && l.Credit == 800_000m);
    }

    [Fact]
    public void Reports_AreIndependentPerFiscalYear()
    {
        var fy1404 = CreateBaseYear1404(1_000_000m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);
        var fy1405 = fyMgmt.CreateFiscalYearWizard(new FiscalYearCreateRequest(
            Title: "سال مالی ۱۴۰۵",
            StartDate: PersianCalendarHelper.StartOfJalaliYear(1405),
            EndDate: PersianCalendarHelper.EndOfJalaliYear(1405)), _adminUser).FiscalYear;

        var a4 = new AccountService(_dbPath).GetAll(fy1404.Id);
        var a5 = new AccountService(_dbPath).GetAll(fy1405.Id);
        var docSvc = new AccountingDocumentService(_dbPath);

        docSvc.CreateManual(fy1404.Id, fy1404.StartDate.AddDays(3), "فروش ۴",
            new[]
            {
                new AccountingEngine.JournalLine(a4.First(a => a.Code == "1111").Id, 2_000_000m, 0m, "d"),
                new AccountingEngine.JournalLine(a4.First(a => a.Code == "4100").Id, 0m, 2_000_000m, "c"),
            });
        docSvc.CreateManual(fy1405.Id, fy1405.StartDate.AddDays(3), "فروش ۵",
            new[]
            {
                new AccountingEngine.JournalLine(a5.First(a => a.Code == "1111").Id, 9_000_000m, 0m, "d"),
                new AccountingEngine.JournalLine(a5.First(a => a.Code == "4100").Id, 0m, 9_000_000m, "c"),
            });

        var reportSvc = new ReportService(_dbPath);
        Assert.Equal(2_000_000m, reportSvc.GetProfitAndLoss(fy1404.Id).First(r => r.Label == "سود خالص").Amount);
        Assert.Equal(9_000_000m, reportSvc.GetProfitAndLoss(fy1405.Id).First(r => r.Label == "سود خالص").Amount);

        var multi = fyMgmt.GetMultiYearProfitLoss(new[] { fy1404.Id, fy1405.Id });
        var netRow = multi.First(r => r.Label == "سود خالص");
        Assert.Equal(2_000_000m, netRow.AmountsByFiscalYear[fy1404.Id]);
        Assert.Equal(9_000_000m, netRow.AmountsByFiscalYear[fy1405.Id]);
    }

    [Fact]
    public void CloseAndReopen_EnforceAdminPermissionReasonAndAuditLog()
    {
        var fy1404 = CreateBaseYear1404(1_000_000m);
        var fyMgmt = new FiscalYearManagementService(_dbPath);

        var preview = fyMgmt.PreviewCloseFiscalYear(fy1404.Id);
        Assert.Equal(8, preview.Checklist.Count);
        Assert.True(preview.CanClose);

        // Non-admin cannot close
        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.CloseFiscalYear(fy1404.Id, "nonexistent_user", "test"));

        var closeRes = fyMgmt.CloseFiscalYear(fy1404.Id, _adminUser, "بستن پایان دوره");
        Assert.True(closeRes.BackupIntegrityOk);

        // Reopen requires reason and admin permission
        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.ReopenFiscalYear(fy1404.Id, _adminUser, ""));
        Assert.Throws<InvalidOperationException>(() =>
            fyMgmt.ReopenFiscalYear(fy1404.Id, "nonexistent_user", "اصلاح سند"));

        var reopenRes = fyMgmt.ReopenFiscalYear(fy1404.Id, _adminUser, "ثبت سند اصلاحی پایان سال");
        Assert.True(reopenRes.BackupIntegrityOk);

        var logs = fyMgmt.GetAuditHistory(fy1404.Id);
        Assert.Contains(logs, l => l.Action == "FiscalYear.Close");
        Assert.Contains(logs, l => l.Action == "FiscalYear.Reopen" && l.Details.Contains("ثبت سند اصلاحی"));
    }

    [Fact]
    public void BackupAndRestore_UsesIntegrityCheckAndRestoresDataCleanly()
    {
        var fy1404 = CreateBaseYear1404(3_000_000m);
        var init = new DatabaseInitializationService(_dbPath);
        var (bakPath, ok, msg) = init.CreateVerifiedBackup();

        Assert.True(ok, msg);
        Assert.True(File.Exists(bakPath));

        var restoreTarget = Path.Combine(Path.GetTempPath(), $"novin-fy-restore-{Guid.NewGuid():N}.db");
        try
        {
            DatabaseInitializationService.RestoreBackup(bakPath, restoreTarget);
            var (restoredOk, _) = DatabaseInitializationService.VerifyBackupIntegrity(restoreTarget);
            Assert.True(restoredOk);
            Assert.Contains(new FiscalYearService(restoreTarget).GetAll(), f => f.Title == fy1404.Title);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                try { if (File.Exists(restoreTarget + suffix)) File.Delete(restoreTarget + suffix); } catch { }
            }
        }
    }
}
