using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

#region Module 4: حساب صندوق‌دار (Cashier Account)

public sealed record CashierProfileUpsertRequest(
    int? Id,
    string? Code,
    string DisplayName,
    int? PartyId,
    string? Username,
    int TreasuryAccountId,
    bool IsActive,
    string? Notes);

public sealed record CashierSummaryRow(
    CashierProfile Profile,
    string CashBoxName,
    bool IsCentralCashBox,
    string PartyName,
    decimal OpeningBalance,
    decimal PeriodReceipts,
    decimal PeriodPayments,
    decimal CurrentBalance,
    decimal DeliverableBalance,
    string StatusLabel);

public sealed record CashierTurnoverRow(
    DateTime Date,
    int DocumentNumber,
    string KindLabel,
    string Description,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance);

public sealed record CashierReportResult(
    CashierSummaryRow Summary,
    DateTime FromDate,
    DateTime ToDate,
    List<CashierTurnoverRow> Turnover);

public class CashierService
{
    private readonly string _dbPath;
    public CashierService(string dbPath) => _dbPath = dbPath;

    public static void EnsureCentralCashBoxDefault(NovinDbContext db)
    {
        if (db.TreasuryAccounts.Any(t => t.Type == TreasuryAccountType.Cash && t.IsCentralCashBox))
            return;
        var firstCash = db.TreasuryAccounts
            .Where(t => t.Type == TreasuryAccountType.Cash && t.IsActive)
            .OrderBy(t => t.Id)
            .FirstOrDefault();
        if (firstCash is not null)
        {
            firstCash.IsCentralCashBox = true;
            db.SaveChanges();
        }
    }

    public static bool IsAdminUser(NovinDbContext db, string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) return true;
        var u = db.Users.FirstOrDefault(x => x.Username == username);
        return u is null || u.IsAdmin;
    }

    public static bool CanUserAccessCashier(NovinDbContext db, string? username, CashierProfile profile)
    {
        if (IsAdminUser(db, username)) return true;
        if (string.IsNullOrWhiteSpace(profile.Username)) return false;
        return string.Equals(profile.Username.Trim(), username?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public void SetCentralCashBox(int treasuryAccountId, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username, requireAdmin: true);
        var acc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == treasuryAccountId)
            ?? throw new InvalidOperationException("صندوق انتخاب‌شده یافت نشد.");
        if (acc.Type != TreasuryAccountType.Cash)
            throw new InvalidOperationException("تنها حساب از نوع «صندوق» می‌تواند به‌عنوان صندوق مرکزی انتخاب شود.");
        foreach (var c in db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Cash))
            c.IsCentralCashBox = c.Id == treasuryAccountId;
        BankHelper.LogAudit(db, username, "Cashier.SetCentralCashBox", $"تنظیم صندوق مرکزی: {acc.Name}");
        db.SaveChanges();
    }

    public TreasuryAccount? GetCentralCashBox()
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureCentralCashBoxDefault(db);
        return db.TreasuryAccounts.Include(t => t.LedgerAccount)
            .FirstOrDefault(t => t.Type == TreasuryAccountType.Cash && t.IsCentralCashBox);
    }

    public List<CashierSummaryRow> GetCashiers(
        int fiscalYearId,
        string? currentUsername = null,
        bool includeInactive = true,
        DateTime? fromDate = null,
        DateTime? toDate = null)
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureCentralCashBoxDefault(db);
        var isAdmin = IsAdminUser(db, currentUsername);

        var q = db.CashierProfiles
            .Include(c => c.TreasuryAccount).ThenInclude(t => t.LedgerAccount)
            .Include(c => c.Party)
            .AsQueryable();
        if (!includeInactive) q = q.Where(c => c.IsActive);
        if (!isAdmin && !string.IsNullOrWhiteSpace(currentUsername))
            q = q.Where(c => c.Username != null && c.Username.ToLower() == currentUsername.Trim().ToLower());

        var list = q.OrderBy(c => c.Code).ThenBy(c => c.DisplayName).ToList();
        var result = new List<CashierSummaryRow>(list.Count);

        foreach (var cp in list)
        {
            var (opening, inAmt, outAmt, curBal) = ComputeBalanceAndTurnover(db, fiscalYearId, cp.TreasuryAccountId, fromDate, toDate);
            var deliverable = Math.Max(0m, curBal);
            result.Add(new CashierSummaryRow(
                cp,
                cp.TreasuryAccount?.Name ?? "—",
                cp.TreasuryAccount?.IsCentralCashBox ?? false,
                cp.Party?.DisplayName ?? "—",
                opening,
                inAmt,
                outAmt,
                curBal,
                deliverable,
                cp.IsActive ? "فعال" : "غیرفعال"));
        }

        return result;
    }

    public CashierProfile UpsertCashier(CashierProfileUpsertRequest req, string currentUsername = "system")
    {
        var name = (req.DisplayName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("نام صندوق‌دار الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, currentUsername, requireAdmin: true);

        var cashBox = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.TreasuryAccountId)
            ?? throw new InvalidOperationException("صندوق انتخاب‌شده یافت نشد.");
        if (cashBox.Type != TreasuryAccountType.Cash)
            throw new InvalidOperationException($"حساب «{cashBox.Name}» از نوع صندوق نیست.");

        var dupBox = db.CashierProfiles.Any(c =>
            c.TreasuryAccountId == req.TreasuryAccountId && (!req.Id.HasValue || c.Id != req.Id.Value));
        if (dupBox)
            throw new InvalidOperationException($"صندوق «{cashBox.Name}» قبلاً به صندوق‌دار دیگری اختصاص داده شده است.");

        if (req.PartyId.HasValue)
        {
            var party = db.Parties.FirstOrDefault(p => p.Id == req.PartyId.Value)
                ?? throw new InvalidOperationException("طرف حساب متصل یافت نشد.");
            if (!party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
        }

        var code = string.IsNullOrWhiteSpace(req.Code)
            ? $"CSH-{(db.CashierProfiles.Max(c => (int?)c.Id) ?? 0) + 1:00}"
            : BankHelper.NormalizeDigits(req.Code).Trim();

        if (db.CashierProfiles.Any(c => c.Code.ToLower() == code.ToLower() && (!req.Id.HasValue || c.Id != req.Id.Value)))
            throw new InvalidOperationException($"کد صندوق‌دار «{code}» تکراری است.");

        CashierProfile profile;
        if (req.Id.HasValue)
        {
            profile = db.CashierProfiles.FirstOrDefault(c => c.Id == req.Id.Value)
                ?? throw new InvalidOperationException("صندوق‌دار یافت نشد.");
            profile.Code = code;
            profile.DisplayName = name;
            profile.PartyId = req.PartyId;
            profile.Username = string.IsNullOrWhiteSpace(req.Username) ? null : req.Username.Trim();
            profile.TreasuryAccountId = req.TreasuryAccountId;
            profile.IsActive = req.IsActive;
            profile.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        }
        else
        {
            profile = new CashierProfile
            {
                Code = code,
                DisplayName = name,
                PartyId = req.PartyId,
                Username = string.IsNullOrWhiteSpace(req.Username) ? null : req.Username.Trim(),
                TreasuryAccountId = req.TreasuryAccountId,
                IsActive = req.IsActive,
                Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
                CreatedAt = DateTime.UtcNow,
            };
            db.CashierProfiles.Add(profile);
        }

        BankHelper.LogAudit(db, currentUsername, req.Id.HasValue ? "Cashier.Update" : "Cashier.Create",
            $"ذخیره صندوق‌دار «{name}» متصل به صندوق «{cashBox.Name}»");
        db.SaveChanges();
        return profile;
    }

    public TransferOperationResult TransferBetweenCashBoxes(
        int fiscalYearId,
        DateTime date,
        int sourceTreasuryAccountId,
        int destinationTreasuryAccountId,
        decimal amount,
        string? description,
        int? cashierPartyId = null,
        string username = "system",
        bool allowNegativeCash = false)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var isAdmin = IsAdminUser(db, username);
        if (!isAdmin)
        {
            var srcProfile = db.CashierProfiles.FirstOrDefault(c => c.TreasuryAccountId == sourceTreasuryAccountId);
            if (srcProfile is null || !CanUserAccessCashier(db, username, srcProfile))
                throw new InvalidOperationException("شما مجاز به ثبت انتقال از این صندوق نیستید.");
        }

        var res = PaymentVoucherService.ExecuteTransferCore(db, new TransferOperationRequest(
            FiscalYearId: fiscalYearId,
            Date: date,
            OperationCode: PaymentOperationCodes.TransferCashierCharge,
            SourceTreasuryAccountId: sourceTreasuryAccountId,
            DestinationTreasuryAccountId: destinationTreasuryAccountId,
            Amount: amount,
            BankFeeAmount: 0m,
            CashierPartyId: cashierPartyId,
            ReferenceNumber: null,
            Description: string.IsNullOrWhiteSpace(description) ? "انتقال وجه بین صندوق‌ها" : description.Trim(),
            AttachmentPath: null,
            CreatedBy: username,
            IdempotencyKey: null,
            AllowNegativeCash: allowNegativeCash));

        tx.Commit();
        return res;
    }

    public CashierReportResult GetReport(int fiscalYearId, int cashierProfileId, DateTime fromDate, DateTime toDate, string? currentUsername = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var cp = db.CashierProfiles
            .Include(c => c.TreasuryAccount).ThenInclude(t => t.LedgerAccount)
            .Include(c => c.Party)
            .FirstOrDefault(c => c.Id == cashierProfileId)
            ?? throw new InvalidOperationException("صندوق‌دار یافت نشد.");

        if (!CanUserAccessCashier(db, currentUsername, cp))
            throw new InvalidOperationException("شما دسترسی مشاهده گزارش این صندوق‌دار را ندارید.");

        var (opening, inAmt, outAmt, curBal) = ComputeBalanceAndTurnover(db, fiscalYearId, cp.TreasuryAccountId, fromDate, toDate);
        var priorOpening = opening + db.DocumentLines
            .Where(l => l.AccountId == cp.TreasuryAccount.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed)
                        && l.Document.Date < fromDate.Date)
            .Select(l => l.Debit - l.Credit)
            .ToList()
            .Sum();

        var docLines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.AccountId == cp.TreasuryAccount.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed)
                        && l.Document.Date >= fromDate.Date
                        && l.Document.Date <= toDate.Date.AddDays(1).AddTicks(-1))
            .OrderBy(l => l.Document!.Date).ThenBy(l => l.Document!.DocumentNumber).ThenBy(l => l.Id)
            .ToList();

        var running = priorOpening;
        var turnover = new List<CashierTurnoverRow>(docLines.Count);
        foreach (var l in docLines)
        {
            running += l.Debit - l.Credit;
            var kind = l.Debit > 0m ? "دریافت / ورودی" : "پرداخت / خروجی";
            turnover.Add(new CashierTurnoverRow(
                l.Document!.Date,
                l.Document.DocumentNumber,
                kind,
                l.Description ?? l.Document.Description ?? "",
                l.Debit,
                l.Credit,
                running));
        }

        var summary = new CashierSummaryRow(
            cp, cp.TreasuryAccount?.Name ?? "—", cp.TreasuryAccount?.IsCentralCashBox ?? false,
            cp.Party?.DisplayName ?? "—", priorOpening, inAmt, outAmt, curBal, Math.Max(0m, curBal),
            cp.IsActive ? "فعال" : "غیرفعال");

        return new CashierReportResult(summary, fromDate.Date, toDate.Date, turnover);
    }

    internal static (decimal Opening, decimal PeriodIn, decimal PeriodOut, decimal CurrentBalance) ComputeBalanceAndTurnover(
        NovinDbContext db, int fiscalYearId, int treasuryAccountId, DateTime? fromDate, DateTime? toDate)
    {
        var acc = db.TreasuryAccounts.Include(t => t.LedgerAccount).FirstOrDefault(t => t.Id == treasuryAccountId);
        if (acc is null) return (0m, 0m, 0m, 0m);

        var opening = acc.LedgerAccount.OpeningDebit - acc.LedgerAccount.OpeningCredit;
        var allLines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.AccountId == acc.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Document!.Date, l.Debit, l.Credit })
            .ToList();

        var periodLines = allLines.AsEnumerable();
        if (fromDate.HasValue) periodLines = periodLines.Where(x => x.Date >= fromDate.Value.Date);
        if (toDate.HasValue) periodLines = periodLines.Where(x => x.Date <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        var pList = periodLines.ToList();

        var inAmt = pList.Sum(x => x.Debit);
        var outAmt = pList.Sum(x => x.Credit);
        var curBal = opening + allLines.Sum(x => x.Debit - x.Credit);
        return (opening, inAmt, outAmt, curBal);
    }
}

#endregion

#region Module 5: بستن حساب صندوق‌دار (Cashier Period Close)

public sealed record CashierClosePreview(
    int CashierProfileId,
    string CashierName,
    string CashBoxName,
    DateTime PeriodFrom,
    DateTime PeriodTo,
    decimal OpeningCash,
    decimal PeriodReceipts,
    decimal PeriodPayments,
    decimal ExpectedCash,
    bool HasOverlapWarning,
    string? OverlapMessage);

public sealed record CashierCloseRequest(
    int FiscalYearId,
    int CashierProfileId,
    DateTime PeriodFrom,
    DateTime PeriodTo,
    DateTime CloseDate,
    decimal CountedCash,
    decimal HandoverAmount,
    int? CentralCashAccountId,
    string? DifferenceReason,
    string CreatedBy = "system");

public sealed record CashierCloseListRow(
    CashierCloseRecord Entity,
    string CashierName,
    string CashBoxName,
    string CentralCashBoxName,
    string DifferenceStatusLabel,
    int? DifferenceDocNumber,
    string StatusLabel);

public class CashierCloseService
{
    private readonly string _dbPath;
    public CashierCloseService(string dbPath) => _dbPath = dbPath;

    public CashierClosePreview ComputePreview(int fiscalYearId, int cashierProfileId, DateTime periodFrom, DateTime periodTo, string? currentUsername = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var cp = db.CashierProfiles
            .Include(c => c.TreasuryAccount).ThenInclude(t => t.LedgerAccount)
            .FirstOrDefault(c => c.Id == cashierProfileId)
            ?? throw new InvalidOperationException("صندوق‌دار یافت نشد.");

        if (!CashierService.CanUserAccessCashier(db, currentUsername, cp))
            throw new InvalidOperationException("شما مجاز به مشاهده یا بستن حساب این صندوق‌دار نیستید.");

        var from = periodFrom.Date;
        var to = periodTo.Date;
        var openingBase = cp.TreasuryAccount.LedgerAccount.OpeningDebit - cp.TreasuryAccount.LedgerAccount.OpeningCredit;
        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.AccountId == cp.TreasuryAccount.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Document!.Date, l.Debit, l.Credit })
            .ToList();

        var priorNet = lines.Where(x => x.Date < from).Sum(x => x.Debit - x.Credit);
        var openingCash = openingBase + priorNet;
        var periodIn = lines.Where(x => x.Date >= from && x.Date <= to.AddDays(1).AddTicks(-1)).Sum(x => x.Debit);
        var periodOut = lines.Where(x => x.Date >= from && x.Date <= to.AddDays(1).AddTicks(-1)).Sum(x => x.Credit);
        var expected = openingCash + periodIn - periodOut;

        var overlap = db.CashierCloseRecords.FirstOrDefault(r =>
            r.CashierProfileId == cashierProfileId
            && !r.IsCancelled
            && r.FiscalYearId == fiscalYearId
            && r.PeriodFrom <= to
            && r.PeriodTo >= from);

        return new CashierClosePreview(
            cp.Id,
            cp.DisplayName,
            cp.TreasuryAccount.Name,
            from,
            to,
            openingCash,
            periodIn,
            periodOut,
            expected,
            overlap is not null,
            overlap is not null
                ? $"بازه انتخاب‌شده با سند بستن حساب #{overlap.CloseNumber} ({BankHelper.FormatJalali(overlap.PeriodFrom)} تا {BankHelper.FormatJalali(overlap.PeriodTo)}) هم‌پوشانی دارد."
                : null);
    }

    public List<CashierCloseListRow> GetHistory(int fiscalYearId, int? cashierProfileId = null, bool includeCancelled = true, string? currentUsername = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var isAdmin = CashierService.IsAdminUser(db, currentUsername);

        var q = db.CashierCloseRecords
            .Include(r => r.CashierProfile)
            .Include(r => r.TreasuryAccount)
            .Include(r => r.CentralCashAccount)
            .Where(r => r.FiscalYearId == fiscalYearId);

        if (cashierProfileId.HasValue) q = q.Where(r => r.CashierProfileId == cashierProfileId.Value);
        if (!includeCancelled) q = q.Where(r => !r.IsCancelled);
        if (!isAdmin && !string.IsNullOrWhiteSpace(currentUsername))
            q = q.Where(r => r.CashierProfile.Username != null && r.CashierProfile.Username.ToLower() == currentUsername.Trim().ToLower());

        var items = q.OrderByDescending(r => r.CloseDate).ThenByDescending(r => r.CloseNumber).ToList();
        var docMap = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "CashierClose")
            .ToDictionary(d => d.Id, d => d.DocumentNumber);

        return items.Select(r =>
        {
            var diffLabel = Math.Abs(r.DifferenceAmount) < 0.01m
                ? "مطابق"
                : (r.DifferenceAmount > 0m ? $"اضافه: {PersianNumberHelper.FormatMoney(r.DifferenceAmount)}" : $"کسری: {PersianNumberHelper.FormatMoney(Math.Abs(r.DifferenceAmount))}");
            int? docNo = r.DifferenceDocumentId.HasValue && docMap.TryGetValue(r.DifferenceDocumentId.Value, out var dn) ? dn : null;
            return new CashierCloseListRow(
                r,
                r.CashierProfile?.DisplayName ?? "—",
                r.TreasuryAccount?.Name ?? "—",
                r.CentralCashAccount?.Name ?? "—",
                diffLabel,
                docNo,
                r.IsCancelled ? "ابطال‌شده" : "ثبت‌شده");
        }).ToList();
    }

    public CashierCloseRecord ClosePeriod(CashierCloseRequest req)
    {
        if (req.PeriodTo.Date < req.PeriodFrom.Date)
            throw new InvalidOperationException("تاریخ پایان بازه نمی‌تواند قبل از تاریخ شروع باشد.");
        if (req.CountedCash < 0m)
            throw new InvalidOperationException("مبلغ شمارش‌شده نمی‌تواند منفی باشد.");
        if (req.HandoverAmount < 0m)
            throw new InvalidOperationException("مبلغ تحویل به صندوق مرکزی نمی‌تواند منفی باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        var cp = db.CashierProfiles
            .Include(c => c.TreasuryAccount).ThenInclude(t => t.LedgerAccount)
            .FirstOrDefault(c => c.Id == req.CashierProfileId)
            ?? throw new InvalidOperationException("صندوق‌دار یافت نشد.");

        if (!CashierService.CanUserAccessCashier(db, req.CreatedBy, cp))
            throw new InvalidOperationException("شما مجاز به بستن حساب این صندوق‌دار نیستید.");

        var from = req.PeriodFrom.Date;
        var to = req.PeriodTo.Date;

        // Block duplicate / overlapping non-cancelled period close
        var existingOverlap = db.CashierCloseRecords.FirstOrDefault(r =>
            r.CashierProfileId == req.CashierProfileId
            && !r.IsCancelled
            && r.FiscalYearId == req.FiscalYearId
            && r.PeriodFrom <= to
            && r.PeriodTo >= from);
        if (existingOverlap is not null)
            throw new InvalidOperationException($"بستن حساب این صندوق‌دار برای این بازه با سند #{existingOverlap.CloseNumber} هم‌پوشانی دارد و مجاز نیست.");

        var openingBase = cp.TreasuryAccount.LedgerAccount.OpeningDebit - cp.TreasuryAccount.LedgerAccount.OpeningCredit;
        var expected = openingBase + db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.AccountId == cp.TreasuryAccount.LedgerAccountId
                        && l.Document!.FiscalYearId == req.FiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed)
                        && l.Document.Date <= to.AddDays(1).AddTicks(-1))
            .Select(l => l.Debit - l.Credit)
            .ToList()
            .Sum();

        var diff = req.CountedCash - expected;
        if (Math.Abs(diff) >= 0.01m && string.IsNullOrWhiteSpace(req.DifferenceReason))
            throw new InvalidOperationException("در صورت وجود کسری یا اضافه صندوق، ثبت علت مغایرت الزامی است.");

        TreasuryAccount? centralBox = null;
        if (req.HandoverAmount > 0m)
        {
            if (req.HandoverAmount > req.CountedCash + 0.01m)
                throw new InvalidOperationException("مبلغ تحویل به صندوق مرکزی نمی‌تواند بیشتر از موجودی شمارش‌شده باشد.");
            centralBox = req.CentralCashAccountId.HasValue
                ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.CentralCashAccountId.Value)
                : db.TreasuryAccounts.FirstOrDefault(t => t.Type == TreasuryAccountType.Cash && t.IsCentralCashBox && t.IsActive);
            if (centralBox is null)
                throw new InvalidOperationException("صندوق مرکزی برای تحویل وجه یافت نشد.");
            if (centralBox.Id == cp.TreasuryAccountId)
                throw new InvalidOperationException("صندوق مبدأ و صندوق مرکزی تحویل نمی‌توانند یکسان باشند.");
            BankHelper.EnsureAccountActive(centralBox);
        }

        var nextNo = (db.CashierCloseRecords.Max(r => (int?)r.CloseNumber) ?? 0) + 1;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();

        var record = new CashierCloseRecord
        {
            CloseNumber = nextNo,
            CashierProfileId = cp.Id,
            TreasuryAccountId = cp.TreasuryAccountId,
            PeriodFrom = from,
            PeriodTo = to,
            CloseDate = req.CloseDate,
            ExpectedCash = expected,
            CountedCash = req.CountedCash,
            DifferenceAmount = diff,
            HandoverAmount = req.HandoverAmount,
            CentralCashAccountId = centralBox?.Id,
            DifferenceReason = string.IsNullOrWhiteSpace(req.DifferenceReason) ? null : req.DifferenceReason.Trim(),
            FiscalYearId = req.FiscalYearId,
            CreatedBy = user,
            CreatedAt = DateTime.UtcNow,
        };
        db.CashierCloseRecords.Add(record);
        db.SaveChanges();

        // Post balanced shortage (5220) / overage (4220) accounting document
        if (Math.Abs(diff) >= 0.01m)
        {
            var reasonText = record.DifferenceReason ?? "";
            List<AccountingEngine.JournalLine> journal;
            if (diff < 0m)
            {
                var shortageAmt = Math.Abs(diff);
                var shortageAcc = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5220");
                journal = new List<AccountingEngine.JournalLine>
                {
                    new(shortageAcc.Id, shortageAmt, 0m, $"کسری صندوق «{cp.DisplayName}» (سند بستن #{nextNo}): {reasonText}", PartyId: cp.PartyId),
                    new(cp.TreasuryAccount.LedgerAccountId, 0m, shortageAmt, $"تعدیل کسری صندوق «{cp.TreasuryAccount.Name}»", PartyId: cp.PartyId),
                };
            }
            else
            {
                var overageAcc = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4220");
                journal = new List<AccountingEngine.JournalLine>
                {
                    new(cp.TreasuryAccount.LedgerAccountId, diff, 0m, $"تعدیل اضافه صندوق «{cp.TreasuryAccount.Name}»", PartyId: cp.PartyId),
                    new(overageAcc.Id, 0m, diff, $"اضافه صندوق «{cp.DisplayName}» (سند بستن #{nextNo}): {reasonText}", PartyId: cp.PartyId),
                };
            }

            PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
            var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
            var doc = new AccountingEngine().CreateDocument(
                docNo, req.CloseDate,
                $"سند مغایرت بستن صندوق #{nextNo} - {cp.DisplayName}",
                req.FiscalYearId, journal, isAutomatic: true, "CashierClose", record.Id);
            db.Documents.Add(doc);
            db.SaveChanges();
            record.DifferenceDocumentId = doc.Id;
        }

        // Optional atomic handover to central cash box
        if (req.HandoverAmount > 0m && centralBox is not null)
        {
            var transferRes = PaymentVoucherService.ExecuteTransferCore(db, new TransferOperationRequest(
                FiscalYearId: req.FiscalYearId,
                Date: req.CloseDate,
                OperationCode: PaymentOperationCodes.TransferCashierCharge,
                SourceTreasuryAccountId: cp.TreasuryAccountId,
                DestinationTreasuryAccountId: centralBox.Id,
                Amount: req.HandoverAmount,
                BankFeeAmount: 0m,
                CashierPartyId: cp.PartyId,
                ReferenceNumber: $"CLOSE-{nextNo}",
                Description: $"تحویل وجه صندوق «{cp.DisplayName}» هنگام بستن حساب #{nextNo}",
                AttachmentPath: null,
                CreatedBy: user,
                IdempotencyKey: null,
                AllowNegativeCash: false));
            record.HandoverTransferGroupId = transferRes.TransferGroupId;
        }

        BankHelper.LogAudit(db, user, "CashierClose.Create",
            $"بستن حساب صندوق‌دار «{cp.DisplayName}» (#{nextNo}) — مورد انتظار: {PersianNumberHelper.FormatMoney(expected)}، شمارش‌شده: {PersianNumberHelper.FormatMoney(req.CountedCash)}، اختلاف: {PersianNumberHelper.FormatMoney(diff)}");
        db.SaveChanges();
        tx.Commit();
        return record;
    }

    public void CancelClose(int closeId, string reason, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var record = db.CashierCloseRecords.FirstOrDefault(r => r.Id == closeId)
            ?? throw new InvalidOperationException("سند بستن حساب یافت نشد.");
        if (record.IsCancelled)
            throw new InvalidOperationException("این سند قبلاً ابطال شده است.");
        PostingGuards.EnsureFiscalYearOpen(db, record.FiscalYearId);

        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال سند بستن حساب صندوق‌دار" : reason.Trim();
        if (record.DifferenceDocumentId.HasValue)
        {
            var origDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == record.DifferenceDocumentId.Value);
            if (origDoc is not null && origDoc.Status == DocumentStatus.Posted)
            {
                var revLines = origDoc.Lines
                    .Select(l => new AccountingEngine.JournalLine(
                        l.AccountId, l.Credit, l.Debit, $"برگشت: {l.Description}",
                        l.CustomerId, l.SupplierId, l.PartyId))
                    .ToList();
                var revNo = PostingGuards.NextDocNumber(db, record.FiscalYearId);
                var revDoc = new AccountingEngine().CreateDocument(
                    revNo, DateTime.Today, $"سند برگشتی بستن صندوق #{record.CloseNumber} - {cleanReason}",
                    record.FiscalYearId, revLines, isAutomatic: true, "CashierCloseReversal", record.Id);
                db.Documents.Add(revDoc);
                origDoc.Status = DocumentStatus.Reversed;
            }
        }

        if (!string.IsNullOrWhiteSpace(record.HandoverTransferGroupId))
        {
            var groupId = record.HandoverTransferGroupId;
            var pay = db.Payments.FirstOrDefault(p => p.TransferGroupId == groupId && !p.IsCancelled);
            var rec = db.Receipts.FirstOrDefault(r => r.TransferGroupId == groupId && !r.IsCancelled);
            if (pay?.AccountingDocumentId is int pDocId)
            {
                var pDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == pDocId);
                if (pDoc is not null && pDoc.Status == DocumentStatus.Posted)
                {
                    var revLines = pDoc.Lines.Select(l => new AccountingEngine.JournalLine(l.AccountId, l.Credit, l.Debit, $"برگشت تحویل: {l.Description}", l.CustomerId, l.SupplierId, l.PartyId)).ToList();
                    var revDoc = new AccountingEngine().CreateDocument(PostingGuards.NextDocNumber(db, record.FiscalYearId), DateTime.Today,
                        $"برگشت انتقال تحویل صندوق #{record.CloseNumber}", record.FiscalYearId, revLines, true, "CashierCloseHandoverReversal", record.Id);
                    db.Documents.Add(revDoc);
                    pDoc.Status = DocumentStatus.Reversed;
                }
            }
            if (pay is not null) { pay.IsCancelled = true; pay.CancelledAt = DateTime.UtcNow; pay.CancelReason = cleanReason; }
            if (rec is not null) { rec.IsCancelled = true; rec.CancelledAt = DateTime.UtcNow; rec.CancelReason = cleanReason; }
        }

        record.IsCancelled = true;
        record.CancelledAt = DateTime.UtcNow;
        record.CancelReason = cleanReason;
        BankHelper.LogAudit(db, username, "CashierClose.Cancel", $"ابطال سند بستن صندوق #{record.CloseNumber}: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
    }
}

#endregion
