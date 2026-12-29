using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

#region Modules 6 & 7: عملیات چک و چک‌های استقرار (extending existing Check / CheckStatusHistory / CheckService)

public sealed record CheckOperationListRow(
    Check Check,
    string TypeLabel,
    string KindLabel,
    string StatusLabel,
    string PartyName,
    string AccountName,
    bool IsDueSoon,
    int HistoryCount);

public sealed record OpeningCheckRequest(
    int FiscalYearId,
    CheckType Type,
    CheckKind CheckKind,
    CheckStatus InitialStatus,
    int PartyId,
    string CheckNumber,
    string? BankName,
    string? BranchName,
    string? AccountNumber,
    string? SayadId,
    string? AccountHolderName,
    decimal Amount,
    DateTime IssueDate,
    DateTime DueDate,
    int? TreasuryAccountId,
    string? Description,
    string CreatedBy = "system");

public class CheckOperationsService
{
    private readonly string _dbPath;
    private readonly CheckService _checkService;

    public CheckOperationsService(string dbPath)
    {
        _dbPath = dbPath;
        _checkService = new CheckService(dbPath);
    }

    public static string CheckTypeLabel(CheckType t) => t switch
    {
        CheckType.Received => "دریافتی",
        CheckType.Payable => "پرداختنی",
        _ => "—",
    };

    public static string CheckKindLabel(CheckKind k) => k switch
    {
        CheckKind.Normal => "عادی",
        CheckKind.Guarantee => "ضمانتی",
        _ => "—",
    };

    public List<CheckOperationListRow> GetFilteredChecks(
        int fiscalYearId,
        CheckType? type = null,
        CheckStatus? status = null,
        string? bankName = null,
        int? partyId = null,
        string? checkNumber = null,
        DateTime? dueFrom = null,
        DateTime? dueTo = null,
        bool onlyDueSoon = false,
        bool onlyOpening = false,
        int dueSoonDays = 7)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Checks
            .Include(c => c.Customer)
            .Include(c => c.Supplier)
            .Include(c => c.Party)
            .Include(c => c.TreasuryAccount)
            .Include(c => c.StatusHistory)
            .Where(c => c.FiscalYearId == fiscalYearId);

        if (type.HasValue) q = q.Where(c => c.Type == type.Value);
        if (status.HasValue) q = q.Where(c => c.Status == status.Value);
        if (onlyOpening) q = q.Where(c => c.IsOpeningCheck);
        if (dueFrom.HasValue) q = q.Where(c => c.DueDate >= dueFrom.Value.Date);
        if (dueTo.HasValue) q = q.Where(c => c.DueDate <= dueTo.Value.Date.AddDays(1).AddTicks(-1));
        if (onlyDueSoon)
        {
            var cutoff = DateTime.Today.AddDays(dueSoonDays);
            q = q.Where(c => c.DueDate <= cutoff && (c.Status == CheckStatus.InHand || c.Status == CheckStatus.Deposited));
        }

        if (partyId.HasValue)
        {
            var custId = db.Customers.Where(c => c.PartyId == partyId.Value).Select(c => (int?)c.Id).FirstOrDefault();
            var supId = db.Suppliers.Where(s => s.PartyId == partyId.Value).Select(s => (int?)s.Id).FirstOrDefault();
            q = q.Where(c => c.PartyId == partyId.Value
                             || (custId != null && c.CustomerId == custId)
                             || (supId != null && c.SupplierId == supId));
        }

        var items = q.OrderBy(c => c.DueDate).ThenByDescending(c => c.Id).ToList();
        var bankTerm = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim();
        var numTerm = string.IsNullOrWhiteSpace(checkNumber) ? null : BankHelper.NormalizeDigits(checkNumber).Trim();
        var soonCutoff = DateTime.Today.AddDays(dueSoonDays);

        var rows = new List<CheckOperationListRow>(items.Count);
        foreach (var c in items)
        {
            if (bankTerm is not null && !(c.BankName ?? "").Contains(bankTerm, StringComparison.OrdinalIgnoreCase))
                continue;
            if (numTerm is not null
                && !BankHelper.NormalizeDigits(c.CheckNumber).Contains(numTerm, StringComparison.OrdinalIgnoreCase)
                && !BankHelper.NormalizeDigits(c.SayadId).Contains(numTerm, StringComparison.OrdinalIgnoreCase))
                continue;

            var partyName = c.Party?.DisplayName ?? c.Customer?.Name ?? c.Supplier?.Name ?? "—";
            var isDueSoon = c.DueDate <= soonCutoff && (c.Status == CheckStatus.InHand || c.Status == CheckStatus.Deposited);
            rows.Add(new CheckOperationListRow(
                c,
                CheckTypeLabel(c.Type),
                CheckKindLabel(c.CheckKind),
                BankHelper.CheckStatusLabel(c.Status),
                partyName,
                c.TreasuryAccount?.Name ?? "—",
                isDueSoon,
                c.StatusHistory.Count));
        }
        return rows;
    }

    public List<CheckStatusHistory> GetHistory(int checkId) => _checkService.GetStatusHistory(checkId);

    public void Deposit(int checkId, int treasuryAccountId, string? username = null) =>
        _checkService.Deposit(checkId, treasuryAccountId, username);

    public void Clear(int checkId, int? treasuryAccountId = null, string? username = null) =>
        _checkService.MarkCleared(checkId, treasuryAccountId, username);

    public void CashCollect(int checkId, int treasuryAccountId, string? description = null, string? username = null) =>
        _checkService.CashCollect(checkId, treasuryAccountId, description, username);

    public void Bounce(int checkId, string? reason = null, string? username = null) =>
        _checkService.MarkReturned(checkId, reason, username);

    public void ProtestCheck(int checkId, DateTime actionDate, string? reason = null, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var check = db.Checks.FirstOrDefault(c => c.Id == checkId)
            ?? throw new InvalidOperationException("چک انتخاب‌شده یافت نشد.");
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);

        if (check.Type != CheckType.Received)
            throw new InvalidOperationException("عملیات واخواست تنها برای چک‌های دریافتی مجاز است.");
        if (check.CheckKind == CheckKind.Guarantee)
            throw new InvalidOperationException("چک ضمانتی قابل واخواست عادی در گردش خزانه‌داری نیست.");
        if (check.Status is not (CheckStatus.InHand or CheckStatus.Deposited or CheckStatus.Returned))
            throw new InvalidOperationException($"تغییر وضعیت چک از حالت «{BankHelper.CheckStatusLabel(check.Status)}» به «واخواست‌شده» مجاز نیست.");
        if (db.BankTransactions.Any(t => t.CheckId == check.Id && t.Type == BankTransactionType.CheckProtest && !t.IsCancelled))
            throw new InvalidOperationException("واخواست این چک قبلاً ثبت شده است.");

        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);

        var fromStatus = check.Status;
        var protestedAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "1213");
        string creditCode = fromStatus switch
        {
            CheckStatus.Deposited => "1212",
            CheckStatus.Returned => "1210",
            _ => "1211",
        };
        var creditAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == creditCode);
        var checkPartyId = ResolveCheckPartyId(db, check);

        var desc = string.IsNullOrWhiteSpace(reason)
            ? $"واخواست چک دریافتی {check.CheckNumber}"
            : $"واخواست چک دریافتی {check.CheckNumber} - {reason.Trim()}";

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(protestedAcc.Id, check.Amount, 0m, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
            new(creditAcc.Id, 0m, check.Amount, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);
        var doc = new AccountingEngine().CreateDocument(
            PostingGuards.NextDocNumber(db, check.FiscalYearId), actionDate, desc, check.FiscalYearId,
            journal, isAutomatic: true, "Check", check.Id);
        db.Documents.Add(doc);
        check.Status = CheckStatus.Protested;
        db.SaveChanges();

        BankHelper.RecordCheckStatusHistory(db, check.Id, actionDate, fromStatus, CheckStatus.Protested, check.TreasuryAccountId, doc.Id, desc, username);

        if (check.TreasuryAccountId.HasValue && db.TreasuryAccounts.Any(t => t.Id == check.TreasuryAccountId.Value && t.Type == TreasuryAccountType.Bank))
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = actionDate,
                TreasuryAccountId = check.TreasuryAccountId.Value,
                Type = BankTransactionType.CheckProtest,
                Direction = BankTransactionDirection.Out,
                Amount = check.Amount,
                ReferenceNumber = check.CheckNumber,
                Description = desc,
                PartyId = checkPartyId,
                CustomerId = check.CustomerId,
                SupplierId = check.SupplierId,
                AccountingDocumentId = doc.Id,
                CheckId = check.Id,
                FiscalYearId = check.FiscalYearId,
                CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
                CreatedAt = DateTime.UtcNow,
            });
        }

        BankHelper.LogAudit(db, username, "Check.Protest", desc);
        db.SaveChanges();
        tx.Commit();
    }

    public void ReturnCheckToGiver(int checkId, DateTime actionDate, string? reason = null, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var check = db.Checks.FirstOrDefault(c => c.Id == checkId)
            ?? throw new InvalidOperationException("چک انتخاب‌شده یافت نشد.");
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);

        if (check.Status is CheckStatus.Cleared or CheckStatus.Cancelled or CheckStatus.ReturnedToGiver)
            throw new InvalidOperationException($"چک با وضعیت «{BankHelper.CheckStatusLabel(check.Status)}» قابل عودت نیست.");

        if (check.Type == CheckType.Received && check.Status == CheckStatus.PassedToSupplier)
            throw new InvalidOperationException("این چک قبلاً به تأمین‌کننده خرج شده و نزد صندوق نیست.");

        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);
        var fromStatus = check.Status;
        var checkPartyId = ResolveCheckPartyId(db, check);
        var desc = string.IsNullOrWhiteSpace(reason)
            ? $"عودت چک {check.CheckNumber} به طرف حساب"
            : $"عودت چک {check.CheckNumber} به طرف حساب - {reason.Trim()}";

        int? docId = null;
        if (check.CheckKind == CheckKind.Normal)
        {
            List<AccountingEngine.JournalLine> journal;
            if (check.Type == CheckType.Received)
            {
                if (fromStatus == CheckStatus.Returned)
                {
                    // Already debited back to 1210 on bounce; no duplicate financial journal needed
                    journal = new List<AccountingEngine.JournalLine>();
                }
                else
                {
                    var isSup = !check.CustomerId.HasValue && check.SupplierId.HasValue;
                    var partyAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == (isSup ? "2111" : "1210"));
                    var holdCode = fromStatus switch
                    {
                        CheckStatus.Deposited => "1212",
                        CheckStatus.Protested => "1213",
                        _ => "1211",
                    };
                    var holdAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == holdCode);
                    journal = new List<AccountingEngine.JournalLine>
                    {
                        new(partyAcc.Id, check.Amount, 0m, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
                        new(holdAcc.Id, 0m, check.Amount, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
                    };
                }
            }
            else
            {
                // Payable check returned/cancelled back to us: reverse 2113 -> 2111
                var notesPayable = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "2113");
                var apAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "2111");
                journal = new List<AccountingEngine.JournalLine>
                {
                    new(notesPayable.Id, check.Amount, 0m, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
                    new(apAcc.Id, 0m, check.Amount, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
                };
            }

            if (journal.Count > 0)
            {
                PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);
                var doc = new AccountingEngine().CreateDocument(
                    PostingGuards.NextDocNumber(db, check.FiscalYearId), actionDate, desc, check.FiscalYearId,
                    journal, isAutomatic: true, "Check", check.Id);
                db.Documents.Add(doc);
                db.SaveChanges();
                docId = doc.Id;
            }
        }

        check.Status = CheckStatus.ReturnedToGiver;
        BankHelper.RecordCheckStatusHistory(db, check.Id, actionDate, fromStatus, CheckStatus.ReturnedToGiver, check.TreasuryAccountId, docId, desc, username);

        if (check.TreasuryAccountId.HasValue && db.TreasuryAccounts.Any(t => t.Id == check.TreasuryAccountId.Value && t.Type == TreasuryAccountType.Bank)
            && check.CheckKind == CheckKind.Normal)
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = actionDate,
                TreasuryAccountId = check.TreasuryAccountId.Value,
                Type = BankTransactionType.CheckReturnToParty,
                Direction = check.Type == CheckType.Received ? BankTransactionDirection.Out : BankTransactionDirection.In,
                Amount = check.Amount,
                ReferenceNumber = check.CheckNumber,
                Description = desc,
                PartyId = checkPartyId,
                CustomerId = check.CustomerId,
                SupplierId = check.SupplierId,
                AccountingDocumentId = docId,
                CheckId = check.Id,
                FiscalYearId = check.FiscalYearId,
                CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
                CreatedAt = DateTime.UtcNow,
            });
        }

        BankHelper.LogAudit(db, username, "Check.ReturnToGiver", desc);
        db.SaveChanges();
        tx.Commit();
    }

    public Check RegisterOpeningCheck(OpeningCheckRequest req)
    {
        var chkNo = BankHelper.NormalizeDigits(req.CheckNumber ?? "").Trim();
        if (string.IsNullOrWhiteSpace(chkNo))
            throw new InvalidOperationException("شماره چک استقرار الزامی است.");
        if (req.Amount <= 0m)
            throw new InvalidOperationException("مبلغ چک استقرار باید بزرگ‌تر از صفر باشد.");

        var sayad = string.IsNullOrWhiteSpace(req.SayadId) ? null : BankHelper.NormalizeDigits(req.SayadId).Trim();
        if (sayad is not null && sayad.Length != 16)
            throw new InvalidOperationException("شناسه صیاد چک در صورت ثبت باید دقیقاً ۱۶ رقم باشد.");

        // Validate allowed initial statuses per Dasht rules
        if (req.CheckKind == CheckKind.Guarantee)
        {
            if (req.InitialStatus != CheckStatus.InHand)
                throw new InvalidOperationException("چک ضمانتی در استقرار تنها می‌تواند با وضعیت «نزد صندوق» ثبت شود.");
        }
        else if (req.Type == CheckType.Received)
        {
            if (req.InitialStatus is not (CheckStatus.InHand or CheckStatus.Deposited or CheckStatus.Protested))
                throw new InvalidOperationException("وضعیت مجاز برای چک دریافتی استقرار فقط «نزد صندوق»، «واگذارشده به بانک» یا «واخواست‌شده» است.");
        }
        else
        {
            if (req.InitialStatus != CheckStatus.InHand)
                throw new InvalidOperationException("وضعیت مجاز برای چک پرداختنی استقرار فقط «در جریان / نزد طرف حساب» است.");
        }

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        // Duplicate check guard (CheckNumber + Type + FiscalYear OR SayadId)
        if (db.Checks.Any(c => c.FiscalYearId == req.FiscalYearId
                               && c.Type == req.Type
                               && c.CheckNumber == chkNo
                               && c.Status != CheckStatus.Cancelled))
            throw new InvalidOperationException($"چک شماره «{chkNo}» قبلاً در این سال مالی ثبت شده است.");
        if (sayad is not null && db.Checks.Any(c => c.SayadId == sayad && c.Status != CheckStatus.Cancelled))
            throw new InvalidOperationException($"شناسه صیاد «{sayad}» قبلاً در سیستم ثبت شده است.");

        var resolvedParty = TreasuryBalanceHelper.ResolveParty(
            db, req.FiscalYearId, req.PartyId, null, null,
            preferReceivable: req.Type == CheckType.Received);

        TreasuryAccount? linkedBank = null;
        if (req.InitialStatus == CheckStatus.Deposited)
        {
            if (!req.TreasuryAccountId.HasValue)
                throw new InvalidOperationException("برای چک استقرار با وضعیت «واگذارشده به بانک»، انتخاب حساب بانکی الزامی است.");
            linkedBank = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.TreasuryAccountId.Value)
                ?? throw new InvalidOperationException("حساب بانکی انتخاب‌شده یافت نشد.");
            BankHelper.EnsureAccountActive(linkedBank);
        }
        else if (req.TreasuryAccountId.HasValue)
        {
            linkedBank = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.TreasuryAccountId.Value);
        }

        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var check = new Check
        {
            Type = req.Type,
            CheckKind = req.CheckKind,
            Status = req.InitialStatus,
            CheckNumber = chkNo,
            BankName = string.IsNullOrWhiteSpace(req.BankName) ? linkedBank?.BankName : req.BankName.Trim(),
            BranchName = string.IsNullOrWhiteSpace(req.BranchName) ? null : req.BranchName.Trim(),
            AccountNumber = string.IsNullOrWhiteSpace(req.AccountNumber) ? null : BankHelper.NormalizeDigits(req.AccountNumber).Trim(),
            SayadId = sayad,
            AccountHolderName = string.IsNullOrWhiteSpace(req.AccountHolderName) ? null : req.AccountHolderName.Trim(),
            Amount = req.Amount,
            IssueDate = req.IssueDate,
            DueDate = req.DueDate,
            CustomerId = resolvedParty.CustomerId,
            SupplierId = resolvedParty.SupplierId,
            PartyId = resolvedParty.PartyId,
            TreasuryAccountId = linkedBank?.Id,
            IsOpeningCheck = true,
            Description = string.IsNullOrWhiteSpace(req.Description)
                ? $"چک استقرار {(req.CheckKind == CheckKind.Guarantee ? "ضمانتی" : "عادی")} - {resolvedParty.Name}"
                : req.Description.Trim(),
            FiscalYearId = req.FiscalYearId,
            CreatedBy = user,
            CreatedAt = DateTime.UtcNow,
        };
        db.Checks.Add(check);
        db.SaveChanges();

        int? docId = null;
        // Post balanced opening balance document (NO fake current Receipt/Payment!) — Normal checks only
        if (req.CheckKind == CheckKind.Normal)
        {
            var capitalAcc = db.Accounts.FirstOrDefault(a => a.FiscalYearId == req.FiscalYearId && a.Code == "3100")
                ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "3200");

            List<AccountingEngine.JournalLine> journal;
            if (req.Type == CheckType.Received)
            {
                var targetCode = req.InitialStatus switch
                {
                    CheckStatus.Deposited => "1212",
                    CheckStatus.Protested => "1213",
                    _ => "1211",
                };
                var drAcc = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == targetCode);
                journal = new List<AccountingEngine.JournalLine>
                {
                    new(drAcc.Id, req.Amount, 0m, $"سند استقرار چک دریافتی {chkNo} - {resolvedParty.Name}",
                        CustomerId: resolvedParty.CustomerId, SupplierId: resolvedParty.SupplierId, PartyId: resolvedParty.PartyId),
                    new(capitalAcc.Id, 0m, req.Amount, $"طرف حساب افتتاحیه چک دریافتی {chkNo}",
                        CustomerId: resolvedParty.CustomerId, SupplierId: resolvedParty.SupplierId, PartyId: resolvedParty.PartyId),
                };
            }
            else
            {
                var notesPayable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2113");
                journal = new List<AccountingEngine.JournalLine>
                {
                    new(capitalAcc.Id, req.Amount, 0m, $"طرف حساب افتتاحیه چک پرداختنی {chkNo}",
                        CustomerId: resolvedParty.CustomerId, SupplierId: resolvedParty.SupplierId, PartyId: resolvedParty.PartyId),
                    new(notesPayable.Id, 0m, req.Amount, $"سند استقرار چک پرداختنی {chkNo} - {resolvedParty.Name}",
                        CustomerId: resolvedParty.CustomerId, SupplierId: resolvedParty.SupplierId, PartyId: resolvedParty.PartyId),
                };
            }

            PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
            var doc = new AccountingEngine().CreateDocument(
                PostingGuards.NextDocNumber(db, req.FiscalYearId), req.IssueDate,
                $"سند افتتاحیه چک استقرار {chkNo} ({CheckTypeLabel(req.Type)})",
                req.FiscalYearId, journal, isAutomatic: true, "OpeningCheck", check.Id);
            db.Documents.Add(doc);
            db.SaveChanges();
            docId = doc.Id;
            check.ReceivableDocumentId = doc.Id;
        }

        BankHelper.RecordCheckStatusHistory(db, check.Id, req.IssueDate, null, req.InitialStatus, linkedBank?.Id, docId,
            $"ثبت چک استقرار {CheckTypeLabel(req.Type)} ({CheckKindLabel(req.CheckKind)}) شماره {chkNo}", user);
        BankHelper.LogAudit(db, user, "Check.OpeningRegister",
            $"ثبت چک استقرار {chkNo} به مبلغ {PersianNumberHelper.FormatMoney(req.Amount)} برای {resolvedParty.Name}");
        db.SaveChanges();
        tx.Commit();
        return check;
    }

    public List<CheckOperationListRow> GetOpeningChecks(int fiscalYearId, CheckType? type = null) =>
        GetFilteredChecks(fiscalYearId, type: type, onlyOpening: true);

    private static int? ResolveCheckPartyId(NovinDbContext db, Check check)
    {
        if (check.PartyId.HasValue) return check.PartyId.Value;
        if (check.CustomerId.HasValue)
            return db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault();
        if (check.SupplierId.HasValue)
            return db.Suppliers.Where(s => s.Id == check.SupplierId.Value).Select(s => s.PartyId).FirstOrDefault();
        return null;
    }
}

#endregion
