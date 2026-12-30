using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public enum CarryForwardMode
{
    None = 0,
    FromPreviousYear = 1,
}

public sealed record FiscalYearSummaryRow(
    int Id,
    string Title,
    DateTime StartDate,
    DateTime EndDate,
    bool IsClosed,
    bool IsDefault,
    string StatusLabel,
    int DocumentCount,
    int DraftCount,
    int UnbalancedCount,
    DateTime? LastActivityAt,
    bool CarryForwardCompleted,
    DateTime? CarryForwardAt,
    string? CarryForwardBy,
    int? CarryForwardDocumentId,
    int? SourceFiscalYearId,
    string? SourceFiscalYearTitle,
    bool TemporaryAccountsClosed,
    int? ClosingDocumentId,
    DateTime? ClosedAt,
    string? ClosedBy,
    string? CloseNote,
    DateTime? ReopenedAt,
    string? ReopenedBy,
    string? ReopenReason,
    string? Description,
    DateTime? CreatedAt,
    string? CreatedBy);

public sealed record FiscalYearCreateRequest(
    string Title,
    DateTime StartDate,
    DateTime EndDate,
    string? Description = null,
    bool MakeDefault = false,
    CarryForwardMode CarryForwardMode = CarryForwardMode.None,
    int? SourceFiscalYearId = null,
    bool AutoCloseSourceTemporaryAccounts = false,
    bool ExecuteCarryForwardNow = false);

public sealed record FiscalYearCreateResult(
    FiscalYear FiscalYear,
    string? BackupPath,
    CarryForwardResult? CarryForwardResult,
    string Message);

public sealed record CarryForwardAccountLine(
    string AccountCode,
    string AccountName,
    AccountType AccountType,
    string Category,
    decimal OpeningDebit,
    decimal OpeningCredit,
    string? SubLedgerNote = null,
    int? CustomerId = null,
    int? SupplierId = null,
    int? PartyId = null);

public sealed record CarryForwardSubLedgerLine(
    string Kind,
    string Code,
    string Name,
    decimal Debit,
    decimal Credit,
    decimal NetBalance,
    string Note);

public sealed record CarryForwardCheckSummary(
    int OpenReceivedCount,
    decimal OpenReceivedTotal,
    int OpenPayableCount,
    decimal OpenPayableTotal);

public sealed record CarryForwardPreview(
    int SourceFiscalYearId,
    string SourceTitle,
    int TargetFiscalYearId,
    string TargetTitle,
    bool AlreadyCarriedForward,
    int? ExistingOpeningDocumentId,
    bool SourceTemporaryAccountsClosed,
    decimal ProjectedNetProfitToRetainedEarnings,
    decimal TotalDebit,
    decimal TotalCredit,
    bool IsBalanced,
    decimal CashAndBankTotal,
    decimal ReceivablesTotal,
    decimal PayablesTotal,
    decimal InventoryLedgerTotal,
    decimal InventoryWarehouseValue,
    decimal FixedAssetsGrossTotal,
    decimal AccumulatedDepreciationTotal,
    decimal OtherBalanceSheetNet,
    CarryForwardCheckSummary OpenChecks,
    List<CarryForwardAccountLine> OpeningLines,
    List<CarryForwardSubLedgerLine> CashBankDetails,
    List<CarryForwardSubLedgerLine> CustomerDetails,
    List<CarryForwardSubLedgerLine> SupplierDetails,
    List<string> Warnings);

public sealed record CarryForwardResult(
    int SourceFiscalYearId,
    int TargetFiscalYearId,
    int OpeningDocumentId,
    int OpeningDocumentNumber,
    int? SourceClosingDocumentId,
    decimal TotalDebit,
    decimal TotalCredit,
    int LineCount,
    string BackupPath,
    bool BackupIntegrityOk,
    string Message);

public sealed record CloseTemporaryAccountsResult(
    int FiscalYearId,
    int ClosingDocumentId,
    int ClosingDocumentNumber,
    decimal TotalRevenue,
    decimal TotalExpense,
    decimal NetProfitTransferred,
    string BackupPath,
    bool BackupIntegrityOk,
    string Message);

public sealed record CloseChecklistItem(
    int Order,
    string Title,
    string StatusText,
    bool IsPassed,
    bool IsBlocking,
    string Details);

public sealed record CloseFiscalYearPreview(
    int FiscalYearId,
    string Title,
    bool IsAlreadyClosed,
    bool CanClose,
    int TotalDocuments,
    int UnbalancedDocuments,
    int DraftDocuments,
    decimal TrialBalanceDifference,
    bool TemporaryAccountsClosed,
    decimal RemainingTemporaryNet,
    decimal TotalAssets,
    decimal TotalLiabilities,
    decimal TotalEquity,
    decimal NetProfit,
    bool HasCarryForwardToNextYear,
    string? TargetCarryForwardYearTitle,
    List<CloseChecklistItem> Checklist);

public sealed record CloseFiscalYearResult(
    int FiscalYearId,
    DateTime ClosedAt,
    string ClosedBy,
    string BackupPath,
    bool BackupIntegrityOk,
    string Message);

public sealed record ReopenFiscalYearResult(
    int FiscalYearId,
    DateTime ReopenedAt,
    string ReopenedBy,
    string Reason,
    string BackupPath,
    bool BackupIntegrityOk,
    string Message);

public sealed record FiscalYearReportItem(
    int FiscalYearId,
    string FiscalYearTitle);

public sealed record JournalReportRow(
    DateTime Date,
    int DocNumber,
    string AccountCode,
    string AccountName,
    string Description,
    string PartyLabel,
    decimal Debit,
    decimal Credit,
    string StatusLabel);

public sealed record SubsidiaryLedgerReportRow(
    DateTime Date,
    int DocNumber,
    string AccountCode,
    string AccountName,
    string PartyLabel,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal Balance);

public sealed record PartyTurnoverReportRow(
    string Kind,
    string Code,
    string Name,
    decimal Debit,
    decimal Credit,
    decimal NetBalance,
    int DocumentCount);

public sealed record SalesPurchaseReportRow(
    int InvoiceNumber,
    DateTime Date,
    string PartyName,
    string StatusLabel,
    decimal GrossTotal,
    decimal Discount,
    decimal Tax,
    decimal FinalTotal);

public sealed record TreasuryMovementReportRow(
    string Kind,
    int Number,
    DateTime Date,
    string AccountName,
    string PartyName,
    string PaymentType,
    decimal Amount,
    string Description);

public sealed record TreasurySummaryReportRow(
    string AccountName,
    string AccountType,
    string LedgerCode,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance);

public sealed record InventoryReportRow(
    string Code,
    string Name,
    string UnitName,
    decimal Quantity,
    decimal AverageCost,
    decimal StockValue);

public sealed record MultiYearTrialBalanceRow(
    string AccountCode,
    string AccountName,
    string FiscalYearTitle,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal BalanceDebit,
    decimal BalanceCredit);

public sealed record MultiYearPnlComparisonRow(
    string Label,
    Dictionary<int, decimal> AmountsByFiscalYear);

public class FiscalYearManagementService
{
    private readonly string _dbPath;

    public FiscalYearManagementService(string dbPath) => _dbPath = dbPath;

    public List<FiscalYearSummaryRow> GetSummaries()
    {
        using var db = new NovinDbContext(_dbPath);
        var years = db.FiscalYears.OrderByDescending(f => f.StartDate).ThenByDescending(f => f.Id).ToList();
        var titleById = years.ToDictionary(f => f.Id, f => f.Title);

        var docs = db.Documents
            .Include(d => d.Lines)
            .Select(d => new
            {
                d.Id,
                d.FiscalYearId,
                d.Date,
                d.Status,
                LineCount = d.Lines.Count,
                DebitSum = d.Lines.Sum(l => (double)l.Debit),
                CreditSum = d.Lines.Sum(l => (double)l.Credit),
            })
            .ToList();

        var docsByFy = docs.GroupBy(d => d.FiscalYearId).ToDictionary(g => g.Key, g => g.ToList());

        return years.Select(fy =>
        {
            docsByFy.TryGetValue(fy.Id, out var fyDocs);
            fyDocs ??= new();

            var draftCount = fyDocs.Count(d => d.Status == DocumentStatus.Draft);
            var unbalancedCount = fyDocs.Count(d => d.LineCount < 2 || Math.Abs((decimal)d.DebitSum - (decimal)d.CreditSum) > 0.001m);
            var lastDocDate = fyDocs.Count > 0 ? (DateTime?)fyDocs.Max(d => d.Date) : null;
            var lastActivity = fy.LastActivityAt.HasValue && lastDocDate.HasValue
                ? (fy.LastActivityAt.Value >= lastDocDate.Value ? fy.LastActivityAt : lastDocDate)
                : fy.LastActivityAt ?? lastDocDate ?? fy.ClosedAt ?? fy.CarryForwardAt ?? fy.CreatedAt;

            var statusLabel = fy.IsClosed ? "بسته" : (fy.IsDefault ? "فعال" : "باز");
            var sourceTitle = fy.SourceFiscalYearId.HasValue && titleById.TryGetValue(fy.SourceFiscalYearId.Value, out var st)
                ? st
                : null;

            return new FiscalYearSummaryRow(
                Id: fy.Id,
                Title: fy.Title,
                StartDate: fy.StartDate,
                EndDate: fy.EndDate,
                IsClosed: fy.IsClosed,
                IsDefault: fy.IsDefault,
                StatusLabel: statusLabel,
                DocumentCount: fyDocs.Count,
                DraftCount: draftCount,
                UnbalancedCount: unbalancedCount,
                LastActivityAt: lastActivity,
                CarryForwardCompleted: fy.CarryForwardCompleted,
                CarryForwardAt: fy.CarryForwardAt,
                CarryForwardBy: fy.CarryForwardBy,
                CarryForwardDocumentId: fy.CarryForwardDocumentId,
                SourceFiscalYearId: fy.SourceFiscalYearId,
                SourceFiscalYearTitle: sourceTitle,
                TemporaryAccountsClosed: fy.TemporaryAccountsClosed,
                ClosingDocumentId: fy.ClosingDocumentId,
                ClosedAt: fy.ClosedAt,
                ClosedBy: fy.ClosedBy,
                CloseNote: fy.CloseNote,
                ReopenedAt: fy.ReopenedAt,
                ReopenedBy: fy.ReopenedBy,
                ReopenReason: fy.ReopenReason,
                Description: fy.Description,
                CreatedAt: fy.CreatedAt,
                CreatedBy: fy.CreatedBy);
        }).ToList();
    }

    public int GetNextSuggestedJalaliYear()
    {
        using var db = new NovinDbContext(_dbPath);
        var latestEnd = db.FiscalYears.OrderByDescending(f => f.EndDate).Select(f => (DateTime?)f.EndDate).FirstOrDefault();
        if (latestEnd.HasValue)
            return PersianCalendarHelper.ToJalali(latestEnd.Value).Year + 1;
        return PersianCalendarHelper.ToJalali(DateTime.Today).Year;
    }

    public (bool IsValid, string? ErrorMessage) ValidateNewFiscalYear(string title, DateTime startDate, DateTime endDate, int? excludeFiscalYearId = null)
    {
        var cleanTitle = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanTitle))
            return (false, "عنوان سال مالی نمی‌تواند خالی باشد.");

        if (endDate.Date < startDate.Date)
            return (false, "تاریخ پایان سال مالی نمی‌تواند قبل از تاریخ شروع آن باشد.");

        using var db = new NovinDbContext(_dbPath);
        var existing = db.FiscalYears
            .Where(f => !excludeFiscalYearId.HasValue || f.Id != excludeFiscalYearId.Value)
            .ToList();

        if (existing.Any(f => string.Equals(f.Title.Trim(), cleanTitle, StringComparison.OrdinalIgnoreCase)))
            return (false, $"سال مالی با عنوان «{cleanTitle}» قبلاً ثبت شده است.");

        var overlapping = existing.FirstOrDefault(f =>
            startDate.Date <= f.EndDate.Date && endDate.Date >= f.StartDate.Date);
        if (overlapping is not null)
        {
            var (sy, sm, sd) = PersianCalendarHelper.ToJalali(overlapping.StartDate);
            var (ey, em, ed) = PersianCalendarHelper.ToJalali(overlapping.EndDate);
            return (false, $"بازه تاریخ انتخاب‌شده با سال مالی «{overlapping.Title}» ({sy:0000}/{sm:00}/{sd:00} تا {ey:0000}/{em:00}/{ed:00}) هم‌پوشانی دارد.");
        }

        return (true, null);
    }

    public FiscalYearCreateResult CreateFiscalYearWizard(FiscalYearCreateRequest req, string? username)
    {
        var cleanTitle = (req.Title ?? "").Trim();
        var start = req.StartDate.Date;
        var end = new DateTime(req.EndDate.Year, req.EndDate.Month, req.EndDate.Day, 23, 59, 59);

        var (valid, err) = ValidateNewFiscalYear(cleanTitle, start, end);
        if (!valid)
            throw new InvalidOperationException(err);

        if (req.CarryForwardMode == CarryForwardMode.FromPreviousYear && !req.SourceFiscalYearId.HasValue)
            throw new InvalidOperationException("برای انتقال مانده‌ها باید سال مالی مبدأ انتخاب شود.");

        var init = new DatabaseInitializationService(_dbPath);
        var backup = init.CreateVerifiedBackup();

        FiscalYear created;
        using (var db = new NovinDbContext(_dbPath))
        using (var tx = db.Database.BeginTransaction())
        {
            if (req.SourceFiscalYearId.HasValue && !db.FiscalYears.Any(f => f.Id == req.SourceFiscalYearId.Value))
                throw new InvalidOperationException("سال مالی مبدأ یافت نشد.");

            if (req.MakeDefault)
            {
                foreach (var f in db.FiscalYears.Where(f => f.IsDefault).ToList())
                    f.IsDefault = false;
                db.SaveChanges();
            }

            created = new FiscalYear
            {
                Title = cleanTitle,
                StartDate = start,
                EndDate = end,
                IsClosed = false,
                IsDefault = req.MakeDefault,
                Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = NormalizeUser(username),
                LastActivityAt = DateTime.UtcNow,
                SourceFiscalYearId = req.CarryForwardMode == CarryForwardMode.FromPreviousYear ? req.SourceFiscalYearId : null,
            };
            db.FiscalYears.Add(created);
            db.SaveChanges();

            db.AccountingPeriods.Add(new AccountingPeriod
            {
                FiscalYearId = created.Id,
                Title = "دوره کامل",
                StartDate = start,
                EndDate = end,
                IsClosed = false,
            });
            db.SaveChanges();

            // Seed standard chart of accounts cleanly for the new fiscal year.
            FiscalYearService.EnsureStandardAccounts(db, created.Id);

            // Also clone any custom non-standard accounts from the source (or latest) FY so mappings carry smoothly.
            var templateFyId = req.SourceFiscalYearId
                ?? db.FiscalYears.Where(f => f.Id != created.Id).OrderByDescending(f => f.EndDate).Select(f => (int?)f.Id).FirstOrDefault();
            if (templateFyId.HasValue)
            {
                CloneMissingAccounts(db, templateFyId.Value, created.Id);
            }

            AssetGroupService.EnsureDefaultGroups(db, created.Id);

            WriteAudit(db, username, "FiscalYear.Create",
                $"ایجاد سال مالی «{created.Title}» (شناسه {created.Id}) از {FormatJalali(start)} تا {FormatJalali(end)} | فعال‌سازی={req.MakeDefault} | پشتیبان={backup.BackupPath}");

            db.SaveChanges();
            tx.Commit();
        }

        CarryForwardResult? cfResult = null;
        if (req.CarryForwardMode == CarryForwardMode.FromPreviousYear && req.ExecuteCarryForwardNow && req.SourceFiscalYearId.HasValue)
        {
            cfResult = ExecuteCarryForward(
                req.SourceFiscalYearId.Value,
                created.Id,
                username,
                req.AutoCloseSourceTemporaryAccounts);
        }

        var message = cfResult is null
            ? $"سال مالی «{created.Title}» با موفقیت ایجاد شد. اطلاعات تمام سال‌های قبل دست‌نخورده باقی ماند."
            : $"سال مالی «{created.Title}» ایجاد شد و انتقال مانده‌ها با سند شماره {cfResult.OpeningDocumentNumber} انجام گردید.";

        return new FiscalYearCreateResult(created, backup.BackupPath, cfResult, message);
    }

    public void ActivateFiscalYear(int fiscalYearId, string? username)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var target = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId)
            ?? throw new InvalidOperationException("سال مالی مورد نظر یافت نشد.");

        if (target.IsClosed)
            throw new InvalidOperationException($"سال مالی «{target.Title}» بسته است. برای فعال‌سازی به‌عنوان سال مالی جاری، ابتدا باید توسط مدیر سیستم بازگشایی شود.");

        foreach (var fy in db.FiscalYears.Where(f => f.IsDefault).ToList())
            fy.IsDefault = false;

        target.IsDefault = true;
        target.LastActivityAt = DateTime.UtcNow;

        WriteAudit(db, username, "FiscalYear.Activate",
            $"فعال‌سازی سال مالی «{target.Title}» (شناسه {target.Id}) به‌عنوان سال مالی جاری.");

        db.SaveChanges();
        tx.Commit();
    }

    public CarryForwardPreview PreviewCarryForward(int sourceFyId, int targetFyId)
    {
        using var db = new NovinDbContext(_dbPath);
        return BuildCarryForwardPreview(db, sourceFyId, targetFyId);
    }

    private static CarryForwardPreview BuildCarryForwardPreview(NovinDbContext db, int sourceFyId, int targetFyId)
    {
        if (sourceFyId == targetFyId)
            throw new InvalidOperationException("سال مالی مبدأ و مقصد نمی‌توانند یکسان باشند.");

        var source = db.FiscalYears.FirstOrDefault(f => f.Id == sourceFyId)
            ?? throw new InvalidOperationException("سال مالی مبدأ یافت نشد.");
        var target = db.FiscalYears.FirstOrDefault(f => f.Id == targetFyId)
            ?? throw new InvalidOperationException("سال مالی مقصد یافت نشد.");

        var existingOpening = db.Documents.FirstOrDefault(d =>
            d.FiscalYearId == targetFyId &&
            d.ReferenceType == "OpeningBalance" &&
            d.ReferenceId == sourceFyId &&
            d.Status == DocumentStatus.Posted);

        var alreadyDone = target.CarryForwardCompleted && target.SourceFiscalYearId == sourceFyId || existingOpening is not null;

        var accounts = db.Accounts
            .Where(a => a.FiscalYearId == sourceFyId && !a.IsGroup)
            .OrderBy(a => a.Code)
            .ToList();

        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.Document.FiscalYearId == sourceFyId &&
                        (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .ToList();

        var linesByAccount = lines.GroupBy(l => l.AccountId).ToDictionary(g => g.Key, g => g.ToList());

        var customers = db.Customers.ToDictionary(c => c.Id);
        var suppliers = db.Suppliers.ToDictionary(s => s.Id);
        var parties = db.Parties.ToDictionary(p => p.Id);
        var treasuryAccounts = db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();

        var openingLines = new List<CarryForwardAccountLine>();
        var cashBankDetails = new List<CarryForwardSubLedgerLine>();
        var customerDetails = new List<CarryForwardSubLedgerLine>();
        var supplierDetails = new List<CarryForwardSubLedgerLine>();
        var warnings = new List<string>();

        decimal revenueNet = 0m;
        decimal expenseNet = 0m;
        decimal cashAndBankTotal = 0m;
        decimal receivablesTotal = 0m;
        decimal payablesTotal = 0m;
        decimal inventoryLedgerTotal = 0m;
        decimal fixedAssetsGrossTotal = 0m;
        decimal accumDeprTotal = 0m;
        decimal otherBsNet = 0m;

        var retainedEarningsAccount = accounts.FirstOrDefault(a => a.Code == "3200");

        foreach (var acc in accounts)
        {
            linesByAccount.TryGetValue(acc.Id, out var accLines);
            accLines ??= new();

            var totalDebit = acc.OpeningDebit + accLines.Sum(l => l.Debit);
            var totalCredit = acc.OpeningCredit + accLines.Sum(l => l.Credit);
            var net = AccountingEngine.Round(totalDebit - totalCredit); // + = Debit, - = Credit

            if (acc.Type == AccountType.Revenue)
            {
                revenueNet += -net;
                continue; // Temporary account — NEVER carried forward directly!
            }
            if (acc.Type == AccountType.Expense)
            {
                expenseNet += net;
                continue; // Temporary account — NEVER carried forward directly!
            }

            if (net == 0m) continue;

            // Sub-ledger breakdown for AR (1210)
            if (acc.Code == "1210")
            {
                receivablesTotal += net;
                var byCustomer = accLines
                    .Where(l => l.CustomerId.HasValue)
                    .GroupBy(l => l.CustomerId!.Value)
                    .Select(g => new { CustomerId = g.Key, Net = AccountingEngine.Round(g.Sum(x => x.Debit - x.Credit)) })
                    .Where(x => x.Net != 0m)
                    .ToList();

                decimal attributed = 0m;
                foreach (var item in byCustomer)
                {
                    attributed += item.Net;
                    var cust = customers.GetValueOrDefault(item.CustomerId);
                    var custLabel = cust is not null ? $"{cust.Code} - {cust.Name}" : $"مشتری #{item.CustomerId}";
                    var dr = item.Net > 0m ? item.Net : 0m;
                    var cr = item.Net < 0m ? -item.Net : 0m;

                    openingLines.Add(new CarryForwardAccountLine(
                        acc.Code, acc.Name, acc.Type, "حساب‌های دریافتنی (مشتریان)", dr, cr,
                        custLabel, CustomerId: item.CustomerId, PartyId: cust?.PartyId));

                    customerDetails.Add(new CarryForwardSubLedgerLine(
                        "مشتری", cust?.Code ?? item.CustomerId.ToString(), cust?.Name ?? custLabel, dr, cr, item.Net, "حساب ۱۲۱۰"));
                }

                var unattributed = AccountingEngine.Round(net - attributed);
                if (unattributed != 0m)
                {
                    var dr = unattributed > 0m ? unattributed : 0m;
                    var cr = unattributed < 0m ? -unattributed : 0m;
                    openingLines.Add(new CarryForwardAccountLine(
                        acc.Code, acc.Name, acc.Type, "حساب‌های دریافتنی (بدون تفصیلی)", dr, cr,
                        "مانده کل بدون انتساب به مشتری مشخص"));
                    warnings.Add($"بخشی از مانده حساب ۱۲۱۰ به مبلغ {PersianNumberHelper.FormatMoneyRial(Math.Abs(unattributed))} بدون شناسه مشتری بوده و به‌صورت مانده تجمیعی منتقل می‌شود.");
                }
                continue;
            }

            // Sub-ledger breakdown for AP (2111)
            if (acc.Code == "2111")
            {
                payablesTotal += -net;
                var bySupplier = accLines
                    .Where(l => l.SupplierId.HasValue)
                    .GroupBy(l => l.SupplierId!.Value)
                    .Select(g => new { SupplierId = g.Key, Net = AccountingEngine.Round(g.Sum(x => x.Debit - x.Credit)) })
                    .Where(x => x.Net != 0m)
                    .ToList();

                decimal attributed = 0m;
                foreach (var item in bySupplier)
                {
                    attributed += item.Net;
                    var sup = suppliers.GetValueOrDefault(item.SupplierId);
                    var supLabel = sup is not null ? $"{sup.Code} - {sup.Name}" : $"تأمین‌کننده #{item.SupplierId}";
                    var dr = item.Net > 0m ? item.Net : 0m;
                    var cr = item.Net < 0m ? -item.Net : 0m;

                    openingLines.Add(new CarryForwardAccountLine(
                        acc.Code, acc.Name, acc.Type, "حساب‌های پرداختنی (تأمین‌کنندگان)", dr, cr,
                        supLabel, SupplierId: item.SupplierId, PartyId: sup?.PartyId));

                    supplierDetails.Add(new CarryForwardSubLedgerLine(
                        "تأمین‌کننده", sup?.Code ?? item.SupplierId.ToString(), sup?.Name ?? supLabel, dr, cr, -item.Net, "حساب ۲۱۱۱"));
                }

                var unattributed = AccountingEngine.Round(net - attributed);
                if (unattributed != 0m)
                {
                    var dr = unattributed > 0m ? unattributed : 0m;
                    var cr = unattributed < 0m ? -unattributed : 0m;
                    openingLines.Add(new CarryForwardAccountLine(
                        acc.Code, acc.Name, acc.Type, "حساب‌های پرداختنی (بدون تفصیلی)", dr, cr,
                        "مانده کل بدون انتساب به تأمین‌کننده مشخص"));
                    warnings.Add($"بخشی از مانده حساب ۲۱۱۱ به مبلغ {PersianNumberHelper.FormatMoneyRial(Math.Abs(unattributed))} بدون شناسه تأمین‌کننده بوده و به‌صورت مانده تجمیعی منتقل می‌شود.");
                }
                continue;
            }

            var category = ClassifyBalanceSheetAccount(acc);
            var debit = net > 0m ? net : 0m;
            var credit = net < 0m ? -net : 0m;

            var matchedTreasury = treasuryAccounts.FirstOrDefault(t => t.LedgerAccountId == acc.Id);
            if (matchedTreasury is not null || acc.Code is "1111" or "1112" || acc.Code.StartsWith("111"))
            {
                cashAndBankTotal += net;
                cashBankDetails.Add(new CarryForwardSubLedgerLine(
                    matchedTreasury?.Type == TreasuryAccountType.Bank ? "بانک" : "صندوق",
                    acc.Code,
                    matchedTreasury?.Name ?? acc.Name,
                    debit,
                    credit,
                    net,
                    matchedTreasury?.AccountNumber ?? "حساب کل نقد و بانک"));
            }
            else if (acc.Code == "1310" || acc.Code.StartsWith("13"))
            {
                inventoryLedgerTotal += net;
            }
            else if (acc.Code == "1490")
            {
                accumDeprTotal += -net;
            }
            else if (acc.Code.StartsWith("14"))
            {
                fixedAssetsGrossTotal += net;
            }
            else if (acc.Code != "3200")
            {
                otherBsNet += net;
            }

            openingLines.Add(new CarryForwardAccountLine(
                acc.Code, acc.Name, acc.Type, category, debit, credit,
                matchedTreasury is not null ? matchedTreasury.Name : null));
        }

        // Handle temporary accounts net profit / loss strictly into Retained Earnings (3200).
        var projectedNetProfit = AccountingEngine.Round(revenueNet - expenseNet);
        if (projectedNetProfit != 0m)
        {
            var reCode = retainedEarningsAccount?.Code ?? "3200";
            var reName = retainedEarningsAccount?.Name ?? "سود و زیان انباشته";

            // Merge cleanly with existing 3200 opening line if present, or add a dedicated closing-roll line.
            var existingReIdx = openingLines.FindIndex(l => l.AccountCode == reCode && l.CustomerId == null && l.SupplierId == null);
            var addDr = projectedNetProfit < 0m ? -projectedNetProfit : 0m;
            var addCr = projectedNetProfit > 0m ? projectedNetProfit : 0m;

            if (existingReIdx >= 0)
            {
                var ex = openingLines[existingReIdx];
                var combinedNet = (ex.OpeningDebit - ex.OpeningCredit) + (addDr - addCr);
                openingLines.RemoveAt(existingReIdx);
                if (combinedNet != 0m)
                {
                    openingLines.Add(new CarryForwardAccountLine(
                        reCode, reName, AccountType.Equity, "حقوق صاحبان سهام (سود/زیان انباشته)",
                        combinedNet > 0m ? combinedNet : 0m,
                        combinedNet < 0m ? -combinedNet : 0m,
                        "شامل مانده انباشته و سود (زیان) خالص سال قبل"));
                }
            }
            else
            {
                openingLines.Add(new CarryForwardAccountLine(
                    reCode, reName, AccountType.Equity, "بستن حساب‌های موقت به سود/زیان انباشته",
                    addDr, addCr,
                    "انتقال سود (زیان) خالص حساب‌های درآمد و هزینه سال قبل"));
            }

            if (!source.TemporaryAccountsClosed)
            {
                warnings.Add("حساب‌های موقت (درآمد و هزینه) در سال مالی مبدأ هنوز بسته نشده‌اند؛ نتیجه سود/زیان خالص آن‌ها به‌صورت خودکار به حساب ۳۲۰۰ (سود و زیان انباشته) منتقل می‌شود و درآمد/هزینه مستقیماً انتقال نمی‌یابد.");
            }
        }

        // Warehouse inventory snapshot up to source end date (for reconciliation check against GL 1310).
        var products = db.Products.ToList();
        var movements = db.InventoryMovements.Where(m => m.Date <= source.EndDate).ToList();
        var stockByProduct = movements
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));
        var inventoryWarehouseValue = AccountingEngine.Round(
            products.Sum(p => (stockByProduct.TryGetValue(p.Id, out var q) ? q : 0m) * p.AverageCost));

        if (Math.Abs(inventoryWarehouseValue - inventoryLedgerTotal) > 1m)
        {
            warnings.Add($"مغایرت جزئی بین ارزش موجودی انبار ({PersianNumberHelper.FormatMoneyRial(inventoryWarehouseValue)}) و مانده حساب کل موجودی کالا ({PersianNumberHelper.FormatMoneyRial(inventoryLedgerTotal)}) وجود دارد. انتقال حسابداری بر مبنای دفتر کل انجام می‌شود.");
        }

        // Open checks summary in source FY.
        var openChecks = db.Checks
            .Where(c => c.FiscalYearId == sourceFyId &&
                        (c.Status == CheckStatus.InHand || c.Status == CheckStatus.Deposited))
            .ToList();
        var openRec = openChecks.Where(c => c.Type == CheckType.Received).ToList();
        var openPay = openChecks.Where(c => c.Type == CheckType.Payable).ToList();

        var totalDr = AccountingEngine.Round(openingLines.Sum(l => l.OpeningDebit));
        var totalCr = AccountingEngine.Round(openingLines.Sum(l => l.OpeningCredit));
        var isBalanced = totalDr == totalCr;

        if (!isBalanced)
            warnings.Add($"سند افتتاحیه پیشنهادی متوازن نیست (بدهکار: {PersianNumberHelper.FormatMoney(totalDr)}، بستانکار: {PersianNumberHelper.FormatMoney(totalCr)}). لطفاً تراز آزمایشی سال مبدأ را بررسی کنید.");

        if (alreadyDone)
            warnings.Add("انتقال مانده از این سال مالی مبدأ قبلاً به سال مقصد انجام شده است. برای جلوگیری از دوباره‌نویسی، امکان انتقال مجدد مسدود است.");

        return new CarryForwardPreview(
            SourceFiscalYearId: source.Id,
            SourceTitle: source.Title,
            TargetFiscalYearId: target.Id,
            TargetTitle: target.Title,
            AlreadyCarriedForward: alreadyDone,
            ExistingOpeningDocumentId: existingOpening?.Id ?? target.CarryForwardDocumentId,
            SourceTemporaryAccountsClosed: source.TemporaryAccountsClosed,
            ProjectedNetProfitToRetainedEarnings: projectedNetProfit,
            TotalDebit: totalDr,
            TotalCredit: totalCr,
            IsBalanced: isBalanced,
            CashAndBankTotal: cashAndBankTotal,
            ReceivablesTotal: receivablesTotal,
            PayablesTotal: payablesTotal,
            InventoryLedgerTotal: inventoryLedgerTotal,
            InventoryWarehouseValue: inventoryWarehouseValue,
            FixedAssetsGrossTotal: fixedAssetsGrossTotal,
            AccumulatedDepreciationTotal: accumDeprTotal,
            OtherBalanceSheetNet: otherBsNet,
            OpenChecks: new CarryForwardCheckSummary(
                openRec.Count, openRec.Sum(c => c.Amount),
                openPay.Count, openPay.Sum(c => c.Amount)),
            OpeningLines: openingLines.OrderBy(l => l.AccountCode).ThenBy(l => l.CustomerId).ThenBy(l => l.SupplierId).ToList(),
            CashBankDetails: cashBankDetails,
            CustomerDetails: customerDetails,
            SupplierDetails: supplierDetails,
            Warnings: warnings);
    }

    public CloseTemporaryAccountsResult CloseTemporaryAccounts(int fiscalYearId, string? username)
    {
        var init = new DatabaseInitializationService(_dbPath);
        var backup = init.CreateVerifiedBackup();

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId)
            ?? throw new InvalidOperationException("سال مالی یافت نشد.");

        if (fy.IsClosed)
            throw new InvalidOperationException($"سال مالی «{fy.Title}» قبلاً بسته شده است.");

        var existingClose = db.Documents.FirstOrDefault(d =>
            d.FiscalYearId == fiscalYearId &&
            d.ReferenceType == "ClosingEntry" &&
            d.Status == DocumentStatus.Posted);

        if (fy.TemporaryAccountsClosed || existingClose is not null)
            throw new InvalidOperationException($"حساب‌های موقت سال مالی «{fy.Title}» قبلاً بسته شده‌اند (سند شماره {existingClose?.DocumentNumber ?? fy.ClosingDocumentId}).");

        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var accounts = db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup)
            .ToList();

        var retained = accounts.FirstOrDefault(a => a.Code == "3200")
            ?? throw new InvalidOperationException("حساب سود و زیان انباشته (۳۲۰۰) در این سال مالی یافت نشد.");

        var postedLines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.Document.FiscalYearId == fiscalYearId &&
                        (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .ToList();

        var byAcc = postedLines.GroupBy(l => l.AccountId).ToDictionary(g => g.Key, g => g.ToList());

        var closingLines = new List<AccountingEngine.JournalLine>();
        decimal totalRevenue = 0m;
        decimal totalExpense = 0m;

        foreach (var acc in accounts.Where(a => a.Type == AccountType.Revenue || a.Type == AccountType.Expense).OrderBy(a => a.Code))
        {
            byAcc.TryGetValue(acc.Id, out var accLines);
            var dr = acc.OpeningDebit + (accLines?.Sum(l => l.Debit) ?? 0m);
            var cr = acc.OpeningCredit + (accLines?.Sum(l => l.Credit) ?? 0m);
            var net = AccountingEngine.Round(dr - cr);
            if (net == 0m) continue;

            if (acc.Type == AccountType.Revenue)
                totalRevenue += -net;
            else
                totalExpense += net;

            // Reverse the net balance to zero out the temporary account.
            if (net > 0m)
                closingLines.Add(new AccountingEngine.JournalLine(acc.Id, 0m, net, $"بستن حساب موقت {acc.Code} - {acc.Name}"));
            else
                closingLines.Add(new AccountingEngine.JournalLine(acc.Id, -net, 0m, $"بستن حساب موقت {acc.Code} - {acc.Name}"));
        }

        var netProfit = AccountingEngine.Round(totalRevenue - totalExpense);
        if (closingLines.Count == 0)
        {
            fy.TemporaryAccountsClosed = true;
            fy.LastActivityAt = DateTime.UtcNow;
            WriteAudit(db, username, "FiscalYear.CloseTemporaryAccounts",
                $"بستن حساب‌های موقت سال مالی «{fy.Title}» — مانده حساب‌های درآمد و هزینه صفر بود | پشتیبان={backup.BackupPath}");
            db.SaveChanges();
            tx.Commit();
            return new CloseTemporaryAccountsResult(fiscalYearId, 0, 0, 0m, 0m, 0m, backup.BackupPath, backup.IntegrityOk,
                "حساب‌های موقت بدون گردش بودند و وضعیت آن‌ها بسته شد.");
        }

        if (netProfit > 0m)
            closingLines.Add(new AccountingEngine.JournalLine(retained.Id, 0m, netProfit, $"انتقال سود خالص سال مالی {fy.Title} به سود و زیان انباشته"));
        else if (netProfit < 0m)
            closingLines.Add(new AccountingEngine.JournalLine(retained.Id, -netProfit, 0m, $"انتقال زیان خالص سال مالی {fy.Title} به سود و زیان انباشته"));

        if (closingLines.Count < 2)
            throw new InvalidOperationException("تعداد آرتیکل‌های سند اختتامیه حساب‌های موقت کافی نیست.");

        var docNo = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo,
            fy.EndDate.Date,
            $"سند بستن حساب‌های موقت سال مالی {fy.Title}",
            fiscalYearId,
            closingLines,
            isAutomatic: true,
            referenceType: "ClosingEntry",
            referenceId: fiscalYearId);

        db.Documents.Add(doc);
        db.SaveChanges();

        fy.TemporaryAccountsClosed = true;
        fy.ClosingDocumentId = doc.Id;
        fy.LastActivityAt = DateTime.UtcNow;

        WriteAudit(db, username, "FiscalYear.CloseTemporaryAccounts",
            $"بستن حساب‌های موقت سال مالی «{fy.Title}» با سند شماره {doc.DocumentNumber} | درآمد={totalRevenue:N0} | هزینه={totalExpense:N0} | سود/زیان خالص={netProfit:N0} | پشتیبان={backup.BackupPath}");

        db.SaveChanges();
        tx.Commit();

        return new CloseTemporaryAccountsResult(
            fiscalYearId,
            doc.Id,
            doc.DocumentNumber,
            totalRevenue,
            totalExpense,
            netProfit,
            backup.BackupPath,
            backup.IntegrityOk,
            $"حساب‌های موقت با سند شماره {doc.DocumentNumber} بسته شد و سود (زیان) خالص {PersianNumberHelper.FormatMoneyRial(netProfit)} به حساب ۳۲۰۰ منتقل گردید.");
    }

    public CarryForwardResult ExecuteCarryForward(int sourceFyId, int targetFyId, string? username, bool autoCloseSourceTemporaryAccounts = false)
    {
        if (sourceFyId == targetFyId)
            throw new InvalidOperationException("سال مالی مبدأ و مقصد نمی‌توانند یکسان باشند.");

        int? closingDocId = null;
        if (autoCloseSourceTemporaryAccounts)
        {
            using var checkDb = new NovinDbContext(_dbPath);
            var src = checkDb.FiscalYears.FirstOrDefault(f => f.Id == sourceFyId)
                ?? throw new InvalidOperationException("سال مالی مبدأ یافت نشد.");
            if (!src.TemporaryAccountsClosed && !src.IsClosed)
            {
                var closeRes = CloseTemporaryAccounts(sourceFyId, username);
                closingDocId = closeRes.ClosingDocumentId > 0 ? closeRes.ClosingDocumentId : null;
            }
        }

        var init = new DatabaseInitializationService(_dbPath);
        var backup = init.CreateVerifiedBackup();

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var source = db.FiscalYears.FirstOrDefault(f => f.Id == sourceFyId)
            ?? throw new InvalidOperationException("سال مالی مبدأ یافت نشد.");
        var target = PostingGuards.EnsureFiscalYearOpen(db, targetFyId);

        var existingOpening = db.Documents.FirstOrDefault(d =>
            d.FiscalYearId == targetFyId &&
            d.ReferenceType == "OpeningBalance" &&
            d.Status == DocumentStatus.Posted);

        if (target.CarryForwardCompleted || existingOpening is not null)
            throw new InvalidOperationException($"انتقال مانده‌ها به سال مالی «{target.Title}» قبلاً انجام شده است (سند شماره {existingOpening?.DocumentNumber ?? target.CarryForwardDocumentId}). انتقال تکراری مجاز نیست.");

        var preview = BuildCarryForwardPreview(db, sourceFyId, targetFyId);
        if (!preview.IsBalanced)
            throw new InvalidOperationException($"سند افتتاحیه متوازن نیست (بدهکار {PersianNumberHelper.FormatMoney(preview.TotalDebit)} ≠ بستانکار {PersianNumberHelper.FormatMoney(preview.TotalCredit)}).");

        if (preview.OpeningLines.Count == 0)
            throw new InvalidOperationException("در سال مالی مبدأ مانده‌ای برای انتقال به سال مقصد وجود ندارد.");

        if (preview.OpeningLines.Count < 2)
            throw new InvalidOperationException("حداقل دو ردیف متوازن برای ثبت سند افتتاحیه مورد نیاز است.");

        FiscalYearService.EnsureStandardAccounts(db, targetFyId);
        CloneMissingAccounts(db, sourceFyId, targetFyId);

        var targetAccountsByCode = db.Accounts
            .Where(a => a.FiscalYearId == targetFyId && !a.IsGroup)
            .ToDictionary(a => a.Code, a => a);

        var journalLines = new List<AccountingEngine.JournalLine>();
        foreach (var line in preview.OpeningLines)
        {
            if (!targetAccountsByCode.TryGetValue(line.AccountCode, out var tAcc))
                throw new InvalidOperationException($"حساب معادل «{line.AccountCode} - {line.AccountName}» در سال مالی مقصد یافت نشد.");

            var desc = string.IsNullOrWhiteSpace(line.SubLedgerNote)
                ? $"مانده افتتاحیه انتقالی از {source.Title}"
                : $"مانده افتتاحیه انتقالی از {source.Title} — {line.SubLedgerNote}";

            journalLines.Add(new AccountingEngine.JournalLine(
                tAcc.Id,
                line.OpeningDebit,
                line.OpeningCredit,
                desc,
                line.CustomerId,
                line.SupplierId,
                line.PartyId));
        }

        var docNo = PostingGuards.NextDocNumber(db, targetFyId);
        var doc = new AccountingEngine().CreateDocument(
            docNo,
            target.StartDate.Date,
            $"سند افتتاحیه — انتقال مانده از {source.Title}",
            targetFyId,
            journalLines,
            isAutomatic: true,
            referenceType: "OpeningBalance",
            referenceId: sourceFyId);

        db.Documents.Add(doc);
        db.SaveChanges();

        target.CarryForwardCompleted = true;
        target.CarryForwardAt = DateTime.UtcNow;
        target.CarryForwardBy = NormalizeUser(username);
        target.CarryForwardDocumentId = doc.Id;
        target.SourceFiscalYearId = sourceFyId;
        target.LastActivityAt = DateTime.UtcNow;

        WriteAudit(db, username, "FiscalYear.CarryForward",
            $"انتقال مانده‌ها از «{source.Title}» به «{target.Title}» با سند شماره {doc.DocumentNumber} | جمع={preview.TotalDebit:N0} | تعداد ردیف={journalLines.Count} | سود/زیان انباشته منتقل‌شده={preview.ProjectedNetProfitToRetainedEarnings:N0} | پشتیبان={backup.BackupPath}");

        db.SaveChanges();
        tx.Commit();

        return new CarryForwardResult(
            SourceFiscalYearId: sourceFyId,
            TargetFiscalYearId: targetFyId,
            OpeningDocumentId: doc.Id,
            OpeningDocumentNumber: doc.DocumentNumber,
            SourceClosingDocumentId: closingDocId ?? source.ClosingDocumentId,
            TotalDebit: preview.TotalDebit,
            TotalCredit: preview.TotalCredit,
            LineCount: journalLines.Count,
            BackupPath: backup.BackupPath,
            BackupIntegrityOk: backup.IntegrityOk,
            Message: $"انتقال مانده‌ها با موفقیت انجام شد. سند افتتاحیه شماره {doc.DocumentNumber} با جمع متوازن {PersianNumberHelper.FormatMoneyRial(preview.TotalDebit)} ثبت گردید.");
    }

    public CloseFiscalYearPreview PreviewCloseFiscalYear(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId)
            ?? throw new InvalidOperationException("سال مالی یافت نشد.");

        var docs = db.Documents.Include(d => d.Lines).Where(d => d.FiscalYearId == fiscalYearId).ToList();
        var draftCount = docs.Count(d => d.Status == DocumentStatus.Draft);
        var unbalancedCount = docs.Count(d => !d.IsBalanced);

        var tb = new AccountingDocumentService(_dbPath).GetTrialBalance(fiscalYearId);
        var tbDiff = AccountingEngine.Round(tb.Sum(r => r.BalanceDebit) - tb.Sum(r => r.BalanceCredit));

        var bs = new ReportService(_dbPath).GetBalanceSheet(fiscalYearId);
        var totalAssets = bs.Assets.Sum(a => a.Amount);
        var totalLiab = bs.Liabilities.Sum(l => l.Amount);
        var totalEquity = bs.Equity.Sum(e => e.Amount);
        var bsDiff = AccountingEngine.Round(totalAssets - (totalLiab + totalEquity + bs.NetProfit));

        var hasCarryForward = db.FiscalYears.FirstOrDefault(f => f.SourceFiscalYearId == fiscalYearId && f.CarryForwardCompleted);
        var tempClosed = fy.TemporaryAccountsClosed || bs.NetProfit == 0m;

        var checklist = new List<CloseChecklistItem>
        {
            new(1, "اسناد نامتوازن", unbalancedCount == 0 ? "تأیید شده" : $"{unbalancedCount} سند نامتوازن",
                unbalancedCount == 0, true,
                unbalancedCount == 0 ? "تمام اسناد این سال مالی متوازن هستند." : "قبل از بستن سال باید تمام اسناد نامتوازن اصلاح شوند."),

            new(2, "اسناد پیش‌نویس / ثبت‌نشده", draftCount == 0 ? "تأیید شده" : $"{draftCount} سند پیش‌نویس",
                draftCount == 0, true,
                draftCount == 0 ? "هیچ سند پیش‌نویسی باقی نمانده است." : "اسناد پیش‌نویس باید قطعی یا حذف شوند."),

            new(3, "تراز آزمایشی و معادله حسابداری", (tbDiff == 0m && bsDiff == 0m) ? "تراز است" : $"اختلاف {PersianNumberHelper.FormatMoney(Math.Max(Math.Abs(tbDiff), Math.Abs(bsDiff)))}",
                tbDiff == 0m && bsDiff == 0m, true,
                tbDiff == 0m && bsDiff == 0m ? "مجموع بدهکار و بستانکار و معادله ترازنامه برقرار است." : "مغایرت در تراز آزمایشی یا ترازنامه مشاهده شد."),

            new(4, "وضعیت بستن حساب‌های موقت", fy.TemporaryAccountsClosed ? "بسته شده" : (bs.NetProfit == 0m ? "مانده صفر" : "باز (نیاز به بررسی)"),
                tempClosed, false,
                fy.TemporaryAccountsClosed ? $"سند اختتامیه حساب‌های موقت ثبت شده است." : $"مانده سود (زیان) حساب‌های موقت: {PersianNumberHelper.FormatMoneyRial(bs.NetProfit)}"),

            new(5, "محاسبه مانده حساب‌ها", "محاسبه شد", true, false,
                $"دارایی: {PersianNumberHelper.FormatMoneyRial(totalAssets)} | بدهی: {PersianNumberHelper.FormatMoneyRial(totalLiab)} | سرمایه: {PersianNumberHelper.FormatMoneyRial(totalEquity)}"),

            new(6, "وضعیت انتقال مانده به سال بعد", hasCarryForward is not null ? $"منتقل به {hasCarryForward.Title}" : "هنوز منتقل نشده",
                hasCarryForward is not null, false,
                hasCarryForward is not null ? $"انتقال مانده به «{hasCarryForward.Title}» ثبت شده است." : "می‌توانید بعد از ایجاد سال جدید، مانده‌ها را از این سال منتقل کنید."),

            new(7, "پشتیبان‌گیری امن SQLite (WAL-Safe)", File.Exists(_dbPath) ? "آماده پشتیبان‌گیری" : "دیتابیس یافت نشد",
                File.Exists(_dbPath), true,
                "قبل از بستن سال مالی، یک نسخه پشتیبان کامل گرفته و با PRAGMA integrity_check بررسی می‌شود."),

            new(8, "تأیید نهایی مدیر سیستم", fy.IsClosed ? "قبلاً بسته شده" : "در انتظار تأیید کاربر",
                !fy.IsClosed, true,
                fy.IsClosed ? "این سال مالی هم‌اکنون بسته و فقط‌خواندنی است." : "پس از بستن، این سال مالی فقط‌خواندنی شده و امکان ثبت/ویرایش سند در آن وجود نخواهد داشت.")
        };

        var canClose = !fy.IsClosed && checklist.Where(c => c.IsBlocking && c.Order != 8).All(c => c.IsPassed);

        return new CloseFiscalYearPreview(
            FiscalYearId: fy.Id,
            Title: fy.Title,
            IsAlreadyClosed: fy.IsClosed,
            CanClose: canClose,
            TotalDocuments: docs.Count,
            UnbalancedDocuments: unbalancedCount,
            DraftDocuments: draftCount,
            TrialBalanceDifference: tbDiff,
            TemporaryAccountsClosed: fy.TemporaryAccountsClosed,
            RemainingTemporaryNet: bs.NetProfit,
            TotalAssets: totalAssets,
            TotalLiabilities: totalLiab,
            TotalEquity: totalEquity,
            NetProfit: bs.NetProfit,
            HasCarryForwardToNextYear: hasCarryForward is not null,
            TargetCarryForwardYearTitle: hasCarryForward?.Title,
            Checklist: checklist);
    }

    public CloseFiscalYearResult CloseFiscalYear(int fiscalYearId, string? username, string? note = null)
    {
        var init = new DatabaseInitializationService(_dbPath);
        if (!init.IsAdminUser(username))
            throw new InvalidOperationException("فقط مدیر سیستم مجاز به بستن سال مالی است.");

        var preview = PreviewCloseFiscalYear(fiscalYearId);
        if (preview.IsAlreadyClosed)
            throw new InvalidOperationException($"سال مالی «{preview.Title}» قبلاً بسته شده است.");

        if (!preview.CanClose)
        {
            var firstBlocker = preview.Checklist.FirstOrDefault(c => c.IsBlocking && c.Order != 8 && !c.IsPassed);
            throw new InvalidOperationException($"بستن سال مالی امکان‌پذیر نیست: {firstBlocker?.Title} — {firstBlocker?.Details}");
        }

        var backup = init.CreateVerifiedBackup();

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var fy = db.FiscalYears.First(f => f.Id == fiscalYearId);
        var now = DateTime.UtcNow;
        fy.IsClosed = true;
        fy.ClosedAt = now;
        fy.ClosedBy = NormalizeUser(username);
        fy.CloseNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        fy.LastActivityAt = now;

        foreach (var period in db.AccountingPeriods.Where(p => p.FiscalYearId == fiscalYearId).ToList())
            period.IsClosed = true;

        WriteAudit(db, username, "FiscalYear.Close",
            $"بستن سال مالی «{fy.Title}» | تعداد اسناد={preview.TotalDocuments} | سود/زیان={preview.NetProfit:N0} | یادداشت={fy.CloseNote ?? "-"} | پشتیبان={backup.BackupPath}");

        db.SaveChanges();
        tx.Commit();

        return new CloseFiscalYearResult(
            fiscalYearId,
            now,
            NormalizeUser(username),
            backup.BackupPath,
            backup.IntegrityOk,
            $"سال مالی «{fy.Title}» با موفقیت بسته شد و اکنون در حالت فقط‌خواندنی قرار دارد.");
    }

    public ReopenFiscalYearResult ReopenFiscalYear(int fiscalYearId, string? username, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("ذکر دلیل بازگشایی سال مالی الزامی است.");

        var init = new DatabaseInitializationService(_dbPath);
        if (!init.IsAdminUser(username))
            throw new InvalidOperationException("فقط مدیر سیستم مجاز به بازگشایی سال مالی بسته است.");

        var backup = init.CreateVerifiedBackup();

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId)
            ?? throw new InvalidOperationException("سال مالی یافت نشد.");

        if (!fy.IsClosed)
            throw new InvalidOperationException($"سال مالی «{fy.Title}» بسته نیست.");

        var now = DateTime.UtcNow;
        var cleanReason = reason.Trim();
        fy.IsClosed = false;
        fy.ReopenedAt = now;
        fy.ReopenedBy = NormalizeUser(username);
        fy.ReopenReason = cleanReason;
        fy.LastActivityAt = now;

        foreach (var period in db.AccountingPeriods.Where(p => p.FiscalYearId == fiscalYearId).ToList())
            period.IsClosed = false;

        WriteAudit(db, username, "FiscalYear.Reopen",
            $"بازگشایی سال مالی «{fy.Title}» توسط مدیر | دلیل={cleanReason} | پشتیبان={backup.BackupPath}");

        db.SaveChanges();
        tx.Commit();

        return new ReopenFiscalYearResult(
            fiscalYearId,
            now,
            NormalizeUser(username),
            cleanReason,
            backup.BackupPath,
            backup.IntegrityOk,
            $"سال مالی «{fy.Title}» با ثبت گزارش ممیزی بازگشایی شد.");
    }

    public List<AuditLog> GetAuditHistory(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId);
        if (fy is null) return new();

        return db.AuditLogs
            .Where(a => a.Action.StartsWith("FiscalYear.") && a.Details.Contains(fy.Title))
            .OrderByDescending(a => a.Timestamp)
            .Take(100)
            .ToList();
    }

    // =========================================================================
    //  Comprehensive Fiscal-Year-Scoped & Multi-Year Reports (all 12 reports)
    // =========================================================================

    public List<JournalReportRow> GetJournalReport(int fiscalYearId, DateTime? from = null, DateTime? to = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var customers = db.Customers.ToDictionary(c => c.Id, c => c.Name);
        var suppliers = db.Suppliers.ToDictionary(s => s.Id, s => s.Name);
        var parties = db.Parties.AsNoTracking().ToList().ToDictionary(p => p.Id, ResolvePartyDisplayName);

        var query = db.DocumentLines
            .Include(l => l.Document)
            .Include(l => l.Account)
            .Where(l => l.Document.FiscalYearId == fiscalYearId);

        if (from.HasValue) query = query.Where(l => l.Document.Date >= from.Value.Date);
        if (to.HasValue) query = query.Where(l => l.Document.Date <= to.Value.Date.AddDays(1).AddTicks(-1));

        return query
            .OrderBy(l => l.Document.Date)
            .ThenBy(l => l.Document.DocumentNumber)
            .ThenBy(l => l.Id)
            .ToList()
            .Select(l =>
            {
                var partyLabel = l.PartyId.HasValue && parties.TryGetValue(l.PartyId.Value, out var pn) ? pn
                    : l.CustomerId.HasValue && customers.TryGetValue(l.CustomerId.Value, out var cn) ? cn
                    : l.SupplierId.HasValue && suppliers.TryGetValue(l.SupplierId.Value, out var sn) ? sn
                    : "—";

                var statusLabel = l.Document.Status switch
                {
                    DocumentStatus.Draft => "پیش‌نویس",
                    DocumentStatus.Posted => "قطعی",
                    DocumentStatus.Reversed => "برگشتی",
                    _ => l.Document.Status.ToString(),
                };

                return new JournalReportRow(
                    l.Document.Date,
                    l.Document.DocumentNumber,
                    l.Account.Code,
                    l.Account.Name,
                    l.Description,
                    partyLabel,
                    l.Debit,
                    l.Credit,
                    statusLabel);
            })
            .ToList();
    }

    public List<SubsidiaryLedgerReportRow> GetSubsidiaryLedger(int fiscalYearId, int? accountId = null, DateTime? from = null, DateTime? to = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var customers = db.Customers.ToDictionary(c => c.Id, c => c.Name);
        var suppliers = db.Suppliers.ToDictionary(s => s.Id, s => s.Name);
        var parties = db.Parties.AsNoTracking().ToList().ToDictionary(p => p.Id, ResolvePartyDisplayName);

        var query = db.DocumentLines
            .Include(l => l.Document)
            .Include(l => l.Account)
            .Where(l => l.Document.FiscalYearId == fiscalYearId &&
                        (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed) &&
                        (l.CustomerId != null || l.SupplierId != null || l.PartyId != null || (accountId != null && l.AccountId == accountId)));

        if (accountId.HasValue) query = query.Where(l => l.AccountId == accountId.Value);
        if (from.HasValue) query = query.Where(l => l.Document.Date >= from.Value.Date);
        if (to.HasValue) query = query.Where(l => l.Document.Date <= to.Value.Date.AddDays(1).AddTicks(-1));

        var raw = query
            .OrderBy(l => l.Document.Date)
            .ThenBy(l => l.Document.DocumentNumber)
            .ThenBy(l => l.Id)
            .ToList();

        decimal running = 0m;
        var rows = new List<SubsidiaryLedgerReportRow>();
        foreach (var l in raw)
        {
            running += l.Debit - l.Credit;
            var partyLabel = l.PartyId.HasValue && parties.TryGetValue(l.PartyId.Value, out var pn) ? pn
                : l.CustomerId.HasValue && customers.TryGetValue(l.CustomerId.Value, out var cn) ? cn
                : l.SupplierId.HasValue && suppliers.TryGetValue(l.SupplierId.Value, out var sn) ? sn
                : "عمومی";
            rows.Add(new SubsidiaryLedgerReportRow(
                l.Document.Date, l.Document.DocumentNumber, l.Account.Code, l.Account.Name,
                partyLabel, l.Description, l.Debit, l.Credit, running));
        }
        return rows;
    }

    public List<PartyTurnoverReportRow> GetPartyTurnoverReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Include(l => l.Account)
            .Where(l => l.Document.FiscalYearId == fiscalYearId &&
                        (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed) &&
                        (l.CustomerId != null || l.SupplierId != null || l.PartyId != null))
            .ToList();

        var result = new List<PartyTurnoverReportRow>();

        foreach (var c in db.Customers.OrderBy(c => c.Name).ToList())
        {
            var cLines = lines.Where(l => l.CustomerId == c.Id && l.Account.Code == "1210").ToList();
            if (cLines.Count == 0) continue;
            var dr = cLines.Sum(l => l.Debit);
            var cr = cLines.Sum(l => l.Credit);
            result.Add(new PartyTurnoverReportRow("مشتری", c.Code, c.Name, dr, cr, dr - cr, cLines.Select(x => x.DocumentId).Distinct().Count()));
        }

        foreach (var s in db.Suppliers.OrderBy(s => s.Name).ToList())
        {
            var sLines = lines.Where(l => l.SupplierId == s.Id && l.Account.Code == "2111").ToList();
            if (sLines.Count == 0) continue;
            var dr = sLines.Sum(l => l.Debit);
            var cr = sLines.Sum(l => l.Credit);
            result.Add(new PartyTurnoverReportRow("تأمین‌کننده", s.Code, s.Name, dr, cr, cr - dr, sLines.Select(x => x.DocumentId).Distinct().Count()));
        }

        return result;
    }

    public List<SalesPurchaseReportRow> GetSalesReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines)
            .Where(i => i.FiscalYearId == fiscalYearId)
            .OrderByDescending(i => i.Date).ThenByDescending(i => i.InvoiceNumber)
            .ToList()
            .Select(i => new SalesPurchaseReportRow(
                i.InvoiceNumber,
                i.Date,
                i.Customer?.Name ?? "—",
                i.Status switch
                {
                    InvoiceStatus.Confirmed => "قطعی",
                    InvoiceStatus.Cancelled => "باطل",
                    InvoiceStatus.Suspended => "معلق",
                    _ => "پیش‌نویس",
                },
                i.GrossSubTotal,
                i.TotalDiscount,
                i.TaxAmount,
                i.Total))
            .ToList();
    }

    public List<SalesPurchaseReportRow> GetPurchaseReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines)
            .Where(i => i.FiscalYearId == fiscalYearId)
            .OrderByDescending(i => i.Date).ThenByDescending(i => i.InvoiceNumber)
            .ToList()
            .Select(i => new SalesPurchaseReportRow(
                i.InvoiceNumber,
                i.Date,
                i.Supplier?.Name ?? "—",
                i.Status switch
                {
                    InvoiceStatus.Confirmed => "قطعی",
                    InvoiceStatus.Cancelled => "باطل",
                    InvoiceStatus.Suspended => "معلق",
                    _ => "پیش‌نویس",
                },
                i.GrossSubTotal,
                i.TotalDiscount,
                i.TaxAmount,
                i.Total))
            .ToList();
    }

    public List<TreasuryMovementReportRow> GetReceiptsPaymentsReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var receipts = db.Receipts
            .Include(r => r.TreasuryAccount)
            .Include(r => r.Customer)
            .Include(r => r.Supplier)
            .Include(r => r.Party)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled)
            .ToList()
            .Select(r => new TreasuryMovementReportRow(
                "دریافت",
                r.ReceiptNumber,
                r.Date,
                r.TreasuryAccount?.Name ?? "—",
                TryResolvePartyDisplayName(r.Party) ?? r.Customer?.Name ?? r.Supplier?.Name ?? "—",
                PaymentTypeLabel(r.Type),
                r.Amount,
                r.Description));

        var payments = db.Payments
            .Include(p => p.TreasuryAccount)
            .Include(p => p.Customer)
            .Include(p => p.Supplier)
            .Include(p => p.Party)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled)
            .ToList()
            .Select(p => new TreasuryMovementReportRow(
                "پرداخت",
                p.PaymentNumber,
                p.Date,
                p.TreasuryAccount?.Name ?? "—",
                TryResolvePartyDisplayName(p.Party) ?? p.Supplier?.Name ?? p.Customer?.Name ?? "—",
                PaymentTypeLabel(p.Type),
                p.Amount,
                p.Description));

        return receipts.Concat(payments)
            .OrderByDescending(x => x.Date)
            .ThenByDescending(x => x.Number)
            .ToList();
    }

    public List<TreasurySummaryReportRow> GetTreasuryReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup).ToList();
        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.Document.FiscalYearId == fiscalYearId &&
                        (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .ToList();

        var treasuryList = db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();
        var result = new List<TreasurySummaryReportRow>();

        foreach (var acc in accounts.Where(a => a.Code.StartsWith("111") || treasuryList.Any(t => t.LedgerAccountId == a.Id)).OrderBy(a => a.Code))
        {
            var matched = treasuryList.FirstOrDefault(t => t.LedgerAccountId == acc.Id);
            var accLines = lines.Where(l => l.AccountId == acc.Id).ToList();
            var op = acc.OpeningDebit - acc.OpeningCredit;
            var dr = accLines.Sum(l => l.Debit);
            var cr = accLines.Sum(l => l.Credit);
            result.Add(new TreasurySummaryReportRow(
                matched?.Name ?? acc.Name,
                matched?.Type == TreasuryAccountType.Bank || acc.Code == "1112" ? "بانک" : "صندوق",
                acc.Code,
                op, dr, cr, op + dr - cr));
        }
        return result;
    }

    public List<InventoryReportRow> GetInventoryReport(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId);
        var cutoff = fy?.EndDate ?? DateTime.MaxValue;

        var products = db.Products.OrderBy(p => p.Code).ToList();
        var movements = db.InventoryMovements.Where(m => m.Date <= cutoff).ToList();
        var byProduct = movements.GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        return products.Select(p =>
        {
            var qty = byProduct.TryGetValue(p.Id, out var q) ? q : 0m;
            return new InventoryReportRow(p.Code, p.Name, p.UnitName, qty, p.AverageCost, AccountingEngine.Round(qty * p.AverageCost));
        }).ToList();
    }

    public List<MultiYearTrialBalanceRow> GetMultiYearTrialBalance(IEnumerable<int> fiscalYearIds)
    {
        var ids = fiscalYearIds.Distinct().ToList();
        using var db = new NovinDbContext(_dbPath);
        var docSvc = new AccountingDocumentService(_dbPath);
        var fyTitles = db.FiscalYears.Where(f => ids.Contains(f.Id))
            .OrderByDescending(f => f.StartDate)
            .ToList();

        var result = new List<MultiYearTrialBalanceRow>();
        foreach (var fy in fyTitles)
        {
            foreach (var r in docSvc.GetTrialBalance(fy.Id))
            {
                result.Add(new MultiYearTrialBalanceRow(
                    r.AccountCode, r.AccountName, fy.Title,
                    r.TotalDebit, r.TotalCredit, r.BalanceDebit, r.BalanceCredit));
            }
        }
        return result;
    }

    public List<MultiYearPnlComparisonRow> GetMultiYearProfitLoss(IEnumerable<int> fiscalYearIds)
    {
        var ids = fiscalYearIds.Distinct().ToList();
        var reportSvc = new ReportService(_dbPath);
        var mapByLabel = new Dictionary<string, Dictionary<int, decimal>>();
        var labelOrder = new List<string>();

        foreach (var fyId in ids)
        {
            foreach (var row in reportSvc.GetProfitAndLoss(fyId))
            {
                if (!mapByLabel.TryGetValue(row.Label, out var perYear))
                {
                    perYear = new Dictionary<int, decimal>();
                    mapByLabel[row.Label] = perYear;
                    labelOrder.Add(row.Label);
                }
                perYear[fyId] = row.Amount;
            }
        }

        return labelOrder.Select(lbl => new MultiYearPnlComparisonRow(lbl, mapByLabel[lbl])).ToList();
    }

    // =========================================================================
    //  Internal Helpers
    // =========================================================================

    private static void CloneMissingAccounts(NovinDbContext db, int sourceFyId, int targetFyId)
    {
        var sourceAccounts = db.Accounts
            .Where(a => a.FiscalYearId == sourceFyId)
            .OrderBy(a => a.Code.Length)
            .ThenBy(a => a.Code)
            .ToList();

        var targetByCode = db.Accounts
            .Where(a => a.FiscalYearId == targetFyId)
            .ToDictionary(a => a.Code, a => a);

        var sourceById = sourceAccounts.ToDictionary(a => a.Id);

        foreach (var sAcc in sourceAccounts)
        {
            if (targetByCode.ContainsKey(sAcc.Code)) continue;

            int? targetParentId = null;
            if (sAcc.ParentId.HasValue && sourceById.TryGetValue(sAcc.ParentId.Value, out var sParent) &&
                targetByCode.TryGetValue(sParent.Code, out var tParent))
            {
                targetParentId = tParent.Id;
            }

            var clone = new Account
            {
                Code = sAcc.Code,
                Name = sAcc.Name,
                Type = sAcc.Type,
                IsGroup = sAcc.IsGroup,
                IsActive = sAcc.IsActive,
                ParentId = targetParentId,
                FiscalYearId = targetFyId,
                OpeningDebit = 0m,
                OpeningCredit = 0m,
            };
            db.Accounts.Add(clone);
            db.SaveChanges();
            targetByCode[clone.Code] = clone;
        }
    }

    private static string ClassifyBalanceSheetAccount(Account acc)
    {
        if (acc.Code is "1111" or "1112" || acc.Code.StartsWith("111")) return "نقد و بانک";
        if (acc.Code == "1210") return "حساب‌های دریافتنی";
        if (acc.Code is "1211" or "1212" or "1213") return "اسناد و چک‌های دریافتنی";
        if (acc.Code.StartsWith("13")) return "موجودی کالا";
        if (acc.Code == "1490") return "استهلاک انباشته";
        if (acc.Code.StartsWith("14")) return "دارایی‌های ثابت";
        if (acc.Code == "2111") return "حساب‌های پرداختنی";
        if (acc.Code == "2113") return "چک‌های پرداختنی";
        if (acc.Code == "2114") return "مالیات پرداختنی";
        if (acc.Type == AccountType.Equity) return "حقوق صاحبان سهام";
        if (acc.Type == AccountType.Liability) return "سایر بدهی‌ها";
        return "سایر دارایی‌ها";
    }

    private static string PaymentTypeLabel(ReceiptPaymentType t) => t switch
    {
        ReceiptPaymentType.Cash => "نقدی",
        ReceiptPaymentType.BankTransfer => "کارت/حواله بانکی",
        ReceiptPaymentType.Check => "چک",
        ReceiptPaymentType.Pos => "کارت‌خوان (POS)",
        _ => t.ToString(),
    };

    private static void WriteAudit(NovinDbContext db, string? username, string action, string details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            Username = NormalizeUser(username),
            Action = action,
            Details = details,
        });
    }

    private static string NormalizeUser(string? username) =>
        string.IsNullOrWhiteSpace(username) ? "system" : username.Trim();

    private static string? TryResolvePartyDisplayName(Party? party)
    {
        if (party is null) return null;
        if (!string.IsNullOrWhiteSpace(party.DisplayName))
            return party.DisplayName.Trim();

        var computed = PartyService.ComputeDisplayName(party.Type, party.FirstName, party.LastName, party.CompanyName);
        return string.IsNullOrWhiteSpace(computed) ? null : computed;
    }

    private static string ResolvePartyDisplayName(Party party)
    {
        var resolved = TryResolvePartyDisplayName(party);
        if (!string.IsNullOrWhiteSpace(resolved)) return resolved;
        return !string.IsNullOrWhiteSpace(party.Code) ? party.Code.Trim() : $"طرف‌حساب #{party.Id}";
    }

    private static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return $"{y:0000}/{m:00}/{d:00}";
    }
}
