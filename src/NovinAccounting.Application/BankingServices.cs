using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public static class BankHelper
{
    public static void EnsureDefaultBanks(NovinDbContext db)
    {
        if (!db.Banks.Any())
        {
            var defaults = new (string Code, string Name, string ShortName)[]
            {
                ("017", "بانک ملی ایران", "ملی"),
                ("012", "بانک ملت", "ملت"),
                ("019", "بانک صادرات ایران", "صادرات"),
                ("018", "بانک تجارت", "تجارت"),
                ("015", "بانک سپه", "سپه"),
                ("057", "بانک پاسارگاد", "پاسارگاد"),
                ("054", "بانک پارسیان", "پارسیان"),
                ("056", "بانک سامان", "سامان"),
                ("013", "بانک رفاه کارگران", "رفاه"),
                ("016", "بانک کشاورزی", "کشاورزی"),
                ("014", "بانک مسکن", "مسکن"),
                ("061", "بانک شهر", "شهر"),
                ("062", "بانک آینده", "آینده"),
                ("069", "بانک ایران زمین", "ایران‌زمین"),
            };

            foreach (var (code, name, shortName) in defaults)
            {
                db.Banks.Add(new Bank
                {
                    Code = code,
                    Name = name,
                    ShortName = shortName,
                    IsActive = true,
                });
            }
            db.SaveChanges();
        }

        // Link any legacy Bank TreasuryAccount whose BankName matches a defined bank.
        var unlinked = db.TreasuryAccounts
            .Where(t => t.Type == TreasuryAccountType.Bank && t.BankId == null && t.BankName != null)
            .ToList();
        if (unlinked.Count > 0)
        {
            var banks = db.Banks.ToList();
            var changed = false;
            foreach (var acc in unlinked)
            {
                var match = banks.FirstOrDefault(b =>
                    string.Equals(b.Name, acc.BankName, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(b.ShortName) && acc.BankName!.Contains(b.ShortName, StringComparison.OrdinalIgnoreCase)));
                if (match is not null)
                {
                    acc.BankId = match.Id;
                    changed = true;
                }
            }
            if (changed)
                db.SaveChanges();
        }
    }

    public static string TransactionTypeLabel(BankTransactionType type) => type switch
    {
        BankTransactionType.Receipt => "دریافت به بانک",
        BankTransactionType.Payment => "پرداخت از بانک",
        BankTransactionType.CashDeposit => "واریز نقدی به بانک",
        BankTransactionType.CashWithdrawal => "برداشت نقدی از بانک",
        BankTransactionType.TransferOut => "انتقال به حساب دیگر",
        BankTransactionType.TransferIn => "انتقال از حساب دیگر",
        BankTransactionType.ExpensePayment => "پرداخت هزینه",
        BankTransactionType.PartyReceipt => "دریافت از طرف حساب",
        BankTransactionType.PartyPayment => "پرداخت به طرف حساب",
        BankTransactionType.CheckDeposit => "واگذاری چک به بانک",
        BankTransactionType.CheckClear => "وصول چک",
        BankTransactionType.CheckBounce => "برگشت چک",
        BankTransactionType.CheckCash => "وصول نقدی چک",
        BankTransactionType.Reversal => "سند برگشتی / ابطال",
        BankTransactionType.CheckProtest => "واخواست چک",
        BankTransactionType.CheckReturnToParty => "عودت چک به پرداخت‌کننده",
        BankTransactionType.ExpenseCheck => "چک پرداختی صورت هزینه",
        _ => "نامشخص",
    };

    public static string DirectionLabel(BankTransactionDirection dir) => dir switch
    {
        BankTransactionDirection.In => "واریز (بدهکار بانک)",
        BankTransactionDirection.Out => "برداشت (بستانکار بانک)",
        _ => "—",
    };

    public static string ReconciliationStatusLabel(BankReconciliationStatus status) => status switch
    {
        BankReconciliationStatus.Unmatched => "مغایر / تطبیق‌نشده",
        BankReconciliationStatus.Matched => "تطبیق‌شده",
        BankReconciliationStatus.ReviewedDiscrepancy => "بررسی‌شده (اختلاف تأییدشده)",
        _ => "—",
    };

    public static string CheckStatusLabel(CheckStatus status) => status switch
    {
        CheckStatus.InHand => "در جریان / نزد صندوق",
        CheckStatus.Deposited => "واگذارشده به بانک",
        CheckStatus.Cleared => "وصول‌شده",
        CheckStatus.Returned => "برگشتی",
        CheckStatus.PassedToSupplier => "واگذارشده به تأمین‌کننده",
        CheckStatus.Cancelled => "ابطال‌شده",
        CheckStatus.Protested => "واخواست‌شده",
        CheckStatus.ReturnedToGiver => "عودت‌شده به صادرکننده",
        _ => "—",
    };

    public static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    public static string NormalizeDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch is >= '۰' and <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else if (ch is >= '٠' and <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    public static string? NormalizeAndValidateIban(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban)) return null;
        var clean = Regex.Replace(NormalizeDigits(iban).ToUpperInvariant(), @"[\s\-]+", "");
        if (!clean.StartsWith("IR", StringComparison.Ordinal))
            clean = "IR" + clean;
        if (!Regex.IsMatch(clean, @"^IR\d{24}$"))
            throw new InvalidOperationException("شماره شبا باید با IR شروع شده و شامل ۲۴ رقم باشد.");
        return clean;
    }

    public static string? NormalizeAndValidateCardNumber(string? cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber)) return null;
        var clean = Regex.Replace(NormalizeDigits(cardNumber), @"[\s\-]+", "");
        if (!Regex.IsMatch(clean, @"^\d{16}$"))
            throw new InvalidOperationException("شماره کارت باید دقیقاً ۱۶ رقم باشد.");
        return clean;
    }

    public static string FormatCardNumber(string? card)
    {
        if (string.IsNullOrWhiteSpace(card)) return "—";
        var d = Regex.Replace(NormalizeDigits(card), @"\D", "");
        if (d.Length != 16) return card;
        return $"{d[..4]}-{d.Substring(4, 4)}-{d.Substring(8, 4)}-{d.Substring(12, 4)}";
    }

    public static void EnsureAccountActive(TreasuryAccount account)
    {
        if (!account.IsActive)
            throw new InvalidOperationException($"حساب «{account.Name}» غیرفعال است و امکان ثبت عملیات جدید روی آن وجود ندارد.");
    }

    public static void EnsureUserAllowed(NovinDbContext db, string? username, bool requireAdmin = false)
    {
        if (string.IsNullOrWhiteSpace(username)) return;
        var user = db.Users.FirstOrDefault(u => u.Username == username);
        if (user is null) return;
        if (!user.IsActive)
            throw new InvalidOperationException("حساب کاربری شما غیرفعال است و مجاز به انجام عملیات بانکی نیستید.");
        if (requireAdmin && !user.IsAdmin)
            throw new InvalidOperationException("انجام این عملیات حساس تنها برای مدیر سیستم مجاز است.");
    }

    public static void LogAudit(NovinDbContext db, string? username, string action, string details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            Username = string.IsNullOrWhiteSpace(username) ? "system" : username,
            Action = action,
            Details = details,
        });
    }

    public static int NextBankTransactionNumber(NovinDbContext db) =>
        db.BankTransactions.Max(t => (int?)t.TransactionNumber) + 1 ?? 1;

    public static Account CreateDedicatedBankLedgerAccount(NovinDbContext db, int fiscalYearId, string title)
    {
        var existingCodes = db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId)
            .Select(a => a.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parent = db.Accounts.FirstOrDefault(a => a.FiscalYearId == fiscalYearId && a.Code == "1110")
            ?? db.Accounts.FirstOrDefault(a => a.FiscalYearId == fiscalYearId && a.Code == "1100");

        var seq = 1;
        string code;
        do
        {
            code = $"1112{seq:00}";
            seq++;
        } while (existingCodes.Contains(code));

        var ledger = new Account
        {
            ParentId = parent?.Id,
            Code = code,
            Name = $"بانک - {title}",
            Type = AccountType.Asset,
            IsGroup = false,
            FiscalYearId = fiscalYearId,
        };
        db.Accounts.Add(ledger);
        db.SaveChanges();
        return ledger;
    }

    public static void RecordCheckStatusHistory(
        NovinDbContext db,
        int checkId,
        DateTime date,
        CheckStatus? fromStatus,
        CheckStatus toStatus,
        int? treasuryAccountId,
        int? accountingDocumentId,
        string description,
        string? username = null)
    {
        db.CheckStatusHistories.Add(new CheckStatusHistory
        {
            CheckId = checkId,
            Date = date,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            TreasuryAccountId = treasuryAccountId,
            AccountingDocumentId = accountingDocumentId,
            Description = description,
            CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
            CreatedAt = DateTime.UtcNow,
        });
    }
}

public sealed record BankAccountSummaryRow(
    TreasuryAccount Account,
    Bank? Bank,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal CurrentBalance,
    decimal PendingPayableChecks,
    decimal InCollectionReceivedChecks,
    decimal AvailableBalance,
    bool HasHistory);

public sealed record BankDashboardSummary(
    decimal TotalBankBalance,
    decimal TotalAvailableBalance,
    int ActiveBanksCount,
    int ActiveAccountsCount,
    decimal TodayReceipts,
    decimal TodayPayments);

public sealed record BankTurnoverRow(
    DateTime Date,
    int DocNumber,
    int? BankTransactionId,
    int? TransactionNumber,
    BankTransactionType? Type,
    string TypeLabel,
    BankTransactionDirection Direction,
    string DirectionLabel,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance,
    string? ReferenceNumber,
    string Description,
    string? PartyName,
    string? CounterpartyAccountName,
    string? AttachmentPath,
    bool IsCancelled,
    string SourceType,
    int? SourceId);

public sealed record BankOperationRequest(
    int FiscalYearId,
    DateTime Date,
    BankTransactionType Type,
    int BankAccountId,
    decimal Amount,
    string Description,
    string? ReferenceNumber = null,
    int? CounterpartyTreasuryAccountId = null,
    int? PartyId = null,
    int? CustomerId = null,
    int? SupplierId = null,
    int? ExpenseCategoryId = null,
    string? AttachmentPath = null,
    string? Username = null);

public sealed record BankTransactionListRow(
    BankTransaction Transaction,
    string BankName,
    string AccountName,
    string? CounterpartyAccountName,
    string? PartyName,
    int? DocumentNumber,
    string TypeLabel,
    string DirectionLabel);

public sealed record BankDailySummaryRow(DateTime Date, string DateText, int Count, decimal TotalIn, decimal TotalOut, decimal Net);
public sealed record BankMonthlySummaryRow(int JalaliYear, int JalaliMonth, string PeriodLabel, int Count, decimal TotalIn, decimal TotalOut, decimal Net);
public sealed record BankCheckReportRow(
    Check Check,
    string BankAccountName,
    string PartyName,
    string TypeLabel,
    string StatusLabel,
    int HistoryCount);

public sealed record BankReceiptPaymentReportRow(
    DateTime Date,
    string Kind,
    int Number,
    string BankName,
    string AccountName,
    string? PartyName,
    string? ReferenceNumber,
    decimal AmountIn,
    decimal AmountOut,
    string Description);

public sealed record BankTransferReportRow(
    DateTime Date,
    int TransactionNumber,
    string FromAccountName,
    string ToAccountName,
    decimal Amount,
    string? ReferenceNumber,
    string Description,
    int? DocumentNumber,
    bool IsCancelled);

public class BankService
{
    private readonly string _dbPath;
    public BankService(string dbPath) => _dbPath = dbPath;

    public List<Bank> GetBanks(bool includeInactive = true)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureDefaultBanks(db);
        var q = db.Banks.Include(b => b.Accounts).AsQueryable();
        if (!includeInactive) q = q.Where(b => b.IsActive);
        return q.OrderBy(b => b.Name).ToList();
    }

    public Bank SaveBank(
        int? id,
        string code,
        string name,
        string? shortName = null,
        string? website = null,
        string? supportPhone = null,
        bool isActive = true,
        string? notes = null,
        string? username = null)
    {
        code = BankHelper.NormalizeDigits(code).Trim();
        name = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("کد بانک الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("نام بانک الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);

        if (db.Banks.Any(b => b.Code == code && (!id.HasValue || b.Id != id.Value)))
            throw new InvalidOperationException("کد بانک تکراری است.");
        if (db.Banks.Any(b => b.Name == name && (!id.HasValue || b.Id != id.Value)))
            throw new InvalidOperationException("نام بانک تکراری است.");

        Bank entity;
        if (id.HasValue)
        {
            entity = db.Banks.FirstOrDefault(b => b.Id == id.Value)
                ?? throw new InvalidOperationException("بانک انتخاب‌شده یافت نشد.");
            entity.Code = code;
            entity.Name = name;
            entity.ShortName = string.IsNullOrWhiteSpace(shortName) ? null : shortName.Trim();
            entity.Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim();
            entity.SupportPhone = string.IsNullOrWhiteSpace(supportPhone) ? null : supportPhone.Trim();
            entity.IsActive = isActive;
            entity.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            BankHelper.LogAudit(db, username, "Bank.Update", $"ویرایش بانک {name} ({code})");
        }
        else
        {
            entity = new Bank
            {
                Code = code,
                Name = name,
                ShortName = string.IsNullOrWhiteSpace(shortName) ? null : shortName.Trim(),
                Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim(),
                SupportPhone = string.IsNullOrWhiteSpace(supportPhone) ? null : supportPhone.Trim(),
                IsActive = isActive,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            };
            db.Banks.Add(entity);
            BankHelper.LogAudit(db, username, "Bank.Create", $"تعریف بانک {name} ({code})");
        }

        db.SaveChanges();
        return entity;
    }

    public void ToggleBankActive(int bankId, bool isActive, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var bank = db.Banks.FirstOrDefault(b => b.Id == bankId)
            ?? throw new InvalidOperationException("بانک یافت نشد.");
        bank.IsActive = isActive;
        BankHelper.LogAudit(db, username, "Bank.ToggleActive", $"{(isActive ? "فعال" : "غیرفعال")}‌سازی بانک {bank.Name}");
        db.SaveChanges();
    }

    public void DeleteBank(int bankId, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username, requireAdmin: true);
        var bank = db.Banks.FirstOrDefault(b => b.Id == bankId)
            ?? throw new InvalidOperationException("بانک یافت نشد.");
        if (db.TreasuryAccounts.Any(t => t.BankId == bankId))
            throw new InvalidOperationException("برای این بانک حساب بانکی ثبت شده است و امکان حذف آن وجود ندارد. می‌توانید بانک را غیرفعال کنید.");
        db.Banks.Remove(bank);
        BankHelper.LogAudit(db, username, "Bank.Delete", $"حذف بانک {bank.Name}");
        db.SaveChanges();
    }

    public List<TreasuryAccount> GetBankAccounts(bool includeInactive = true, int? bankId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureDefaultBanks(db);
        var q = db.TreasuryAccounts
            .Include(t => t.Bank)
            .Include(t => t.LedgerAccount)
            .Where(t => t.Type == TreasuryAccountType.Bank);
        if (!includeInactive) q = q.Where(t => t.IsActive);
        if (bankId.HasValue) q = q.Where(t => t.BankId == bankId.Value);
        return q.OrderBy(t => t.Bank != null ? t.Bank.Name : t.BankName).ThenBy(t => t.Name).ToList();
    }

    public TreasuryAccount? GetDefaultReceiptAccount()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.TreasuryAccounts.Include(t => t.Bank)
            .Where(t => t.Type == TreasuryAccountType.Bank && t.IsActive)
            .OrderByDescending(t => t.IsDefaultReceipt)
            .ThenBy(t => t.Id)
            .FirstOrDefault();
    }

    public TreasuryAccount? GetDefaultPaymentAccount()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.TreasuryAccounts.Include(t => t.Bank)
            .Where(t => t.Type == TreasuryAccountType.Bank && t.IsActive)
            .OrderByDescending(t => t.IsDefaultPayment)
            .ThenBy(t => t.Id)
            .FirstOrDefault();
    }

    public TreasuryAccount CreateBankAccount(
        int fiscalYearId,
        int? bankId,
        string title,
        string? accountNumber,
        string? iban,
        string? cardNumber,
        string? branchName,
        string? accountHolderName,
        string? description,
        bool isDefaultReceipt,
        bool isDefaultPayment,
        decimal openingBalance = 0m,
        DateTime? openingDate = null,
        string? username = null)
    {
        title = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("عنوان حساب بانکی الزامی است.");
        if (openingBalance < 0m)
            throw new InvalidOperationException("موجودی اول دوره نمی‌تواند منفی باشد.");

        var normalizedIban = BankHelper.NormalizeAndValidateIban(iban);
        var normalizedCard = BankHelper.NormalizeAndValidateCardNumber(cardNumber);

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        BankHelper.EnsureUserAllowed(db, username);
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        BankHelper.EnsureDefaultBanks(db);

        if (db.TreasuryAccounts.Any(t => t.Name == title))
            throw new InvalidOperationException("عنوان حساب بانکی تکراری است.");

        Bank? bank = null;
        if (bankId.HasValue)
        {
            bank = db.Banks.FirstOrDefault(b => b.Id == bankId.Value)
                ?? throw new InvalidOperationException("بانک انتخاب‌شده یافت نشد.");
            if (!bank.IsActive)
                throw new InvalidOperationException($"بانک «{bank.Name}» غیرفعال است.");
        }

        if (isDefaultReceipt)
        {
            foreach (var other in db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank && t.IsDefaultReceipt).ToList())
                other.IsDefaultReceipt = false;
        }
        if (isDefaultPayment)
        {
            foreach (var other in db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank && t.IsDefaultPayment).ToList())
                other.IsDefaultPayment = false;
        }

        var ledgerAccount = BankHelper.CreateDedicatedBankLedgerAccount(db, fiscalYearId, title);

        var account = new TreasuryAccount
        {
            Name = title,
            Type = TreasuryAccountType.Bank,
            BankId = bank?.Id,
            BankName = bank?.Name,
            AccountNumber = string.IsNullOrWhiteSpace(accountNumber) ? null : BankHelper.NormalizeDigits(accountNumber).Trim(),
            Iban = normalizedIban,
            CardNumber = normalizedCard,
            BranchName = string.IsNullOrWhiteSpace(branchName) ? null : branchName.Trim(),
            AccountHolderName = string.IsNullOrWhiteSpace(accountHolderName) ? null : accountHolderName.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsDefaultReceipt = isDefaultReceipt,
            IsDefaultPayment = isDefaultPayment,
            OpeningBalance = 0m, // Single source of truth: opening balance lives in OpeningBalance journal entry.
            IsActive = true,
            LedgerAccountId = ledgerAccount.Id,
        };
        db.TreasuryAccounts.Add(account);
        db.SaveChanges();

        if (openingBalance > 0m)
        {
            var capital = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "3100");
            var fy = db.FiscalYears.First(f => f.Id == fiscalYearId);
            var docDate = openingDate ?? fy.StartDate;
            var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
            var doc = new AccountingEngine().CreateDocument(
                docNumber,
                docDate,
                $"سند افتتاحیه - موجودی اول دوره حساب بانکی {title}",
                fiscalYearId,
                new[]
                {
                    new AccountingEngine.JournalLine(ledgerAccount.Id, openingBalance, 0m, $"موجودی اول دوره {title}"),
                    new AccountingEngine.JournalLine(capital.Id, 0m, openingBalance, $"سرمایه اول دوره - {title}"),
                },
                isAutomatic: true,
                referenceType: "BankOpeningBalance",
                referenceId: account.Id);
            db.Documents.Add(doc);
            db.SaveChanges();
        }

        BankHelper.LogAudit(db, username, "BankAccount.Create", $"تعریف حساب بانکی «{title}» ({bank?.Name ?? "—"}) با موجودی اول دوره {openingBalance:N0}");
        db.SaveChanges();
        tx.Commit();
        return account;
    }

    public TreasuryAccount UpdateBankAccount(
        int accountId,
        int? bankId,
        string title,
        string? accountNumber,
        string? iban,
        string? cardNumber,
        string? branchName,
        string? accountHolderName,
        string? description,
        bool isDefaultReceipt,
        bool isDefaultPayment,
        string? username = null)
    {
        title = (title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("عنوان حساب بانکی الزامی است.");

        var normalizedIban = BankHelper.NormalizeAndValidateIban(iban);
        var normalizedCard = BankHelper.NormalizeAndValidateCardNumber(cardNumber);

        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);

        var account = db.TreasuryAccounts.FirstOrDefault(t => t.Id == accountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");

        if (db.TreasuryAccounts.Any(t => t.Name == title && t.Id != accountId))
            throw new InvalidOperationException("عنوان حساب بانکی تکراری است.");

        Bank? bank = null;
        if (bankId.HasValue)
        {
            bank = db.Banks.FirstOrDefault(b => b.Id == bankId.Value)
                ?? throw new InvalidOperationException("بانک انتخاب‌شده یافت نشد.");
        }

        if (isDefaultReceipt)
        {
            foreach (var other in db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank && t.Id != accountId && t.IsDefaultReceipt).ToList())
                other.IsDefaultReceipt = false;
        }
        if (isDefaultPayment)
        {
            foreach (var other in db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank && t.Id != accountId && t.IsDefaultPayment).ToList())
                other.IsDefaultPayment = false;
        }

        // Update metadata ONLY; never touch historical documents/balances.
        account.Name = title;
        account.BankId = bank?.Id;
        account.BankName = bank?.Name ?? account.BankName;
        account.AccountNumber = string.IsNullOrWhiteSpace(accountNumber) ? null : BankHelper.NormalizeDigits(accountNumber).Trim();
        account.Iban = normalizedIban;
        account.CardNumber = normalizedCard;
        account.BranchName = string.IsNullOrWhiteSpace(branchName) ? null : branchName.Trim();
        account.AccountHolderName = string.IsNullOrWhiteSpace(accountHolderName) ? null : accountHolderName.Trim();
        account.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        account.IsDefaultReceipt = isDefaultReceipt;
        account.IsDefaultPayment = isDefaultPayment;

        BankHelper.LogAudit(db, username, "BankAccount.Update", $"ویرایش مشخصات حساب بانکی «{title}»");
        db.SaveChanges();
        return account;
    }

    public void ToggleBankAccountActive(int accountId, bool isActive, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var account = db.TreasuryAccounts.FirstOrDefault(t => t.Id == accountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");
        account.IsActive = isActive;
        BankHelper.LogAudit(db, username, "BankAccount.ToggleActive", $"{(isActive ? "فعال" : "غیرفعال")}‌سازی حساب بانکی «{account.Name}»");
        db.SaveChanges();
    }

    public void DeleteBankAccount(int accountId, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username, requireAdmin: true);
        var account = db.TreasuryAccounts.FirstOrDefault(t => t.Id == accountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");

        if (HasAccountHistory(db, account))
            throw new InvalidOperationException("این حساب بانکی دارای سابقه گردش یا اسناد مرتبط است و قابل حذف نیست. می‌توانید آن را غیرفعال کنید.");

        var ledger = db.Accounts.FirstOrDefault(a => a.Id == account.LedgerAccountId);
        db.TreasuryAccounts.Remove(account);
        if (ledger is not null && ledger.Code.StartsWith("1112") && ledger.Code.Length > 4 &&
            !db.DocumentLines.Any(l => l.AccountId == ledger.Id) &&
            !db.TreasuryAccounts.Any(t => t.Id != accountId && t.LedgerAccountId == ledger.Id))
        {
            db.Accounts.Remove(ledger);
        }

        BankHelper.LogAudit(db, username, "BankAccount.Delete", $"حذف حساب بانکی «{account.Name}»");
        db.SaveChanges();
    }

    public static bool HasAccountHistory(NovinDbContext db, TreasuryAccount account)
    {
        var id = account.Id;
        var ledgerId = account.LedgerAccountId;
        return db.BankTransactions.Any(t => t.TreasuryAccountId == id || t.CounterpartyTreasuryAccountId == id)
            || db.Receipts.Any(r => r.TreasuryAccountId == id)
            || db.Payments.Any(p => p.TreasuryAccountId == id)
            || db.Expenses.Any(e => e.TreasuryAccountId == id)
            || db.Incomes.Any(i => i.TreasuryAccountId == id)
            || db.Checks.Any(c => c.TreasuryAccountId == id)
            || db.SalesInvoiceSettlements.Any(s => s.TreasuryAccountId == id)
            || db.SalesReturnSettlements.Any(s => s.TreasuryAccountId == id)
            || db.PurchaseReturnSettlements.Any(s => s.TreasuryAccountId == id)
            || db.BankReconciliationEntries.Any(r => r.TreasuryAccountId == id)
            || db.DocumentLines.Any(l => l.AccountId == ledgerId);
    }

    public List<BankAccountSummaryRow> GetBankAccountsWithSummary(int fiscalYearId, bool includeInactive = true, int? bankId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureDefaultBanks(db);

        var q = db.TreasuryAccounts
            .Include(t => t.Bank)
            .Include(t => t.LedgerAccount)
            .Where(t => t.Type == TreasuryAccountType.Bank);
        if (!includeInactive) q = q.Where(t => t.IsActive);
        if (bankId.HasValue) q = q.Where(t => t.BankId == bankId.Value);
        var accounts = q.OrderBy(t => t.Bank != null ? t.Bank.Name : t.BankName).ThenBy(t => t.Name).ToList();
        if (accounts.Count == 0) return new List<BankAccountSummaryRow>();

        var ledgerIds = accounts.Select(a => a.LedgerAccountId).Distinct().ToList();
        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => ledgerIds.Contains(l.AccountId)
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .ToList();

        var checks = db.Checks
            .Where(c => c.FiscalYearId == fiscalYearId && c.TreasuryAccountId != null)
            .ToList();

        var result = new List<BankAccountSummaryRow>(accounts.Count);
        foreach (var acc in accounts)
        {
            var accLines = lines.Where(l => l.AccountId == acc.LedgerAccountId).ToList();

            var ledgerOpening = acc.LedgerAccount.OpeningDebit - acc.LedgerAccount.OpeningCredit;
            var bankOpeningLines = accLines
                .Where(l => l.Document!.ReferenceType is "OpeningBalance" or "BankOpeningBalance")
                .ToList();
            var openingFromDocs = bankOpeningLines.Sum(l => l.Debit - l.Credit);
            var opening = ledgerOpening + openingFromDocs;

            var nonOpeningLines = accLines
                .Where(l => l.Document!.ReferenceType is not ("OpeningBalance" or "BankOpeningBalance"))
                .ToList();
            var totalDebit = nonOpeningLines.Sum(l => l.Debit);
            var totalCredit = nonOpeningLines.Sum(l => l.Credit);
            var current = opening + totalDebit - totalCredit;

            var pendingPayableChecks = checks
                .Where(c => c.TreasuryAccountId == acc.Id && c.Type == CheckType.Payable && c.Status is CheckStatus.InHand or CheckStatus.Deposited)
                .Sum(c => c.Amount);
            var inCollectionReceivedChecks = checks
                .Where(c => c.TreasuryAccountId == acc.Id && c.Type == CheckType.Received && c.Status == CheckStatus.Deposited)
                .Sum(c => c.Amount);

            var available = current - pendingPayableChecks;
            var hasHistory = HasAccountHistory(db, acc);

            result.Add(new BankAccountSummaryRow(
                acc, acc.Bank, opening, totalDebit, totalCredit, current,
                pendingPayableChecks, inCollectionReceivedChecks, available, hasHistory));
        }
        return result;
    }

    public BankAccountSummaryRow GetAccountSummary(int fiscalYearId, int treasuryAccountId)
    {
        return GetBankAccountsWithSummary(fiscalYearId, includeInactive: true)
            .FirstOrDefault(r => r.Account.Id == treasuryAccountId)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");
    }

    public BankDashboardSummary GetDashboardSummary(int fiscalYearId)
    {
        var summaries = GetBankAccountsWithSummary(fiscalYearId, includeInactive: true);
        var activeAccounts = summaries.Where(s => s.Account.IsActive).ToList();

        using var db = new NovinDbContext(_dbPath);
        var activeBanksCount = db.Banks.Count(b => b.IsActive);
        var bankLedgerIds = summaries.Select(s => s.Account.LedgerAccountId).Distinct().ToList();
        var today = DateTime.Today;
        var todayEnd = today.AddDays(1);

        var todayLines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => bankLedgerIds.Contains(l.AccountId)
                        && l.Document!.FiscalYearId == fiscalYearId
                        && l.Document!.Status == DocumentStatus.Posted
                        && l.Document!.Date >= today && l.Document!.Date < todayEnd)
            .ToList();

        return new BankDashboardSummary(
            TotalBankBalance: activeAccounts.Sum(s => s.CurrentBalance),
            TotalAvailableBalance: activeAccounts.Sum(s => s.AvailableBalance),
            ActiveBanksCount: activeBanksCount,
            ActiveAccountsCount: activeAccounts.Count,
            TodayReceipts: todayLines.Sum(l => l.Debit),
            TodayPayments: todayLines.Sum(l => l.Credit));
    }

    public List<BankTurnoverRow> GetAccountTurnover(
        int fiscalYearId,
        int treasuryAccountId,
        DateTime? from = null,
        DateTime? to = null,
        BankTransactionType? typeFilter = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var account = db.TreasuryAccounts.Include(t => t.LedgerAccount)
            .FirstOrDefault(t => t.Id == treasuryAccountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");

        var allLines = db.DocumentLines
            .Include(l => l.Document)
            .Include(l => l.Party)
            .Include(l => l.Customer)
            .Include(l => l.Supplier)
            .Where(l => l.AccountId == account.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .OrderBy(l => l.Document!.Date)
            .ThenBy(l => l.Document!.DocumentNumber)
            .ThenBy(l => l.Id)
            .ToList();

        var docIds = allLines.Select(l => l.DocumentId).Distinct().ToList();
        var bankTxns = db.BankTransactions
            .Include(t => t.CounterpartyTreasuryAccount)
            .Include(t => t.Party)
            .Include(t => t.Customer)
            .Include(t => t.Supplier)
            .Where(t => t.TreasuryAccountId == treasuryAccountId && t.AccountingDocumentId != null && docIds.Contains(t.AccountingDocumentId.Value))
            .ToList()
            .GroupBy(t => t.AccountingDocumentId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Id).First());

        var receipts = db.Receipts.Include(r => r.Customer).Include(r => r.Supplier)
            .Where(r => r.TreasuryAccountId == treasuryAccountId)
            .ToDictionary(r => r.Id);
        var payments = db.Payments.Include(p => p.Customer).Include(p => p.Supplier)
            .Where(p => p.TreasuryAccountId == treasuryAccountId)
            .ToDictionary(p => p.Id);

        var partyNames = db.Parties.ToDictionary(p => p.Id, p => p.DisplayName);
        var customerNames = db.Customers.ToDictionary(c => c.Id, c => c.Name);
        var supplierNames = db.Suppliers.ToDictionary(s => s.Id, s => s.Name);

        decimal running = account.LedgerAccount.OpeningDebit - account.LedgerAccount.OpeningCredit;
        var rows = new List<BankTurnoverRow>();

        var fyStart = db.FiscalYears.Where(f => f.Id == fiscalYearId).Select(f => f.StartDate).FirstOrDefault();
        if (from.HasValue)
        {
            var fromDate = from.Value.Date;
            foreach (var p in allLines.Where(l => l.Document!.Date.Date < fromDate))
                running += p.Debit - p.Credit;

            rows.Add(new BankTurnoverRow(
                Date: fromDate,
                DocNumber: 0,
                BankTransactionId: null,
                TransactionNumber: null,
                Type: null,
                TypeLabel: "مانده از قبل",
                Direction: running >= 0 ? BankTransactionDirection.In : BankTransactionDirection.Out,
                DirectionLabel: running >= 0 ? "بدهکار" : "بستانکار",
                Debit: 0m,
                Credit: 0m,
                RunningBalance: running,
                ReferenceNumber: null,
                Description: "مانده نقل از قبل",
                PartyName: null,
                CounterpartyAccountName: null,
                AttachmentPath: null,
                IsCancelled: false,
                SourceType: "Opening",
                SourceId: null));
        }
        else if (running != 0m)
        {
            rows.Add(new BankTurnoverRow(
                Date: fyStart == default ? DateTime.Today : fyStart,
                DocNumber: 0,
                BankTransactionId: null,
                TransactionNumber: null,
                Type: null,
                TypeLabel: "افتتاحیه",
                Direction: BankTransactionDirection.In,
                DirectionLabel: "افتتاحیه",
                Debit: account.LedgerAccount.OpeningDebit,
                Credit: account.LedgerAccount.OpeningCredit,
                RunningBalance: running,
                ReferenceNumber: null,
                Description: "مانده افتتاحیه دفتر حساب",
                PartyName: null,
                CounterpartyAccountName: null,
                AttachmentPath: null,
                IsCancelled: false,
                SourceType: "Opening",
                SourceId: null));
        }

        var toDate = to?.Date;
        foreach (var line in allLines)
        {
            var doc = line.Document!;
            if (from.HasValue && doc.Date.Date < from.Value.Date) continue;
            if (toDate.HasValue && doc.Date.Date > toDate.Value) continue;

            running += line.Debit - line.Credit;
            var dir = line.Debit >= line.Credit ? BankTransactionDirection.In : BankTransactionDirection.Out;

            bankTxns.TryGetValue(doc.Id, out var bt);
            BankTransactionType? txnType = bt?.Type ?? InferTypeFromDoc(doc, dir);
            if (typeFilter.HasValue && txnType != typeFilter.Value) continue;

            string? partyName = bt?.Party?.DisplayName
                ?? bt?.Customer?.Name
                ?? bt?.Supplier?.Name
                ?? (line.PartyId.HasValue && partyNames.TryGetValue(line.PartyId.Value, out var pn) ? pn : null)
                ?? (line.CustomerId.HasValue && customerNames.TryGetValue(line.CustomerId.Value, out var cn) ? cn : null)
                ?? (line.SupplierId.HasValue && supplierNames.TryGetValue(line.SupplierId.Value, out var sn) ? sn : null);

            string? refNumber = bt?.ReferenceNumber;
            string? attachment = bt?.AttachmentPath;

            if (doc.ReferenceType == "Receipt" && doc.ReferenceId.HasValue && receipts.TryGetValue(doc.ReferenceId.Value, out var rec))
            {
                partyName ??= rec.Customer?.Name ?? rec.Supplier?.Name;
                refNumber ??= rec.ReferenceNumber;
                attachment ??= rec.AttachmentPath;
            }
            else if (doc.ReferenceType == "Payment" && doc.ReferenceId.HasValue && payments.TryGetValue(doc.ReferenceId.Value, out var pay))
            {
                partyName ??= pay.Supplier?.Name ?? pay.Customer?.Name;
                refNumber ??= pay.ReferenceNumber;
                attachment ??= pay.AttachmentPath;
            }

            rows.Add(new BankTurnoverRow(
                Date: doc.Date,
                DocNumber: doc.DocumentNumber,
                BankTransactionId: bt?.Id,
                TransactionNumber: bt?.TransactionNumber,
                Type: txnType,
                TypeLabel: doc.ReversalOfDocumentId.HasValue
                    ? "سند برگشتی / ابطال"
                    : (txnType.HasValue ? BankHelper.TransactionTypeLabel(txnType.Value) : doc.ReferenceType ?? "سند حسابداری"),
                Direction: dir,
                DirectionLabel: BankHelper.DirectionLabel(dir),
                Debit: line.Debit,
                Credit: line.Credit,
                RunningBalance: running,
                ReferenceNumber: refNumber,
                Description: string.IsNullOrWhiteSpace(line.Description) ? doc.Description : line.Description,
                PartyName: partyName,
                CounterpartyAccountName: bt?.CounterpartyTreasuryAccount?.Name,
                AttachmentPath: attachment,
                IsCancelled: (bt?.IsCancelled ?? false) || doc.Status == DocumentStatus.Reversed,
                SourceType: doc.ReferenceType ?? "Document",
                SourceId: doc.ReferenceId ?? doc.Id));
        }

        return rows;
    }

    private static BankTransactionType? InferTypeFromDoc(AccountingDocument doc, BankTransactionDirection dir)
    {
        if (doc.ReversalOfDocumentId.HasValue) return BankTransactionType.Reversal;
        return doc.ReferenceType switch
        {
            "Receipt" => BankTransactionType.Receipt,
            "Payment" => BankTransactionType.Payment,
            "Transfer" => dir == BankTransactionDirection.In ? BankTransactionType.TransferIn : BankTransactionType.TransferOut,
            "Expense" => BankTransactionType.ExpensePayment,
            "Check" => dir == BankTransactionDirection.In ? BankTransactionType.CheckClear : BankTransactionType.CheckClear,
            "SalesInvoice" => BankTransactionType.Receipt,
            "PurchaseInvoice" => BankTransactionType.Payment,
            "SalesReturn" => BankTransactionType.Payment,
            "PurchaseReturn" => BankTransactionType.Receipt,
            "Income" => BankTransactionType.Receipt,
            _ => null,
        };
    }
}

public class BankOperationService
{
    private readonly string _dbPath;
    public BankOperationService(string dbPath) => _dbPath = dbPath;

    public BankTransaction Execute(BankOperationRequest req)
    {
        if (req.Amount <= 0m)
            throw new InvalidOperationException("مبلغ عملیات بانکی باید بزرگ‌تر از صفر باشد.");

        var description = string.IsNullOrWhiteSpace(req.Description)
            ? BankHelper.TransactionTypeLabel(req.Type)
            : req.Description.Trim();

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        BankHelper.EnsureUserAllowed(db, req.Username);
        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        var bankAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.BankAccountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی انتخاب‌شده یافت نشد.");
        BankHelper.EnsureAccountActive(bankAcc);

        var engine = new AccountingEngine();
        var refNumber = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim();
        var attachment = string.IsNullOrWhiteSpace(req.AttachmentPath) ? null : req.AttachmentPath.Trim();
        var createdBy = string.IsNullOrWhiteSpace(req.Username) ? "system" : req.Username;
        var now = DateTime.UtcNow;

        var journal = new List<AccountingEngine.JournalLine>();
        BankTransactionDirection direction;
        string docTitle;
        string docRefType;
        int? docRefId = null;
        int? receiptId = null;
        int? paymentId = null;
        int? expenseId = null;
        int? partyId = req.PartyId;
        int? customerId = req.CustomerId;
        int? supplierId = req.SupplierId;
        BankTransaction? pairedTransferIn = null;

        switch (req.Type)
        {
            case BankTransactionType.Receipt:
            {
                direction = BankTransactionDirection.In;
                var otherIncome = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4200");
                journal.Add(new(bankAcc.LedgerAccountId, req.Amount, 0m, description));
                journal.Add(new(otherIncome.Id, 0m, req.Amount, description));

                var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
                var receipt = new Receipt
                {
                    ReceiptNumber = recNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = description, ReferenceNumber = refNumber,
                    AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Receipts.Add(receipt);
                db.SaveChanges();
                receiptId = receipt.Id;
                docTitle = $"سند دریافت بانکی {recNo} - {bankAcc.Name}";
                docRefType = "Receipt";
                docRefId = receipt.Id;
                break;
            }
            case BankTransactionType.Payment:
            {
                direction = BankTransactionDirection.Out;
                var opExpense = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5200");
                journal.Add(new(opExpense.Id, req.Amount, 0m, description));
                journal.Add(new(bankAcc.LedgerAccountId, 0m, req.Amount, description));

                var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                var payment = new Payment
                {
                    PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = description, ReferenceNumber = refNumber,
                    AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Payments.Add(payment);
                db.SaveChanges();
                paymentId = payment.Id;
                docTitle = $"سند پرداخت بانکی {payNo} - {bankAcc.Name}";
                docRefType = "Payment";
                docRefId = payment.Id;
                break;
            }
            case BankTransactionType.CashDeposit:
            {
                direction = BankTransactionDirection.In;
                if (!req.CounterpartyTreasuryAccountId.HasValue)
                    throw new InvalidOperationException("برای واریز نقدی به بانک، انتخاب صندوق مبدأ الزامی است.");
                var cashAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.CounterpartyTreasuryAccountId.Value && t.Type == TreasuryAccountType.Cash)
                    ?? throw new InvalidOperationException("صندوق مبدأ یافت نشد.");
                BankHelper.EnsureAccountActive(cashAcc);
                if (cashAcc.Id == bankAcc.Id || cashAcc.LedgerAccountId == bankAcc.LedgerAccountId)
                    throw new InvalidOperationException("حساب مبدأ و مقصد نمی‌توانند یکسان باشند.");

                journal.Add(new(bankAcc.LedgerAccountId, req.Amount, 0m, $"واریز نقدی از {cashAcc.Name}: {description}"));
                journal.Add(new(cashAcc.LedgerAccountId, 0m, req.Amount, $"واریز نقدی به {bankAcc.Name}: {description}"));

                var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
                var pay = new Payment
                {
                    PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = cashAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.Cash, Description = $"واریز نقدی به {bankAcc.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                var rec = new Receipt
                {
                    ReceiptNumber = recNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.Cash, Description = $"واریز نقدی از {cashAcc.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Payments.Add(pay);
                db.Receipts.Add(rec);
                db.SaveChanges();
                paymentId = pay.Id;
                receiptId = rec.Id;
                docTitle = $"واریز نقدی از {cashAcc.Name} به {bankAcc.Name}";
                docRefType = "Transfer";
                docRefId = rec.Id;
                break;
            }
            case BankTransactionType.CashWithdrawal:
            {
                direction = BankTransactionDirection.Out;
                if (!req.CounterpartyTreasuryAccountId.HasValue)
                    throw new InvalidOperationException("برای برداشت نقدی از بانک، انتخاب صندوق مقصد الزامی است.");
                var cashAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.CounterpartyTreasuryAccountId.Value && t.Type == TreasuryAccountType.Cash)
                    ?? throw new InvalidOperationException("صندوق مقصد یافت نشد.");
                BankHelper.EnsureAccountActive(cashAcc);
                if (cashAcc.Id == bankAcc.Id || cashAcc.LedgerAccountId == bankAcc.LedgerAccountId)
                    throw new InvalidOperationException("حساب مبدأ و مقصد نمی‌توانند یکسان باشند.");

                journal.Add(new(cashAcc.LedgerAccountId, req.Amount, 0m, $"برداشت نقدی از {bankAcc.Name}: {description}"));
                journal.Add(new(bankAcc.LedgerAccountId, 0m, req.Amount, $"برداشت نقدی به {cashAcc.Name}: {description}"));

                var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
                var pay = new Payment
                {
                    PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.Cash, Description = $"برداشت نقدی به {cashAcc.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                var rec = new Receipt
                {
                    ReceiptNumber = recNo, Date = req.Date, TreasuryAccountId = cashAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.Cash, Description = $"برداشت نقدی از {bankAcc.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Payments.Add(pay);
                db.Receipts.Add(rec);
                db.SaveChanges();
                paymentId = pay.Id;
                receiptId = rec.Id;
                docTitle = $"برداشت نقدی از {bankAcc.Name} به {cashAcc.Name}";
                docRefType = "Transfer";
                docRefId = pay.Id;
                break;
            }
            case BankTransactionType.TransferOut:
            {
                direction = BankTransactionDirection.Out;
                if (!req.CounterpartyTreasuryAccountId.HasValue)
                    throw new InvalidOperationException("برای انتقال بین حساب‌ها، انتخاب حساب بانکی مقصد الزامی است.");
                var destBank = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.CounterpartyTreasuryAccountId.Value && t.Type == TreasuryAccountType.Bank)
                    ?? throw new InvalidOperationException("حساب بانکی مقصد یافت نشد.");
                BankHelper.EnsureAccountActive(destBank);
                if (destBank.Id == bankAcc.Id)
                    throw new InvalidOperationException("حساب بانکی مبدأ و مقصد نمی‌توانند یکسان باشند.");
                if (destBank.LedgerAccountId == bankAcc.LedgerAccountId)
                    throw new InvalidOperationException("حساب بانکی مبدأ و مقصد هر دو به یک حساب معین واحد متصل‌اند. لطفاً از حساب با کد معین مستقل استفاده کنید.");

                // Strictly asset-to-asset transfer: NEVER affects revenue or expense!
                journal.Add(new(destBank.LedgerAccountId, req.Amount, 0m, $"انتقال از {bankAcc.Name}: {description}"));
                journal.Add(new(bankAcc.LedgerAccountId, 0m, req.Amount, $"انتقال به {destBank.Name}: {description}"));

                var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
                var pay = new Payment
                {
                    PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال به {destBank.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                var rec = new Receipt
                {
                    ReceiptNumber = recNo, Date = req.Date, TreasuryAccountId = destBank.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال از {bankAcc.Name}: {description}",
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Payments.Add(pay);
                db.Receipts.Add(rec);
                db.SaveChanges();
                paymentId = pay.Id;
                receiptId = rec.Id;
                docTitle = $"انتقال بین بانکی از {bankAcc.Name} به {destBank.Name}";
                docRefType = "Transfer";
                docRefId = pay.Id;

                pairedTransferIn = new BankTransaction
                {
                    Date = req.Date,
                    TreasuryAccountId = destBank.Id,
                    CounterpartyTreasuryAccountId = bankAcc.Id,
                    Type = BankTransactionType.TransferIn,
                    Direction = BankTransactionDirection.In,
                    Amount = req.Amount,
                    ReferenceNumber = refNumber,
                    Description = $"انتقال از {bankAcc.Name}: {description}",
                    AttachmentPath = attachment,
                    ReceiptId = rec.Id,
                    FiscalYearId = req.FiscalYearId,
                    CreatedBy = createdBy,
                    CreatedAt = now,
                };
                break;
            }
            case BankTransactionType.ExpensePayment:
            {
                direction = BankTransactionDirection.Out;
                ExpenseCategory? category = null;
                if (req.ExpenseCategoryId.HasValue)
                {
                    category = db.ExpenseCategories.FirstOrDefault(c => c.Id == req.ExpenseCategoryId.Value)
                        ?? throw new InvalidOperationException("سرفصل هزینه انتخاب‌شده یافت نشد.");
                }
                var expenseLedgerId = category?.LedgerAccountId
                    ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5200").Id;

                journal.Add(new(expenseLedgerId, req.Amount, 0m, description));
                journal.Add(new(bankAcc.LedgerAccountId, 0m, req.Amount, description));

                if (category is not null)
                {
                    var expNo = db.Expenses.Max(e => (int?)e.ExpenseNumber) + 1 ?? 1;
                    var expense = new Expense
                    {
                        ExpenseNumber = expNo, Date = req.Date, CategoryId = category.Id,
                        TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                        Description = description, FiscalYearId = req.FiscalYearId,
                    };
                    db.Expenses.Add(expense);
                    db.SaveChanges();
                    expenseId = expense.Id;
                    docTitle = $"سند پرداخت هزینه {expNo} - {category.Name}";
                    docRefType = "Expense";
                    docRefId = expense.Id;
                }
                else
                {
                    var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                    var pay = new Payment
                    {
                        PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                        Type = ReceiptPaymentType.BankTransfer, Description = description,
                        ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                    };
                    db.Payments.Add(pay);
                    db.SaveChanges();
                    paymentId = pay.Id;
                    docTitle = $"سند پرداخت هزینه بانکی - {bankAcc.Name}";
                    docRefType = "Payment";
                    docRefId = pay.Id;
                }
                break;
            }
            case BankTransactionType.PartyReceipt:
            {
                direction = BankTransactionDirection.In;
                var (resolvedAccountId, resPartyId, resCustId, resSupId, partyName) =
                    ResolvePartySide(db, req.FiscalYearId, partyId, customerId, supplierId, isReceipt: true);
                partyId = resPartyId;
                customerId = resCustId;
                supplierId = resSupId;

                journal.Add(new(bankAcc.LedgerAccountId, req.Amount, 0m, $"دریافت از {partyName}: {description}"));
                journal.Add(new(resolvedAccountId, 0m, req.Amount, $"دریافت از {partyName}: {description}",
                    CustomerId: customerId, SupplierId: supplierId, PartyId: partyId));

                var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
                var rec = new Receipt
                {
                    ReceiptNumber = recNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = description,
                    CustomerId = customerId, SupplierId = supplierId,
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Receipts.Add(rec);
                db.SaveChanges();
                receiptId = rec.Id;
                docTitle = $"دریافت بانکی از {partyName} - شماره {recNo}";
                docRefType = "Receipt";
                docRefId = rec.Id;
                break;
            }
            case BankTransactionType.PartyPayment:
            {
                direction = BankTransactionDirection.Out;
                var (resolvedAccountId, resPartyId, resCustId, resSupId, partyName) =
                    ResolvePartySide(db, req.FiscalYearId, partyId, customerId, supplierId, isReceipt: false);
                partyId = resPartyId;
                customerId = resCustId;
                supplierId = resSupId;

                journal.Add(new(resolvedAccountId, req.Amount, 0m, $"پرداخت به {partyName}: {description}",
                    CustomerId: customerId, SupplierId: supplierId, PartyId: partyId));
                journal.Add(new(bankAcc.LedgerAccountId, 0m, req.Amount, $"پرداخت به {partyName}: {description}"));

                var payNo = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
                var pay = new Payment
                {
                    PaymentNumber = payNo, Date = req.Date, TreasuryAccountId = bankAcc.Id, Amount = req.Amount,
                    Type = ReceiptPaymentType.BankTransfer, Description = description,
                    CustomerId = customerId, SupplierId = supplierId,
                    ReferenceNumber = refNumber, AttachmentPath = attachment, FiscalYearId = req.FiscalYearId,
                };
                db.Payments.Add(pay);
                db.SaveChanges();
                paymentId = pay.Id;
                docTitle = $"پرداخت بانکی به {partyName} - شماره {payNo}";
                docRefType = "Payment";
                docRefId = pay.Id;
                break;
            }
            default:
                throw new InvalidOperationException("نوع عملیات بانکی پشتیبانی نمی‌شود.");
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var docNumber = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = engine.CreateDocument(docNumber, req.Date, docTitle, req.FiscalYearId, journal, isAutomatic: true, docRefType, docRefId);
        db.Documents.Add(doc);
        db.SaveChanges();

        var txnNo = BankHelper.NextBankTransactionNumber(db);
        var bankTxn = new BankTransaction
        {
            TransactionNumber = txnNo,
            Date = req.Date,
            TreasuryAccountId = bankAcc.Id,
            CounterpartyTreasuryAccountId = req.CounterpartyTreasuryAccountId,
            Type = req.Type,
            Direction = direction,
            Amount = req.Amount,
            ReferenceNumber = refNumber,
            Description = description,
            PartyId = partyId,
            CustomerId = customerId,
            SupplierId = supplierId,
            ExpenseCategoryId = req.ExpenseCategoryId,
            AttachmentPath = attachment,
            AccountingDocumentId = doc.Id,
            ReceiptId = receiptId,
            PaymentId = paymentId,
            ExpenseId = expenseId,
            FiscalYearId = req.FiscalYearId,
            CreatedBy = createdBy,
            CreatedAt = now,
        };
        db.BankTransactions.Add(bankTxn);
        db.SaveChanges();

        if (pairedTransferIn is not null)
        {
            pairedTransferIn.TransactionNumber = BankHelper.NextBankTransactionNumber(db);
            pairedTransferIn.AccountingDocumentId = doc.Id;
            pairedTransferIn.RelatedTransactionId = bankTxn.Id;
            db.BankTransactions.Add(pairedTransferIn);
            db.SaveChanges();
            bankTxn.RelatedTransactionId = pairedTransferIn.Id;
            db.SaveChanges();
        }

        BankHelper.LogAudit(db, req.Username, $"BankTxn.{req.Type}",
            $"ثبت عملیات بانکی شماره {txnNo} ({BankHelper.TransactionTypeLabel(req.Type)}) به مبلغ {req.Amount:N0} روی حساب «{bankAcc.Name}»");
        db.SaveChanges();
        tx.Commit();
        return bankTxn;
    }

    private static (int LedgerAccountId, int? PartyId, int? CustomerId, int? SupplierId, string Name) ResolvePartySide(
        NovinDbContext db, int fiscalYearId, int? partyId, int? customerId, int? supplierId, bool isReceipt)
    {
        Party? party = null;
        Customer? customer = null;
        Supplier? supplier = null;

        if (partyId.HasValue)
        {
            party = db.Parties.FirstOrDefault(p => p.Id == partyId.Value)
                ?? throw new InvalidOperationException("طرف حساب انتخاب‌شده یافت نشد.");
            if (!party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
            customer = db.Customers.FirstOrDefault(c => c.PartyId == party.Id);
            supplier = db.Suppliers.FirstOrDefault(s => s.PartyId == party.Id);
        }
        else if (customerId.HasValue)
        {
            customer = db.Customers.FirstOrDefault(c => c.Id == customerId.Value)
                ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
            if (!customer.IsActive)
                throw new InvalidOperationException($"مشتری «{customer.Name}» غیرفعال است.");
            if (customer.PartyId.HasValue)
                party = db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value);
            if (party is not null && !party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
        }
        else if (supplierId.HasValue)
        {
            supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId.Value)
                ?? throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده یافت نشد.");
            if (!supplier.IsActive)
                throw new InvalidOperationException($"تأمین‌کننده «{supplier.Name}» غیرفعال است.");
            if (supplier.PartyId.HasValue)
                party = db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value);
            if (party is not null && !party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
        }
        else
        {
            throw new InvalidOperationException("انتخاب طرف حساب الزامی است.");
        }

        int ledgerId;
        if (isReceipt)
        {
            if (customer is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
            else if (supplier is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
            else
                ledgerId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
        }
        else
        {
            if (supplier is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
            else if (customer is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
            else
                ledgerId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
        }

        var name = party?.DisplayName ?? customer?.Name ?? supplier?.Name ?? "طرف حساب";
        return (ledgerId, party?.Id, customer?.Id, supplier?.Id, name);
    }

    public List<BankTransactionListRow> GetTransactions(
        int fiscalYearId,
        int? bankId = null,
        int? treasuryAccountId = null,
        DateTime? from = null,
        DateTime? to = null,
        BankTransactionType? type = null,
        string? search = null,
        bool includeCancelled = true)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.BankTransactions
            .Include(t => t.TreasuryAccount).ThenInclude(a => a.Bank)
            .Include(t => t.CounterpartyTreasuryAccount)
            .Include(t => t.Party)
            .Include(t => t.Customer)
            .Include(t => t.Supplier)
            .Where(t => t.FiscalYearId == fiscalYearId);

        if (bankId.HasValue) q = q.Where(t => t.TreasuryAccount.BankId == bankId.Value);
        if (treasuryAccountId.HasValue) q = q.Where(t => t.TreasuryAccountId == treasuryAccountId.Value);
        if (from.HasValue) q = q.Where(t => t.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(t => t.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        if (type.HasValue) q = q.Where(t => t.Type == type.Value);
        if (!includeCancelled) q = q.Where(t => !t.IsCancelled);

        var list = q.OrderByDescending(t => t.Date).ThenByDescending(t => t.TransactionNumber).ToList();
        var docIds = list.Where(t => t.AccountingDocumentId.HasValue).Select(t => t.AccountingDocumentId!.Value).Distinct().ToList();
        var docNums = db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        var rows = list.Select(t =>
        {
            var partyName = t.Party?.DisplayName ?? t.Customer?.Name ?? t.Supplier?.Name;
            var docNum = t.AccountingDocumentId.HasValue && docNums.TryGetValue(t.AccountingDocumentId.Value, out var dn) ? dn : (int?)null;
            return new BankTransactionListRow(
                t,
                t.TreasuryAccount.Bank?.Name ?? t.TreasuryAccount.BankName ?? "—",
                t.TreasuryAccount.Name,
                t.CounterpartyTreasuryAccount?.Name,
                partyName,
                docNum,
                BankHelper.TransactionTypeLabel(t.Type),
                BankHelper.DirectionLabel(t.Direction));
        }).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = BankHelper.NormalizeDigits(search).Trim();
            rows = rows.Where(r =>
                r.Transaction.TransactionNumber.ToString().Contains(s, StringComparison.OrdinalIgnoreCase)
                || r.AccountName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || r.BankName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (r.Transaction.ReferenceNumber?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || r.Transaction.Description.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (r.PartyName?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || r.TypeLabel.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return rows;
    }

    public BankTransaction? GetById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.BankTransactions
            .Include(t => t.TreasuryAccount).ThenInclude(a => a.Bank)
            .Include(t => t.CounterpartyTreasuryAccount)
            .Include(t => t.Party)
            .Include(t => t.Customer)
            .Include(t => t.Supplier)
            .Include(t => t.ExpenseCategory)
            .FirstOrDefault(t => t.Id == id);
    }

    public AccountingDocument Cancel(int transactionId, DateTime cancelDate, string reason, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        BankHelper.EnsureUserAllowed(db, username);
        var txn = db.BankTransactions.FirstOrDefault(t => t.Id == transactionId)
            ?? throw new InvalidOperationException("تراکنش بانکی یافت نشد.");
        if (txn.IsCancelled)
            throw new InvalidOperationException("این تراکنش بانکی قبلاً ابطال شده است.");
        if (txn.Type == BankTransactionType.Reversal)
            throw new InvalidOperationException("امکان ابطال مجدد سند برگشتی وجود ندارد.");
        if (txn.Type is BankTransactionType.CheckDeposit or BankTransactionType.CheckClear or BankTransactionType.CheckBounce or BankTransactionType.CheckCash)
            throw new InvalidOperationException("عملیات مرتبط با چک باید از بخش مدیریت چک‌ها پیگیری و کنترل شود.");

        PostingGuards.EnsureFiscalYearOpen(db, txn.FiscalYearId);

        if (!txn.AccountingDocumentId.HasValue)
            throw new InvalidOperationException("سند حسابداری متصل به این تراکنش یافت نشد.");

        var originalDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == txn.AccountingDocumentId.Value)
            ?? throw new InvalidOperationException("سند حسابداری اصلی یافت نشد.");

        if (originalDoc.Status == DocumentStatus.Reversed || db.Documents.Any(d => d.ReversalOfDocumentId == originalDoc.Id))
            throw new InvalidOperationException("سند حسابداری این تراکنش قبلاً معکوس شده است.");

        var revNumber = PostingGuards.NextDocNumber(db, txn.FiscalYearId);
        var reversal = new AccountingEngine().CreateReversal(originalDoc, revNumber, cancelDate);
        originalDoc.Status = DocumentStatus.Reversed;
        db.Documents.Add(reversal);
        db.SaveChanges();

        var now = DateTime.UtcNow;
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال دستی توسط کاربر" : reason.Trim();
        txn.IsCancelled = true;
        txn.CancelledAt = now;
        txn.CancelReason = cleanReason;

        if (txn.ReceiptId.HasValue)
        {
            var r = db.Receipts.FirstOrDefault(x => x.Id == txn.ReceiptId.Value);
            if (r is not null) r.IsCancelled = true;
        }
        if (txn.PaymentId.HasValue)
        {
            var p = db.Payments.FirstOrDefault(x => x.Id == txn.PaymentId.Value);
            if (p is not null) p.IsCancelled = true;
        }

        if (txn.RelatedTransactionId.HasValue)
        {
            var paired = db.BankTransactions.FirstOrDefault(t => t.Id == txn.RelatedTransactionId.Value);
            if (paired is not null && !paired.IsCancelled)
            {
                paired.IsCancelled = true;
                paired.CancelledAt = now;
                paired.CancelReason = cleanReason;
                if (paired.ReceiptId.HasValue)
                {
                    var pr = db.Receipts.FirstOrDefault(x => x.Id == paired.ReceiptId.Value);
                    if (pr is not null) pr.IsCancelled = true;
                }
                if (paired.PaymentId.HasValue)
                {
                    var pp = db.Payments.FirstOrDefault(x => x.Id == paired.PaymentId.Value);
                    if (pp is not null) pp.IsCancelled = true;
                }
            }
        }

        BankHelper.LogAudit(db, username, "BankTxn.Cancel",
            $"ابطال تراکنش بانکی {txn.TransactionNumber} و صدور سند معکوس {revNumber} — علت: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
        return reversal;
    }
}

public class BankReconciliationService
{
    private readonly string _dbPath;
    public BankReconciliationService(string dbPath) => _dbPath = dbPath;

    public List<BankReconciliationEntry> GetEntries(
        int treasuryAccountId,
        DateTime? from = null,
        DateTime? to = null,
        BankReconciliationStatus? status = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.BankReconciliationEntries
            .Include(e => e.TreasuryAccount)
            .Include(e => e.MatchedBankTransaction)
            .Where(e => e.TreasuryAccountId == treasuryAccountId);
        if (from.HasValue) q = q.Where(e => e.StatementDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(e => e.StatementDate <= to.Value.Date.AddDays(1).AddTicks(-1));
        if (status.HasValue) q = q.Where(e => e.Status == status.Value);
        return q.OrderByDescending(e => e.StatementDate).ThenByDescending(e => e.Id).ToList();
    }

    /// <summary>
    /// Adds a manual bank statement row WITHOUT posting any accounting document.
    /// </summary>
    public BankReconciliationEntry AddStatementRow(
        int treasuryAccountId,
        DateTime statementDate,
        decimal amount,
        BankTransactionDirection direction,
        string? referenceNumber,
        string description,
        string? username = null)
    {
        if (amount <= 0m)
            throw new InvalidOperationException("مبلغ ردیف صورت‌حساب باید بیشتر از صفر باشد.");

        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var acc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == treasuryAccountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");

        var entry = new BankReconciliationEntry
        {
            TreasuryAccountId = acc.Id,
            StatementDate = statementDate.Date,
            Amount = amount,
            Direction = direction,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : BankHelper.NormalizeDigits(referenceNumber).Trim(),
            Description = (description ?? "").Trim(),
            Status = BankReconciliationStatus.Unmatched,
            CreatedAt = DateTime.UtcNow,
        };
        db.BankReconciliationEntries.Add(entry);
        db.SaveChanges();
        return entry;
    }

    public void DeleteStatementRow(int entryId, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var entry = db.BankReconciliationEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new InvalidOperationException("ردیف صورت‌حساب یافت نشد.");
        db.BankReconciliationEntries.Remove(entry);
        db.SaveChanges();
    }

    /// <summary>
    /// Matches unmatched statement rows against real app transactions by amount, direction,
    /// reference number, and date tolerance. NEVER posts any accounting document.
    /// </summary>
    public int AutoMatch(int fiscalYearId, int treasuryAccountId, int dateToleranceDays = 3, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);

        var account = db.TreasuryAccounts.FirstOrDefault(t => t.Id == treasuryAccountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("حساب بانکی یافت نشد.");

        var unmatchedEntries = db.BankReconciliationEntries
            .Where(e => e.TreasuryAccountId == treasuryAccountId && e.Status == BankReconciliationStatus.Unmatched)
            .OrderBy(e => e.StatementDate)
            .ToList();
        if (unmatchedEntries.Count == 0) return 0;

        var usedTxnIds = db.BankReconciliationEntries
            .Where(e => e.TreasuryAccountId == treasuryAccountId && e.MatchedBankTransactionId != null)
            .Select(e => e.MatchedBankTransactionId!.Value)
            .ToHashSet();
        var usedLineIds = db.BankReconciliationEntries
            .Where(e => e.TreasuryAccountId == treasuryAccountId && e.MatchedDocumentLineId != null)
            .Select(e => e.MatchedDocumentLineId!.Value)
            .ToHashSet();

        var bankTxns = db.BankTransactions
            .Where(t => t.FiscalYearId == fiscalYearId && t.TreasuryAccountId == treasuryAccountId && !t.IsCancelled)
            .ToList();

        var docLines = db.DocumentLines
            .Include(l => l.Document)
            .Where(l => l.AccountId == account.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && l.Document!.Status == DocumentStatus.Posted)
            .ToList();

        var matchedCount = 0;
        foreach (var entry in unmatchedEntries)
        {
            // Priority 1: Exact amount + direction + tracking/reference number against BankTransaction
            BankTransaction? bestTxn = null;
            if (!string.IsNullOrWhiteSpace(entry.ReferenceNumber))
            {
                bestTxn = bankTxns.FirstOrDefault(t =>
                    !usedTxnIds.Contains(t.Id)
                    && t.Direction == entry.Direction
                    && t.Amount == entry.Amount
                    && string.Equals(t.ReferenceNumber, entry.ReferenceNumber, StringComparison.OrdinalIgnoreCase));
            }

            // Priority 2: Exact amount + direction + date within tolerance against BankTransaction
            bestTxn ??= bankTxns
                .Where(t => !usedTxnIds.Contains(t.Id)
                            && t.Direction == entry.Direction
                            && t.Amount == entry.Amount
                            && Math.Abs((t.Date.Date - entry.StatementDate.Date).TotalDays) <= dateToleranceDays)
                .OrderBy(t => Math.Abs((t.Date.Date - entry.StatementDate.Date).TotalDays))
                .FirstOrDefault();

            if (bestTxn is not null)
            {
                entry.MatchedBankTransactionId = bestTxn.Id;
                entry.Status = BankReconciliationStatus.Matched;
                entry.ReviewedAt = DateTime.UtcNow;
                entry.ReviewedBy = username ?? "system";
                usedTxnIds.Add(bestTxn.Id);
                matchedCount++;
                continue;
            }

            // Fallback: Match directly against posted ledger document lines (e.g., Sales/Purchase invoice payments)
            var matchedLine = docLines
                .Where(l => !usedLineIds.Contains(l.Id)
                            && (entry.Direction == BankTransactionDirection.In ? l.Debit == entry.Amount && l.Credit == 0m : l.Credit == entry.Amount && l.Debit == 0m)
                            && Math.Abs((l.Document!.Date.Date - entry.StatementDate.Date).TotalDays) <= dateToleranceDays)
                .OrderBy(l => Math.Abs((l.Document!.Date.Date - entry.StatementDate.Date).TotalDays))
                .FirstOrDefault();

            if (matchedLine is not null)
            {
                entry.MatchedDocumentLineId = matchedLine.Id;
                entry.Status = BankReconciliationStatus.Matched;
                entry.ReviewedAt = DateTime.UtcNow;
                entry.ReviewedBy = username ?? "system";
                usedLineIds.Add(matchedLine.Id);
                matchedCount++;
            }
        }

        if (matchedCount > 0)
            db.SaveChanges();
        return matchedCount;
    }

    public void ManualMatch(int entryId, int? bankTransactionId, int? documentLineId, string? note = null, string? username = null)
    {
        if (!bankTransactionId.HasValue && !documentLineId.HasValue)
            throw new InvalidOperationException("یک تراکنش سیستم یا ردیف سند حسابداری برای تطبیق انتخاب کنید.");

        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var entry = db.BankReconciliationEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new InvalidOperationException("ردیف صورت‌حساب یافت نشد.");

        entry.MatchedBankTransactionId = bankTransactionId;
        entry.MatchedDocumentLineId = documentLineId;
        entry.Status = BankReconciliationStatus.Matched;
        entry.ReviewedNote = string.IsNullOrWhiteSpace(note) ? entry.ReviewedNote : note.Trim();
        entry.ReviewedAt = DateTime.UtcNow;
        entry.ReviewedBy = username ?? "system";
        db.SaveChanges();
    }

    public void Unmatch(int entryId, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var entry = db.BankReconciliationEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new InvalidOperationException("ردیف صورت‌حساب یافت نشد.");
        entry.MatchedBankTransactionId = null;
        entry.MatchedDocumentLineId = null;
        entry.Status = BankReconciliationStatus.Unmatched;
        entry.ReviewedAt = DateTime.UtcNow;
        entry.ReviewedBy = username ?? "system";
        db.SaveChanges();
    }

    public void MarkDiscrepancyReviewed(int entryId, string note, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        BankHelper.EnsureUserAllowed(db, username);
        var entry = db.BankReconciliationEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new InvalidOperationException("ردیف صورت‌حساب یافت نشد.");
        entry.Status = BankReconciliationStatus.ReviewedDiscrepancy;
        entry.ReviewedNote = string.IsNullOrWhiteSpace(note) ? "بررسی و تأیید شده" : note.Trim();
        entry.ReviewedAt = DateTime.UtcNow;
        entry.ReviewedBy = username ?? "system";
        BankHelper.LogAudit(db, username, "BankRecon.Review", $"تأیید بررسی اختلاف صورت‌حساب ردیف {entry.Id}: {entry.ReviewedNote}");
        db.SaveChanges();
    }

    /// <summary>
    /// Creates a real accounting adjustment ONLY upon explicit user confirmation.
    /// </summary>
    public BankTransaction PostConfirmedAdjustment(
        int entryId,
        int fiscalYearId,
        BankTransactionType adjustmentType,
        int? expenseCategoryId,
        int? partyId,
        string? description,
        string? username = null)
    {
        BankReconciliationEntry entry;
        using (var db = new NovinDbContext(_dbPath))
        {
            entry = db.BankReconciliationEntries.FirstOrDefault(e => e.Id == entryId)
                ?? throw new InvalidOperationException("ردیف صورت‌حساب یافت نشد.");
            if (entry.Status == BankReconciliationStatus.Matched)
                throw new InvalidOperationException("این ردیف قبلاً تطبیق داده شده است.");
        }

        var opService = new BankOperationService(_dbPath);
        var desc = string.IsNullOrWhiteSpace(description)
            ? $"سند اصلاحی مغایرت‌گیری: {entry.Description}"
            : description.Trim();

        var txn = opService.Execute(new BankOperationRequest(
            FiscalYearId: fiscalYearId,
            Date: entry.StatementDate,
            Type: adjustmentType,
            BankAccountId: entry.TreasuryAccountId,
            Amount: entry.Amount,
            Description: desc,
            ReferenceNumber: entry.ReferenceNumber,
            PartyId: partyId,
            ExpenseCategoryId: expenseCategoryId,
            Username: username));

        using (var db = new NovinDbContext(_dbPath))
        {
            var e = db.BankReconciliationEntries.First(x => x.Id == entryId);
            e.MatchedBankTransactionId = txn.Id;
            e.Status = BankReconciliationStatus.Matched;
            e.ReviewedNote = $"اصلاحیه با تراکنش شماره {txn.TransactionNumber} ثبت شد.";
            e.ReviewedAt = DateTime.UtcNow;
            e.ReviewedBy = username ?? "system";
            db.SaveChanges();
        }
        return txn;
    }

    public List<BankTransaction> GetUnmatchedSystemTransactions(int fiscalYearId, int treasuryAccountId)
    {
        using var db = new NovinDbContext(_dbPath);
        var matchedIds = db.BankReconciliationEntries
            .Where(e => e.TreasuryAccountId == treasuryAccountId && e.MatchedBankTransactionId != null)
            .Select(e => e.MatchedBankTransactionId!.Value)
            .ToHashSet();

        return db.BankTransactions
            .Where(t => t.FiscalYearId == fiscalYearId
                        && t.TreasuryAccountId == treasuryAccountId
                        && !t.IsCancelled
                        && !matchedIds.Contains(t.Id))
            .OrderByDescending(t => t.Date)
            .ToList();
    }
}

public class BankReportService
{
    private readonly string _dbPath;
    public BankReportService(string dbPath) => _dbPath = dbPath;

    public List<BankTurnoverRow> GetAccountTurnoverReport(int fiscalYearId, int treasuryAccountId, DateTime? from, DateTime? to, BankTransactionType? type = null) =>
        new BankService(_dbPath).GetAccountTurnover(fiscalYearId, treasuryAccountId, from, to, type);

    public List<BankAccountSummaryRow> GetAllBankBalancesReport(int fiscalYearId, int? bankId = null) =>
        new BankService(_dbPath).GetBankAccountsWithSummary(fiscalYearId, includeInactive: true, bankId: bankId);

    public List<BankReceiptPaymentReportRow> GetReceiptsAndPaymentsReport(
        int fiscalYearId, int? bankId = null, int? treasuryAccountId = null, DateTime? from = null, DateTime? to = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var bankAccounts = db.TreasuryAccounts.Include(t => t.Bank)
            .Where(t => t.Type == TreasuryAccountType.Bank)
            .ToList();
        if (bankId.HasValue) bankAccounts = bankAccounts.Where(a => a.BankId == bankId.Value).ToList();
        if (treasuryAccountId.HasValue) bankAccounts = bankAccounts.Where(a => a.Id == treasuryAccountId.Value).ToList();
        var ids = bankAccounts.Select(a => a.Id).ToHashSet();

        var recQ = db.Receipts.Include(r => r.TreasuryAccount).ThenInclude(a => a.Bank).Include(r => r.Customer).Include(r => r.Supplier)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled && ids.Contains(r.TreasuryAccountId));
        var payQ = db.Payments.Include(p => p.TreasuryAccount).ThenInclude(a => a.Bank).Include(p => p.Customer).Include(p => p.Supplier)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled && ids.Contains(p.TreasuryAccountId));

        if (from.HasValue)
        {
            recQ = recQ.Where(r => r.Date >= from.Value.Date);
            payQ = payQ.Where(p => p.Date >= from.Value.Date);
        }
        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1).AddTicks(-1);
            recQ = recQ.Where(r => r.Date <= end);
            payQ = payQ.Where(p => p.Date <= end);
        }

        var rows = new List<BankReceiptPaymentReportRow>();
        foreach (var r in recQ.ToList())
        {
            rows.Add(new BankReceiptPaymentReportRow(
                r.Date, "دریافت", r.ReceiptNumber,
                r.TreasuryAccount.Bank?.Name ?? r.TreasuryAccount.BankName ?? "—",
                r.TreasuryAccount.Name,
                r.Customer?.Name ?? r.Supplier?.Name,
                r.ReferenceNumber, r.Amount, 0m, r.Description));
        }
        foreach (var p in payQ.ToList())
        {
            rows.Add(new BankReceiptPaymentReportRow(
                p.Date, "پرداخت", p.PaymentNumber,
                p.TreasuryAccount.Bank?.Name ?? p.TreasuryAccount.BankName ?? "—",
                p.TreasuryAccount.Name,
                p.Supplier?.Name ?? p.Customer?.Name,
                p.ReferenceNumber, 0m, p.Amount, p.Description));
        }
        return rows.OrderByDescending(x => x.Date).ThenBy(x => x.Number).ToList();
    }

    public List<BankTransferReportRow> GetTransfersReport(int fiscalYearId, int? treasuryAccountId = null, DateTime? from = null, DateTime? to = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.BankTransactions
            .Include(t => t.TreasuryAccount)
            .Include(t => t.CounterpartyTreasuryAccount)
            .Where(t => t.FiscalYearId == fiscalYearId
                        && (t.Type == BankTransactionType.TransferOut || t.Type == BankTransactionType.CashDeposit || t.Type == BankTransactionType.CashWithdrawal));
        if (treasuryAccountId.HasValue)
            q = q.Where(t => t.TreasuryAccountId == treasuryAccountId.Value || t.CounterpartyTreasuryAccountId == treasuryAccountId.Value);
        if (from.HasValue) q = q.Where(t => t.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(t => t.Date <= to.Value.Date.AddDays(1).AddTicks(-1));

        var list = q.OrderByDescending(t => t.Date).ThenByDescending(t => t.TransactionNumber).ToList();
        var docIds = list.Where(t => t.AccountingDocumentId.HasValue).Select(t => t.AccountingDocumentId!.Value).Distinct().ToList();
        var docNums = db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        return list.Select(t =>
        {
            var fromName = t.Type == BankTransactionType.CashDeposit
                ? (t.CounterpartyTreasuryAccount?.Name ?? "صندوق")
                : t.TreasuryAccount.Name;
            var toName = t.Type == BankTransactionType.CashDeposit
                ? t.TreasuryAccount.Name
                : (t.CounterpartyTreasuryAccount?.Name ?? "—");
            int? dn = t.AccountingDocumentId.HasValue && docNums.TryGetValue(t.AccountingDocumentId.Value, out var d) ? d : null;
            return new BankTransferReportRow(t.Date, t.TransactionNumber, fromName, toName, t.Amount, t.ReferenceNumber, t.Description, dn, t.IsCancelled);
        }).ToList();
    }

    public List<BankDailySummaryRow> GetDailySummaryReport(int fiscalYearId, int? treasuryAccountId = null, DateTime? from = null, DateTime? to = null)
    {
        var txns = new BankOperationService(_dbPath)
            .GetTransactions(fiscalYearId, treasuryAccountId: treasuryAccountId, from: from, to: to, includeCancelled: false);
        return txns
            .GroupBy(t => t.Transaction.Date.Date)
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var totalIn = g.Where(x => x.Transaction.Direction == BankTransactionDirection.In).Sum(x => x.Transaction.Amount);
                var totalOut = g.Where(x => x.Transaction.Direction == BankTransactionDirection.Out).Sum(x => x.Transaction.Amount);
                return new BankDailySummaryRow(g.Key, BankHelper.FormatJalali(g.Key), g.Count(), totalIn, totalOut, totalIn - totalOut);
            }).ToList();
    }

    public List<BankMonthlySummaryRow> GetMonthlySummaryReport(int fiscalYearId, int? treasuryAccountId = null, DateTime? from = null, DateTime? to = null)
    {
        var monthNames = new[] { "", "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        var txns = new BankOperationService(_dbPath)
            .GetTransactions(fiscalYearId, treasuryAccountId: treasuryAccountId, from: from, to: to, includeCancelled: false);

        return txns
            .GroupBy(t =>
            {
                var (y, m, _) = PersianCalendarHelper.ToJalali(t.Transaction.Date);
                return (y, m);
            })
            .OrderByDescending(g => g.Key.y).ThenByDescending(g => g.Key.m)
            .Select(g =>
            {
                var totalIn = g.Where(x => x.Transaction.Direction == BankTransactionDirection.In).Sum(x => x.Transaction.Amount);
                var totalOut = g.Where(x => x.Transaction.Direction == BankTransactionDirection.Out).Sum(x => x.Transaction.Amount);
                var label = $"{monthNames[g.Key.m]} {PersianNumberHelper.ToPersianDigits(g.Key.y.ToString())}";
                return new BankMonthlySummaryRow(g.Key.y, g.Key.m, label, g.Count(), totalIn, totalOut, totalIn - totalOut);
            }).ToList();
    }

    public List<BankTransactionListRow> GetByBankReport(int fiscalYearId, int? bankId, DateTime? from, DateTime? to) =>
        new BankOperationService(_dbPath).GetTransactions(fiscalYearId, bankId: bankId, from: from, to: to);

    public List<BankTransactionListRow> GetByPartyReport(int fiscalYearId, int? partyId, DateTime? from, DateTime? to)
    {
        var all = new BankOperationService(_dbPath).GetTransactions(fiscalYearId, from: from, to: to);
        if (partyId.HasValue)
            return all.Where(x => x.Transaction.PartyId == partyId.Value).ToList();
        return all.Where(x => x.Transaction.PartyId != null || x.Transaction.CustomerId != null || x.Transaction.SupplierId != null).ToList();
    }

    public List<BankCheckReportRow> GetBankChecksReport(int fiscalYearId, int? treasuryAccountId = null, DateTime? from = null, DateTime? to = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Checks
            .Include(c => c.TreasuryAccount)
            .Include(c => c.Customer)
            .Include(c => c.Supplier)
            .Include(c => c.StatusHistory)
            .Where(c => c.FiscalYearId == fiscalYearId && c.TreasuryAccountId != null);
        if (treasuryAccountId.HasValue) q = q.Where(c => c.TreasuryAccountId == treasuryAccountId.Value);
        if (from.HasValue) q = q.Where(c => c.DueDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(c => c.DueDate <= to.Value.Date.AddDays(1).AddTicks(-1));

        return q.OrderBy(c => c.DueDate).ToList().Select(c => new BankCheckReportRow(
            c,
            c.TreasuryAccount?.Name ?? "—",
            c.Customer?.Name ?? c.Supplier?.Name ?? "—",
            c.Type == CheckType.Received ? "دریافتی" : "پرداختنی",
            BankHelper.CheckStatusLabel(c.Status),
            c.StatusHistory.Count)).ToList();
    }
}

/// <summary>
/// Zero-dependency Excel export (SpreadsheetML .xls with UTF-8 RTL worksheet + CSV UTF-8 BOM).
/// </summary>
public static class BankExcelExporter
{
    public static void ExportToExcelXml(string filePath, string sheetTitle, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows)
    {
        var safeSheet = string.Concat((sheetTitle ?? "Report").Take(30)).Replace("/", "-").Replace("\\", "-");
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<?mso-application progid=\"Excel.Sheet\"?>");
        sb.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
        sb.AppendLine(" <Styles>");
        sb.AppendLine("  <Style ss:ID=\"Header\"><Font ss:Bold=\"1\" ss:Color=\"#FFFFFF\"/><Interior ss:Color=\"#0F254E\" ss:Pattern=\"Solid\"/><Alignment ss:Horizontal=\"Center\" ss:ReadingOrder=\"RightToLeft\"/></Style>");
        sb.AppendLine("  <Style ss:ID=\"Cell\"><Alignment ss:Horizontal=\"Right\" ss:ReadingOrder=\"RightToLeft\"/></Style>");
        sb.AppendLine("  <Style ss:ID=\"Num\"><NumberFormat ss:Format=\"#,##0\"/><Alignment ss:Horizontal=\"Center\"/></Style>");
        sb.AppendLine(" </Styles>");
        sb.AppendLine($" <Worksheet ss:Name=\"{EscapeXml(safeSheet)}\">");
        sb.AppendLine("  <Table>");

        sb.AppendLine("   <Row>");
        foreach (var h in headers)
            sb.AppendLine($"    <Cell ss:StyleID=\"Header\"><Data ss:Type=\"String\">{EscapeXml(h)}</Data></Cell>");
        sb.AppendLine("   </Row>");

        foreach (var row in rows)
        {
            sb.AppendLine("   <Row>");
            foreach (var val in row)
            {
                if (val is decimal d)
                    sb.AppendLine($"    <Cell ss:StyleID=\"Num\"><Data ss:Type=\"Number\">{d.ToString(CultureInfo.InvariantCulture)}</Data></Cell>");
                else if (val is int i)
                    sb.AppendLine($"    <Cell ss:StyleID=\"Num\"><Data ss:Type=\"Number\">{i}</Data></Cell>");
                else if (val is double dbl)
                    sb.AppendLine($"    <Cell ss:StyleID=\"Num\"><Data ss:Type=\"Number\">{dbl.ToString(CultureInfo.InvariantCulture)}</Data></Cell>");
                else
                    sb.AppendLine($"    <Cell ss:StyleID=\"Cell\"><Data ss:Type=\"String\">{EscapeXml(val?.ToString() ?? "")}</Data></Cell>");
            }
            sb.AppendLine("   </Row>");
        }

        sb.AppendLine("  </Table>");
        sb.AppendLine("  <WorksheetOptions xmlns=\"urn:schemas-microsoft-com:office:excel\"><DisplayRightToLeft/></WorksheetOptions>");
        sb.AppendLine(" </Worksheet>");
        sb.AppendLine("</Workbook>");

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void ExportToCsv(string filePath, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers.Select(CsvCell)));
        foreach (var row in rows)
            sb.AppendLine(string.Join(",", row.Select(v => CsvCell(v?.ToString() ?? ""))));
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string EscapeXml(string s) => SecurityElement.Escape(s) ?? "";

    private static string CsvCell(string s) =>
        "\"" + s.Replace("\"", "\"\"") + "\"";
}
