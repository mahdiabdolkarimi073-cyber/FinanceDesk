using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

#region Module 1: صورت هزینه (Expense Sheet)

public sealed record ExpensePaymentLineInput(
    VoucherMethodKind Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    string? CheckNumber = null,
    string? BankName = null,
    string? BranchName = null,
    string? AccountHolderName = null,
    string? SayadId = null,
    DateTime? DueDate = null,
    string? ReferenceNumber = null,
    string? Description = null);

public sealed record ExpenseSheetRequest(
    int FiscalYearId,
    DateTime Date,
    int CategoryId,
    int? PartyId,
    string Description,
    string? ReferenceNumber,
    string? Notes,
    List<ExpensePaymentLineInput> PaymentLines,
    string CreatedBy = "system",
    bool AllowNegativeCash = false);

public sealed record ExpenseSheetListRow(
    Expense Entity,
    string CategoryName,
    string PartyName,
    string AccountSummary,
    string MethodsSummary,
    string StatusLabel,
    int? DocumentNumber);

public sealed record ExpenseSheetDetails(
    Expense Expense,
    string CategoryName,
    string PartyName,
    int? DocumentNumber,
    List<ExpensePaymentLine> Lines,
    Dictionary<int, string> AccountNames,
    Dictionary<int, Check> ChecksById);

public sealed record ExpenseReportBucket(
    string GroupKey,
    string Label,
    int Count,
    decimal TotalAmount);

public sealed record ExpenseReportResult(
    int TotalCount,
    decimal TotalAmount,
    List<ExpenseReportBucket> ByCategory,
    List<ExpenseReportBucket> ByParty,
    List<ExpenseReportBucket> ByAccount,
    List<ExpenseSheetListRow> Rows);

public class ExpenseSheetService
{
    private readonly string _dbPath;
    public ExpenseSheetService(string dbPath) => _dbPath = dbPath;

    public int GetNextExpenseNumber()
    {
        using var db = new NovinDbContext(_dbPath);
        return (db.Expenses.Max(e => (int?)e.ExpenseNumber) ?? 0) + 1;
    }

    public List<ExpenseCategory> GetCategories(bool includeInactive = true)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.ExpenseCategories.Include(c => c.LedgerAccount).AsQueryable();
        if (!includeInactive) q = q.Where(c => c.IsActive);
        return q.OrderBy(c => c.Name).ToList();
    }

    public ExpenseCategory UpsertCategory(
        int fiscalYearId, int? id, string name, int? ledgerAccountId, string? description, bool isActive = true)
    {
        var cleanName = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanName))
            throw new InvalidOperationException("عنوان نوع هزینه الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        int resolvedLedgerId;
        if (ledgerAccountId.HasValue)
        {
            var acc = db.Accounts.FirstOrDefault(a => a.Id == ledgerAccountId.Value && a.FiscalYearId == fiscalYearId)
                ?? throw new InvalidOperationException("حساب معین انتخاب‌شده در سال مالی جاری یافت نشد.");
            if (acc.IsGroup)
                throw new InvalidOperationException("حساب معین نوع هزینه نمی‌تواند حساب گروه باشد.");
            resolvedLedgerId = acc.Id;
        }
        else
        {
            resolvedLedgerId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200").Id;
        }

        var duplicate = db.ExpenseCategories.Any(c =>
            c.Name.ToLower() == cleanName.ToLower() && (!id.HasValue || c.Id != id.Value));
        if (duplicate)
            throw new InvalidOperationException($"نوع هزینه «{cleanName}» قبلاً تعریف شده است.");

        ExpenseCategory cat;
        if (id.HasValue)
        {
            cat = db.ExpenseCategories.FirstOrDefault(c => c.Id == id.Value)
                ?? throw new InvalidOperationException("نوع هزینه انتخاب‌شده یافت نشد.");
            cat.Name = cleanName;
            cat.LedgerAccountId = resolvedLedgerId;
            cat.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            cat.IsActive = isActive;
        }
        else
        {
            cat = new ExpenseCategory
            {
                Name = cleanName,
                LedgerAccountId = resolvedLedgerId,
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                IsActive = isActive,
            };
            db.ExpenseCategories.Add(cat);
        }

        db.SaveChanges();
        return cat;
    }

    public void DeleteCategory(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        var cat = db.ExpenseCategories.FirstOrDefault(c => c.Id == id)
            ?? throw new InvalidOperationException("نوع هزینه یافت نشد.");
        if (db.Expenses.Any(e => e.CategoryId == id))
            throw new InvalidOperationException("این نوع هزینه در صورت هزینه‌های ثبت‌شده استفاده شده و قابل حذف نیست؛ می‌توانید آن را غیرفعال کنید.");
        db.ExpenseCategories.Remove(cat);
        db.SaveChanges();
    }

    public List<ExpenseSheetListRow> GetList(
        int fiscalYearId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? categoryId = null,
        int? partyId = null,
        int? treasuryAccountId = null,
        bool includeCancelled = true,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Expenses
            .Include(e => e.Category)
            .Include(e => e.TreasuryAccount)
            .Include(e => e.Party)
            .Include(e => e.PaymentLines)
            .Where(e => e.FiscalYearId == fiscalYearId);

        if (fromDate.HasValue) q = q.Where(e => e.Date >= fromDate.Value.Date);
        if (toDate.HasValue) q = q.Where(e => e.Date <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        if (categoryId.HasValue) q = q.Where(e => e.CategoryId == categoryId.Value);
        if (partyId.HasValue) q = q.Where(e => e.PartyId == partyId.Value);
        if (!includeCancelled) q = q.Where(e => !e.IsCancelled);
        if (treasuryAccountId.HasValue)
        {
            var tid = treasuryAccountId.Value;
            q = q.Where(e => e.TreasuryAccountId == tid || e.PaymentLines.Any(l => l.TreasuryAccountId == tid));
        }

        var items = q.OrderByDescending(e => e.Date).ThenByDescending(e => e.ExpenseNumber).ToList();
        var docMap = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "Expense" && d.ReferenceId != null)
            .Select(d => new { d.Id, d.DocumentNumber })
            .ToDictionary(d => d.Id, d => d.DocumentNumber);
        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);

        var rows = new List<ExpenseSheetListRow>(items.Count);
        var term = string.IsNullOrWhiteSpace(search) ? null : BankHelper.NormalizeDigits(search).Trim();

        foreach (var e in items)
        {
            var catName = e.Category?.Name ?? "—";
            var partyName = e.Party?.DisplayName ?? "—";
            string accSummary;
            string methodsSummary;
            if (e.PaymentLines.Count > 0)
            {
                var accs = e.PaymentLines
                    .Select(l => l.TreasuryAccountId.HasValue && accNames.TryGetValue(l.TreasuryAccountId.Value, out var n) ? n : null)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct()
                    .ToList();
                accSummary = accs.Count > 0 ? string.Join("، ", accs) : (e.TreasuryAccount?.Name ?? "—");
                methodsSummary = string.Join(" + ", e.PaymentLines.Select(l => VoucherLabels.Method(l.Method)).Distinct());
            }
            else
            {
                accSummary = e.TreasuryAccount?.Name ?? "—";
                methodsSummary = e.TreasuryAccount?.Type == TreasuryAccountType.Bank ? "بانک" : "نقد";
            }

            if (term is not null)
            {
                var hit = e.ExpenseNumber.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                          || catName.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || partyName.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || (e.Description ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                          || (e.ReferenceNumber ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                          || accSummary.Contains(term, StringComparison.OrdinalIgnoreCase);
                if (!hit) continue;
            }

            int? docNo = e.AccountingDocumentId.HasValue && docMap.TryGetValue(e.AccountingDocumentId.Value, out var dn)
                ? dn
                : null;
            rows.Add(new(e, catName, partyName, accSummary, methodsSummary, e.IsCancelled ? "ابطال‌شده" : "تأییدشده", docNo));
        }
        return rows;
    }

    public ExpenseSheetDetails GetDetails(int expenseId)
    {
        using var db = new NovinDbContext(_dbPath);
        var exp = db.Expenses
            .Include(e => e.Category)
            .Include(e => e.Party)
            .Include(e => e.TreasuryAccount)
            .Include(e => e.PaymentLines)
            .FirstOrDefault(e => e.Id == expenseId)
            ?? throw new InvalidOperationException("صورت هزینه یافت نشد.");

        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);
        var checkIds = exp.PaymentLines.Where(l => l.CheckId.HasValue).Select(l => l.CheckId!.Value).Distinct().ToList();
        var checks = db.Checks.Where(c => checkIds.Contains(c.Id)).ToDictionary(c => c.Id);
        int? docNo = exp.AccountingDocumentId.HasValue
            ? db.Documents.Where(d => d.Id == exp.AccountingDocumentId.Value).Select(d => (int?)d.DocumentNumber).FirstOrDefault()
            : null;

        return new ExpenseSheetDetails(
            exp,
            exp.Category?.Name ?? "—",
            exp.Party?.DisplayName ?? "—",
            docNo,
            exp.PaymentLines.OrderBy(l => l.Id).ToList(),
            accNames,
            checks);
    }

    public Expense Create(ExpenseSheetRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var exp = CreateCore(db, req, existing: null);
        tx.Commit();
        return exp;
    }

    public Expense Update(int expenseId, ExpenseSheetRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.Expenses
            .Include(e => e.PaymentLines)
            .FirstOrDefault(e => e.Id == expenseId)
            ?? throw new InvalidOperationException("صورت هزینه یافت نشد.");
        if (existing.IsCancelled)
            throw new InvalidOperationException("امکان ویرایش صورت هزینه ابطال‌شده وجود ندارد.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);
        ReverseExpenseEffects(db, existing, req.Date, "اصلاح و جایگزینی با نسخه جدید صورت هزینه", req.CreatedBy);

        db.ExpensePaymentLines.RemoveRange(existing.PaymentLines);
        existing.PaymentLines.Clear();
        db.SaveChanges();

        var updated = CreateCore(db, req, existing);
        tx.Commit();
        return updated;
    }

    public void Cancel(int expenseId, string reason, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.Expenses
            .Include(e => e.PaymentLines)
            .FirstOrDefault(e => e.Id == expenseId)
            ?? throw new InvalidOperationException("صورت هزینه یافت نشد.");
        if (existing.IsCancelled)
            throw new InvalidOperationException("این صورت هزینه قبلاً ابطال شده است.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال صورت هزینه" : reason.Trim();
        ReverseExpenseEffects(db, existing, DateTime.Today, cleanReason, username);

        existing.IsCancelled = true;
        existing.CancelledAt = DateTime.UtcNow;
        existing.CancelReason = cleanReason;
        BankHelper.LogAudit(db, username, "ExpenseSheet.Cancel", $"ابطال صورت هزینه #{existing.ExpenseNumber}: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
    }

    private Expense CreateCore(NovinDbContext db, ExpenseSheetRequest req, Expense? existing)
    {
        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        var category = db.ExpenseCategories.Include(c => c.LedgerAccount)
            .FirstOrDefault(c => c.Id == req.CategoryId)
            ?? throw new InvalidOperationException("نوع هزینه انتخاب‌شده یافت نشد.");
        if (!category.IsActive)
            throw new InvalidOperationException($"نوع هزینه «{category.Name}» غیرفعال است.");

        if (req.PaymentLines is null || req.PaymentLines.Count == 0)
            throw new InvalidOperationException("حداقل یک روش پرداخت (نقد، بانکی یا چک) برای صورت هزینه ثبت کنید.");
        foreach (var l in req.PaymentLines)
        {
            if (l.Amount <= 0m)
                throw new InvalidOperationException($"مبلغ ردیف پرداخت ({VoucherLabels.Method(l.Method)}) باید بزرگ‌تر از صفر باشد.");
            if (l.Method is not (VoucherMethodKind.Cash or VoucherMethodKind.BankTransfer or VoucherMethodKind.DepositSlip or VoucherMethodKind.Check))
                throw new InvalidOperationException($"روش پرداخت «{VoucherLabels.Method(l.Method)}» در صورت هزینه پشتیبانی نمی‌شود.");
        }

        int? partyId = null, customerId = null, supplierId = null;
        string partyName = "";
        if (req.PartyId.HasValue)
        {
            var resolved = TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.PartyId, null, null, preferReceivable: false);
            partyId = resolved.PartyId;
            customerId = resolved.CustomerId;
            supplierId = resolved.SupplierId;
            partyName = resolved.Name;
        }

        var firstAccountId = req.PaymentLines.FirstOrDefault(l => l.TreasuryAccountId.HasValue)?.TreasuryAccountId
            ?? db.TreasuryAccounts.Where(t => t.IsActive).OrderBy(t => t.Type).Select(t => (int?)t.Id).FirstOrDefault()
            ?? throw new InvalidOperationException("هیچ حساب صندوق یا بانکی فعالی تعریف نشده است.");

        var totalAmount = req.PaymentLines.Sum(l => l.Amount);
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var now = DateTime.UtcNow;
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? (string.IsNullOrWhiteSpace(partyName) ? $"هزینه {category.Name}" : $"هزینه {category.Name} - {partyName}")
            : req.Description.Trim();

        Expense expense;
        if (existing is null)
        {
            var nextNo = (db.Expenses.Max(e => (int?)e.ExpenseNumber) ?? 0) + 1;
            expense = new Expense
            {
                ExpenseNumber = nextNo,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.Expenses.Add(expense);
        }
        else
        {
            expense = existing;
        }

        expense.Date = req.Date;
        expense.CategoryId = category.Id;
        expense.TreasuryAccountId = firstAccountId;
        expense.PartyId = partyId;
        expense.Amount = totalAmount;
        expense.Description = desc;
        expense.ReferenceNumber = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim();
        expense.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        expense.IsCancelled = false;
        expense.CancelledAt = null;
        expense.CancelReason = null;
        expense.FiscalYearId = req.FiscalYearId;
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(category.LedgerAccountId, totalAmount, 0m,
                $"صورت هزینه #{expense.ExpenseNumber} ({category.Name}): {desc}",
                CustomerId: customerId, SupplierId: supplierId, PartyId: partyId),
        };
        var createdBankTxns = new List<BankTransaction>();
        var notesPayable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2113");

        foreach (var line in req.PaymentLines)
        {
            var lineDesc = string.IsNullOrWhiteSpace(line.Description) ? desc : line.Description.Trim();
            var lineRef = string.IsNullOrWhiteSpace(line.ReferenceNumber) ? null : BankHelper.NormalizeDigits(line.ReferenceNumber).Trim();

            switch (line.Method)
            {
                case VoucherMethodKind.Cash:
                {
                    if (!line.TreasuryAccountId.HasValue)
                        throw new InvalidOperationException("برای پرداخت نقدی هزینه، انتخاب صندوق الزامی است.");
                    var cashAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        ?? throw new InvalidOperationException("صندوق انتخاب‌شده یافت نشد.");
                    if (cashAcc.Type != TreasuryAccountType.Cash)
                        throw new InvalidOperationException($"حساب «{cashAcc.Name}» از نوع صندوق نیست.");
                    BankHelper.EnsureAccountActive(cashAcc);
                    if (!req.AllowNegativeCash)
                    {
                        var bal = TreasuryBalanceHelper.GetAccountBalance(db, req.FiscalYearId, cashAcc.Id);
                        if (line.Amount > bal + 0.01m)
                            throw new InvalidOperationException($"موجودی صندوق «{cashAcc.Name}» ({PersianNumberHelper.FormatMoney(bal)}) برای پرداخت این هزینه کافی نیست.");
                    }

                    journal.Add(new(cashAcc.LedgerAccountId, 0m, line.Amount, $"پرداخت نقدی صورت هزینه #{expense.ExpenseNumber}: {lineDesc}"));
                    db.ExpensePaymentLines.Add(new ExpensePaymentLine
                    {
                        ExpenseId = expense.Id,
                        Method = VoucherMethodKind.Cash,
                        Amount = line.Amount,
                        TreasuryAccountId = cashAcc.Id,
                        ReferenceNumber = lineRef,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.BankTransfer:
                case VoucherMethodKind.DepositSlip:
                {
                    if (!line.TreasuryAccountId.HasValue)
                        throw new InvalidOperationException("برای پرداخت بانکی هزینه، انتخاب حساب بانکی الزامی است.");
                    var bankAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        ?? throw new InvalidOperationException("حساب بانکی انتخاب‌شده یافت نشد.");
                    if (bankAcc.Type != TreasuryAccountType.Bank)
                        throw new InvalidOperationException($"حساب «{bankAcc.Name}» از نوع حساب بانکی نیست.");
                    BankHelper.EnsureAccountActive(bankAcc);

                    journal.Add(new(bankAcc.LedgerAccountId, 0m, line.Amount, $"پرداخت بانکی صورت هزینه #{expense.ExpenseNumber} از {bankAcc.Name}: {lineDesc}"));
                    var bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = req.Date,
                        TreasuryAccountId = bankAcc.Id,
                        Type = BankTransactionType.ExpensePayment,
                        Direction = BankTransactionDirection.Out,
                        Amount = line.Amount,
                        ReferenceNumber = lineRef ?? expense.ReferenceNumber,
                        Description = $"صورت هزینه #{expense.ExpenseNumber} ({category.Name}): {lineDesc}",
                        PartyId = partyId,
                        CustomerId = customerId,
                        SupplierId = supplierId,
                        ExpenseId = expense.Id,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                    createdBankTxns.Add(bt);

                    db.ExpensePaymentLines.Add(new ExpensePaymentLine
                    {
                        ExpenseId = expense.Id,
                        Method = line.Method,
                        Amount = line.Amount,
                        TreasuryAccountId = bankAcc.Id,
                        ReferenceNumber = lineRef,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.Check:
                {
                    var chkNo = BankHelper.NormalizeDigits(line.CheckNumber ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(chkNo))
                        throw new InvalidOperationException("شماره چک پرداختی صورت هزینه الزامی است.");
                    if (!line.TreasuryAccountId.HasValue)
                        throw new InvalidOperationException("برای صدور چک پرداختی صورت هزینه، انتخاب حساب بانکی مبدأ الزامی است.");
                    var bankAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        ?? throw new InvalidOperationException("حساب بانکی چک یافت نشد.");
                    if (bankAcc.Type != TreasuryAccountType.Bank)
                        throw new InvalidOperationException($"حساب «{bankAcc.Name}» برای صدور چک باید بانکی باشد.");
                    BankHelper.EnsureAccountActive(bankAcc);

                    var due = line.DueDate ?? req.Date;
                    var check = new Check
                    {
                        Type = CheckType.Payable,
                        Status = CheckStatus.InHand,
                        CheckKind = CheckKind.Normal,
                        CheckNumber = chkNo,
                        BankName = string.IsNullOrWhiteSpace(line.BankName) ? (bankAcc.BankName ?? bankAcc.Name) : line.BankName.Trim(),
                        BranchName = string.IsNullOrWhiteSpace(line.BranchName) ? null : line.BranchName.Trim(),
                        AccountHolderName = string.IsNullOrWhiteSpace(line.AccountHolderName) ? null : line.AccountHolderName.Trim(),
                        SayadId = string.IsNullOrWhiteSpace(line.SayadId) ? null : BankHelper.NormalizeDigits(line.SayadId).Trim(),
                        Amount = line.Amount,
                        IssueDate = req.Date,
                        DueDate = due,
                        SupplierId = supplierId,
                        CustomerId = customerId,
                        PartyId = partyId,
                        TreasuryAccountId = bankAcc.Id,
                        Description = $"چک پرداختی صورت هزینه #{expense.ExpenseNumber} - {lineDesc}",
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.Checks.Add(check);
                    db.SaveChanges();

                    BankHelper.RecordCheckStatusHistory(db, check.Id, req.Date, null, CheckStatus.InHand, bankAcc.Id, null,
                        $"صدور چک پرداختی {chkNo} بابت صورت هزینه #{expense.ExpenseNumber}", user);

                    journal.Add(new(notesPayable.Id, 0m, line.Amount,
                        $"صدور چک پرداختی {chkNo} بابت صورت هزینه #{expense.ExpenseNumber}",
                        CustomerId: customerId, SupplierId: supplierId, PartyId: partyId));

                    db.ExpensePaymentLines.Add(new ExpensePaymentLine
                    {
                        ExpenseId = expense.Id,
                        Method = VoucherMethodKind.Check,
                        Amount = line.Amount,
                        TreasuryAccountId = bankAcc.Id,
                        CheckId = check.Id,
                        ReferenceNumber = chkNo,
                        BankName = check.BankName,
                        BranchName = check.BranchName,
                        DueDate = due,
                        Description = lineDesc,
                    });
                    break;
                }
            }
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo, req.Date, $"صورت هزینه #{expense.ExpenseNumber} - {category.Name}",
            req.FiscalYearId, journal, isAutomatic: true, "Expense", expense.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        expense.AccountingDocumentId = doc.Id;
        foreach (var bt in createdBankTxns)
            bt.AccountingDocumentId = doc.Id;
        BankHelper.LogAudit(db, user, existing is null ? "ExpenseSheet.Create" : "ExpenseSheet.Update",
            $"ثبت صورت هزینه #{expense.ExpenseNumber} به مبلغ {PersianNumberHelper.FormatMoney(totalAmount)} ({category.Name})");
        db.SaveChanges();
        return expense;
    }

    private static void ReverseExpenseEffects(NovinDbContext db, Expense expense, DateTime reversalDate, string reason, string username)
    {
        var checkIds = expense.PaymentLines.Where(l => l.CheckId.HasValue).Select(l => l.CheckId!.Value).ToList();
        foreach (var chkId in checkIds)
        {
            var chk = db.Checks.FirstOrDefault(c => c.Id == chkId);
            if (chk is null) continue;
            if (chk.Status == CheckStatus.Cleared)
                throw new InvalidOperationException($"چک شماره {chk.CheckNumber} متصل به این صورت هزینه قبلاً وصول شده و امکان ابطال/ویرایش مستقیم وجود ندارد.");
            if (chk.Status != CheckStatus.Cancelled)
            {
                var prev = chk.Status;
                chk.Status = CheckStatus.Cancelled;
                BankHelper.RecordCheckStatusHistory(db, chk.Id, reversalDate, prev, CheckStatus.Cancelled, chk.TreasuryAccountId, null,
                    $"ابطال چک به دلیل ابطال/ویرایش صورت هزینه #{expense.ExpenseNumber}: {reason}", username);
            }
        }

        if (expense.AccountingDocumentId.HasValue)
        {
            var origDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == expense.AccountingDocumentId.Value);
            if (origDoc is not null && origDoc.Status == DocumentStatus.Posted)
            {
                var revLines = origDoc.Lines
                    .Select(l => new AccountingEngine.JournalLine(
                        l.AccountId, l.Credit, l.Debit, $"برگشت: {l.Description}",
                        l.CustomerId, l.SupplierId, l.PartyId))
                    .ToList();
                var revNo = PostingGuards.NextDocNumber(db, expense.FiscalYearId);
                var revDoc = new AccountingEngine().CreateDocument(
                    revNo, reversalDate, $"سند برگشتی صورت هزینه #{expense.ExpenseNumber} - {reason}",
                    expense.FiscalYearId, revLines, isAutomatic: true, "ExpenseReversal", expense.Id);
                db.Documents.Add(revDoc);
                origDoc.Status = DocumentStatus.Reversed;
                db.SaveChanges();

                var bankTxns = db.BankTransactions
                    .Where(bt => bt.AccountingDocumentId == origDoc.Id && !bt.IsCancelled)
                    .ToList();
                foreach (var bt in bankTxns)
                {
                    bt.IsCancelled = true;
                    bt.CancelledAt = DateTime.UtcNow;
                    bt.CancelReason = reason;
                }
            }
        }
        db.SaveChanges();
    }

    public ExpenseReportResult GetReport(
        int fiscalYearId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? categoryId = null,
        int? partyId = null,
        int? treasuryAccountId = null)
    {
        var rows = GetList(fiscalYearId, fromDate, toDate, categoryId, partyId, treasuryAccountId, includeCancelled: false);
        var byCat = rows.GroupBy(r => r.Entity.CategoryId)
            .Select(g => new ExpenseReportBucket(g.Key.ToString(), g.First().CategoryName, g.Count(), g.Sum(x => x.Entity.Amount)))
            .OrderByDescending(b => b.TotalAmount).ToList();
        var byParty = rows.GroupBy(r => r.Entity.PartyId ?? 0)
            .Select(g => new ExpenseReportBucket(g.Key.ToString(), g.Key == 0 ? "بدون طرف حساب" : g.First().PartyName, g.Count(), g.Sum(x => x.Entity.Amount)))
            .OrderByDescending(b => b.TotalAmount).ToList();
        var byAcc = rows.GroupBy(r => r.AccountSummary)
            .Select(g => new ExpenseReportBucket(g.Key, g.Key, g.Count(), g.Sum(x => x.Entity.Amount)))
            .OrderByDescending(b => b.TotalAmount).ToList();
        return new ExpenseReportResult(rows.Count, rows.Sum(r => r.Entity.Amount), byCat, byParty, byAcc, rows);
    }
}

#endregion

#region Module 2: تسویه طرف حساب (Counterparty Settlement)

public enum SettlementPartyRole
{
    Customer = 1,
    Supplier = 2,
}

public sealed record OpenSettlementDocumentRow(
    string TargetType,
    int TargetId,
    string TargetLabel,
    int DocumentNumber,
    DateTime Date,
    decimal TotalAmount,
    decimal SettledAmount,
    decimal RemainingAmount,
    bool IsDeduction,
    string SettlementStatusLabel);

public sealed record PartySettlementHistoryRow(
    DateTime Date,
    string KindLabel,
    string NumberLabel,
    decimal Amount,
    string Description,
    string StatusLabel);

public class CounterpartySettlementService
{
    private readonly string _dbPath;
    public CounterpartySettlementService(string dbPath) => _dbPath = dbPath;

    public List<Party> GetActiveParties(SettlementPartyRole role)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Parties.Where(p => p.IsActive);
        q = role == SettlementPartyRole.Customer ? q.Where(p => p.IsCustomer) : q.Where(p => p.IsSupplier);
        return q.OrderBy(p => p.DisplayName).ToList();
    }

    public decimal GetPartyNetBalance(int fiscalYearId, int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        var party = db.Parties.FirstOrDefault(p => p.Id == partyId);
        if (party is null) return 0m;
        var cust = db.Customers.FirstOrDefault(c => c.PartyId == party.Id);
        var sup = db.Suppliers.FirstOrDefault(s => s.PartyId == party.Id);
        var lines = db.DocumentLines
            .Where(l => l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed)
                        && (l.PartyId == partyId
                            || (cust != null && l.CustomerId == cust.Id)
                            || (sup != null && l.SupplierId == sup.Id)))
            .Select(l => new { l.Debit, l.Credit })
            .ToList();
        return lines.Sum(l => l.Debit - l.Credit);
    }

    public List<OpenSettlementDocumentRow> GetOpenDocuments(
        int fiscalYearId, SettlementPartyRole role, int partyId, bool includeSettled = false)
    {
        using var db = new NovinDbContext(_dbPath);
        var rows = new List<OpenSettlementDocumentRow>();
        var cust = db.Customers.FirstOrDefault(c => c.PartyId == partyId);
        var sup = db.Suppliers.FirstOrDefault(s => s.PartyId == partyId);

        if (role == SettlementPartyRole.Customer && cust is not null)
        {
            var invoices = db.SalesInvoices.Include(i => i.Lines)
                .Where(i => i.FiscalYearId == fiscalYearId && i.CustomerId == cust.Id && i.Status == InvoiceStatus.Confirmed)
                .OrderBy(i => i.Date).ThenBy(i => i.InvoiceNumber).ToList();
            foreach (var inv in invoices)
            {
                var settled = TreasuryBalanceHelper.GetSalesInvoiceSettled(db, inv.Id);
                var rem = Math.Max(0m, inv.Total - settled);
                if (!includeSettled && rem <= 0.01m) continue;
                var status = rem <= 0.01m ? "تسویه‌شده" : (settled > 0.01m ? "تسویه جزئی" : "تسویه‌نشده");
                rows.Add(new("SalesInvoice", inv.Id, "فاکتور فروش", inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, false, status));
            }

            var returns = db.SalesReturns.Include(r => r.Lines)
                .Where(r => r.FiscalYearId == fiscalYearId && r.CustomerId == cust.Id && r.Status == ReturnStatus.Confirmed)
                .OrderBy(r => r.Date).ThenBy(r => r.ReturnNumber).ToList();
            foreach (var ret in returns)
            {
                var settled = TreasuryBalanceHelper.GetSalesReturnSettled(db, ret.Id);
                var rem = Math.Max(0m, ret.Total - settled);
                if (!includeSettled && rem <= 0.01m) continue;
                var status = rem <= 0.01m ? "تسویه‌شده" : (settled > 0.01m ? "تسویه جزئی" : "تسویه‌نشده");
                rows.Add(new("SalesReturn", ret.Id, "برگشت از فروش", ret.ReturnNumber, ret.Date, ret.Total, settled, rem, true, status));
            }
        }
        else if (role == SettlementPartyRole.Supplier && sup is not null)
        {
            var invoices = db.PurchaseInvoices.Include(i => i.Lines)
                .Where(i => i.FiscalYearId == fiscalYearId && i.SupplierId == sup.Id && i.Status == InvoiceStatus.Confirmed)
                .OrderBy(i => i.Date).ThenBy(i => i.InvoiceNumber).ToList();
            foreach (var inv in invoices)
            {
                var settled = TreasuryBalanceHelper.GetPurchaseInvoiceSettled(db, inv.Id);
                var rem = Math.Max(0m, inv.Total - settled);
                if (!includeSettled && rem <= 0.01m) continue;
                var status = rem <= 0.01m ? "تسویه‌شده" : (settled > 0.01m ? "تسویه جزئی" : "تسویه‌نشده");
                rows.Add(new("PurchaseInvoice", inv.Id, "فاکتور خرید", inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, false, status));
            }

            var returns = db.PurchaseReturns.Include(r => r.Lines)
                .Where(r => r.FiscalYearId == fiscalYearId && r.SupplierId == sup.Id && r.Status == ReturnStatus.Confirmed)
                .OrderBy(r => r.Date).ThenBy(r => r.ReturnNumber).ToList();
            foreach (var ret in returns)
            {
                var settled = TreasuryBalanceHelper.GetPurchaseReturnSettled(db, ret.Id);
                var rem = Math.Max(0m, ret.Total - settled);
                if (!includeSettled && rem <= 0.01m) continue;
                var status = rem <= 0.01m ? "تسویه‌شده" : (settled > 0.01m ? "تسویه جزئی" : "تسویه‌نشده");
                rows.Add(new("PurchaseReturn", ret.Id, "برگشت از خرید", ret.ReturnNumber, ret.Date, ret.Total, settled, rem, true, status));
            }
        }

        return rows.OrderBy(r => r.Date).ThenBy(r => r.DocumentNumber).ToList();
    }

    public static decimal ComputeNetSettleable(IEnumerable<(decimal Amount, bool IsDeduction)> selected)
    {
        var gross = 0m;
        var deduct = 0m;
        foreach (var (amt, isDed) in selected)
        {
            if (amt <= 0m) continue;
            if (isDed) deduct += amt;
            else gross += amt;
        }
        return gross - deduct;
    }

    public List<PartySettlementHistoryRow> GetPartySettlementHistory(int fiscalYearId, int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        var custId = db.Customers.Where(c => c.PartyId == partyId).Select(c => (int?)c.Id).FirstOrDefault();
        var supId = db.Suppliers.Where(s => s.PartyId == partyId).Select(s => (int?)s.Id).FirstOrDefault();

        var history = new List<PartySettlementHistoryRow>();

        var receipts = db.Receipts
            .Where(r => r.FiscalYearId == fiscalYearId
                        && (r.PartyId == partyId
                            || (custId != null && r.CustomerId == custId)
                            || (supId != null && r.SupplierId == supId)))
            .ToList();
        foreach (var r in receipts)
        {
            history.Add(new(r.Date, "رسید دریافت", $"#{r.ReceiptNumber}", r.Amount,
                r.Description ?? "دریافت", r.IsCancelled ? "ابطال‌شده" : "تأییدشده"));
        }

        var payments = db.Payments
            .Where(p => p.FiscalYearId == fiscalYearId
                        && (p.PartyId == partyId
                            || (custId != null && p.CustomerId == custId)
                            || (supId != null && p.SupplierId == supId)))
            .ToList();
        foreach (var p in payments)
        {
            history.Add(new(p.Date, "رسید پرداخت", $"#{p.PaymentNumber}", p.Amount,
                p.Description ?? "پرداخت", p.IsCancelled ? "ابطال‌شده" : "تأییدشده"));
        }

        var offsets = db.AccountOffsets
            .Include(o => o.FirstParty).Include(o => o.SecondParty)
            .Where(o => o.FiscalYearId == fiscalYearId && (o.FirstPartyId == partyId || o.SecondPartyId == partyId))
            .ToList();
        foreach (var o in offsets)
        {
            var other = o.FirstPartyId == partyId ? o.SecondParty?.DisplayName : o.FirstParty?.DisplayName;
            history.Add(new(o.Date, "تهاتر حساب‌ها", $"#{o.OffsetNumber}", o.Amount,
                $"تهاتر با {other ?? "طرف حساب"} — {o.Description ?? ""}".TrimEnd(' ', '—'),
                o.IsCancelled ? "ابطال‌شده" : "تأییدشده"));
        }

        return history.OrderByDescending(h => h.Date).ToList();
    }
}

#endregion

#region Module 3: تهاتر حساب‌ها (Account Offset)

public sealed record AccountOffsetLineInput(
    int PartyId,
    OffsetDirection Direction,
    string TargetType,
    int TargetId,
    decimal Amount,
    string? Description = null);

public sealed record AccountOffsetRequest(
    int FiscalYearId,
    DateTime Date,
    int PartyOneId,
    int PartyTwoId,
    decimal Amount,
    string Description,
    List<AccountOffsetLineInput> Lines,
    string CreatedBy = "system");

public sealed record AccountOffsetListRow(
    AccountOffset Entity,
    string PartyOneName,
    string PartyTwoName,
    string StatusLabel,
    int? DocumentNumber,
    int LineCount);

public sealed record AccountOffsetDetails(
    AccountOffset Offset,
    string PartyOneName,
    string PartyTwoName,
    int? DocumentNumber,
    List<AccountOffsetLine> Lines,
    Dictionary<int, string> PartyNames);

public sealed record PartyOffsetTargetRow(
    string TargetType,
    int TargetId,
    int DocumentNumber,
    DateTime Date,
    decimal TotalAmount,
    decimal SettledAmount,
    decimal RemainingAmount,
    string Label,
    bool IsReceivable);

public sealed record PartyBalanceSnapshot(
    int PartyId,
    string DisplayName,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal NetBalance,
    string BalanceLabel);

public class AccountOffsetService
{
    private readonly string _dbPath;
    public AccountOffsetService(string dbPath) => _dbPath = dbPath;

    public int GetNextOffsetNumber()
    {
        using var db = new NovinDbContext(_dbPath);
        return (db.AccountOffsets.Max(o => (int?)o.OffsetNumber) ?? 0) + 1;
    }

    public PartyBalanceSnapshot GetPartyBalanceSnapshot(int fiscalYearId, int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        var party = db.Parties.FirstOrDefault(p => p.Id == partyId)
            ?? throw new InvalidOperationException("طرف حساب یافت نشد.");
        var custId = db.Customers.Where(c => c.PartyId == partyId).Select(c => (int?)c.Id).FirstOrDefault();
        var supId = db.Suppliers.Where(s => s.PartyId == partyId).Select(s => (int?)s.Id).FirstOrDefault();

        var lines = db.DocumentLines
            .Where(l => l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed)
                        && (l.PartyId == partyId
                            || (custId != null && l.CustomerId == custId)
                            || (supId != null && l.SupplierId == supId)))
            .Select(l => new { l.Debit, l.Credit })
            .ToList();

        var dr = lines.Sum(l => l.Debit);
        var cr = lines.Sum(l => l.Credit);
        var net = dr - cr;
        var label = net > 0.01m ? "بدهکار" : (net < -0.01m ? "بستانکار" : "تسویه");
        return new PartyBalanceSnapshot(partyId, party.DisplayName, dr, cr, net, label);
    }

    public List<PartyOffsetTargetRow> GetOffsettableTargets(int fiscalYearId, int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        var custId = db.Customers.Where(c => c.PartyId == partyId).Select(c => (int?)c.Id).FirstOrDefault();
        var supId = db.Suppliers.Where(s => s.PartyId == partyId).Select(s => (int?)s.Id).FirstOrDefault();
        var list = new List<PartyOffsetTargetRow>();

        if (custId.HasValue)
        {
            foreach (var inv in db.SalesInvoices.Include(i => i.Lines)
                         .Where(i => i.FiscalYearId == fiscalYearId && i.CustomerId == custId.Value && i.Status == InvoiceStatus.Confirmed)
                         .OrderBy(i => i.Date))
            {
                var settled = TreasuryBalanceHelper.GetSalesInvoiceSettled(db, inv.Id);
                var rem = inv.Total - settled;
                if (rem > 0.01m)
                    list.Add(new("SalesInvoice", inv.Id, inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, $"فاکتور فروش #{inv.InvoiceNumber}", IsReceivable: true));
            }
            foreach (var ret in db.SalesReturns.Include(r => r.Lines)
                         .Where(r => r.FiscalYearId == fiscalYearId && r.CustomerId == custId.Value && r.Status == ReturnStatus.Confirmed)
                         .OrderBy(r => r.Date))
            {
                var settled = TreasuryBalanceHelper.GetSalesReturnSettled(db, ret.Id);
                var rem = ret.Total - settled;
                if (rem > 0.01m)
                    list.Add(new("SalesReturn", ret.Id, ret.ReturnNumber, ret.Date, ret.Total, settled, rem, $"برگشت از فروش #{ret.ReturnNumber}", IsReceivable: false));
            }
        }
        if (supId.HasValue)
        {
            foreach (var inv in db.PurchaseInvoices.Include(i => i.Lines)
                         .Where(i => i.FiscalYearId == fiscalYearId && i.SupplierId == supId.Value && i.Status == InvoiceStatus.Confirmed)
                         .OrderBy(i => i.Date))
            {
                var settled = TreasuryBalanceHelper.GetPurchaseInvoiceSettled(db, inv.Id);
                var rem = inv.Total - settled;
                if (rem > 0.01m)
                    list.Add(new("PurchaseInvoice", inv.Id, inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, $"فاکتور خرید #{inv.InvoiceNumber}", IsReceivable: false));
            }
            foreach (var ret in db.PurchaseReturns.Include(r => r.Lines)
                         .Where(r => r.FiscalYearId == fiscalYearId && r.SupplierId == supId.Value && r.Status == ReturnStatus.Confirmed)
                         .OrderBy(r => r.Date))
            {
                var settled = TreasuryBalanceHelper.GetPurchaseReturnSettled(db, ret.Id);
                var rem = ret.Total - settled;
                if (rem > 0.01m)
                    list.Add(new("PurchaseReturn", ret.Id, ret.ReturnNumber, ret.Date, ret.Total, settled, rem, $"برگشت از خرید #{ret.ReturnNumber}", IsReceivable: true));
            }
        }

        return list.OrderBy(t => t.Date).ThenBy(t => t.DocumentNumber).ToList();
    }

    public List<AccountOffsetListRow> GetAll(
        int fiscalYearId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? partyId = null,
        bool includeCancelled = true,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.AccountOffsets
            .Include(o => o.FirstParty)
            .Include(o => o.SecondParty)
            .Include(o => o.Lines)
            .Where(o => o.FiscalYearId == fiscalYearId);

        if (fromDate.HasValue) q = q.Where(o => o.Date >= fromDate.Value.Date);
        if (toDate.HasValue) q = q.Where(o => o.Date <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        if (partyId.HasValue) q = q.Where(o => o.FirstPartyId == partyId.Value || o.SecondPartyId == partyId.Value);
        if (!includeCancelled) q = q.Where(o => !o.IsCancelled);

        var items = q.OrderByDescending(o => o.Date).ThenByDescending(o => o.OffsetNumber).ToList();
        var docMap = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "AccountOffset" && d.ReferenceId != null)
            .ToDictionary(d => d.Id, d => d.DocumentNumber);

        var term = string.IsNullOrWhiteSpace(search) ? null : BankHelper.NormalizeDigits(search).Trim();
        var rows = new List<AccountOffsetListRow>(items.Count);
        foreach (var o in items)
        {
            var p1 = o.FirstParty?.DisplayName ?? "—";
            var p2 = o.SecondParty?.DisplayName ?? "—";
            if (term is not null)
            {
                var hit = o.OffsetNumber.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                          || p1.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || p2.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || (o.Description ?? "").Contains(term, StringComparison.OrdinalIgnoreCase);
                if (!hit) continue;
            }
            int? docNo = o.AccountingDocumentId.HasValue && docMap.TryGetValue(o.AccountingDocumentId.Value, out var dn) ? dn : null;
            rows.Add(new(o, p1, p2, o.IsCancelled ? "ابطال‌شده" : "تأییدشده", docNo, o.Lines.Count));
        }
        return rows;
    }

    public AccountOffsetDetails GetDetails(int offsetId)
    {
        using var db = new NovinDbContext(_dbPath);
        var offset = db.AccountOffsets
            .Include(o => o.FirstParty)
            .Include(o => o.SecondParty)
            .Include(o => o.Lines)
            .FirstOrDefault(o => o.Id == offsetId)
            ?? throw new InvalidOperationException("سند تهاتر یافت نشد.");
        var partyNames = db.Parties.ToDictionary(p => p.Id, p => p.DisplayName);
        int? docNo = offset.AccountingDocumentId.HasValue
            ? db.Documents.Where(d => d.Id == offset.AccountingDocumentId.Value).Select(d => (int?)d.DocumentNumber).FirstOrDefault()
            : null;
        return new AccountOffsetDetails(
            offset, offset.FirstParty?.DisplayName ?? "—", offset.SecondParty?.DisplayName ?? "—",
            docNo, offset.Lines.OrderBy(l => l.Id).ToList(), partyNames);
    }

    public AccountOffset Create(AccountOffsetRequest req)
    {
        if (req.Amount <= 0m)
            throw new InvalidOperationException("مبلغ تهاتر باید بزرگ‌تر از صفر باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        var p1 = TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.PartyOneId, null, null, preferReceivable: true);
        var p2 = TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.PartyTwoId, null, null, preferReceivable: false);

        if (req.PartyOneId == req.PartyTwoId)
        {
            if (p1.CustomerId is null || p1.SupplierId is null)
                throw new InvalidOperationException("برای تهاتر حساب یک طرف حساب با خودش، طرف حساب باید هم‌زمان مشتری و تأمین‌کننده باشد.");
        }

        var lines = req.Lines?.Where(l => l.Amount > 0m).ToList() ?? new List<AccountOffsetLineInput>();
        if (lines.Count > 0)
        {
            var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in lines)
            {
                var key = $"{l.TargetType}:{l.TargetId}";
                if (!seenTargets.Add(key))
                    throw new InvalidOperationException("یک سند/فاکتور به‌صورت تکراری در لیست تهاتر انتخاب شده است.");

                if (l.TargetType == "SalesInvoice")
                {
                    var inv = db.SalesInvoices.Include(i => i.Lines).FirstOrDefault(i => i.Id == l.TargetId)
                        ?? throw new InvalidOperationException("فاکتور فروش انتخاب‌شده برای تهاتر یافت نشد.");
                    var rem = inv.Total - TreasuryBalanceHelper.GetSalesInvoiceSettled(db, inv.Id);
                    if (l.Amount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تهاتر فاکتور فروش #{inv.InvoiceNumber} بیشتر از مانده قابل تسویه ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
                else if (l.TargetType == "PurchaseInvoice")
                {
                    var inv = db.PurchaseInvoices.Include(i => i.Lines).FirstOrDefault(i => i.Id == l.TargetId)
                        ?? throw new InvalidOperationException("فاکتور خرید انتخاب‌شده برای تهاتر یافت نشد.");
                    var rem = inv.Total - TreasuryBalanceHelper.GetPurchaseInvoiceSettled(db, inv.Id);
                    if (l.Amount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تهاتر فاکتور خرید #{inv.InvoiceNumber} بیشتر از مانده قابل تسویه ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
                else if (l.TargetType == "SalesReturn")
                {
                    var ret = db.SalesReturns.Include(r => r.Lines).FirstOrDefault(r => r.Id == l.TargetId)
                        ?? throw new InvalidOperationException("برگشت از فروش انتخاب‌شده یافت نشد.");
                    var rem = ret.Total - TreasuryBalanceHelper.GetSalesReturnSettled(db, ret.Id);
                    if (l.Amount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تهاتر برگشت از فروش #{ret.ReturnNumber} بیشتر از مانده ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
                else if (l.TargetType == "PurchaseReturn")
                {
                    var ret = db.PurchaseReturns.Include(r => r.Lines).FirstOrDefault(r => r.Id == l.TargetId)
                        ?? throw new InvalidOperationException("برگشت از خرید انتخاب‌شده یافت نشد.");
                    var rem = ret.Total - TreasuryBalanceHelper.GetPurchaseReturnSettled(db, ret.Id);
                    if (l.Amount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تهاتر برگشت از خرید #{ret.ReturnNumber} بیشتر از مانده ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
            }

            var recSum = lines.Where(l => l.Direction == OffsetDirection.Receivable).Sum(l => l.Amount);
            var paySum = lines.Where(l => l.Direction == OffsetDirection.Payable).Sum(l => l.Amount);
            if (recSum > 0m && paySum > 0m && Math.Abs(recSum - paySum) > 0.01m)
                throw new InvalidOperationException($"جمع اسناد مطالباتی ({PersianNumberHelper.FormatMoney(recSum)}) و بدهی ({PersianNumberHelper.FormatMoney(paySum)}) در تهاتر برابر نیست.");
            if (recSum > req.Amount + 0.01m || paySum > req.Amount + 0.01m)
                throw new InvalidOperationException("مبلغ تخصیص‌داده‌شده به اسناد نمی‌تواند از مبلغ کل تهاتر بیشتر باشد.");
        }

        // Duplicate offset guard for same day + parties + amount
        var sameDayDup = db.AccountOffsets.Any(o =>
            o.FiscalYearId == req.FiscalYearId
            && !o.IsCancelled
            && o.Date.Date == req.Date.Date
            && o.FirstPartyId == req.PartyOneId
            && o.SecondPartyId == req.PartyTwoId
            && Math.Abs(o.Amount - req.Amount) < 0.01m
            && o.Description == (req.Description ?? "").Trim());
        if (sameDayDup)
            throw new InvalidOperationException("سند تهاتر مشابهی با همین تاریخ، طرف حساب‌ها و مبلغ قبلاً ثبت شده است.");

        var nextNo = (db.AccountOffsets.Max(o => (int?)o.OffsetNumber) ?? 0) + 1;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? $"تهاتر حساب «{p1.Name}» با «{p2.Name}»"
            : req.Description.Trim();

        var offset = new AccountOffset
        {
            OffsetNumber = nextNo,
            Date = req.Date,
            FirstPartyId = req.PartyOneId,
            SecondPartyId = req.PartyTwoId,
            Amount = req.Amount,
            Description = desc,
            FiscalYearId = req.FiscalYearId,
            CreatedBy = user,
            CreatedAt = DateTime.UtcNow,
        };
        db.AccountOffsets.Add(offset);
        db.SaveChanges();

        foreach (var l in lines)
        {
            var ol = new AccountOffsetLine
            {
                AccountOffsetId = offset.Id,
                PartyId = l.PartyId,
                Direction = l.Direction,
                TargetType = l.TargetType,
                TargetId = l.TargetId,
                Amount = l.Amount,
                Description = l.Description,
            };
            db.AccountOffsetLines.Add(ol);
            db.VoucherAllocations.Add(new VoucherAllocation
            {
                AccountOffsetId = offset.Id,
                SalesInvoiceId = l.TargetType == "SalesInvoice" ? l.TargetId : null,
                PurchaseInvoiceId = l.TargetType == "PurchaseInvoice" ? l.TargetId : null,
                SalesReturnId = l.TargetType == "SalesReturn" ? l.TargetId : null,
                PurchaseReturnId = l.TargetType == "PurchaseReturn" ? l.TargetId : null,
                AllocatedAmount = l.Amount,
                Description = $"تهاتر #{nextNo}: {l.Description ?? desc}",
            });
        }

        // Balanced double-entry offset journal: Debit SecondParty (reduces payable), Credit FirstParty (reduces receivable)
        var drLedger = req.PartyOneId == req.PartyTwoId
            ? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2111").Id
            : p2.DefaultLedgerId;
        var crLedger = req.PartyOneId == req.PartyTwoId
            ? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1210").Id
            : p1.DefaultLedgerId;

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(drLedger, req.Amount, 0m, $"تهاتر حساب #{nextNo} ({p2.Name}): {desc}",
                CustomerId: p2.CustomerId, SupplierId: p2.SupplierId, PartyId: p2.PartyId),
            new(crLedger, 0m, req.Amount, $"تهاتر حساب #{nextNo} ({p1.Name}): {desc}",
                CustomerId: p1.CustomerId, SupplierId: p1.SupplierId, PartyId: p1.PartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo, req.Date, $"سند تهاتر حساب #{nextNo} - {p1.Name} / {p2.Name}",
            req.FiscalYearId, journal, isAutomatic: true, "AccountOffset", offset.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        offset.AccountingDocumentId = doc.Id;
        BankHelper.LogAudit(db, user, "AccountOffset.Create",
            $"ثبت تهاتر #{nextNo} بین «{p1.Name}» و «{p2.Name}» به مبلغ {PersianNumberHelper.FormatMoney(req.Amount)}");
        db.SaveChanges();
        tx.Commit();
        return offset;
    }

    public void Cancel(int offsetId, string reason, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var offset = db.AccountOffsets.FirstOrDefault(o => o.Id == offsetId)
            ?? throw new InvalidOperationException("سند تهاتر یافت نشد.");
        if (offset.IsCancelled)
            throw new InvalidOperationException("این سند تهاتر قبلاً ابطال شده است.");
        PostingGuards.EnsureFiscalYearOpen(db, offset.FiscalYearId);

        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال سند تهاتر" : reason.Trim();
        if (offset.AccountingDocumentId.HasValue)
        {
            var origDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == offset.AccountingDocumentId.Value);
            if (origDoc is not null && origDoc.Status == DocumentStatus.Posted)
            {
                var revLines = origDoc.Lines
                    .Select(l => new AccountingEngine.JournalLine(
                        l.AccountId, l.Credit, l.Debit, $"برگشت: {l.Description}",
                        l.CustomerId, l.SupplierId, l.PartyId))
                    .ToList();
                var revNo = PostingGuards.NextDocNumber(db, offset.FiscalYearId);
                var revDoc = new AccountingEngine().CreateDocument(
                    revNo, DateTime.Today, $"سند برگشتی تهاتر #{offset.OffsetNumber} - {cleanReason}",
                    offset.FiscalYearId, revLines, isAutomatic: true, "AccountOffsetReversal", offset.Id);
                db.Documents.Add(revDoc);
                origDoc.Status = DocumentStatus.Reversed;
            }
        }

        offset.IsCancelled = true;
        offset.CancelledAt = DateTime.UtcNow;
        offset.CancelReason = cleanReason;
        BankHelper.LogAudit(db, username, "AccountOffset.Cancel", $"ابطال سند تهاتر #{offset.OffsetNumber}: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
    }
}

#endregion
