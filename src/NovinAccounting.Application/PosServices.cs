using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record PosTerminalUpsertRequest(
    int? Id,
    string Name,
    PosPspType PspType,
    string? Brand,
    string? Model,
    string TerminalId,
    string? MerchantId,
    string? SerialNumber,
    int TreasuryAccountId,
    PosConnectionType ConnectionType,
    string? IpAddress,
    int? Port,
    string? ComPort,
    string? LocalServiceUrl,
    string? SdkDllPath,
    string? PlainSecretCredential,
    bool ClearCredential,
    int TimeoutSeconds,
    bool IsActive,
    bool IsDefault,
    string? Notes);

public sealed record PosTerminalListRow(
    PosTerminal Terminal,
    string BankName,
    string BankAccountName,
    string PspDisplayName,
    string ConnectionLabel,
    string StatusLabel,
    int TransactionCount,
    decimal SucceededTotal);

public sealed record PosTransactionListRow(
    PosTransaction Transaction,
    string BankName,
    string BankAccountName,
    string PspDisplayName,
    string StatusLabel,
    string TypeLabel,
    int? SalesInvoiceNumber,
    int? ReceiptNumber,
    int? DocumentNumber);

public sealed record PosTerminalTurnoverRow(
    int PosTerminalId,
    string TerminalName,
    string TerminalId,
    string PspDisplayName,
    string BankAccountName,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    int CancelledCount,
    int UnknownCount,
    decimal SucceededTotal);

public sealed record PosGroupSummaryRow(
    string GroupKey,
    string GroupLabel,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    int UnknownCount,
    decimal SucceededTotal);

public sealed record PosPeriodSummaryRow(
    string PeriodLabel,
    DateTime SortDate,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    int UnknownCount,
    decimal SucceededTotal);

public class PosTerminalService
{
    private readonly string _dbPath;
    private readonly string? _keyFilePath;

    public PosTerminalService(string dbPath, string? keyFilePath = null)
    {
        _dbPath = dbPath;
        _keyFilePath = keyFilePath ?? Path.Combine(Path.GetDirectoryName(dbPath) ?? AppContext.BaseDirectory, ".poskey");
    }

    public List<PosTerminal> GetTerminals(bool includeInactive = true)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.PosTerminals
            .Include(t => t.TreasuryAccount)
            .ThenInclude(a => a.Bank)
            .AsQueryable();
        if (!includeInactive) q = q.Where(t => t.IsActive && t.TreasuryAccount.IsActive);
        return q.OrderByDescending(t => t.IsDefault).ThenByDescending(t => t.IsActive).ThenBy(t => t.Name).ToList();
    }

    public List<PosTerminalListRow> GetTerminalRows(bool includeInactive = true)
    {
        using var db = new NovinDbContext(_dbPath);
        var terminals = db.PosTerminals
            .Include(t => t.TreasuryAccount)
            .ThenInclude(a => a.Bank)
            .Where(t => includeInactive || (t.IsActive && t.TreasuryAccount.IsActive))
            .OrderByDescending(t => t.IsDefault).ThenByDescending(t => t.IsActive).ThenBy(t => t.Name)
            .ToList();

        var stats = db.PosTransactions
            .GroupBy(x => x.PosTerminalId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Count: g.Count(),
                    SucceededTotal: g.Where(x => x.Status == PosTransactionStatus.Succeeded && x.TransactionType == PosTransactionType.Purchase).Sum(x => x.Amount)));

        return terminals.Select(t =>
        {
            var (count, total) = stats.TryGetValue(t.Id, out var s) ? s : (0, 0m);
            var bankName = t.TreasuryAccount?.Bank?.Name ?? t.TreasuryAccount?.BankName ?? "—";
            return new PosTerminalListRow(
                t,
                bankName,
                t.TreasuryAccount?.Name ?? "—",
                PosHelper.PspLabel(t.PspType),
                PosHelper.ConnectionTypeLabel(t.ConnectionType),
                PosHelper.ConnectionStatusLabel(t.LastConnectionStatus),
                count,
                total);
        }).ToList();
    }

    public PosTerminal? GetById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PosTerminals
            .Include(t => t.TreasuryAccount)
            .ThenInclude(a => a.Bank)
            .FirstOrDefault(t => t.Id == id);
    }

    public PosTerminal? GetDefaultActiveTerminal()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PosTerminals
            .Include(t => t.TreasuryAccount)
            .ThenInclude(a => a.Bank)
            .Where(t => t.IsActive && t.TreasuryAccount.IsActive)
            .OrderByDescending(t => t.IsDefault)
            .ThenBy(t => t.Id)
            .FirstOrDefault();
    }

    public PosTerminal Save(PosTerminalUpsertRequest req)
    {
        var name = req.Name?.Trim() ?? "";
        var termId = BankHelper.NormalizeDigits(req.TerminalId).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("نام دستگاه کارتخوان الزامی است.");
        if (string.IsNullOrWhiteSpace(termId))
            throw new InvalidOperationException("شماره ترمینال (Terminal ID) الزامی است.");
        if (req.Port.HasValue && req.Port.Value is < 1 or > 65535)
            throw new InvalidOperationException("شماره Port باید بین ۱ تا ۶۵۵۳۵ باشد.");
        if (req.ConnectionType == PosConnectionType.LocalService && !string.IsNullOrWhiteSpace(req.LocalServiceUrl))
        {
            if (!Uri.TryCreate(req.LocalServiceUrl.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                throw new InvalidOperationException("آدرس سرویس واسط محلی باید یک نشانی http/https معتبر باشد.");
        }

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var bankAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.TreasuryAccountId && t.Type == TreasuryAccountType.Bank)
            ?? throw new InvalidOperationException("هر دستگاه کارتخوان باید به یک حساب بانکی معتبر متصل باشد.");
        if (!bankAcc.IsActive)
            throw new InvalidOperationException($"حساب بانکی «{bankAcc.Name}» غیرفعال است و نمی‌توان کارتخوان را به آن متصل کرد.");

        var dupName = db.PosTerminals.Any(t => t.Name == name && (!req.Id.HasValue || t.Id != req.Id.Value));
        if (dupName)
            throw new InvalidOperationException($"دستگاه کارتخوان دیگری با نام «{name}» قبلاً ثبت شده است.");

        PosTerminal entity;
        if (req.Id.HasValue)
        {
            entity = db.PosTerminals.FirstOrDefault(t => t.Id == req.Id.Value)
                ?? throw new InvalidOperationException("دستگاه کارتخوان انتخاب‌شده یافت نشد.");
        }
        else
        {
            entity = new PosTerminal { CreatedAt = DateTime.UtcNow };
            db.PosTerminals.Add(entity);
        }

        entity.Name = name;
        entity.PspType = req.PspType;
        entity.Brand = string.IsNullOrWhiteSpace(req.Brand) ? null : req.Brand.Trim();
        entity.Model = string.IsNullOrWhiteSpace(req.Model) ? null : req.Model.Trim();
        entity.TerminalId = termId;
        entity.MerchantId = string.IsNullOrWhiteSpace(req.MerchantId) ? null : BankHelper.NormalizeDigits(req.MerchantId).Trim();
        entity.SerialNumber = string.IsNullOrWhiteSpace(req.SerialNumber) ? null : req.SerialNumber.Trim();
        entity.TreasuryAccountId = bankAcc.Id;
        entity.ConnectionType = req.ConnectionType;
        entity.IpAddress = string.IsNullOrWhiteSpace(req.IpAddress) ? null : BankHelper.NormalizeDigits(req.IpAddress).Trim();
        entity.Port = req.Port;
        entity.ComPort = string.IsNullOrWhiteSpace(req.ComPort) ? null : req.ComPort.Trim();
        entity.LocalServiceUrl = string.IsNullOrWhiteSpace(req.LocalServiceUrl) ? null : req.LocalServiceUrl.Trim();
        entity.SdkDllPath = string.IsNullOrWhiteSpace(req.SdkDllPath) ? null : req.SdkDllPath.Trim();
        entity.TimeoutSeconds = Math.Clamp(req.TimeoutSeconds <= 0 ? 90 : req.TimeoutSeconds, 15, 300);
        entity.IsActive = req.IsActive;
        entity.IsDefault = req.IsActive && req.IsDefault;
        entity.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        if (req.ClearCredential)
            entity.ProtectedCredentials = null;
        else if (!string.IsNullOrWhiteSpace(req.PlainSecretCredential))
            entity.ProtectedCredentials = PosCredentialProtector.Protect(req.PlainSecretCredential, _keyFilePath);

        db.SaveChanges();

        if (entity.IsDefault)
        {
            var others = db.PosTerminals.Where(t => t.Id != entity.Id && t.IsDefault).ToList();
            foreach (var o in others)
                o.IsDefault = false;
            db.SaveChanges();
        }
        else if (!db.PosTerminals.Any(t => t.IsActive && t.IsDefault) && entity.IsActive)
        {
            // Keep first active terminal as default automatically if none exists.
            entity.IsDefault = true;
            db.SaveChanges();
        }

        tx.Commit();
        return entity;
    }

    public void SetActive(int terminalId, bool isActive)
    {
        using var db = new NovinDbContext(_dbPath);
        var t = db.PosTerminals.FirstOrDefault(x => x.Id == terminalId)
            ?? throw new InvalidOperationException("دستگاه کارتخوان یافت نشد.");
        t.IsActive = isActive;
        if (!isActive) t.IsDefault = false;
        t.UpdatedAt = DateTime.UtcNow;
        db.SaveChanges();

        if (!isActive && !db.PosTerminals.Any(x => x.IsActive && x.IsDefault))
        {
            var next = db.PosTerminals.Where(x => x.IsActive).OrderBy(x => x.Id).FirstOrDefault();
            if (next is not null)
            {
                next.IsDefault = true;
                db.SaveChanges();
            }
        }
    }

    public void SetDefault(int terminalId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var t = db.PosTerminals.Include(x => x.TreasuryAccount).FirstOrDefault(x => x.Id == terminalId)
            ?? throw new InvalidOperationException("دستگاه کارتخوان یافت نشد.");
        if (!t.IsActive)
            throw new InvalidOperationException("کارتخوان غیرفعال را نمی‌توان به‌عنوان پیش‌فرض انتخاب کرد.");
        if (!t.TreasuryAccount.IsActive)
            throw new InvalidOperationException("حساب بانکی متصل به این کارتخوان غیرفعال است.");

        foreach (var other in db.PosTerminals.Where(x => x.IsDefault))
            other.IsDefault = false;
        t.IsDefault = true;
        t.UpdatedAt = DateTime.UtcNow;
        db.SaveChanges();
        tx.Commit();
    }

    /// <summary>
    /// Deletes a terminal only if it has no transaction history; otherwise disables it safely
    /// to preserve historical transaction and audit records.
    /// </summary>
    public bool DeleteOrDisable(int terminalId, out string message)
    {
        using var db = new NovinDbContext(_dbPath);
        var t = db.PosTerminals.FirstOrDefault(x => x.Id == terminalId)
            ?? throw new InvalidOperationException("دستگاه کارتخوان یافت نشد.");

        var hasTxns = db.PosTransactions.Any(x => x.PosTerminalId == terminalId);
        var hasReceipts = db.Receipts.Any(x => x.PosTerminalId == terminalId);
        if (hasTxns || hasReceipts)
        {
            t.IsActive = false;
            t.IsDefault = false;
            t.UpdatedAt = DateTime.UtcNow;
            db.SaveChanges();
            message = $"کارتخوان «{t.Name}» دارای سابقه تراکنش است؛ به‌جای حذف، غیرفعال شد تا سوابق حفظ شوند.";
            return false;
        }

        db.PosTerminals.Remove(t);
        db.SaveChanges();
        message = $"کارتخوان «{t.Name}» با موفقیت حذف شد.";
        return true;
    }

    public async Task<PosConnectionTestResult> TestConnectionAsync(
        int terminalId,
        HttpMessageHandler? bridgeHandler = null,
        CancellationToken ct = default)
    {
        PosTerminal terminal;
        using (var db = new NovinDbContext(_dbPath))
        {
            terminal = db.PosTerminals.Include(t => t.TreasuryAccount).FirstOrDefault(t => t.Id == terminalId)
                ?? throw new InvalidOperationException("دستگاه کارتخوان یافت نشد.");
        }

        var provider = PosProviderRegistry.Resolve(terminal.PspType, bridgeHandler);
        var result = await provider.TestConnectionAsync(terminal, ct);

        using (var db = new NovinDbContext(_dbPath))
        {
            var entity = db.PosTerminals.FirstOrDefault(t => t.Id == terminalId);
            if (entity is not null)
            {
                entity.LastConnectionStatus = result.Status;
                entity.LastConnectionCheckAt = DateTime.UtcNow;
                entity.LastConnectionMessage = result.Message;
                db.SaveChanges();
            }
        }

        return result;
    }
}

public class PosTransactionService
{
    private readonly string _dbPath;

    public PosTransactionService(string dbPath) => _dbPath = dbPath;

    public async Task<PosTransaction> ExecutePurchaseAsync(
        int fiscalYearId,
        int posTerminalId,
        decimal amount,
        string idempotencyKey,
        string username,
        string? invoiceHint = null,
        string? description = null,
        Action<PosTransactionStatus, string>? onStatusChanged = null,
        HttpMessageHandler? bridgeHandler = null,
        CancellationToken ct = default)
    {
        if (amount <= 0m)
            throw new InvalidOperationException("مبلغ ارسال‌شده به کارتخوان باید بزرگ‌تر از صفر باشد.");
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            idempotencyKey = Guid.NewGuid().ToString("N");
        amount = AccountingEngine.Round(amount);

        PosTerminal terminal;
        PosTransaction txn;

        using (var db = new NovinDbContext(_dbPath))
        {
            var existing = db.PosTransactions.FirstOrDefault(x => x.IdempotencyKey == idempotencyKey);
            if (existing is not null)
            {
                if (existing.Status == PosTransactionStatus.Succeeded)
                    return existing; // Strict idempotency: never double-charge!
                if (existing.Status == PosTransactionStatus.Unknown)
                    throw new InvalidOperationException("تراکنش قبلی با این شناسه در وضعیت نامشخص است؛ پیش از تلاش مجدد استعلام بگیرید.");
                if (existing.Status is PosTransactionStatus.Pending or PosTransactionStatus.SendingAmount or PosTransactionStatus.WaitingForCard)
                    throw new InvalidOperationException("این درخواست هم‌اکنون در حال پردازش روی کارتخوان است.");
                throw new InvalidOperationException("این شناسه یکتا قبلاً استفاده شده است. برای تلاش مجدد شناسه جدید بسازید.");
            }

            terminal = db.PosTerminals
                .Include(t => t.TreasuryAccount)
                .FirstOrDefault(t => t.Id == posTerminalId)
                ?? throw new InvalidOperationException("دستگاه کارتخوان انتخاب‌شده یافت نشد.");

            if (!terminal.IsActive)
                throw new InvalidOperationException($"کارتخوان «{terminal.Name}» غیرفعال است.");
            if (!terminal.TreasuryAccount.IsActive)
                throw new InvalidOperationException($"حساب بانکی «{terminal.TreasuryAccount.Name}» متصل به این کارتخوان غیرفعال است.");

            txn = new PosTransaction
            {
                IdempotencyKey = idempotencyKey,
                PosTerminalId = terminal.Id,
                TreasuryAccountId = terminal.TreasuryAccountId,
                PspType = terminal.PspType,
                TerminalIdSnapshot = terminal.TerminalId,
                TerminalNameSnapshot = terminal.Name,
                TransactionType = PosTransactionType.Purchase,
                Amount = amount,
                Currency = "IRR",
                Status = PosTransactionStatus.Pending,
                FiscalYearId = fiscalYearId,
                IsLinked = false,
                RequiresRecovery = false,
                CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
                CreatedAt = DateTime.UtcNow,
            };
            db.PosTransactions.Add(txn);
            db.SaveChanges();
        }

        var provider = PosProviderRegistry.Resolve(terminal.PspType, bridgeHandler);

        void UpdateStage(PosTransactionStatus st, string msg)
        {
            try
            {
                using var dbStage = new NovinDbContext(_dbPath);
                var row = dbStage.PosTransactions.FirstOrDefault(x => x.Id == txn.Id);
                if (row is not null)
                {
                    row.Status = st;
                    row.ResponseMessage = msg;
                    dbStage.SaveChanges();
                }
            }
            catch { /* Non-fatal UI stage persistence */ }
            onStatusChanged?.Invoke(st, msg);
        }

        var req = new PosPaymentRequest(idempotencyKey, amount, "IRR", invoiceHint, description);
        var resp = await provider.SendPurchaseAsync(terminal, req, UpdateStage, ct);

        using (var dbDone = new NovinDbContext(_dbPath))
        {
            var row = dbDone.PosTransactions.First(x => x.Id == txn.Id);
            row.Status = resp.Status;
            row.ResponseCode = resp.ResponseCode;
            row.ResponseMessage = resp.ResponseMessage;
            row.TraceNumber = string.IsNullOrWhiteSpace(resp.TraceNumber) ? row.TraceNumber : resp.TraceNumber.Trim();
            row.ReferenceNumber = string.IsNullOrWhiteSpace(resp.ReferenceNumber) ? row.ReferenceNumber : resp.ReferenceNumber.Trim();
            row.MaskedCardNumber = PosCardMasker.Mask(resp.MaskedCardNumber);
            row.RawStatusNote = resp.RawNote;
            if (resp.Status is PosTransactionStatus.Succeeded or PosTransactionStatus.Failed or PosTransactionStatus.Cancelled)
                row.CompletedAt = DateTime.UtcNow;
            if (resp.Status == PosTransactionStatus.Succeeded && !row.IsLinked)
                row.RequiresRecovery = true;
            dbDone.SaveChanges();
            txn = row;
        }

        onStatusChanged?.Invoke(txn.Status, txn.ResponseMessage ?? PosHelper.TransactionStatusLabel(txn.Status));
        return txn;
    }

    public async Task<PosTransaction> InquireAsync(
        int posTransactionId,
        HttpMessageHandler? bridgeHandler = null,
        CancellationToken ct = default)
    {
        PosTransaction txn;
        PosTerminal terminal;
        using (var db = new NovinDbContext(_dbPath))
        {
            txn = db.PosTransactions.FirstOrDefault(x => x.Id == posTransactionId)
                ?? throw new InvalidOperationException("تراکنش کارتخوان یافت نشد.");
            terminal = db.PosTerminals.FirstOrDefault(x => x.Id == txn.PosTerminalId)
                ?? throw new InvalidOperationException("دستگاه کارتخوان مرتبط یافت نشد.");
        }

        if (txn.Status == PosTransactionStatus.Succeeded) return txn;

        var provider = PosProviderRegistry.Resolve(terminal.PspType, bridgeHandler);
        var resp = await provider.InquireTransactionAsync(terminal, txn.IdempotencyKey, txn.TraceNumber, ct);

        using (var db = new NovinDbContext(_dbPath))
        {
            var row = db.PosTransactions.First(x => x.Id == posTransactionId);
            row.Status = resp.Status;
            if (!string.IsNullOrWhiteSpace(resp.ResponseCode)) row.ResponseCode = resp.ResponseCode;
            if (!string.IsNullOrWhiteSpace(resp.ResponseMessage)) row.ResponseMessage = resp.ResponseMessage;
            if (!string.IsNullOrWhiteSpace(resp.TraceNumber)) row.TraceNumber = resp.TraceNumber.Trim();
            if (!string.IsNullOrWhiteSpace(resp.ReferenceNumber)) row.ReferenceNumber = resp.ReferenceNumber.Trim();
            if (!string.IsNullOrWhiteSpace(resp.MaskedCardNumber)) row.MaskedCardNumber = PosCardMasker.Mask(resp.MaskedCardNumber);
            if (!string.IsNullOrWhiteSpace(resp.RawNote)) row.RawStatusNote = resp.RawNote;
            if (resp.Status is PosTransactionStatus.Succeeded or PosTransactionStatus.Failed or PosTransactionStatus.Cancelled)
                row.CompletedAt = DateTime.UtcNow;
            if (resp.Status == PosTransactionStatus.Succeeded && !row.IsLinked)
                row.RequiresRecovery = true;
            db.SaveChanges();
            return row;
        }
    }

    public async Task<PosTransaction> ExecuteVoidOrRefundAsync(
        int originalPosTransactionId,
        bool isVoid,
        string username,
        HttpMessageHandler? bridgeHandler = null,
        CancellationToken ct = default)
    {
        PosTransaction original;
        PosTerminal terminal;
        using (var db = new NovinDbContext(_dbPath))
        {
            original = db.PosTransactions.FirstOrDefault(x => x.Id == originalPosTransactionId)
                ?? throw new InvalidOperationException("تراکنش اصلی یافت نشد.");
            if (original.Status != PosTransactionStatus.Succeeded || original.TransactionType != PosTransactionType.Purchase)
                throw new InvalidOperationException("فقط تراکنش‌های خرید موفق قابل ابطال یا بازگشت وجه هستند.");
            terminal = db.PosTerminals.FirstOrDefault(x => x.Id == original.PosTerminalId)
                ?? throw new InvalidOperationException("دستگاه کارتخوان مرتبط یافت نشد.");
        }

        if (!PosProviderRegistry.SupportsRefundForTerminal(terminal))
            throw new InvalidOperationException($"ابطال/بازگشت وجه مستقیم برای «{PosHelper.PspLabel(terminal.PspType)}» پشتیبانی نمی‌شود.");

        var idempotencyKey = Guid.NewGuid().ToString("N");
        var provider = PosProviderRegistry.Resolve(terminal.PspType, bridgeHandler);
        var resp = await provider.VoidOrRefundAsync(
            terminal,
            new PosRefundRequest(
                idempotencyKey,
                original.IdempotencyKey,
                original.TraceNumber,
                original.ReferenceNumber,
                original.Amount,
                isVoid),
            ct);

        using var dbSave = new NovinDbContext(_dbPath);
        var rec = new PosTransaction
        {
            IdempotencyKey = idempotencyKey,
            PosTerminalId = terminal.Id,
            TreasuryAccountId = original.TreasuryAccountId,
            PspType = terminal.PspType,
            TerminalIdSnapshot = terminal.TerminalId,
            TerminalNameSnapshot = terminal.Name,
            TransactionType = isVoid ? PosTransactionType.Void : PosTransactionType.Refund,
            Amount = original.Amount,
            Currency = original.Currency,
            Status = resp.Status,
            TraceNumber = resp.TraceNumber,
            ReferenceNumber = resp.ReferenceNumber,
            MaskedCardNumber = PosCardMasker.Mask(resp.MaskedCardNumber ?? original.MaskedCardNumber),
            ResponseCode = resp.ResponseCode,
            ResponseMessage = resp.ResponseMessage,
            RawStatusNote = resp.RawNote,
            OriginalPosTransactionId = original.Id,
            FiscalYearId = original.FiscalYearId,
            CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
            CreatedAt = DateTime.UtcNow,
            CompletedAt = resp.Status is PosTransactionStatus.Succeeded or PosTransactionStatus.Failed or PosTransactionStatus.Cancelled
                ? DateTime.UtcNow
                : null,
        };
        dbSave.PosTransactions.Add(rec);
        dbSave.SaveChanges();
        return rec;
    }

    public List<PosTransaction> GetUnlinkedSucceededTransactions(int? fiscalYearId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.PosTransactions
            .Include(t => t.TreasuryAccount).ThenInclude(a => a.Bank)
            .Include(t => t.PosTerminal)
            .Where(t => t.Status == PosTransactionStatus.Succeeded && !t.IsLinked && t.TransactionType == PosTransactionType.Purchase);
        if (fiscalYearId.HasValue) q = q.Where(t => t.FiscalYearId == fiscalYearId.Value);
        return q.OrderByDescending(t => t.CreatedAt).ToList();
    }

    public List<PosTransaction> GetUnknownTransactions(int? fiscalYearId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.PosTransactions
            .Include(t => t.TreasuryAccount).ThenInclude(a => a.Bank)
            .Include(t => t.PosTerminal)
            .Where(t => t.Status == PosTransactionStatus.Unknown);
        if (fiscalYearId.HasValue) q = q.Where(t => t.FiscalYearId == fiscalYearId.Value);
        return q.OrderByDescending(t => t.CreatedAt).ToList();
    }

    public PosTransaction ReconcileUnlinkedToReceipt(
        int posTransactionId,
        DateTime date,
        int? salesInvoiceId,
        int? customerId,
        string? description,
        string username)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var posTxn = db.PosTransactions.FirstOrDefault(x => x.Id == posTransactionId)
            ?? throw new InvalidOperationException("تراکنش کارتخوان یافت نشد.");
        if (posTxn.Status != PosTransactionStatus.Succeeded)
            throw new InvalidOperationException("فقط تراکنش‌های موفق قابل تطبیق و ثبت در حسابداری هستند.");
        if (posTxn.IsLinked)
            throw new InvalidOperationException("این تراکنش قبلاً به رسید یا فاکتور متصل شده است.");

        PostingGuards.EnsureFiscalYearOpen(db, posTxn.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, posTxn.FiscalYearId);

        var bankAcc = db.TreasuryAccounts.First(t => t.Id == posTxn.TreasuryAccountId);
        var engine = new AccountingEngine();
        var refNum = posTxn.ReferenceNumber ?? posTxn.TraceNumber;
        var suffix = !string.IsNullOrWhiteSpace(refNum) ? $" (پیگیری/مرجع: {refNum})" : "";
        int? resolvedCustomerId = customerId;
        int? partyId = null;
        int creditAccountId;
        string docDesc;

        if (salesInvoiceId.HasValue)
        {
            var inv = db.SalesInvoices.Include(i => i.Customer).FirstOrDefault(i => i.Id == salesInvoiceId.Value)
                ?? throw new InvalidOperationException("فاکتور فروش انتخاب‌شده یافت نشد.");
            resolvedCustomerId = inv.CustomerId;
            partyId = inv.Customer.PartyId;
            var arAcc = db.Accounts.FirstOrDefault(a => a.Id == inv.Customer.ReceivableAccountId && a.FiscalYearId == posTxn.FiscalYearId)
                ?? db.Accounts.First(a => a.FiscalYearId == posTxn.FiscalYearId && a.Code == "1210");
            creditAccountId = arAcc.Id;
            docDesc = string.IsNullOrWhiteSpace(description)
                ? $"بازیابی دریافت کارتخوان - فاکتور فروش {inv.InvoiceNumber}{suffix}"
                : description.Trim();
        }
        else if (customerId.HasValue)
        {
            var cust = db.Customers.FirstOrDefault(c => c.Id == customerId.Value)
                ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
            partyId = cust.PartyId;
            var arAcc = db.Accounts.FirstOrDefault(a => a.Id == cust.ReceivableAccountId && a.FiscalYearId == posTxn.FiscalYearId)
                ?? db.Accounts.First(a => a.FiscalYearId == posTxn.FiscalYearId && a.Code == "1210");
            creditAccountId = arAcc.Id;
            docDesc = string.IsNullOrWhiteSpace(description)
                ? $"بازیابی دریافت کارتخوان از {cust.Name}{suffix}"
                : description.Trim();
        }
        else
        {
            creditAccountId = db.Accounts.First(a => a.FiscalYearId == posTxn.FiscalYearId && a.Code == "4200").Id;
            docDesc = string.IsNullOrWhiteSpace(description)
                ? $"بازیابی دریافت کارتخوان {posTxn.TerminalNameSnapshot}{suffix}"
                : description.Trim();
        }

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(bankAcc.LedgerAccountId, posTxn.Amount, 0m, docDesc),
            new(creditAccountId, 0m, posTxn.Amount, docDesc, CustomerId: resolvedCustomerId, PartyId: partyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, posTxn.FiscalYearId, journal);

        var recNo = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var receipt = new Receipt
        {
            ReceiptNumber = recNo,
            Date = date,
            TreasuryAccountId = bankAcc.Id,
            Amount = posTxn.Amount,
            Type = ReceiptPaymentType.Pos,
            Description = docDesc,
            CustomerId = resolvedCustomerId,
            SalesInvoiceId = salesInvoiceId,
            ReferenceNumber = refNum,
            PosTerminalId = posTxn.PosTerminalId,
            PosTransactionId = posTxn.Id,
            FiscalYearId = posTxn.FiscalYearId,
        };
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var docNo = PostingGuards.NextDocNumber(db, posTxn.FiscalYearId);
        var doc = engine.CreateDocument(docNo, date, docDesc, posTxn.FiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        var btNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
        var bt = new BankTransaction
        {
            TransactionNumber = btNo,
            Date = date,
            TreasuryAccountId = bankAcc.Id,
            Type = BankTransactionType.Receipt,
            Direction = BankTransactionDirection.In,
            Amount = posTxn.Amount,
            ReferenceNumber = refNum,
            Description = docDesc,
            PartyId = partyId,
            CustomerId = resolvedCustomerId,
            AccountingDocumentId = doc.Id,
            ReceiptId = receipt.Id,
            PosTerminalId = posTxn.PosTerminalId,
            PosTransactionId = posTxn.Id,
            FiscalYearId = posTxn.FiscalYearId,
            CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
            CreatedAt = DateTime.UtcNow,
        };
        db.BankTransactions.Add(bt);
        db.SaveChanges();

        posTxn.SalesInvoiceId = salesInvoiceId;
        posTxn.ReceiptId = receipt.Id;
        posTxn.BankTransactionId = bt.Id;
        posTxn.AccountingDocumentId = doc.Id;
        posTxn.IsLinked = true;
        posTxn.RequiresRecovery = false;
        db.SaveChanges();

        tx.Commit();
        return posTxn;
    }

    public List<PosTransactionListRow> GetTransactions(
        int? fiscalYearId = null,
        int? posTerminalId = null,
        PosPspType? pspType = null,
        int? treasuryAccountId = null,
        PosTransactionStatus? status = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.PosTransactions
            .Include(t => t.TreasuryAccount).ThenInclude(a => a.Bank)
            .Include(t => t.PosTerminal)
            .AsQueryable();

        if (fiscalYearId.HasValue) q = q.Where(t => t.FiscalYearId == fiscalYearId.Value);
        if (posTerminalId.HasValue) q = q.Where(t => t.PosTerminalId == posTerminalId.Value);
        if (pspType.HasValue) q = q.Where(t => t.PspType == pspType.Value);
        if (treasuryAccountId.HasValue) q = q.Where(t => t.TreasuryAccountId == treasuryAccountId.Value);
        if (status.HasValue) q = q.Where(t => t.Status == status.Value);
        if (from.HasValue) q = q.Where(t => t.CreatedAt >= from.Value.Date);
        if (to.HasValue) q = q.Where(t => t.CreatedAt <= to.Value.Date.AddDays(1).AddTicks(-1));

        var list = q.OrderByDescending(t => t.CreatedAt).ToList();

        var invIds = list.Where(t => t.SalesInvoiceId.HasValue).Select(t => t.SalesInvoiceId!.Value).Distinct().ToList();
        var recIds = list.Where(t => t.ReceiptId.HasValue).Select(t => t.ReceiptId!.Value).Distinct().ToList();
        var docIds = list.Where(t => t.AccountingDocumentId.HasValue).Select(t => t.AccountingDocumentId!.Value).Distinct().ToList();

        var invMap = invIds.Count == 0 ? new Dictionary<int, int>() : db.SalesInvoices.Where(i => invIds.Contains(i.Id)).ToDictionary(i => i.Id, i => i.InvoiceNumber);
        var recMap = recIds.Count == 0 ? new Dictionary<int, int>() : db.Receipts.Where(r => recIds.Contains(r.Id)).ToDictionary(r => r.Id, r => r.ReceiptNumber);
        var docMap = docIds.Count == 0 ? new Dictionary<int, int>() : db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        var normSearch = BankHelper.NormalizeDigits(search).Trim();
        var rows = list.Select(t => new PosTransactionListRow(
            t,
            t.TreasuryAccount?.Bank?.Name ?? t.TreasuryAccount?.BankName ?? "—",
            t.TreasuryAccount?.Name ?? "—",
            PosHelper.PspLabel(t.PspType),
            PosHelper.TransactionStatusLabel(t.Status),
            PosHelper.TransactionTypeLabel(t.TransactionType),
            t.SalesInvoiceId.HasValue && invMap.TryGetValue(t.SalesInvoiceId.Value, out var ino) ? ino : null,
            t.ReceiptId.HasValue && recMap.TryGetValue(t.ReceiptId.Value, out var rno) ? rno : null,
            t.AccountingDocumentId.HasValue && docMap.TryGetValue(t.AccountingDocumentId.Value, out var dno) ? dno : null));

        if (!string.IsNullOrEmpty(normSearch))
        {
            rows = rows.Where(r =>
                (r.Transaction.TraceNumber?.Contains(normSearch, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Transaction.ReferenceNumber?.Contains(normSearch, StringComparison.OrdinalIgnoreCase) ?? false)
                || r.Transaction.TerminalIdSnapshot.Contains(normSearch, StringComparison.OrdinalIgnoreCase)
                || r.Transaction.TerminalNameSnapshot.Contains(normSearch, StringComparison.OrdinalIgnoreCase)
                || (r.Transaction.MaskedCardNumber?.Contains(normSearch, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.SalesInvoiceNumber?.ToString().Contains(normSearch, StringComparison.OrdinalIgnoreCase) ?? false)
                || r.BankAccountName.Contains(normSearch, StringComparison.OrdinalIgnoreCase));
        }

        return rows.ToList();
    }
}

public class PosReportService
{
    private readonly string _dbPath;

    public PosReportService(string dbPath) => _dbPath = dbPath;

    public List<PosTerminalTurnoverRow> GetTerminalTurnoverReport(int fiscalYearId, DateTime? from = null, DateTime? to = null)
    {
        var txns = new PosTransactionService(_dbPath).GetTransactions(fiscalYearId, from: from, to: to);
        return txns
            .GroupBy(x => x.Transaction.PosTerminalId)
            .Select(g =>
            {
                var first = g.First();
                return new PosTerminalTurnoverRow(
                    g.Key,
                    first.Transaction.TerminalNameSnapshot,
                    first.Transaction.TerminalIdSnapshot,
                    first.PspDisplayName,
                    first.BankAccountName,
                    g.Count(),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Succeeded),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Failed),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Cancelled),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Unknown),
                    g.Where(x => x.Transaction.Status == PosTransactionStatus.Succeeded && x.Transaction.TransactionType == PosTransactionType.Purchase)
                        .Sum(x => x.Transaction.Amount));
            })
            .OrderByDescending(r => r.SucceededTotal)
            .ToList();
    }

    public List<PosGroupSummaryRow> GetByPspReport(int fiscalYearId, DateTime? from = null, DateTime? to = null)
    {
        var txns = new PosTransactionService(_dbPath).GetTransactions(fiscalYearId, from: from, to: to);
        return txns
            .GroupBy(x => x.Transaction.PspType)
            .Select(g => new PosGroupSummaryRow(
                g.Key.ToString(),
                PosHelper.PspLabel(g.Key),
                g.Count(),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Succeeded),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Failed),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Unknown),
                g.Where(x => x.Transaction.Status == PosTransactionStatus.Succeeded && x.Transaction.TransactionType == PosTransactionType.Purchase)
                    .Sum(x => x.Transaction.Amount)))
            .OrderByDescending(r => r.SucceededTotal)
            .ToList();
    }

    public List<PosGroupSummaryRow> GetByBankAccountReport(int fiscalYearId, DateTime? from = null, DateTime? to = null)
    {
        var txns = new PosTransactionService(_dbPath).GetTransactions(fiscalYearId, from: from, to: to);
        return txns
            .GroupBy(x => x.Transaction.TreasuryAccountId)
            .Select(g =>
            {
                var first = g.First();
                return new PosGroupSummaryRow(
                    g.Key.ToString(),
                    $"{first.BankName} — {first.BankAccountName}",
                    g.Count(),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Succeeded),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Failed),
                    g.Count(x => x.Transaction.Status == PosTransactionStatus.Unknown),
                    g.Where(x => x.Transaction.Status == PosTransactionStatus.Succeeded && x.Transaction.TransactionType == PosTransactionType.Purchase)
                        .Sum(x => x.Transaction.Amount));
            })
            .OrderByDescending(r => r.SucceededTotal)
            .ToList();
    }

    public List<PosPeriodSummaryRow> GetDailySummaryReport(int fiscalYearId, DateTime? from = null, DateTime? to = null, int? terminalId = null)
    {
        var txns = new PosTransactionService(_dbPath).GetTransactions(fiscalYearId, posTerminalId: terminalId, from: from, to: to);
        return txns
            .GroupBy(x => x.Transaction.CreatedAt.ToLocalTime().Date)
            .OrderByDescending(g => g.Key)
            .Select(g => new PosPeriodSummaryRow(
                BankHelper.FormatJalali(g.Key),
                g.Key,
                g.Count(),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Succeeded),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Failed),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Unknown),
                g.Where(x => x.Transaction.Status == PosTransactionStatus.Succeeded && x.Transaction.TransactionType == PosTransactionType.Purchase)
                    .Sum(x => x.Transaction.Amount)))
            .ToList();
    }

    public List<PosPeriodSummaryRow> GetMonthlySummaryReport(int fiscalYearId, DateTime? from = null, DateTime? to = null, int? terminalId = null)
    {
        var monthNames = new[] { "", "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };
        var txns = new PosTransactionService(_dbPath).GetTransactions(fiscalYearId, posTerminalId: terminalId, from: from, to: to);
        return txns
            .GroupBy(x =>
            {
                var (y, m, _) = PersianCalendarHelper.ToJalali(x.Transaction.CreatedAt.ToLocalTime());
                return (y, m);
            })
            .OrderByDescending(g => g.Key.y).ThenByDescending(g => g.Key.m)
            .Select(g => new PosPeriodSummaryRow(
                $"{monthNames[g.Key.m]} {PersianNumberHelper.ToPersianDigits(g.Key.y.ToString())}",
                PersianCalendarHelper.ToGregorian(g.Key.y, g.Key.m, 1),
                g.Count(),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Succeeded),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Failed),
                g.Count(x => x.Transaction.Status == PosTransactionStatus.Unknown),
                g.Where(x => x.Transaction.Status == PosTransactionStatus.Succeeded && x.Transaction.TransactionType == PosTransactionType.Purchase)
                    .Sum(x => x.Transaction.Amount)))
            .ToList();
    }
}
