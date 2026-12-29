using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record SalesInvoiceItemInput(
    int ProductId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    int? AppliedDiscountRuleId = null,
    string? AppliedDiscountTitle = null);

public sealed record SalesSettlementInput(
    SettlementMethod Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    string? CheckNumber = null,
    string? BankName = null,
    DateTime? CheckDueDate = null,
    string? ReferenceNumber = null,
    string? Description = null,
    int? PosTerminalId = null,
    int? PosTransactionId = null);

public sealed record PurchaseSettlementInput(
    SettlementMethod Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    string? CheckNumber = null,
    string? BankName = null,
    DateTime? CheckDueDate = null,
    string? ReferenceNumber = null,
    string? Description = null);

public sealed class SalesInvoiceSummary
{
    public required SalesInvoice Invoice { get; init; }
    public decimal CashAmount { get; init; }
    public decimal PosAmount { get; init; }
    public decimal BankTransferAmount { get; init; }
    public decimal CheckAmount { get; init; }
    public decimal CreditAmount { get; init; }
    public decimal SubsequentPaidAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal RemainingAmount { get; init; }
    public decimal TotalCost { get; init; }
    public decimal EstimatedProfit { get; init; }
    public string SettlementSummary { get; init; } = "";
    public string StatusLabel => InvoiceStatusLabel(Invoice.Status);

    public static string InvoiceStatusLabel(InvoiceStatus status) => status switch
    {
        InvoiceStatus.Draft => "پیش‌نویس",
        InvoiceStatus.Suspended => "معلق",
        InvoiceStatus.Confirmed => "تأییدشده",
        InvoiceStatus.Cancelled => "باطل‌شده",
        _ => "—",
    };

    public static string SettlementMethodLabel(SettlementMethod method) => method switch
    {
        SettlementMethod.Cash => "نقدی",
        SettlementMethod.Pos => "کارتخوان",
        SettlementMethod.BankTransfer => "حواله بانکی",
        SettlementMethod.Check => "چک",
        SettlementMethod.Credit => "نسیه",
        _ => "—",
    };
}

public sealed class PurchaseInvoiceSummary
{
    public required PurchaseInvoice Invoice { get; init; }
    public decimal CashAmount { get; init; }
    public decimal BankTransferAmount { get; init; }
    public decimal CheckAmount { get; init; }
    public decimal CreditAmount { get; init; }
    public decimal SubsequentPaidAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal RemainingAmount { get; init; }
    public string SettlementSummary { get; init; } = "";
    public string StatusLabel => SalesInvoiceSummary.InvoiceStatusLabel(Invoice.Status);
}

public sealed class InvoiceHistoryResult
{
    public List<AccountingDocument> Documents { get; init; } = new();
    public List<Receipt> Receipts { get; init; } = new();
    public List<Payment> Payments { get; init; } = new();
    public List<Check> Checks { get; init; } = new();
    public List<PosTransaction> PosTransactions { get; init; } = new();
    public List<InventoryMovement> InventoryMovements { get; init; } = new();
    public List<SalesReturn> SalesReturns { get; init; } = new();
    public List<PurchaseReturn> PurchaseReturns { get; init; } = new();
}

public class SalesService
{
    private readonly string _dbPath;
    public SalesService(string dbPath) => _dbPath = dbPath;

    public List<SalesInvoice> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesInvoices
            .Include(s => s.Customer)
            .Include(s => s.SaleType)
            .Include(s => s.SellerParty)
            .Include(s => s.Warehouse)
            .Include(s => s.Lines).ThenInclude(l => l.Product)
            .Include(s => s.Settlements).ThenInclude(p => p.TreasuryAccount)
            .Include(s => s.Settlements).ThenInclude(p => p.Check)
            .Where(s => s.FiscalYearId == fiscalYearId)
            .OrderByDescending(s => s.Date).ThenByDescending(s => s.InvoiceNumber)
            .ToList();
    }

    public SalesInvoiceSummary? GetSummaryById(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.SalesInvoices
            .Include(s => s.Customer)
            .Include(s => s.SaleType)
            .Include(s => s.SellerParty)
            .Include(s => s.Warehouse)
            .Include(s => s.Lines).ThenInclude(l => l.Product)
            .Include(s => s.Settlements).ThenInclude(p => p.TreasuryAccount)
            .Include(s => s.Settlements).ThenInclude(p => p.Check)
            .FirstOrDefault(s => s.Id == invoiceId);
        if (invoice is null) return null;
        return BuildSummaries(db, new List<SalesInvoice> { invoice }).First();
    }

    public List<SalesInvoiceSummary> GetSummaries(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoices = db.SalesInvoices
            .Include(s => s.Customer)
            .Include(s => s.SaleType)
            .Include(s => s.SellerParty)
            .Include(s => s.Warehouse)
            .Include(s => s.Lines).ThenInclude(l => l.Product)
            .Include(s => s.Settlements).ThenInclude(p => p.TreasuryAccount)
            .Include(s => s.Settlements).ThenInclude(p => p.Check)
            .Where(s => s.FiscalYearId == fiscalYearId)
            .OrderByDescending(s => s.Date).ThenByDescending(s => s.InvoiceNumber)
            .ToList();
        return BuildSummaries(db, invoices);
    }

    public InvoiceHistoryResult GetInvoiceHistory(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var receipts = db.Receipts
            .Include(r => r.TreasuryAccount)
            .Where(r => r.SalesInvoiceId == invoiceId)
            .OrderByDescending(r => r.Date).ThenByDescending(r => r.ReceiptNumber)
            .ToList();
        var receiptIds = receipts.Select(r => r.Id).ToList();

        var checkIds = db.SalesInvoiceSettlements
            .Where(s => s.SalesInvoiceId == invoiceId && s.CheckId != null)
            .Select(s => s.CheckId!.Value)
            .ToList();
        var checks = checkIds.Count == 0
            ? new List<Check>()
            : db.Checks.Where(c => checkIds.Contains(c.Id)).OrderBy(c => c.DueDate).ToList();

        var posTxns = db.PosTransactions
            .Include(p => p.PosTerminal)
            .Where(p => p.SalesInvoiceId == invoiceId)
            .OrderByDescending(p => p.CreatedAt)
            .ToList();

        var docs = db.Documents
            .Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d =>
                ((d.ReferenceType == "SalesInvoice" || d.ReferenceType == "SalesInvoiceCancel") && d.ReferenceId == invoiceId)
                || (d.ReferenceType == "Receipt" && d.ReferenceId != null && receiptIds.Contains(d.ReferenceId.Value)))
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.DocumentNumber)
            .ToList();

        var movements = db.InventoryMovements
            .Include(m => m.Product)
            .Where(m => (m.ReferenceType == "SalesInvoice" || m.ReferenceType == "SalesInvoiceCancel") && m.ReferenceId == invoiceId)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id)
            .ToList();

        var returns = db.SalesReturns
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .Where(r => r.SalesInvoiceId == invoiceId)
            .OrderByDescending(r => r.Date).ThenByDescending(r => r.ReturnNumber)
            .ToList();

        return new InvoiceHistoryResult
        {
            Documents = docs,
            Receipts = receipts,
            Checks = checks,
            PosTransactions = posTxns,
            InventoryMovements = movements,
            SalesReturns = returns,
        };
    }

    private static List<SalesInvoiceSummary> BuildSummaries(NovinDbContext db, List<SalesInvoice> invoices)
    {
        if (invoices.Count == 0) return new List<SalesInvoiceSummary>();

        var invoiceIds = invoices.Select(i => i.Id).ToList();

        var receipts = db.Receipts
            .Where(r => !r.IsCancelled && r.SalesInvoiceId != null && invoiceIds.Contains(r.SalesInvoiceId.Value))
            .Select(r => new { r.Id, SalesInvoiceId = r.SalesInvoiceId!.Value, r.Amount })
            .ToList();

        var receiptIds = receipts.Select(r => r.Id).ToList();
        var standaloneReceiptDocIds = receiptIds.Count == 0
            ? new HashSet<int>()
            : db.Documents
                .Where(d => d.ReferenceType == "Receipt" && d.ReferenceId != null && receiptIds.Contains(d.ReferenceId.Value))
                .Select(d => d.ReferenceId!.Value)
                .ToHashSet();

        var subsequentByInvoice = receipts
            .Where(r => standaloneReceiptDocIds.Contains(r.Id))
            .GroupBy(r => r.SalesInvoiceId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Amount));

        var issueMovements = db.InventoryMovements
            .Where(m => m.ReferenceType == "SalesInvoice" && m.ReferenceId != null && invoiceIds.Contains(m.ReferenceId.Value) && m.Type == InventoryMovementType.Issue)
            .ToList()
            .GroupBy(m => m.ReferenceId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<SalesInvoiceSummary>(invoices.Count);
        foreach (var inv in invoices)
        {
            decimal cash = 0m, pos = 0m, bank = 0m, check = 0m, credit = 0m;
            if (inv.Settlements.Count > 0)
            {
                cash = inv.Settlements.Where(s => s.Method == SettlementMethod.Cash).Sum(s => s.Amount);
                pos = inv.Settlements.Where(s => s.Method == SettlementMethod.Pos).Sum(s => s.Amount);
                bank = inv.Settlements.Where(s => s.Method == SettlementMethod.BankTransfer).Sum(s => s.Amount);
                check = inv.Settlements.Where(s => s.Method == SettlementMethod.Check).Sum(s => s.Amount);
                credit = inv.Settlements.Where(s => s.Method == SettlementMethod.Credit).Sum(s => s.Amount);
            }
            else if (inv.Type == InvoiceType.Cash)
            {
                cash = inv.Total;
            }
            else
            {
                credit = inv.Total;
            }

            subsequentByInvoice.TryGetValue(inv.Id, out var subsequentPaid);
            var paid = inv.Status == InvoiceStatus.Confirmed ? cash + pos + bank + check + subsequentPaid : 0m;
            var remaining = inv.Status == InvoiceStatus.Confirmed ? Math.Max(0m, inv.Total - paid) : 0m;

            decimal totalCost = 0m;
            issueMovements.TryGetValue(inv.Id, out var invIssues);
            var remainingIssues = invIssues?.ToList();
            foreach (var line in inv.Lines)
            {
                if (line.UnitCost > 0m)
                {
                    totalCost += line.Quantity * line.UnitCost;
                }
                else if (remainingIssues is not null)
                {
                    var matched = remainingIssues.FirstOrDefault(m => m.ProductId == line.ProductId && m.Quantity == line.Quantity)
                                  ?? remainingIssues.FirstOrDefault(m => m.ProductId == line.ProductId);
                    if (matched is not null)
                    {
                        totalCost += line.Quantity * matched.UnitPrice;
                        remainingIssues.Remove(matched);
                    }
                    else
                    {
                        totalCost += line.Quantity * (line.Product?.AverageCost ?? 0m);
                    }
                }
                else
                {
                    totalCost += line.Quantity * (line.Product?.AverageCost ?? 0m);
                }
            }

            var netSales = inv.SubTotalAfterLineDiscounts - inv.Discount;
            var profit = netSales - totalCost;

            var parts = new List<string>();
            if (cash > 0m) parts.Add("نقدی");
            if (pos > 0m) parts.Add("کارتخوان");
            if (bank > 0m) parts.Add("حواله بانکی");
            if (check > 0m) parts.Add("چک");
            if (credit > 0m) parts.Add("نسیه");
            var settlementSummary = parts.Count > 0 ? string.Join(" + ", parts) : (inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه");

            result.Add(new SalesInvoiceSummary
            {
                Invoice = inv,
                CashAmount = cash,
                PosAmount = pos,
                BankTransferAmount = bank,
                CheckAmount = check,
                CreditAmount = credit,
                SubsequentPaidAmount = subsequentPaid,
                PaidAmount = paid,
                RemainingAmount = remaining,
                TotalCost = totalCost,
                EstimatedProfit = profit,
                SettlementSummary = settlementSummary,
            });
        }
        return result;
    }

    public SalesInvoice Create(int fiscalYearId, DateTime date, int customerId, InvoiceType type, int cashAccountId,
        IReadOnlyList<(int ProductId, decimal Qty, decimal UnitPrice)> items, decimal discount, decimal taxRate, decimal shipping)
    {
        var mapped = items.Select(i => new SalesInvoiceItemInput(i.ProductId, i.Qty, i.UnitPrice)).ToList();
        return CreateAdvanced(fiscalYearId, date, customerId, cashAccountId, mapped,
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: discount, taxRate, shipping,
            settlements: null, fallbackType: type);
    }

    public SalesInvoice CreateAdvanced(
        int fiscalYearId,
        DateTime date,
        int customerId,
        int defaultCashAccountId,
        IReadOnlyList<SalesInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        IReadOnlyList<SalesSettlementInput>? settlements = null,
        InvoiceType? fallbackType = null,
        int? saleTypeId = null,
        int? sellerPartyId = null,
        bool allowCreditLimitWarning = true,
        int? warehouseId = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        bool confirmImmediately = true,
        bool saveAsSuspended = false)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = CreateAdvancedCore(
            db, fiscalYearId, date, customerId, defaultCashAccountId, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping, settlements, fallbackType, saleTypeId,
            sellerPartyId, allowCreditLimitWarning, warehouseId, dutiesRate, otherCharges, notes,
            confirmImmediately, saveAsSuspended);
        tx.Commit();
        return invoice;
    }

    public SalesInvoice UpdateDraft(
        int invoiceId,
        DateTime date,
        int customerId,
        int defaultCashAccountId,
        IReadOnlyList<SalesInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        IReadOnlyList<SalesSettlementInput>? settlements = null,
        InvoiceType? fallbackType = null,
        int? saleTypeId = null,
        int? sellerPartyId = null,
        int? warehouseId = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        bool saveAsSuspended = false)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.SalesInvoices
            .Include(s => s.Lines)
            .Include(s => s.Settlements)
            .FirstOrDefault(s => s.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش یافت نشد.");
        if (invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
            throw new InvalidOperationException("فقط فاکتورهای پیش‌نویس یا معلق قابل ویرایش هستند.");

        var (customer, _, defaultCash, normalizedLines, effectiveInvDiscount, taxAmount, dutiesAmount, total, effectiveSettlements, computedType, primaryCashId) =
            ValidateSalesInputs(db, invoice.FiscalYearId, customerId, defaultCashAccountId, items,
                invoiceDiscountPercent, invoiceDiscountAmount, taxRate, dutiesRate, shipping, otherCharges,
                settlements, fallbackType, sellerPartyId, warehouseId, enforceStockAndCredit: false, allowCreditLimitWarning: true);

        invoice.Date = date;
        invoice.CustomerId = customer.Id;
        invoice.Type = computedType;
        invoice.Status = saveAsSuspended ? InvoiceStatus.Suspended : InvoiceStatus.Draft;
        invoice.CashAccountId = primaryCashId;
        invoice.SaleTypeId = saleTypeId;
        invoice.SellerPartyId = sellerPartyId;
        invoice.WarehouseId = warehouseId;
        invoice.DiscountPercent = invoiceDiscountPercent;
        invoice.Discount = effectiveInvDiscount;
        invoice.TaxRate = taxRate;
        invoice.TaxAmount = taxAmount;
        invoice.DutiesRate = dutiesRate;
        invoice.DutiesAmount = dutiesAmount;
        invoice.ShippingCost = shipping;
        invoice.OtherCharges = otherCharges;
        invoice.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        db.SalesInvoiceLines.RemoveRange(invoice.Lines);
        db.SalesInvoiceSettlements.RemoveRange(invoice.Settlements);
        db.SaveChanges();

        foreach (var (product, qty, unitPrice, discPct, discAmt, ruleId, ruleTitle) in normalizedLines)
        {
            invoice.Lines.Add(new SalesInvoiceLine
            {
                ProductId = product.Id,
                Quantity = qty,
                UnitPrice = unitPrice,
                DiscountPercent = discPct,
                DiscountAmount = discAmt,
                AppliedDiscountRuleId = ruleId,
                AppliedDiscountTitle = ruleTitle,
                UnitCost = product.AverageCost,
            });
        }
        foreach (var s in effectiveSettlements)
        {
            invoice.Settlements.Add(new SalesInvoiceSettlement
            {
                Method = s.Method,
                Amount = s.Amount,
                TreasuryAccountId = s.Method is SettlementMethod.Cash or SettlementMethod.Pos or SettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultCash.Id)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
                PosTerminalId = s.PosTerminalId,
                PosTransactionId = s.PosTransactionId,
            });
        }
        db.SaveChanges();
        tx.Commit();
        return invoice;
    }

    public SalesInvoice Confirm(int invoiceId, bool allowCreditLimitWarning = true)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.SalesInvoices
            .Include(s => s.Lines)
            .Include(s => s.Settlements)
            .FirstOrDefault(s => s.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش یافت نشد.");
        if (invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
            throw new InvalidOperationException("این فاکتور قبلاً تأیید قطعی یا باطل شده است.");

        var itemInputs = invoice.Lines
            .Select(l => new SalesInvoiceItemInput(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountPercent, l.DiscountAmount, l.AppliedDiscountRuleId, l.AppliedDiscountTitle))
            .ToList();
        var settlementInputs = invoice.Settlements
            .Select(s => new SalesSettlementInput(s.Method, s.Amount, s.TreasuryAccountId, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber, s.Description, s.PosTerminalId, s.PosTransactionId))
            .ToList();

        ConfirmExistingSalesInvoiceCore(db, invoice, itemInputs, settlementInputs, allowCreditLimitWarning);
        tx.Commit();
        return invoice;
    }

    public void Suspend(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.SalesInvoices.FirstOrDefault(s => s.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش یافت نشد.");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("فقط فاکتورهای پیش‌نویس قابل تعلیق هستند.");
        invoice.Status = InvoiceStatus.Suspended;
        db.SaveChanges();
    }

    public void ResumeToDraft(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.SalesInvoices.FirstOrDefault(s => s.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش یافت نشد.");
        if (invoice.Status != InvoiceStatus.Suspended)
            throw new InvalidOperationException("فقط فاکتورهای معلق قابل بازگردانی به پیش‌نویس هستند.");
        invoice.Status = InvoiceStatus.Draft;
        db.SaveChanges();
    }

    internal static SalesInvoice CreateAdvancedCore(
        NovinDbContext db,
        int fiscalYearId,
        DateTime date,
        int customerId,
        int defaultCashAccountId,
        IReadOnlyList<SalesInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        IReadOnlyList<SalesSettlementInput>? settlements = null,
        InvoiceType? fallbackType = null,
        int? saleTypeId = null,
        int? sellerPartyId = null,
        bool allowCreditLimitWarning = true,
        int? warehouseId = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        bool confirmImmediately = true,
        bool saveAsSuspended = false)
    {
        var (customer, _, defaultCash, normalizedLines, effectiveInvDiscount, taxAmount, dutiesAmount, total, effectiveSettlements, computedType, primaryCashId) =
            ValidateSalesInputs(db, fiscalYearId, customerId, defaultCashAccountId, items,
                invoiceDiscountPercent, invoiceDiscountAmount, taxRate, dutiesRate, shipping, otherCharges,
                settlements, fallbackType, sellerPartyId, warehouseId,
                enforceStockAndCredit: confirmImmediately,
                allowCreditLimitWarning: allowCreditLimitWarning);

        var invoiceNumber = db.SalesInvoices.Max(s => (int?)s.InvoiceNumber) + 1 ?? 1;
        var invoice = new SalesInvoice
        {
            InvoiceNumber = invoiceNumber,
            Date = date,
            CustomerId = customer.Id,
            Type = computedType,
            Status = confirmImmediately ? InvoiceStatus.Draft : (saveAsSuspended ? InvoiceStatus.Suspended : InvoiceStatus.Draft),
            CashAccountId = primaryCashId,
            FiscalYearId = fiscalYearId,
            SaleTypeId = saleTypeId,
            SellerPartyId = sellerPartyId,
            WarehouseId = warehouseId,
            DiscountPercent = invoiceDiscountPercent,
            Discount = effectiveInvDiscount,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            DutiesRate = dutiesRate,
            DutiesAmount = dutiesAmount,
            ShippingCost = shipping,
            OtherCharges = otherCharges,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
        foreach (var (product, qty, unitPrice, discPct, discAmt, ruleId, ruleTitle) in normalizedLines)
        {
            invoice.Lines.Add(new SalesInvoiceLine
            {
                ProductId = product.Id,
                Quantity = qty,
                UnitPrice = unitPrice,
                DiscountPercent = discPct,
                DiscountAmount = discAmt,
                AppliedDiscountRuleId = ruleId,
                AppliedDiscountTitle = ruleTitle,
                UnitCost = product.AverageCost,
            });
        }
        db.SalesInvoices.Add(invoice);
        db.SaveChanges();

        if (!confirmImmediately)
        {
            foreach (var s in effectiveSettlements)
            {
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = s.Method,
                    Amount = s.Amount,
                    TreasuryAccountId = s.Method is SettlementMethod.Cash or SettlementMethod.Pos or SettlementMethod.BankTransfer
                        ? (s.TreasuryAccountId ?? defaultCash.Id)
                        : null,
                    CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                    BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                    CheckDueDate = s.CheckDueDate,
                    ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                    Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
                    PosTerminalId = s.PosTerminalId,
                    PosTransactionId = s.PosTransactionId,
                });
            }
            db.SaveChanges();
            return invoice;
        }

        ConfirmExistingSalesInvoiceCore(db, invoice, items, effectiveSettlements, allowCreditLimitWarning);
        return invoice;
    }

    private static (
        Customer Customer,
        Party? CustomerParty,
        TreasuryAccount DefaultCash,
        List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, int? RuleId, string? RuleTitle)> NormalizedLines,
        decimal EffectiveInvDiscount,
        decimal TaxAmount,
        decimal DutiesAmount,
        decimal Total,
        List<SalesSettlementInput> EffectiveSettlements,
        InvoiceType ComputedType,
        int PrimaryCashId)
        ValidateSalesInputs(
            NovinDbContext db,
            int fiscalYearId,
            int customerId,
            int defaultCashAccountId,
            IReadOnlyList<SalesInvoiceItemInput> items,
            decimal invoiceDiscountPercent,
            decimal invoiceDiscountAmount,
            decimal taxRate,
            decimal dutiesRate,
            decimal shipping,
            decimal otherCharges,
            IReadOnlyList<SalesSettlementInput>? settlements,
            InvoiceType? fallbackType,
            int? sellerPartyId,
            int? warehouseId,
            bool enforceStockAndCredit,
            bool allowCreditLimitWarning)
    {
        if (items.Count == 0) throw new InvalidOperationException("فاکتور باید حداقل یک قلم کالا داشته باشد.");
        if (invoiceDiscountPercent < 0m || invoiceDiscountPercent > 100m)
            throw new InvalidOperationException("درصد تخفیف کل فاکتور باید بین ۰ تا ۱۰۰ باشد.");
        if (invoiceDiscountAmount < 0m)
            throw new InvalidOperationException("مبلغ تخفیف کل فاکتور نمی‌تواند منفی باشد.");
        if (taxRate < 0m || taxRate > 100m)
            throw new InvalidOperationException("نرخ مالیات باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (dutiesRate < 0m || dutiesRate > 100m)
            throw new InvalidOperationException("نرخ عوارض باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (shipping < 0m)
            throw new InvalidOperationException("هزینه ارسال نمی‌تواند منفی باشد.");
        if (otherCharges < 0m)
            throw new InvalidOperationException("سایر هزینه‌ها نمی‌تواند منفی باشد.");

        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var customer = db.Customers.FirstOrDefault(c => c.Id == customerId)
            ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
        var customerParty = customer.PartyId.HasValue
            ? db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value)
            : null;
        if (!customer.IsActive || (customerParty is not null && !customerParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / مشتری «{customer.Name}» غیرفعال است و امکان ثبت فاکتور فروش جدید برای آن وجود ندارد.");

        if (sellerPartyId.HasValue)
        {
            var seller = db.Parties.FirstOrDefault(p => p.Id == sellerPartyId.Value)
                ?? throw new InvalidOperationException("فروشنده انتخاب‌شده یافت نشد.");
            if (!seller.IsSeller)
                throw new InvalidOperationException($"طرف حساب «{seller.DisplayName}» دارای نقش فروشنده نیست.");
            if (!seller.IsActive)
                throw new InvalidOperationException($"فروشنده «{seller.DisplayName}» غیرفعال است.");
        }

        if (warehouseId.HasValue && !db.Warehouses.Any(w => w.Id == warehouseId.Value))
            throw new InvalidOperationException("انبار انتخاب‌شده یافت نشد.");

        var defaultCash = db.TreasuryAccounts.FirstOrDefault(t => t.Id == defaultCashAccountId)
            ?? throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده یافت نشد.");

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);

        var normalizedLines = new List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, int? RuleId, string? RuleTitle)>();
        var requestedByProduct = new Dictionary<int, decimal>();
        var subTotalAfterLineDiscounts = 0m;

        foreach (var item in items)
        {
            if (item.Quantity <= 0m) throw new InvalidOperationException("تعداد باید بیشتر از صفر باشد.");
            if (item.UnitPrice < 0m) throw new InvalidOperationException("قیمت واحد نمی‌تواند منفی باشد.");
            if (item.DiscountPercent < 0m || item.DiscountPercent > 100m)
                throw new InvalidOperationException("درصد تخفیف ردیف باید بین ۰ تا ۱۰۰ باشد.");
            if (item.DiscountAmount < 0m)
                throw new InvalidOperationException("مبلغ تخفیف ردیف نمی‌تواند منفی باشد.");
            if (!products.TryGetValue(item.ProductId, out var product))
                throw new InvalidOperationException("کالای انتخاب‌شده یافت نشد.");

            var lineGross = item.Quantity * item.UnitPrice;
            var discAmt = item.DiscountPercent > 0m && item.DiscountAmount == 0m
                ? AccountingEngine.Round(lineGross * item.DiscountPercent / 100m)
                : AccountingEngine.Round(item.DiscountAmount);

            if (discAmt > lineGross)
                throw new InvalidOperationException($"تخفیف ردیف کالای «{product.Name}» نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");

            requestedByProduct[product.Id] = (requestedByProduct.TryGetValue(product.Id, out var prev) ? prev : 0m) + item.Quantity;
            subTotalAfterLineDiscounts += lineGross - discAmt;
            normalizedLines.Add((product, item.Quantity, item.UnitPrice, item.DiscountPercent, discAmt, item.AppliedDiscountRuleId, item.AppliedDiscountTitle));
        }

        if (enforceStockAndCredit)
        {
            var stockMap = db.InventoryMovements
                .Where(m => productIds.Contains(m.ProductId))
                .ToList()
                .GroupBy(m => m.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

            foreach (var (productId, totalQty) in requestedByProduct)
            {
                var product = products[productId];
                var stock = stockMap.TryGetValue(product.Id, out var s) ? s : 0m;
                if (product.TrackInventory && stock < totalQty)
                    throw new InvalidOperationException($"موجودی کافی برای '{product.Name}' نیست.");
            }
        }

        var effectiveInvDiscount = invoiceDiscountPercent > 0m && invoiceDiscountAmount == 0m
            ? AccountingEngine.Round(subTotalAfterLineDiscounts * invoiceDiscountPercent / 100m)
            : AccountingEngine.Round(invoiceDiscountAmount);

        if (effectiveInvDiscount > subTotalAfterLineDiscounts)
            throw new InvalidOperationException("مبلغ تخفیف کل فاکتور نمی‌تواند بیشتر از جمع خالص اقلام فاکتور باشد.");

        var netSales = subTotalAfterLineDiscounts - effectiveInvDiscount;
        var taxAmount = AccountingEngine.Round(netSales * taxRate / 100m);
        var dutiesAmount = AccountingEngine.Round(netSales * dutiesRate / 100m);
        var total = netSales + taxAmount + dutiesAmount + shipping + otherCharges;
        if (total < 0m) throw new InvalidOperationException("مبلغ کل فاکتور نمی‌تواند منفی باشد.");

        List<SalesSettlementInput> effectiveSettlements;
        if (settlements is null || settlements.Count == 0)
        {
            var mode = fallbackType ?? InvoiceType.Credit;
            effectiveSettlements = total > 0m
                ? new List<SalesSettlementInput>
                {
                    mode == InvoiceType.Cash
                        ? new SalesSettlementInput(SettlementMethod.Cash, total, defaultCash.Id)
                        : new SalesSettlementInput(SettlementMethod.Credit, total),
                }
                : new List<SalesSettlementInput>();
        }
        else
        {
            effectiveSettlements = settlements.ToList();
        }

        var treasuryIds = effectiveSettlements
            .Where(s => s.TreasuryAccountId.HasValue)
            .Select(s => s.TreasuryAccountId!.Value)
            .Distinct()
            .ToList();
        var treasuryMap = treasuryIds.Count == 0
            ? new Dictionary<int, TreasuryAccount>()
            : db.TreasuryAccounts.Where(t => treasuryIds.Contains(t.Id)).ToDictionary(t => t.Id);

        var settlementSum = 0m;
        var seenCheckKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in effectiveSettlements)
        {
            if (s.Amount <= 0m)
                throw new InvalidOperationException("مبلغ هر روش تسویه باید بیشتر از صفر باشد.");
            settlementSum += s.Amount;

            if (s.Method is SettlementMethod.Cash or SettlementMethod.Pos or SettlementMethod.BankTransfer)
            {
                var tid = s.TreasuryAccountId ?? defaultCash.Id;
                if (tid == defaultCash.Id && !treasuryMap.ContainsKey(tid))
                    treasuryMap[tid] = defaultCash;
                if (!treasuryMap.ContainsKey(tid))
                    throw new InvalidOperationException("حساب صندوق/بانک برای روش پرداخت انتخاب‌شده معتبر نیست.");
            }
            else if (s.Method == SettlementMethod.Check && enforceStockAndCredit)
            {
                var allowCheck = customerParty?.AllowCheckReceipt ?? customer.AllowCheckReceipt;
                if (!allowCheck)
                    throw new InvalidOperationException($"دریافت چک از مشتری «{customer.Name}» مجاز نیست.");
                var checkNum = s.CheckNumber?.Trim();
                if (string.IsNullOrWhiteSpace(checkNum))
                    throw new InvalidOperationException("شماره چک برای پرداخت چکی الزامی است.");
                if (!s.CheckDueDate.HasValue)
                    throw new InvalidOperationException("تاریخ سررسید چک الزامی است.");
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var key = $"{checkNum}||{bankName ?? ""}";
                if (!seenCheckKeys.Add(key))
                    throw new InvalidOperationException($"چک شماره «{checkNum}» در این فاکتور تکراری وارد شده است.");
                if (db.Checks.Any(c => c.Type == CheckType.Received && c.CheckNumber == checkNum && c.BankName == bankName))
                    throw new InvalidOperationException($"چک دریافتی با شماره «{checkNum}» و بانک «{bankName ?? "-"}» قبلاً ثبت شده است.");
            }
        }

        if (effectiveSettlements.Count > 0 && settlementSum != total)
            throw new InvalidOperationException($"جمع مبالغ تسویه ({PersianNumberHelper.FormatMoney(settlementSum)}) با مبلغ کل فاکتور ({PersianNumberHelper.FormatMoney(total)}) برابر نیست.");

        if (enforceStockAndCredit)
        {
            var newCreditAmount = effectiveSettlements.Where(s => s.Method == SettlementMethod.Credit).Sum(s => s.Amount);
            if (newCreditAmount > 0m)
            {
                var creditCheck = PartyService.CheckCustomerCreditStatusCore(db, customer.Id, newCreditAmount);
                if (creditCheck.IsExceeded && (creditCheck.Behavior == CreditLimitBehavior.Block || !allowCreditLimitWarning))
                    throw new InvalidOperationException(creditCheck.Message);
            }
        }

        var distinctMethods = effectiveSettlements.Select(s => s.Method).Distinct().ToList();
        InvoiceType computedType;
        if (distinctMethods.Count == 0)
            computedType = fallbackType ?? InvoiceType.Credit;
        else if (distinctMethods.Count == 1 && distinctMethods[0] == SettlementMethod.Credit)
            computedType = InvoiceType.Credit;
        else if (distinctMethods.All(m => m is SettlementMethod.Cash or SettlementMethod.Pos or SettlementMethod.BankTransfer))
            computedType = InvoiceType.Cash;
        else
            computedType = InvoiceType.Mixed;

        var primaryCashId = effectiveSettlements
            .FirstOrDefault(s => s.Method is SettlementMethod.Cash or SettlementMethod.Pos or SettlementMethod.BankTransfer && s.TreasuryAccountId.HasValue)
            ?.TreasuryAccountId ?? defaultCash.Id;

        return (customer, customerParty, defaultCash, normalizedLines, effectiveInvDiscount, taxAmount, dutiesAmount, total, effectiveSettlements, computedType, primaryCashId);
    }

    private static void ConfirmExistingSalesInvoiceCore(
        NovinDbContext db,
        SalesInvoice invoice,
        IReadOnlyList<SalesInvoiceItemInput> itemInputs,
        IReadOnlyList<SalesSettlementInput> settlementInputs,
        bool allowCreditLimitWarning)
    {
        var (customer, _, defaultCash, _, effectiveInvDiscount, taxAmount, dutiesAmount, _, effectiveSettlements, computedType, primaryCashId) =
            ValidateSalesInputs(db, invoice.FiscalYearId, invoice.CustomerId, invoice.CashAccountId, itemInputs,
                invoice.DiscountPercent, invoice.Discount, invoice.TaxRate, invoice.DutiesRate, invoice.ShippingCost, invoice.OtherCharges,
                settlementInputs, invoice.Type, invoice.SellerPartyId, invoice.WarehouseId,
                enforceStockAndCredit: true, allowCreditLimitWarning: allowCreditLimitWarning);

        var fiscalYearId = invoice.FiscalYearId;
        var date = invoice.Date;
        var invoiceNumber = invoice.InvoiceNumber;
        var engine = new AccountingEngine();

        var salesAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4100");
        var arAccount = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");
        var notesReceivableAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1211");
        var taxAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2114");
        var cogsAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5100");
        var freightIncomeAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4400");
        var otherIncomeAccount = db.Accounts.FirstOrDefault(a => a.FiscalYearId == fiscalYearId && a.Code == "4200") ?? freightIncomeAccount;

        var productIds = invoice.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);

        // Refresh UnitCost at actual confirmation time so profit reflects real FIFO/average cost on sale date.
        foreach (var line in invoice.Lines)
        {
            if (products.TryGetValue(line.ProductId, out var prod))
                line.UnitCost = prod.AverageCost;
        }

        // Replace any draft placeholder settlement rows with confirmed rows.
        var existingDraftSettlements = db.SalesInvoiceSettlements.Where(s => s.SalesInvoiceId == invoice.Id).ToList();
        if (existingDraftSettlements.Count > 0)
        {
            db.SalesInvoiceSettlements.RemoveRange(existingDraftSettlements);
            db.SaveChanges();
        }

        var treasuryIds = effectiveSettlements
            .Where(s => s.TreasuryAccountId.HasValue)
            .Select(s => s.TreasuryAccountId!.Value)
            .Distinct()
            .ToList();
        var treasuryMap = treasuryIds.Count == 0
            ? new Dictionary<int, TreasuryAccount>()
            : db.TreasuryAccounts.Where(t => treasuryIds.Contains(t.Id)).ToDictionary(t => t.Id);
        if (!treasuryMap.ContainsKey(defaultCash.Id))
            treasuryMap[defaultCash.Id] = defaultCash;

        var journal = new List<AccountingEngine.JournalLine>();
        var nextReceiptNumber = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var pendingPosLinks = new List<(int PosTransactionId, int PosTerminalId, int TreasuryAccountId, decimal Amount, string? RefNum, string Desc, Receipt Receipt)>();
        var pendingBankTransfers = new List<(int TreasuryAccountId, decimal Amount, string? RefNum, string Desc, Receipt Receipt)>();

        foreach (var s in effectiveSettlements)
        {
            var note = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
            var refNum = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim();

            if (s.Method == SettlementMethod.Cash)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultCash.Id];
                var desc = note ?? $"دریافت نقدی از {customer.Name} - فاکتور {invoiceNumber}";
                journal.Add(new(treasury.LedgerAccountId, s.Amount, 0m, desc));
                db.Receipts.Add(new Receipt
                {
                    ReceiptNumber = nextReceiptNumber++,
                    Date = date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReceiptPaymentType.Cash,
                    Description = desc,
                    CustomerId = customer.Id,
                    SalesInvoiceId = invoice.Id,
                    FiscalYearId = fiscalYearId,
                });
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = SettlementMethod.Cash,
                    Amount = s.Amount,
                    TreasuryAccountId = treasury.Id,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
            }
            else if (s.Method == SettlementMethod.Pos)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultCash.Id];
                var suffix = refNum is not null ? $" (پیگیری: {refNum})" : "";
                var desc = note ?? $"دریافت کارتخوان از {customer.Name} - فاکتور {invoiceNumber}{suffix}";
                journal.Add(new(treasury.LedgerAccountId, s.Amount, 0m, desc));
                var posReceipt = new Receipt
                {
                    ReceiptNumber = nextReceiptNumber++,
                    Date = date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReceiptPaymentType.Pos,
                    Description = desc,
                    CustomerId = customer.Id,
                    SalesInvoiceId = invoice.Id,
                    ReferenceNumber = refNum,
                    PosTerminalId = s.PosTerminalId,
                    PosTransactionId = s.PosTransactionId,
                    FiscalYearId = fiscalYearId,
                };
                db.Receipts.Add(posReceipt);
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = SettlementMethod.Pos,
                    Amount = s.Amount,
                    TreasuryAccountId = treasury.Id,
                    ReferenceNumber = refNum,
                    Description = desc,
                    PosTerminalId = s.PosTerminalId,
                    PosTransactionId = s.PosTransactionId,
                });
                if (s.PosTransactionId.HasValue && s.PosTerminalId.HasValue)
                    pendingPosLinks.Add((s.PosTransactionId.Value, s.PosTerminalId.Value, treasury.Id, s.Amount, refNum, desc, posReceipt));
            }
            else if (s.Method == SettlementMethod.BankTransfer)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultCash.Id];
                var suffix = refNum is not null ? $" (کد پیگیری: {refNum})" : "";
                var desc = note ?? $"حواله بانکی از {customer.Name} - فاکتور {invoiceNumber}{suffix}";
                journal.Add(new(treasury.LedgerAccountId, s.Amount, 0m, desc));
                var bankReceipt = new Receipt
                {
                    ReceiptNumber = nextReceiptNumber++,
                    Date = date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReceiptPaymentType.BankTransfer,
                    Description = desc,
                    CustomerId = customer.Id,
                    SalesInvoiceId = invoice.Id,
                    ReferenceNumber = refNum,
                    FiscalYearId = fiscalYearId,
                };
                db.Receipts.Add(bankReceipt);
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = SettlementMethod.BankTransfer,
                    Amount = s.Amount,
                    TreasuryAccountId = treasury.Id,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
                if (treasury.Type == TreasuryAccountType.Bank)
                    pendingBankTransfers.Add((treasury.Id, s.Amount, refNum, desc, bankReceipt));
            }
            else if (s.Method == SettlementMethod.Check)
            {
                var checkNum = s.CheckNumber!.Trim();
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var desc = note ?? $"چک دریافتی {checkNum} - فاکتور فروش {invoiceNumber}";
                var check = new Check
                {
                    Type = CheckType.Received,
                    Status = CheckStatus.InHand,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    Amount = s.Amount,
                    IssueDate = date,
                    DueDate = s.CheckDueDate!.Value,
                    CustomerId = customer.Id,
                    Description = desc,
                    FiscalYearId = fiscalYearId,
                };
                db.Checks.Add(check);
                db.SaveChanges();

                journal.Add(new(notesReceivableAccount.Id, s.Amount, 0m, desc, CustomerId: customer.Id, PartyId: customer.PartyId));
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = SettlementMethod.Check,
                    Amount = s.Amount,
                    CheckId = check.Id,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    CheckDueDate = check.DueDate,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
            }
            else if (s.Method == SettlementMethod.Credit)
            {
                var desc = note ?? $"فروش نسیه به {customer.Name} - فاکتور {invoiceNumber}";
                journal.Add(new(arAccount.Id, s.Amount, 0m, desc, CustomerId: customer.Id, PartyId: customer.PartyId));
                db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
                {
                    SalesInvoiceId = invoice.Id,
                    Method = SettlementMethod.Credit,
                    Amount = s.Amount,
                    Description = desc,
                });
            }
        }

        var netSales = invoice.SubTotalAfterLineDiscounts - effectiveInvDiscount;
        var saleLabel = computedType switch
        {
            InvoiceType.Cash => "فروش نقدی",
            InvoiceType.Mixed => "فروش ترکیبی",
            _ => "فروش نسیه",
        };
        if (netSales > 0m)
            journal.Add(new(salesAccount.Id, 0m, netSales, $"{saleLabel} به {customer.Name} - فاکتور {invoiceNumber}"));
        if (taxAmount > 0m)
            journal.Add(new(taxAccount.Id, 0m, taxAmount, $"مالیات بر ارزش افزوده فاکتور {invoiceNumber}"));
        if (dutiesAmount > 0m)
            journal.Add(new(taxAccount.Id, 0m, dutiesAmount, $"عوارض فاکتور {invoiceNumber}"));
        if (invoice.ShippingCost > 0m)
            journal.Add(new(freightIncomeAccount.Id, 0m, invoice.ShippingCost, $"درآمد هزینه حمل فاکتور {invoiceNumber}"));
        if (invoice.OtherCharges > 0m)
            journal.Add(new(otherIncomeAccount.Id, 0m, invoice.OtherCharges, $"سایر هزینه‌ها / خدمات فاکتور {invoiceNumber}"));

        var cogsByInventoryAccount = new Dictionary<int, decimal>();
        foreach (var line in invoice.Lines)
        {
            var product = products[line.ProductId];
            if (product.TrackInventory)
            {
                var cost = InventoryService.GetIssueCost(product, line.Quantity);
                if (cost > 0m)
                {
                    cogsByInventoryAccount[product.InventoryAccountId] =
                        (cogsByInventoryAccount.TryGetValue(product.InventoryAccountId, out var prev) ? prev : 0m) + cost;
                }
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id, Type = InventoryMovementType.Issue, Quantity = line.Quantity,
                    UnitPrice = product.AverageCost, Date = date,
                    Description = $"فروش - فاکتور {invoiceNumber}", ReferenceType = "SalesInvoice", ReferenceId = invoice.Id,
                });
            }
        }
        foreach (var (invAccId, cost) in cogsByInventoryAccount)
        {
            journal.Add(new(cogsAccount.Id, cost, 0m, $"بهای تمام‌شده کالای فروش رفته - فاکتور {invoiceNumber}"));
            journal.Add(new(invAccId, 0m, cost, $"کاهش موجودی کالا - فاکتور {invoiceNumber}"));
        }

        AccountingDocument? salesDoc = null;
        if (journal.Count >= 2)
        {
            PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);
            var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
            salesDoc = engine.CreateDocument(docNumber, date, $"سند فروش - فاکتور {invoiceNumber}", fiscalYearId, journal, isAutomatic: true, "SalesInvoice", invoice.Id);
            db.Documents.Add(salesDoc);
        }

        invoice.Type = computedType;
        invoice.Status = InvoiceStatus.Confirmed;
        invoice.CashAccountId = primaryCashId;
        invoice.ConfirmedAt = DateTime.UtcNow;
        db.SaveChanges();

        if (salesDoc is not null)
        {
            invoice.AccountingDocumentId = salesDoc.Id;
            db.SaveChanges();
        }

        if (pendingPosLinks.Count > 0 || pendingBankTransfers.Count > 0)
        {
            var nextBtNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
            foreach (var link in pendingPosLinks)
            {
                var posTxn = db.PosTransactions.FirstOrDefault(p => p.Id == link.PosTransactionId);
                if (posTxn is null) continue;
                if (posTxn.Status != PosTransactionStatus.Succeeded)
                    throw new InvalidOperationException("تراکنش کارتخوان متصل‌شده موفق نیست و امکان ثبت در فاکتور وجود ندارد.");
                if (posTxn.IsLinked)
                    throw new InvalidOperationException("این تراکنش کارتخوان قبلاً به فاکتور یا رسید دیگری متصل شده است.");

                var bt = new BankTransaction
                {
                    TransactionNumber = nextBtNo++,
                    Date = date,
                    TreasuryAccountId = link.TreasuryAccountId,
                    Type = BankTransactionType.Receipt,
                    Direction = BankTransactionDirection.In,
                    Amount = link.Amount,
                    ReferenceNumber = link.RefNum ?? posTxn.ReferenceNumber ?? posTxn.TraceNumber,
                    Description = link.Desc,
                    PartyId = customer.PartyId,
                    CustomerId = customer.Id,
                    AccountingDocumentId = salesDoc?.Id,
                    ReceiptId = link.Receipt.Id,
                    PosTerminalId = link.PosTerminalId,
                    PosTransactionId = posTxn.Id,
                    FiscalYearId = fiscalYearId,
                    CreatedBy = "pos",
                    CreatedAt = DateTime.UtcNow,
                };
                db.BankTransactions.Add(bt);
                db.SaveChanges();

                posTxn.SalesInvoiceId = invoice.Id;
                posTxn.ReceiptId = link.Receipt.Id;
                posTxn.BankTransactionId = bt.Id;
                posTxn.AccountingDocumentId = salesDoc?.Id;
                posTxn.IsLinked = true;
                posTxn.RequiresRecovery = false;
            }
            foreach (var btLink in pendingBankTransfers)
            {
                db.BankTransactions.Add(new BankTransaction
                {
                    TransactionNumber = nextBtNo++,
                    Date = date,
                    TreasuryAccountId = btLink.TreasuryAccountId,
                    Type = BankTransactionType.Receipt,
                    Direction = BankTransactionDirection.In,
                    Amount = btLink.Amount,
                    ReferenceNumber = btLink.RefNum,
                    Description = btLink.Desc,
                    PartyId = customer.PartyId,
                    CustomerId = customer.Id,
                    AccountingDocumentId = salesDoc?.Id,
                    ReceiptId = btLink.Receipt.Id,
                    FiscalYearId = fiscalYearId,
                    CreatedBy = "sales",
                    CreatedAt = DateTime.UtcNow,
                });
            }
            db.SaveChanges();
        }
    }

    public void Cancel(int invoiceId, string? reason = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.SalesInvoices
            .Include(s => s.Lines)
            .Include(s => s.Settlements).ThenInclude(p => p.Check)
            .First(s => s.Id == invoiceId);

        if (invoice.Status == InvoiceStatus.Cancelled)
            throw new InvalidOperationException("این فاکتور قبلاً باطل شده است.");

        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Suspended)
        {
            invoice.Status = InvoiceStatus.Cancelled;
            invoice.CancelledAt = DateTime.UtcNow;
            invoice.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            db.SaveChanges();
            tx.Commit();
            return;
        }

        PostingGuards.EnsureFiscalYearOpen(db, invoice.FiscalYearId);

        if (db.SalesReturns.Any(r => r.SalesInvoiceId == invoiceId && r.Status != ReturnStatus.Cancelled))
            throw new InvalidOperationException("برای این فاکتور برگشت از فروش ثبت شده است و امکان لغو مستقیم فاکتور وجود ندارد.");

        var linkedReceipts = db.Receipts.Where(r => r.SalesInvoiceId == invoiceId && !r.IsCancelled).ToList();
        var linkedReceiptIds = linkedReceipts.Select(r => r.Id).ToList();
        if (linkedReceiptIds.Count > 0 && db.Documents.Any(d => d.ReferenceType == "Receipt" && d.ReferenceId != null && linkedReceiptIds.Contains(d.ReferenceId.Value)))
            throw new InvalidOperationException("برای فاکتورهایی که پرداخت مستقل دارند امکان لغو نیست.");

        var linkedChecks = invoice.Settlements
            .Where(s => s.Check is not null)
            .Select(s => s.Check!)
            .ToList();
        if (linkedChecks.Any(c => c.Status != CheckStatus.InHand && c.Status != CheckStatus.Cancelled))
            throw new InvalidOperationException("چک‌های مرتبط با این فاکتور واگذار یا وصول شده‌اند و امکان لغو فاکتور وجود ندارد.");

        var doc = invoice.AccountingDocumentId.HasValue
            ? db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == invoice.AccountingDocumentId.Value)
            : db.Documents.Include(d => d.Lines)
                .FirstOrDefault(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == invoice.Id && d.ReversalOfDocumentId == null);
        if (doc is not null && !db.Documents.Any(d => d.ReversalOfDocumentId == doc.Id))
        {
            var engine = new AccountingEngine();
            var number = PostingGuards.NextDocNumber(db, invoice.FiscalYearId);
            var reversal = engine.CreateReversal(doc, number, DateTime.Today);
            doc.Status = DocumentStatus.Reversed;
            db.Documents.Add(reversal);
        }

        foreach (var check in linkedChecks)
            check.Status = CheckStatus.Cancelled;

        // Preserve historical receipts by soft-cancelling instead of deleting.
        foreach (var r in linkedReceipts)
            r.IsCancelled = true;

        var linkedBts = linkedReceiptIds.Count == 0
            ? new List<BankTransaction>()
            : db.BankTransactions.Where(b => b.ReceiptId != null && linkedReceiptIds.Contains(b.ReceiptId.Value) && !b.IsCancelled).ToList();
        foreach (var bt in linkedBts)
        {
            bt.IsCancelled = true;
            bt.CancelledAt = DateTime.UtcNow;
            bt.CancelReason = string.IsNullOrWhiteSpace(reason) ? $"ابطال فاکتور فروش #{invoice.InvoiceNumber}" : reason.Trim();
        }

        var originalIssues = db.InventoryMovements
            .Where(m => m.ReferenceType == "SalesInvoice" && m.ReferenceId == invoice.Id && m.Type == InventoryMovementType.Issue)
            .OrderBy(m => m.Id)
            .ToList();
        var stockMap = db.InventoryMovements.ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        foreach (var line in invoice.Lines)
        {
            var product = db.Products.First(p => p.Id == line.ProductId);
            if (product.TrackInventory)
            {
                var matchedIssue = originalIssues.FirstOrDefault(m => m.ProductId == line.ProductId && m.Quantity == line.Quantity)
                    ?? originalIssues.FirstOrDefault(m => m.ProductId == line.ProductId);
                var originalUnitCost = matchedIssue?.UnitPrice ?? product.AverageCost;
                if (matchedIssue is not null)
                    originalIssues.Remove(matchedIssue);

                stockMap.TryGetValue(product.Id, out var currentStock);
                InventoryService.ApplyReceipt(product, line.Quantity, originalUnitCost, currentStock);
                stockMap[product.Id] = currentStock + line.Quantity;

                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id, Type = InventoryMovementType.Receipt, Quantity = line.Quantity,
                    UnitPrice = originalUnitCost, Date = DateTime.Today,
                    Description = $"ابطال فروش - فاکتور {invoice.InvoiceNumber}", ReferenceType = "SalesInvoiceCancel", ReferenceId = invoice.Id,
                });
            }
        }

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAt = DateTime.UtcNow;
        invoice.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        db.SaveChanges();
        tx.Commit();
    }

    public void AddPayment(
        int invoiceId,
        DateTime date,
        int treasuryAccountId,
        decimal amount,
        ReceiptPaymentType type,
        string description,
        string? referenceNumber = null,
        int? posTerminalId = null,
        int? posTransactionId = null)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ دریافت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var invoice = db.SalesInvoices.Include(s => s.Customer).First(s => s.Id == invoiceId);
        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("امکان ثبت دریافت فقط برای فاکتور تأییدشده وجود دارد.");
        PostingGuards.EnsureFiscalYearOpen(db, invoice.FiscalYearId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var arAccount = db.Accounts.FirstOrDefault(a => a.Id == invoice.Customer.ReceivableAccountId && a.FiscalYearId == invoice.FiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == invoice.FiscalYearId && a.Code == "1210");

        var cleanRef = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim();
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, description),
            new(arAccount.Id, 0m, amount, description, CustomerId: invoice.CustomerId, PartyId: invoice.Customer.PartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, invoice.FiscalYearId, journal);

        var number = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var receipt = new Receipt
        {
            ReceiptNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, CustomerId = invoice.CustomerId, SalesInvoiceId = invoiceId,
            ReferenceNumber = cleanRef, PosTerminalId = posTerminalId, PosTransactionId = posTransactionId,
            FiscalYearId = invoice.FiscalYearId,
        };
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, invoice.FiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند دریافت - فاکتور {invoice.InvoiceNumber}", invoice.FiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        if (posTransactionId.HasValue)
        {
            var posTxn = db.PosTransactions.FirstOrDefault(p => p.Id == posTransactionId.Value);
            if (posTxn is not null)
            {
                if (posTxn.Status != PosTransactionStatus.Succeeded)
                    throw new InvalidOperationException("تراکنش کارتخوان موفق نیست.");
                if (posTxn.IsLinked)
                    throw new InvalidOperationException("این تراکنش کارتخوان قبلاً ثبت شده است.");

                var btNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
                var bt = new BankTransaction
                {
                    TransactionNumber = btNo,
                    Date = date,
                    TreasuryAccountId = treasuryAccountId,
                    Type = BankTransactionType.Receipt,
                    Direction = BankTransactionDirection.In,
                    Amount = amount,
                    ReferenceNumber = cleanRef ?? posTxn.ReferenceNumber ?? posTxn.TraceNumber,
                    Description = description,
                    PartyId = invoice.Customer.PartyId,
                    CustomerId = invoice.CustomerId,
                    AccountingDocumentId = doc.Id,
                    ReceiptId = receipt.Id,
                    PosTerminalId = posTerminalId ?? posTxn.PosTerminalId,
                    PosTransactionId = posTxn.Id,
                    FiscalYearId = invoice.FiscalYearId,
                    CreatedBy = "pos",
                    CreatedAt = DateTime.UtcNow,
                };
                db.BankTransactions.Add(bt);
                db.SaveChanges();

                posTxn.SalesInvoiceId = invoiceId;
                posTxn.ReceiptId = receipt.Id;
                posTxn.BankTransactionId = bt.Id;
                posTxn.AccountingDocumentId = doc.Id;
                posTxn.IsLinked = true;
                posTxn.RequiresRecovery = false;
                db.SaveChanges();
            }
        }
        else if (treasury.Type == TreasuryAccountType.Bank)
        {
            var btNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = btNo,
                Date = date,
                TreasuryAccountId = treasuryAccountId,
                Type = BankTransactionType.Receipt,
                Direction = BankTransactionDirection.In,
                Amount = amount,
                ReferenceNumber = cleanRef,
                Description = description,
                PartyId = invoice.Customer.PartyId,
                CustomerId = invoice.CustomerId,
                AccountingDocumentId = doc.Id,
                ReceiptId = receipt.Id,
                FiscalYearId = invoice.FiscalYearId,
                CreatedBy = "sales",
                CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        tx.Commit();
    }
}

public class PurchaseService
{
    private readonly string _dbPath;
    public PurchaseService(string dbPath) => _dbPath = dbPath;

    public List<PurchaseInvoice> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseInvoices
            .Include(p => p.Supplier)
            .Include(p => p.Warehouse)
            .Include(p => p.Lines).ThenInclude(l => l.Product)
            .Include(p => p.Settlements).ThenInclude(s => s.TreasuryAccount)
            .Include(p => p.Settlements).ThenInclude(s => s.Check)
            .Where(p => p.FiscalYearId == fiscalYearId)
            .OrderByDescending(p => p.Date).ThenByDescending(p => p.InvoiceNumber).ToList();
    }

    public PurchaseInvoiceSummary? GetSummaryById(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.PurchaseInvoices
            .Include(p => p.Supplier)
            .Include(p => p.Warehouse)
            .Include(p => p.Lines).ThenInclude(l => l.Product)
            .Include(p => p.Settlements).ThenInclude(s => s.TreasuryAccount)
            .Include(p => p.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(p => p.Id == invoiceId);
        if (invoice is null) return null;
        return BuildSummaries(db, new List<PurchaseInvoice> { invoice }).First();
    }

    public List<PurchaseInvoiceSummary> GetSummaries(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoices = db.PurchaseInvoices
            .Include(p => p.Supplier)
            .Include(p => p.Warehouse)
            .Include(p => p.Lines).ThenInclude(l => l.Product)
            .Include(p => p.Settlements).ThenInclude(s => s.TreasuryAccount)
            .Include(p => p.Settlements).ThenInclude(s => s.Check)
            .Where(p => p.FiscalYearId == fiscalYearId)
            .OrderByDescending(p => p.Date).ThenByDescending(p => p.InvoiceNumber)
            .ToList();
        return BuildSummaries(db, invoices);
    }

    public InvoiceHistoryResult GetInvoiceHistory(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var payments = db.Payments
            .Include(p => p.TreasuryAccount)
            .Where(p => p.PurchaseInvoiceId == invoiceId)
            .OrderByDescending(p => p.Date).ThenByDescending(p => p.PaymentNumber)
            .ToList();
        var paymentIds = payments.Select(p => p.Id).ToList();

        var checkIds = db.PurchaseInvoiceSettlements
            .Where(s => s.PurchaseInvoiceId == invoiceId && s.CheckId != null)
            .Select(s => s.CheckId!.Value)
            .ToList();
        var checks = checkIds.Count == 0
            ? new List<Check>()
            : db.Checks.Where(c => checkIds.Contains(c.Id)).OrderBy(c => c.DueDate).ToList();

        var docs = db.Documents
            .Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d =>
                ((d.ReferenceType == "PurchaseInvoice" || d.ReferenceType == "PurchaseInvoiceCancel") && d.ReferenceId == invoiceId)
                || (d.ReferenceType == "Payment" && d.ReferenceId != null && paymentIds.Contains(d.ReferenceId.Value)))
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.DocumentNumber)
            .ToList();

        var movements = db.InventoryMovements
            .Include(m => m.Product)
            .Where(m => (m.ReferenceType == "PurchaseInvoice" || m.ReferenceType == "PurchaseInvoiceCancel") && m.ReferenceId == invoiceId)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id)
            .ToList();

        var returns = db.PurchaseReturns
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .Where(r => r.PurchaseInvoiceId == invoiceId)
            .OrderByDescending(r => r.Date).ThenByDescending(r => r.ReturnNumber)
            .ToList();

        return new InvoiceHistoryResult
        {
            Documents = docs,
            Payments = payments,
            Checks = checks,
            InventoryMovements = movements,
            PurchaseReturns = returns,
        };
    }

    private static List<PurchaseInvoiceSummary> BuildSummaries(NovinDbContext db, List<PurchaseInvoice> invoices)
    {
        if (invoices.Count == 0) return new List<PurchaseInvoiceSummary>();
        var invoiceIds = invoices.Select(i => i.Id).ToList();

        var payments = db.Payments
            .Where(p => !p.IsCancelled && p.PurchaseInvoiceId != null && invoiceIds.Contains(p.PurchaseInvoiceId.Value))
            .Select(p => new { p.Id, PurchaseInvoiceId = p.PurchaseInvoiceId!.Value, p.Amount })
            .ToList();

        var paymentIds = payments.Select(p => p.Id).ToList();
        var standalonePaymentDocIds = paymentIds.Count == 0
            ? new HashSet<int>()
            : db.Documents
                .Where(d => d.ReferenceType == "Payment" && d.ReferenceId != null && paymentIds.Contains(d.ReferenceId.Value))
                .Select(d => d.ReferenceId!.Value)
                .ToHashSet();

        var subsequentByInvoice = payments
            .Where(p => standalonePaymentDocIds.Contains(p.Id))
            .GroupBy(p => p.PurchaseInvoiceId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var result = new List<PurchaseInvoiceSummary>(invoices.Count);
        foreach (var inv in invoices)
        {
            decimal cash = 0m, bank = 0m, check = 0m, credit = 0m;
            if (inv.Settlements.Count > 0)
            {
                cash = inv.Settlements.Where(s => s.Method == SettlementMethod.Cash).Sum(s => s.Amount);
                bank = inv.Settlements.Where(s => s.Method == SettlementMethod.BankTransfer).Sum(s => s.Amount);
                check = inv.Settlements.Where(s => s.Method == SettlementMethod.Check).Sum(s => s.Amount);
                credit = inv.Settlements.Where(s => s.Method == SettlementMethod.Credit).Sum(s => s.Amount);
            }
            else if (inv.Type == InvoiceType.Cash)
            {
                cash = inv.Total;
            }
            else
            {
                credit = inv.Total;
            }

            subsequentByInvoice.TryGetValue(inv.Id, out var subsequentPaid);
            var paid = inv.Status == InvoiceStatus.Confirmed ? cash + bank + check + subsequentPaid : 0m;
            var remaining = inv.Status == InvoiceStatus.Confirmed ? Math.Max(0m, inv.Total - paid) : 0m;

            var parts = new List<string>();
            if (cash > 0m) parts.Add("نقدی");
            if (bank > 0m) parts.Add("حواله بانکی");
            if (check > 0m) parts.Add("چک");
            if (credit > 0m) parts.Add("نسیه");
            var settlementSummary = parts.Count > 0 ? string.Join(" + ", parts) : (inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه");

            result.Add(new PurchaseInvoiceSummary
            {
                Invoice = inv,
                CashAmount = cash,
                BankTransferAmount = bank,
                CheckAmount = check,
                CreditAmount = credit,
                SubsequentPaidAmount = subsequentPaid,
                PaidAmount = paid,
                RemainingAmount = remaining,
                SettlementSummary = settlementSummary,
            });
        }
        return result;
    }

    public PurchaseInvoice Create(int fiscalYearId, DateTime date, int supplierId, InvoiceType type, int cashAccountId,
        IReadOnlyList<(int ProductId, decimal Qty, decimal UnitPrice)> items, decimal shipping)
    {
        var mapped = items.Select(i => new PurchaseInvoiceItemInput(i.ProductId, i.Qty, i.UnitPrice)).ToList();
        return CreateAdvanced(fiscalYearId, date, supplierId, type, cashAccountId, mapped, 0m, 0m, 0m, shipping);
    }

    public PurchaseInvoice CreateAdvanced(
        int fiscalYearId,
        DateTime date,
        int supplierId,
        InvoiceType type,
        int cashAccountId,
        IReadOnlyList<PurchaseInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        int? warehouseId = null,
        string? supplierInvoiceNumber = null,
        DateTime? supplierInvoiceDate = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        IReadOnlyList<PurchaseSettlementInput>? settlements = null,
        bool confirmImmediately = true,
        bool saveAsSuspended = false)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = CreateAdvancedCore(
            db, fiscalYearId, date, supplierId, type, cashAccountId, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping,
            warehouseId, supplierInvoiceNumber, supplierInvoiceDate, dutiesRate, otherCharges, notes,
            settlements, confirmImmediately, saveAsSuspended);
        tx.Commit();
        return invoice;
    }

    public PurchaseInvoice UpdateDraft(
        int invoiceId,
        DateTime date,
        int supplierId,
        InvoiceType type,
        int cashAccountId,
        IReadOnlyList<PurchaseInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        int? warehouseId = null,
        string? supplierInvoiceNumber = null,
        DateTime? supplierInvoiceDate = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        IReadOnlyList<PurchaseSettlementInput>? settlements = null,
        bool saveAsSuspended = false)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.PurchaseInvoices
            .Include(p => p.Lines)
            .Include(p => p.Settlements)
            .FirstOrDefault(p => p.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید یافت نشد.");
        if (invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
            throw new InvalidOperationException("فقط فاکتورهای خرید پیش‌نویس یا معلق قابل ویرایش هستند.");

        var (supplier, defaultCash, normalized, effectiveInvDiscount, taxAmount, dutiesAmount, _, effectiveSettlements, computedType, primaryCashId) =
            ValidatePurchaseInputs(db, invoice.FiscalYearId, supplierId, type, cashAccountId, items,
                invoiceDiscountPercent, invoiceDiscountAmount, taxRate, dutiesRate, shipping, otherCharges,
                warehouseId, settlements, enforceCheckUniqueness: false);

        invoice.Date = date;
        invoice.SupplierId = supplier.Id;
        invoice.Type = computedType;
        invoice.Status = saveAsSuspended ? InvoiceStatus.Suspended : InvoiceStatus.Draft;
        invoice.CashAccountId = primaryCashId;
        invoice.WarehouseId = warehouseId;
        invoice.SupplierInvoiceNumber = string.IsNullOrWhiteSpace(supplierInvoiceNumber) ? null : supplierInvoiceNumber.Trim();
        invoice.SupplierInvoiceDate = supplierInvoiceDate;
        invoice.DiscountPercent = invoiceDiscountPercent;
        invoice.Discount = effectiveInvDiscount;
        invoice.TaxRate = taxRate;
        invoice.TaxAmount = taxAmount;
        invoice.DutiesRate = dutiesRate;
        invoice.DutiesAmount = dutiesAmount;
        invoice.ShippingCost = shipping;
        invoice.OtherCharges = otherCharges;
        invoice.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        db.PurchaseInvoiceLines.RemoveRange(invoice.Lines);
        db.PurchaseInvoiceSettlements.RemoveRange(invoice.Settlements);
        db.SaveChanges();

        foreach (var line in normalized)
        {
            invoice.Lines.Add(new PurchaseInvoiceLine
            {
                ProductId = line.Product.Id,
                Quantity = line.Qty,
                UnitPrice = line.UnitPrice,
                DiscountPercent = line.DiscPct,
                DiscountAmount = line.DiscAmt,
            });
        }
        foreach (var s in effectiveSettlements)
        {
            invoice.Settlements.Add(new PurchaseInvoiceSettlement
            {
                Method = s.Method,
                Amount = s.Amount,
                TreasuryAccountId = s.Method is SettlementMethod.Cash or SettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultCash.Id)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
            });
        }
        db.SaveChanges();
        tx.Commit();
        return invoice;
    }

    public PurchaseInvoice Confirm(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.PurchaseInvoices
            .Include(p => p.Lines)
            .Include(p => p.Settlements)
            .FirstOrDefault(p => p.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید یافت نشد.");
        if (invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
            throw new InvalidOperationException("این فاکتور خرید قبلاً تأیید قطعی یا باطل شده است.");

        var itemInputs = invoice.Lines
            .Select(l => new PurchaseInvoiceItemInput(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountPercent, l.DiscountAmount))
            .ToList();
        var settlementInputs = invoice.Settlements
            .Select(s => new PurchaseSettlementInput(s.Method, s.Amount, s.TreasuryAccountId, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber, s.Description))
            .ToList();

        ConfirmExistingPurchaseInvoiceCore(db, invoice, itemInputs, settlementInputs);
        tx.Commit();
        return invoice;
    }

    public void Suspend(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.PurchaseInvoices.FirstOrDefault(p => p.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید یافت نشد.");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("فقط فاکتورهای خرید پیش‌نویس قابل تعلیق هستند.");
        invoice.Status = InvoiceStatus.Suspended;
        db.SaveChanges();
    }

    public void ResumeToDraft(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.PurchaseInvoices.FirstOrDefault(p => p.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید یافت نشد.");
        if (invoice.Status != InvoiceStatus.Suspended)
            throw new InvalidOperationException("فقط فاکتورهای خرید معلق قابل بازگردانی به پیش‌نویس هستند.");
        invoice.Status = InvoiceStatus.Draft;
        db.SaveChanges();
    }

    internal static PurchaseInvoice CreateAdvancedCore(
        NovinDbContext db,
        int fiscalYearId,
        DateTime date,
        int supplierId,
        InvoiceType type,
        int cashAccountId,
        IReadOnlyList<PurchaseInvoiceItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        int? warehouseId = null,
        string? supplierInvoiceNumber = null,
        DateTime? supplierInvoiceDate = null,
        decimal dutiesRate = 0m,
        decimal otherCharges = 0m,
        string? notes = null,
        IReadOnlyList<PurchaseSettlementInput>? settlements = null,
        bool confirmImmediately = true,
        bool saveAsSuspended = false)
    {
        var (supplier, defaultCash, normalized, effectiveInvDiscount, taxAmount, dutiesAmount, _, effectiveSettlements, computedType, primaryCashId) =
            ValidatePurchaseInputs(db, fiscalYearId, supplierId, type, cashAccountId, items,
                invoiceDiscountPercent, invoiceDiscountAmount, taxRate, dutiesRate, shipping, otherCharges,
                warehouseId, settlements, enforceCheckUniqueness: confirmImmediately);

        var invoiceNumber = db.PurchaseInvoices.Max(p => (int?)p.InvoiceNumber) + 1 ?? 1;
        var invoice = new PurchaseInvoice
        {
            InvoiceNumber = invoiceNumber,
            Date = date,
            SupplierId = supplier.Id,
            Type = computedType,
            Status = confirmImmediately ? InvoiceStatus.Draft : (saveAsSuspended ? InvoiceStatus.Suspended : InvoiceStatus.Draft),
            CashAccountId = primaryCashId,
            FiscalYearId = fiscalYearId,
            WarehouseId = warehouseId,
            SupplierInvoiceNumber = string.IsNullOrWhiteSpace(supplierInvoiceNumber) ? null : supplierInvoiceNumber.Trim(),
            SupplierInvoiceDate = supplierInvoiceDate,
            DiscountPercent = invoiceDiscountPercent,
            Discount = effectiveInvDiscount,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            DutiesRate = dutiesRate,
            DutiesAmount = dutiesAmount,
            ShippingCost = shipping,
            OtherCharges = otherCharges,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
        foreach (var line in normalized)
        {
            invoice.Lines.Add(new PurchaseInvoiceLine
            {
                ProductId = line.Product.Id,
                Quantity = line.Qty,
                UnitPrice = line.UnitPrice,
                DiscountPercent = line.DiscPct,
                DiscountAmount = line.DiscAmt,
            });
        }
        db.PurchaseInvoices.Add(invoice);
        db.SaveChanges();

        if (!confirmImmediately)
        {
            foreach (var s in effectiveSettlements)
            {
                db.PurchaseInvoiceSettlements.Add(new PurchaseInvoiceSettlement
                {
                    PurchaseInvoiceId = invoice.Id,
                    Method = s.Method,
                    Amount = s.Amount,
                    TreasuryAccountId = s.Method is SettlementMethod.Cash or SettlementMethod.BankTransfer
                        ? (s.TreasuryAccountId ?? defaultCash.Id)
                        : null,
                    CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                    BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                    CheckDueDate = s.CheckDueDate,
                    ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                    Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
                });
            }
            db.SaveChanges();
            return invoice;
        }

        ConfirmExistingPurchaseInvoiceCore(db, invoice, items, effectiveSettlements);
        return invoice;
    }

    private static (
        Supplier Supplier,
        TreasuryAccount DefaultCash,
        List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, decimal NetValue)> Normalized,
        decimal EffectiveInvDiscount,
        decimal TaxAmount,
        decimal DutiesAmount,
        decimal Total,
        List<PurchaseSettlementInput> EffectiveSettlements,
        InvoiceType ComputedType,
        int PrimaryCashId)
        ValidatePurchaseInputs(
            NovinDbContext db,
            int fiscalYearId,
            int supplierId,
            InvoiceType fallbackType,
            int cashAccountId,
            IReadOnlyList<PurchaseInvoiceItemInput> items,
            decimal invoiceDiscountPercent,
            decimal invoiceDiscountAmount,
            decimal taxRate,
            decimal dutiesRate,
            decimal shipping,
            decimal otherCharges,
            int? warehouseId,
            IReadOnlyList<PurchaseSettlementInput>? settlements,
            bool enforceCheckUniqueness)
    {
        if (items.Count == 0) throw new InvalidOperationException("فاکتور خرید باید حداقل یک قلم کالا داشته باشد.");
        if (invoiceDiscountPercent < 0m || invoiceDiscountPercent > 100m)
            throw new InvalidOperationException("درصد تخفیف کل فاکتور باید بین ۰ تا ۱۰۰ باشد.");
        if (invoiceDiscountAmount < 0m)
            throw new InvalidOperationException("مبلغ تخفیف کل فاکتور نمی‌تواند منفی باشد.");
        if (taxRate < 0m || taxRate > 100m)
            throw new InvalidOperationException("نرخ مالیات باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (dutiesRate < 0m || dutiesRate > 100m)
            throw new InvalidOperationException("نرخ عوارض باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (shipping < 0m) throw new InvalidOperationException("هزینه حمل نمی‌تواند منفی باشد.");
        if (otherCharges < 0m) throw new InvalidOperationException("هزینه‌های جانبی نمی‌تواند منفی باشد.");

        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId)
            ?? throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده یافت نشد.");
        var supplierParty = supplier.PartyId.HasValue
            ? db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value)
            : null;
        if (!supplier.IsActive || (supplierParty is not null && !supplierParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / تأمین‌کننده «{supplier.Name}» غیرفعال است و امکان ثبت فاکتور خرید جدید برای آن وجود ندارد.");

        if (warehouseId.HasValue && !db.Warehouses.Any(w => w.Id == warehouseId.Value))
            throw new InvalidOperationException("انبار انتخاب‌شده یافت نشد.");

        var defaultCash = db.TreasuryAccounts.FirstOrDefault(t => t.Id == cashAccountId)
            ?? throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده یافت نشد.");

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);

        var normalized = new List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, decimal NetValue)>();
        var subTotalAfterLines = 0m;
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Quantity <= 0m) throw new InvalidOperationException("تعداد باید بیشتر از صفر باشد.");
            if (item.UnitPrice < 0m) throw new InvalidOperationException("قیمت واحد نمی‌تواند منفی باشد.");
            if (item.DiscountPercent < 0m || item.DiscountPercent > 100m)
                throw new InvalidOperationException("درصد تخفیف ردیف باید بین ۰ تا ۱۰۰ باشد.");
            if (item.DiscountAmount < 0m)
                throw new InvalidOperationException("مبلغ تخفیف ردیف نمی‌تواند منفی باشد.");
            if (!products.TryGetValue(item.ProductId, out var product))
                throw new InvalidOperationException("کالای انتخاب‌شده یافت نشد.");

            var gross = item.Quantity * item.UnitPrice;
            var discAmt = item.DiscountPercent > 0m && item.DiscountAmount == 0m
                ? AccountingEngine.Round(gross * item.DiscountPercent / 100m)
                : AccountingEngine.Round(item.DiscountAmount);
            if (discAmt > gross)
                throw new InvalidOperationException($"تخفیف ردیف کالای «{product.Name}» نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");

            var netVal = gross - discAmt;
            subTotalAfterLines += netVal;
            normalized.Add((product, item.Quantity, item.UnitPrice, item.DiscountPercent, discAmt, netVal));
        }

        var effectiveInvDiscount = invoiceDiscountPercent > 0m && invoiceDiscountAmount == 0m
            ? AccountingEngine.Round(subTotalAfterLines * invoiceDiscountPercent / 100m)
            : AccountingEngine.Round(invoiceDiscountAmount);
        if (effectiveInvDiscount > subTotalAfterLines)
            throw new InvalidOperationException("مبلغ تخفیف کل فاکتور نمی‌تواند بیشتر از جمع خالص اقلام فاکتور باشد.");

        var netPurchase = subTotalAfterLines - effectiveInvDiscount;
        var taxAmount = AccountingEngine.Round(netPurchase * taxRate / 100m);
        var dutiesAmount = AccountingEngine.Round(netPurchase * dutiesRate / 100m);
        var total = netPurchase + taxAmount + dutiesAmount + shipping + otherCharges;

        List<PurchaseSettlementInput> effectiveSettlements;
        if (settlements is null || settlements.Count == 0)
        {
            effectiveSettlements = total > 0m
                ? new List<PurchaseSettlementInput>
                {
                    fallbackType == InvoiceType.Cash
                        ? new PurchaseSettlementInput(SettlementMethod.Cash, total, defaultCash.Id)
                        : new PurchaseSettlementInput(SettlementMethod.Credit, total),
                }
                : new List<PurchaseSettlementInput>();
        }
        else
        {
            effectiveSettlements = settlements.ToList();
        }

        var treasuryIds = effectiveSettlements
            .Where(s => s.TreasuryAccountId.HasValue)
            .Select(s => s.TreasuryAccountId!.Value)
            .Distinct()
            .ToList();
        var treasuryMap = treasuryIds.Count == 0
            ? new Dictionary<int, TreasuryAccount>()
            : db.TreasuryAccounts.Where(t => treasuryIds.Contains(t.Id)).ToDictionary(t => t.Id);

        var settlementSum = 0m;
        var seenCheckKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in effectiveSettlements)
        {
            if (s.Amount <= 0m)
                throw new InvalidOperationException("مبلغ هر روش تسویه باید بیشتر از صفر باشد.");
            settlementSum += s.Amount;

            if (s.Method is SettlementMethod.Cash or SettlementMethod.BankTransfer)
            {
                var tid = s.TreasuryAccountId ?? defaultCash.Id;
                if (tid == defaultCash.Id && !treasuryMap.ContainsKey(tid))
                    treasuryMap[tid] = defaultCash;
                if (!treasuryMap.ContainsKey(tid))
                    throw new InvalidOperationException("حساب صندوق/بانک برای روش پرداخت انتخاب‌شده معتبر نیست.");
            }
            else if (s.Method == SettlementMethod.Pos)
            {
                throw new InvalidOperationException("روش کارتخوان برای تسویه فاکتور خرید پشتیبانی نمی‌شود.");
            }
            else if (s.Method == SettlementMethod.Check && enforceCheckUniqueness)
            {
                var checkNum = s.CheckNumber?.Trim();
                if (string.IsNullOrWhiteSpace(checkNum))
                    throw new InvalidOperationException("شماره چک برای پرداخت چکی الزامی است.");
                if (!s.CheckDueDate.HasValue)
                    throw new InvalidOperationException("تاریخ سررسید چک الزامی است.");
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var key = $"{checkNum}||{bankName ?? ""}";
                if (!seenCheckKeys.Add(key))
                    throw new InvalidOperationException($"چک پرداختنی شماره «{checkNum}» در این فاکتور تکراری وارد شده است.");
                if (db.Checks.Any(c => c.Type == CheckType.Payable && c.CheckNumber == checkNum && c.BankName == bankName))
                    throw new InvalidOperationException($"چک پرداختنی با شماره «{checkNum}» و بانک «{bankName ?? "-"}» قبلاً ثبت شده است.");
            }
        }

        if (effectiveSettlements.Count > 0 && settlementSum != total)
            throw new InvalidOperationException($"جمع مبالغ تسویه ({PersianNumberHelper.FormatMoney(settlementSum)}) با مبلغ کل فاکتور خرید ({PersianNumberHelper.FormatMoney(total)}) برابر نیست.");

        var distinctMethods = effectiveSettlements.Select(s => s.Method).Distinct().ToList();
        InvoiceType computedType;
        if (distinctMethods.Count == 0)
            computedType = fallbackType;
        else if (distinctMethods.Count == 1 && distinctMethods[0] == SettlementMethod.Credit)
            computedType = InvoiceType.Credit;
        else if (distinctMethods.All(m => m is SettlementMethod.Cash or SettlementMethod.BankTransfer))
            computedType = InvoiceType.Cash;
        else
            computedType = InvoiceType.Mixed;

        var primaryCashId = effectiveSettlements
            .FirstOrDefault(s => s.Method is SettlementMethod.Cash or SettlementMethod.BankTransfer && s.TreasuryAccountId.HasValue)
            ?.TreasuryAccountId ?? defaultCash.Id;

        return (supplier, defaultCash, normalized, effectiveInvDiscount, taxAmount, dutiesAmount, total, effectiveSettlements, computedType, primaryCashId);
    }

    private static void ConfirmExistingPurchaseInvoiceCore(
        NovinDbContext db,
        PurchaseInvoice invoice,
        IReadOnlyList<PurchaseInvoiceItemInput> itemInputs,
        IReadOnlyList<PurchaseSettlementInput> settlementInputs)
    {
        var (supplier, defaultCash, normalized, effectiveInvDiscount, taxAmount, dutiesAmount, _, effectiveSettlements, computedType, primaryCashId) =
            ValidatePurchaseInputs(db, invoice.FiscalYearId, invoice.SupplierId, invoice.Type, invoice.CashAccountId, itemInputs,
                invoice.DiscountPercent, invoice.Discount, invoice.TaxRate, invoice.DutiesRate, invoice.ShippingCost, invoice.OtherCharges,
                invoice.WarehouseId, settlementInputs, enforceCheckUniqueness: true);

        var fiscalYearId = invoice.FiscalYearId;
        var date = invoice.Date;
        var invoiceNumber = invoice.InvoiceNumber;
        var engine = new AccountingEngine();

        var stockMap = db.InventoryMovements.ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var apAccount = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");
        var payableChecksAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2113");
        var vatExpenseAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5400");

        var subTotalAfterLines = normalized.Sum(n => n.NetValue);

        // Allocate invoice-level discount proportionally so line costs + tax + duties exactly equal total.
        var allocatedInvDiscount = new decimal[normalized.Count];
        if (effectiveInvDiscount > 0m)
        {
            var remainingDisc = effectiveInvDiscount;
            for (int i = 0; i < normalized.Count; i++)
            {
                if (i == normalized.Count - 1)
                {
                    allocatedInvDiscount[i] = remainingDisc;
                }
                else
                {
                    var share = subTotalAfterLines > 0m
                        ? AccountingEngine.Round(effectiveInvDiscount * normalized[i].NetValue / subTotalAfterLines)
                        : 0m;
                    share = Math.Min(remainingDisc, Math.Min(normalized[i].NetValue, Math.Max(0m, share)));
                    allocatedInvDiscount[i] = share;
                    remainingDisc -= share;
                }
            }
        }

        // Allocate freight + ancillary/other charges proportionally into landed inventory cost.
        var totalAncillary = invoice.ShippingCost + invoice.OtherCharges;
        var allocatedFreight = new decimal[normalized.Count];
        if (totalAncillary > 0m)
        {
            var eligible = Enumerable.Range(0, normalized.Count)
                .Where(i => normalized[i].Product.TrackInventory)
                .ToList();
            if (eligible.Count == 0)
                eligible = Enumerable.Range(0, normalized.Count).ToList();

            var totalValue = eligible.Sum(i => normalized[i].NetValue - allocatedInvDiscount[i]);
            var totalQty = eligible.Sum(i => normalized[i].Qty);
            var remaining = totalAncillary;
            for (int e = 0; e < eligible.Count; e++)
            {
                var idx = eligible[e];
                if (e == eligible.Count - 1)
                {
                    allocatedFreight[idx] = remaining;
                }
                else
                {
                    var baseVal = normalized[idx].NetValue - allocatedInvDiscount[idx];
                    var share = totalValue > 0m
                        ? AccountingEngine.Round(totalAncillary * baseVal / totalValue)
                        : AccountingEngine.Round(totalAncillary * normalized[idx].Qty / totalQty);
                    share = Math.Min(remaining, Math.Max(0m, share));
                    allocatedFreight[idx] = share;
                    remaining -= share;
                }
            }
        }

        var debitByInventoryAccount = new Dictionary<int, decimal>();
        for (int i = 0; i < normalized.Count; i++)
        {
            var line = normalized[i];
            var effectiveTotal = (line.NetValue - allocatedInvDiscount[i]) + allocatedFreight[i];
            if (effectiveTotal > 0m)
            {
                debitByInventoryAccount[line.Product.InventoryAccountId] =
                    (debitByInventoryAccount.TryGetValue(line.Product.InventoryAccountId, out var prev) ? prev : 0m) + effectiveTotal;
            }

            if (line.Product.TrackInventory)
            {
                var effectiveUnitCost = effectiveTotal / line.Qty;
                stockMap.TryGetValue(line.Product.Id, out var currentStock);
                InventoryService.ApplyReceipt(line.Product, line.Qty, effectiveUnitCost, currentStock);
                stockMap[line.Product.Id] = currentStock + line.Qty;
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = line.Product.Id, Type = InventoryMovementType.Receipt, Quantity = line.Qty,
                    UnitPrice = effectiveUnitCost, Date = date,
                    Description = $"خرید - فاکتور {invoiceNumber}", ReferenceType = "PurchaseInvoice", ReferenceId = invoice.Id,
                });
            }
            line.Product.LastPurchasePrice = line.UnitPrice;
        }

        // Replace draft placeholder settlements with confirmed settlements.
        var existingDraftSettlements = db.PurchaseInvoiceSettlements.Where(s => s.PurchaseInvoiceId == invoice.Id).ToList();
        if (existingDraftSettlements.Count > 0)
        {
            db.PurchaseInvoiceSettlements.RemoveRange(existingDraftSettlements);
            db.SaveChanges();
        }

        var treasuryIds = effectiveSettlements
            .Where(s => s.TreasuryAccountId.HasValue)
            .Select(s => s.TreasuryAccountId!.Value)
            .Distinct()
            .ToList();
        var treasuryMap = treasuryIds.Count == 0
            ? new Dictionary<int, TreasuryAccount>()
            : db.TreasuryAccounts.Where(t => treasuryIds.Contains(t.Id)).ToDictionary(t => t.Id);
        if (!treasuryMap.ContainsKey(defaultCash.Id))
            treasuryMap[defaultCash.Id] = defaultCash;

        var journal = new List<AccountingEngine.JournalLine>();
        foreach (var (invAccId, amount) in debitByInventoryAccount)
            journal.Add(new(invAccId, amount, 0m, $"خرید کالا از {supplier.Name} - فاکتور {invoiceNumber}"));
        if (taxAmount > 0m)
            journal.Add(new(vatExpenseAccount.Id, taxAmount, 0m, $"مالیات بر ارزش افزوده خرید - فاکتور {invoiceNumber}"));
        if (dutiesAmount > 0m)
            journal.Add(new(vatExpenseAccount.Id, dutiesAmount, 0m, $"عوارض خرید - فاکتور {invoiceNumber}"));

        var nextPaymentNumber = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var pendingBankTransfers = new List<(int TreasuryAccountId, decimal Amount, string? RefNum, string Desc, Payment Payment)>();

        foreach (var s in effectiveSettlements)
        {
            var note = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
            var refNum = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim();

            if (s.Method == SettlementMethod.Cash)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultCash.Id];
                var desc = note ?? $"پرداخت نقدی به {supplier.Name} - فاکتور خرید {invoiceNumber}";
                journal.Add(new(treasury.LedgerAccountId, 0m, s.Amount, desc));
                db.Payments.Add(new Payment
                {
                    PaymentNumber = nextPaymentNumber++,
                    Date = date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReceiptPaymentType.Cash,
                    Description = desc,
                    SupplierId = supplier.Id,
                    PurchaseInvoiceId = invoice.Id,
                    ReferenceNumber = refNum,
                    FiscalYearId = fiscalYearId,
                });
                db.PurchaseInvoiceSettlements.Add(new PurchaseInvoiceSettlement
                {
                    PurchaseInvoiceId = invoice.Id,
                    Method = SettlementMethod.Cash,
                    Amount = s.Amount,
                    TreasuryAccountId = treasury.Id,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
            }
            else if (s.Method == SettlementMethod.BankTransfer)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultCash.Id];
                var suffix = refNum is not null ? $" (کد پیگیری: {refNum})" : "";
                var desc = note ?? $"حواله بانکی به {supplier.Name} - فاکتور خرید {invoiceNumber}{suffix}";
                journal.Add(new(treasury.LedgerAccountId, 0m, s.Amount, desc));
                var bankPayment = new Payment
                {
                    PaymentNumber = nextPaymentNumber++,
                    Date = date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReceiptPaymentType.BankTransfer,
                    Description = desc,
                    SupplierId = supplier.Id,
                    PurchaseInvoiceId = invoice.Id,
                    ReferenceNumber = refNum,
                    FiscalYearId = fiscalYearId,
                };
                db.Payments.Add(bankPayment);
                db.PurchaseInvoiceSettlements.Add(new PurchaseInvoiceSettlement
                {
                    PurchaseInvoiceId = invoice.Id,
                    Method = SettlementMethod.BankTransfer,
                    Amount = s.Amount,
                    TreasuryAccountId = treasury.Id,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
                if (treasury.Type == TreasuryAccountType.Bank)
                    pendingBankTransfers.Add((treasury.Id, s.Amount, refNum, desc, bankPayment));
            }
            else if (s.Method == SettlementMethod.Check)
            {
                var checkNum = s.CheckNumber!.Trim();
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var desc = note ?? $"چک پرداختنی {checkNum} - فاکتور خرید {invoiceNumber}";
                var check = new Check
                {
                    Type = CheckType.Payable,
                    Status = CheckStatus.InHand,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    Amount = s.Amount,
                    IssueDate = date,
                    DueDate = s.CheckDueDate!.Value,
                    SupplierId = supplier.Id,
                    TreasuryAccountId = s.TreasuryAccountId,
                    Description = desc,
                    FiscalYearId = fiscalYearId,
                };
                db.Checks.Add(check);
                db.SaveChanges();

                journal.Add(new(payableChecksAccount.Id, 0m, s.Amount, desc, SupplierId: supplier.Id, PartyId: supplier.PartyId));
                db.PurchaseInvoiceSettlements.Add(new PurchaseInvoiceSettlement
                {
                    PurchaseInvoiceId = invoice.Id,
                    Method = SettlementMethod.Check,
                    Amount = s.Amount,
                    TreasuryAccountId = s.TreasuryAccountId,
                    CheckId = check.Id,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    CheckDueDate = check.DueDate,
                    ReferenceNumber = refNum,
                    Description = desc,
                });
            }
            else if (s.Method == SettlementMethod.Credit)
            {
                var desc = note ?? $"خرید نسیه از {supplier.Name} - فاکتور {invoiceNumber}";
                journal.Add(new(apAccount.Id, 0m, s.Amount, desc, SupplierId: supplier.Id, PartyId: supplier.PartyId));
                db.PurchaseInvoiceSettlements.Add(new PurchaseInvoiceSettlement
                {
                    PurchaseInvoiceId = invoice.Id,
                    Method = SettlementMethod.Credit,
                    Amount = s.Amount,
                    Description = desc,
                });
            }
        }

        AccountingDocument? purchaseDoc = null;
        if (journal.Count >= 2)
        {
            PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);
            var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
            purchaseDoc = engine.CreateDocument(docNumber, date, $"سند خرید - فاکتور {invoiceNumber}", fiscalYearId, journal, isAutomatic: true, "PurchaseInvoice", invoice.Id);
            db.Documents.Add(purchaseDoc);
        }

        invoice.Type = computedType;
        invoice.Status = InvoiceStatus.Confirmed;
        invoice.CashAccountId = primaryCashId;
        invoice.ConfirmedAt = DateTime.UtcNow;
        db.SaveChanges();

        if (purchaseDoc is not null)
        {
            invoice.AccountingDocumentId = purchaseDoc.Id;
            db.SaveChanges();
        }

        if (pendingBankTransfers.Count > 0)
        {
            var nextBtNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
            foreach (var btLink in pendingBankTransfers)
            {
                db.BankTransactions.Add(new BankTransaction
                {
                    TransactionNumber = nextBtNo++,
                    Date = date,
                    TreasuryAccountId = btLink.TreasuryAccountId,
                    Type = BankTransactionType.Payment,
                    Direction = BankTransactionDirection.Out,
                    Amount = btLink.Amount,
                    ReferenceNumber = btLink.RefNum,
                    Description = btLink.Desc,
                    PartyId = supplier.PartyId,
                    SupplierId = supplier.Id,
                    AccountingDocumentId = purchaseDoc?.Id,
                    PaymentId = btLink.Payment.Id,
                    FiscalYearId = fiscalYearId,
                    CreatedBy = "purchase",
                    CreatedAt = DateTime.UtcNow,
                });
            }
            db.SaveChanges();
        }
    }

    public void Cancel(int invoiceId, string? reason = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.PurchaseInvoices
            .Include(p => p.Lines)
            .Include(p => p.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(p => p.Id == invoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید یافت نشد.");

        if (invoice.Status == InvoiceStatus.Cancelled)
            throw new InvalidOperationException("این فاکتور خرید قبلاً باطل شده است.");

        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Suspended)
        {
            invoice.Status = InvoiceStatus.Cancelled;
            invoice.CancelledAt = DateTime.UtcNow;
            invoice.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            db.SaveChanges();
            tx.Commit();
            return;
        }

        PostingGuards.EnsureFiscalYearOpen(db, invoice.FiscalYearId);

        if (db.PurchaseReturns.Any(r => r.PurchaseInvoiceId == invoiceId && r.Status != ReturnStatus.Cancelled))
            throw new InvalidOperationException("برای این فاکتور برگشت از خرید ثبت شده است و امکان ابطال مستقیم فاکتور وجود ندارد.");

        var linkedPayments = db.Payments.Where(p => p.PurchaseInvoiceId == invoiceId && !p.IsCancelled).ToList();
        var linkedPaymentIds = linkedPayments.Select(p => p.Id).ToList();
        if (linkedPaymentIds.Count > 0 && db.Documents.Any(d => d.ReferenceType == "Payment" && d.ReferenceId != null && linkedPaymentIds.Contains(d.ReferenceId.Value)))
            throw new InvalidOperationException("برای فاکتورهایی که پرداخت مستقل دارند امکان ابطال مستقیم نیست.");

        var linkedChecks = invoice.Settlements
            .Where(s => s.Check is not null)
            .Select(s => s.Check!)
            .ToList();
        if (linkedChecks.Any(c => c.Status != CheckStatus.InHand && c.Status != CheckStatus.Cancelled))
            throw new InvalidOperationException("چک‌های پرداختنی مرتبط با این فاکتور پاس یا واگذار شده‌اند و امکان ابطال فاکتور وجود ندارد.");

        // Ensure sufficient stock exists to reverse purchase receipts.
        var productIds = invoice.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);
        var stockMap = db.InventoryMovements
            .Where(m => productIds.Contains(m.ProductId))
            .ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var needByProduct = invoice.Lines
            .Where(l => products.TryGetValue(l.ProductId, out var p) && p.TrackInventory)
            .GroupBy(l => l.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        foreach (var (pid, qty) in needByProduct)
        {
            var stock = stockMap.TryGetValue(pid, out var s) ? s : 0m;
            if (stock < qty)
                throw new InvalidOperationException($"موجودی کافی برای ابطال فاکتور خرید کالای «{products[pid].Name}» در انبار وجود ندارد.");
        }

        // Create balanced reversal document (never delete accounting history).
        var doc = invoice.AccountingDocumentId.HasValue
            ? db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == invoice.AccountingDocumentId.Value)
            : db.Documents.Include(d => d.Lines)
                .FirstOrDefault(d => d.ReferenceType == "PurchaseInvoice" && d.ReferenceId == invoice.Id && d.ReversalOfDocumentId == null);
        if (doc is not null && !db.Documents.Any(d => d.ReversalOfDocumentId == doc.Id))
        {
            var engine = new AccountingEngine();
            var revNumber = PostingGuards.NextDocNumber(db, invoice.FiscalYearId);
            var reversal = engine.CreateReversal(doc, revNumber, DateTime.Today);
            doc.Status = DocumentStatus.Reversed;
            db.Documents.Add(reversal);
        }

        foreach (var check in linkedChecks)
            check.Status = CheckStatus.Cancelled;

        foreach (var p in linkedPayments)
            p.IsCancelled = true;

        var linkedBts = linkedPaymentIds.Count == 0
            ? new List<BankTransaction>()
            : db.BankTransactions.Where(b => b.PaymentId != null && linkedPaymentIds.Contains(b.PaymentId.Value) && !b.IsCancelled).ToList();
        foreach (var bt in linkedBts)
        {
            bt.IsCancelled = true;
            bt.CancelledAt = DateTime.UtcNow;
            bt.CancelReason = string.IsNullOrWhiteSpace(reason) ? $"ابطال فاکتور خرید #{invoice.InvoiceNumber}" : reason.Trim();
        }

        var originalReceipts = db.InventoryMovements
            .Where(m => m.ReferenceType == "PurchaseInvoice" && m.ReferenceId == invoice.Id && m.Type == InventoryMovementType.Receipt)
            .OrderBy(m => m.Id)
            .ToList();

        foreach (var line in invoice.Lines)
        {
            var product = products[line.ProductId];
            if (!product.TrackInventory) continue;

            var matched = originalReceipts.FirstOrDefault(m => m.ProductId == line.ProductId && m.Quantity == line.Quantity)
                ?? originalReceipts.FirstOrDefault(m => m.ProductId == line.ProductId);
            var origUnitCost = matched?.UnitPrice ?? line.UnitPrice;
            if (matched is not null)
                originalReceipts.Remove(matched);

            stockMap.TryGetValue(product.Id, out var currentStock);
            var newStock = currentStock - line.Quantity;
            if (newStock > 0m)
            {
                var remainingValue = Math.Max(0m, (currentStock * product.AverageCost) - (line.Quantity * origUnitCost));
                product.AverageCost = remainingValue / newStock;
            }
            stockMap[product.Id] = newStock;

            db.InventoryMovements.Add(new InventoryMovement
            {
                ProductId = product.Id,
                Type = InventoryMovementType.Issue,
                Quantity = line.Quantity,
                UnitPrice = origUnitCost,
                Date = DateTime.Today,
                Description = $"ابطال خرید - فاکتور {invoice.InvoiceNumber}",
                ReferenceType = "PurchaseInvoiceCancel",
                ReferenceId = invoice.Id,
            });
        }

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAt = DateTime.UtcNow;
        invoice.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        db.SaveChanges();
        tx.Commit();
    }

    public void AddPayment(int invoiceId, DateTime date, int treasuryAccountId, decimal amount, ReceiptPaymentType type, string description, string? referenceNumber = null)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ پرداخت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var invoice = db.PurchaseInvoices.Include(p => p.Supplier).First(p => p.Id == invoiceId);
        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("امکان ثبت پرداخت فقط برای فاکتور تأییدشده وجود دارد.");
        PostingGuards.EnsureFiscalYearOpen(db, invoice.FiscalYearId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var apAccount = db.Accounts.FirstOrDefault(a => a.Id == invoice.Supplier.PayableAccountId && a.FiscalYearId == invoice.FiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == invoice.FiscalYearId && a.Code == "2111");

        var cleanRef = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim();
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(apAccount.Id, amount, 0m, $"پرداخت به {invoice.Supplier.Name} - فاکتور {invoice.InvoiceNumber}", SupplierId: invoice.SupplierId, PartyId: invoice.Supplier.PartyId),
            new(treasury.LedgerAccountId, 0m, amount, $"پرداخت به {invoice.Supplier.Name} - فاکتور {invoice.InvoiceNumber}"),
        };
        PostingGuards.EnsurePostingAccountsValid(db, invoice.FiscalYearId, journal);

        var number = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var payment = new Payment
        {
            PaymentNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, SupplierId = invoice.SupplierId, PurchaseInvoiceId = invoiceId,
            ReferenceNumber = cleanRef, FiscalYearId = invoice.FiscalYearId,
        };
        db.Payments.Add(payment);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, invoice.FiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند پرداخت - فاکتور {invoice.InvoiceNumber}", invoice.FiscalYearId, journal, isAutomatic: true, "Payment", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        if (treasury.Type == TreasuryAccountType.Bank)
        {
            var btNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = btNo,
                Date = date,
                TreasuryAccountId = treasuryAccountId,
                Type = BankTransactionType.Payment,
                Direction = BankTransactionDirection.Out,
                Amount = amount,
                ReferenceNumber = cleanRef,
                Description = description,
                PartyId = invoice.Supplier.PartyId,
                SupplierId = invoice.SupplierId,
                AccountingDocumentId = doc.Id,
                PaymentId = payment.Id,
                FiscalYearId = invoice.FiscalYearId,
                CreatedBy = "purchase",
                CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        tx.Commit();
    }
}

public class TreasuryService
{
    private readonly string _dbPath;
    public TreasuryService(string dbPath) => _dbPath = dbPath;

    public List<TreasuryAccount> GetAccounts()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();
    }

    public List<(TreasuryAccount Account, decimal Balance)> GetAccountsWithBalances(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var accounts = db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();
        var lines = db.DocumentLines
            .Where(l => l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .ToList();
        return accounts.Select(t =>
        {
            var opening = t.LedgerAccount.OpeningDebit - t.LedgerAccount.OpeningCredit;
            var net = lines.Where(l => l.AccountId == t.LedgerAccountId).Sum(l => l.Debit - l.Credit);
            return (t, opening + net);
        }).ToList();
    }

    public List<Receipt> GetReceipts(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Receipts.Include(r => r.TreasuryAccount).Include(r => r.Customer).Include(r => r.Supplier)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled).OrderByDescending(r => r.Date).ToList();
    }

    public List<Payment> GetPayments(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Payments.Include(p => p.TreasuryAccount).Include(p => p.Supplier).Include(p => p.Customer)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled).OrderByDescending(p => p.Date).ToList();
    }

    public Receipt CreateGeneralReceipt(
        int fiscalYearId,
        DateTime date,
        int treasuryAccountId,
        decimal amount,
        ReceiptPaymentType type,
        string description,
        int? customerId,
        string? referenceNumber = null,
        int? posTerminalId = null,
        int? posTransactionId = null)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ دریافت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        BankHelper.EnsureAccountActive(treasury);

        int creditAccountId;
        int? partyId = null;
        if (customerId.HasValue)
        {
            var customer = db.Customers.FirstOrDefault(c => c.Id == customerId.Value)
                ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
            var arAccount = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)
                ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");
            creditAccountId = arAccount.Id;
            partyId = customer.PartyId;
        }
        else
        {
            creditAccountId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4200").Id;
        }

        var cleanRef = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim();
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, description),
            new(creditAccountId, 0m, amount, description, CustomerId: customerId, PartyId: partyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var number = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var receipt = new Receipt
        {
            ReceiptNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, CustomerId = customerId,
            ReferenceNumber = cleanRef, PosTerminalId = posTerminalId, PosTransactionId = posTransactionId,
            FiscalYearId = fiscalYearId,
        };
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند دریافت عمومی {number}", fiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        if (posTransactionId.HasValue)
        {
            var posTxn = db.PosTransactions.FirstOrDefault(p => p.Id == posTransactionId.Value);
            if (posTxn is not null)
            {
                if (posTxn.Status != PosTransactionStatus.Succeeded)
                    throw new InvalidOperationException("تراکنش کارتخوان موفق نیست.");
                if (posTxn.IsLinked)
                    throw new InvalidOperationException("این تراکنش کارتخوان قبلاً ثبت شده است.");

                var btNo = db.BankTransactions.Max(b => (int?)b.TransactionNumber) + 1 ?? 1;
                var bt = new BankTransaction
                {
                    TransactionNumber = btNo,
                    Date = date,
                    TreasuryAccountId = treasuryAccountId,
                    Type = BankTransactionType.Receipt,
                    Direction = BankTransactionDirection.In,
                    Amount = amount,
                    ReferenceNumber = cleanRef ?? posTxn.ReferenceNumber ?? posTxn.TraceNumber,
                    Description = description,
                    PartyId = partyId,
                    CustomerId = customerId,
                    AccountingDocumentId = doc.Id,
                    ReceiptId = receipt.Id,
                    PosTerminalId = posTerminalId ?? posTxn.PosTerminalId,
                    PosTransactionId = posTxn.Id,
                    FiscalYearId = fiscalYearId,
                    CreatedBy = "pos",
                    CreatedAt = DateTime.UtcNow,
                };
                db.BankTransactions.Add(bt);
                db.SaveChanges();

                posTxn.ReceiptId = receipt.Id;
                posTxn.BankTransactionId = bt.Id;
                posTxn.AccountingDocumentId = doc.Id;
                posTxn.IsLinked = true;
                posTxn.RequiresRecovery = false;
                db.SaveChanges();
            }
        }
        tx.Commit();
        return receipt;
    }

    public Payment CreateGeneralPayment(int fiscalYearId, DateTime date, int treasuryAccountId, decimal amount,
        ReceiptPaymentType type, string description, int? supplierId)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ پرداخت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        BankHelper.EnsureAccountActive(treasury);

        int debitAccountId;
        int? partyId = null;
        if (supplierId.HasValue)
        {
            var supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId.Value)
                ?? throw new InvalidOperationException("تامین‌کننده انتخاب‌شده یافت نشد.");
            var apAccount = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)
                ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");
            debitAccountId = apAccount.Id;
            partyId = supplier.PartyId;
        }
        else
        {
            debitAccountId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200").Id;
        }

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(debitAccountId, amount, 0m, description, SupplierId: supplierId, PartyId: partyId),
            new(treasury.LedgerAccountId, 0m, amount, description),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var number = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var payment = new Payment
        {
            PaymentNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, SupplierId = supplierId, FiscalYearId = fiscalYearId,
        };
        db.Payments.Add(payment);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند پرداخت عمومی {number}", fiscalYearId, journal, isAutomatic: true, "Payment", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return payment;
    }

    public void Transfer(int fiscalYearId, DateTime date, int fromAccountId, int toAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ انتقال باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var from = db.TreasuryAccounts.First(t => t.Id == fromAccountId);
        var to = db.TreasuryAccounts.First(t => t.Id == toAccountId);
        BankHelper.EnsureAccountActive(from);
        BankHelper.EnsureAccountActive(to);
        if (from.Id == to.Id || from.LedgerAccountId == to.LedgerAccountId)
            throw new InvalidOperationException("حساب مبدا و مقصد باید متفاوت باشند.");

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(to.LedgerAccountId, amount, 0m, description),
            new(from.LedgerAccountId, 0m, amount, description),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var paymentNumber = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var receiptNumber = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;

        var payment = new Payment
        {
            PaymentNumber = paymentNumber, Date = date, TreasuryAccountId = fromAccountId, Amount = amount,
            Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال وجه به {to.Name}: {description}",
            FiscalYearId = fiscalYearId,
        };
        var receipt = new Receipt
        {
            ReceiptNumber = receiptNumber, Date = date, TreasuryAccountId = toAccountId, Amount = amount,
            Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال وجه از {from.Name}: {description}",
            FiscalYearId = fiscalYearId,
        };
        db.Payments.Add(payment);
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"انتقال وجه: {description}", fiscalYearId, journal, isAutomatic: true, "Transfer", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
    }
}

public class InventoryItemService
{
    private readonly string _dbPath;
    public InventoryItemService(string dbPath) => _dbPath = dbPath;

    public List<Product> GetProducts()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Products.Include(p => p.Category).Include(p => p.InventoryAccount).OrderBy(p => p.Code).ToList();
    }

    public List<(Product Product, decimal Stock)> GetProductsWithStock()
    {
        using var db = new NovinDbContext(_dbPath);
        var products = db.Products.Include(p => p.Category).Include(p => p.InventoryAccount).OrderBy(p => p.Code).ToList();
        var movements = db.InventoryMovements.ToList();
        return products.Select(p =>
        {
            var stock = movements.Where(m => m.ProductId == p.Id)
                .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
            return (p, stock);
        }).ToList();
    }

    public List<ProductCategory> GetCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.ProductCategories.OrderBy(c => c.Name).ToList();
    }

    public Product AddProduct(int fiscalYearId, string code, string name, string? barcode, int? categoryId, string unitName, decimal salesPrice, decimal minimumStock)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Products.Any(p => p.Code == code))
            throw new InvalidOperationException("کد کالا تکراری است.");
        var invAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1310");
        var product = new Product
        {
            Code = code, Name = name, Barcode = barcode, CategoryId = categoryId, UnitName = unitName,
            SalesPrice = salesPrice, MinimumStock = minimumStock, InventoryAccountId = invAccount.Id, TrackInventory = true,
        };
        db.Products.Add(product);
        db.SaveChanges();
        return product;
    }

    public void StockAdjustment(int fiscalYearId, DateTime date, int productId, decimal quantity, decimal unitCost, bool isReceipt, string description)
    {
        if (quantity <= 0m) throw new InvalidOperationException("تعداد اصلاح موجودی باید بیشتر از صفر باشد.");
        if (isReceipt && unitCost < 0m) throw new InvalidOperationException("بهای واحد نمی‌تواند منفی باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var product = db.Products.First(p => p.Id == productId);
        var adjustmentAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");

        var currentStock = db.InventoryMovements.Where(m => m.ProductId == productId).ToList()
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);

        var journal = new List<AccountingEngine.JournalLine>();
        decimal movementUnitPrice;
        if (isReceipt)
        {
            var value = AccountingEngine.Round(quantity * unitCost);
            movementUnitPrice = unitCost;
            InventoryService.ApplyReceipt(product, quantity, unitCost, currentStock);
            if (value > 0m)
            {
                journal.Add(new(product.InventoryAccountId, value, 0m, description));
                journal.Add(new(adjustmentAccount.Id, 0m, value, description));
            }
        }
        else
        {
            if (currentStock < quantity)
                throw new InvalidOperationException($"موجودی کافی برای '{product.Name}' جهت حواله نیست.");
            var cost = InventoryService.GetIssueCost(product, quantity);
            movementUnitPrice = product.AverageCost;
            if (cost > 0m)
            {
                journal.Add(new(adjustmentAccount.Id, cost, 0m, description));
                journal.Add(new(product.InventoryAccountId, 0m, cost, description));
            }
        }

        if (journal.Count >= 2)
            PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var movement = new InventoryMovement
        {
            ProductId = productId, Type = isReceipt ? InventoryMovementType.Receipt : InventoryMovementType.Issue,
            Quantity = quantity, UnitPrice = movementUnitPrice, Date = date, Description = description,
            ReferenceType = "Adjustment",
        };
        db.InventoryMovements.Add(movement);
        db.SaveChanges();

        if (journal.Count >= 2)
        {
            var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
            var doc = engine.CreateDocument(docNumber, date, $"اصلاح موجودی: {description}", fiscalYearId, journal, isAutomatic: true, "Adjustment", movement.Id);
            db.Documents.Add(doc);
        }
        db.SaveChanges();
        tx.Commit();
    }

    public List<InventoryMovement> GetMovements(int productId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.InventoryMovements.Where(m => m.ProductId == productId).OrderByDescending(m => m.Date).ToList();
    }

    public List<(Product Product, decimal Stock, decimal Value)> GetLowStock()
    {
        using var db = new NovinDbContext(_dbPath);
        var products = db.Products.ToList();
        var movements = db.InventoryMovements.ToList();
        decimal StockOf(int pid) => movements.Where(m => m.ProductId == pid)
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
        return products
            .Where(p => p.TrackInventory && StockOf(p.Id) <= p.MinimumStock)
            .Select(p => (p, StockOf(p.Id), StockOf(p.Id) * p.AverageCost)).ToList();
    }
}

public class ExpenseIncomeService
{
    private readonly string _dbPath;
    public ExpenseIncomeService(string dbPath) => _dbPath = dbPath;

    public List<ExpenseCategory> GetExpenseCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.ExpenseCategories.Include(c => c.LedgerAccount).OrderBy(c => c.Name).ToList();
    }

    public List<IncomeCategory> GetIncomeCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.IncomeCategories.Include(c => c.LedgerAccount).OrderBy(c => c.Name).ToList();
    }

    public List<Expense> GetExpenses(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Expenses.Include(e => e.Category).Include(e => e.TreasuryAccount)
            .Where(e => e.FiscalYearId == fiscalYearId)
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.ExpenseNumber).ToList();
    }

    public List<Income> GetIncomes(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Incomes.Include(i => i.Category).Include(i => i.TreasuryAccount)
            .Where(i => i.FiscalYearId == fiscalYearId)
            .OrderByDescending(i => i.Date).ThenByDescending(i => i.IncomeNumber).ToList();
    }

    public ExpenseCategory AddExpenseCategory(int fiscalYearId, string name)
    {
        using var db = new NovinDbContext(_dbPath);
        var expenseAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");
        var cat = new ExpenseCategory { Name = name, LedgerAccountId = expenseAccount.Id };
        db.ExpenseCategories.Add(cat);
        db.SaveChanges();
        return cat;
    }

    public IncomeCategory AddIncomeCategory(int fiscalYearId, string name)
    {
        using var db = new NovinDbContext(_dbPath);
        var incomeAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4200");
        var cat = new IncomeCategory { Name = name, LedgerAccountId = incomeAccount.Id };
        db.IncomeCategories.Add(cat);
        db.SaveChanges();
        return cat;
    }

    public Expense CreateExpense(int fiscalYearId, DateTime date, int categoryId, int treasuryAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ هزینه باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var category = db.ExpenseCategories.Include(c => c.LedgerAccount).First(c => c.Id == categoryId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        BankHelper.EnsureAccountActive(treasury);

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(category.LedgerAccountId, amount, 0m, description),
            new(treasury.LedgerAccountId, 0m, amount, description),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var number = db.Expenses.Max(e => (int?)e.ExpenseNumber) + 1 ?? 1;
        var expense = new Expense
        {
            ExpenseNumber = number, Date = date, CategoryId = categoryId, TreasuryAccountId = treasuryAccountId,
            Amount = amount, Description = description, FiscalYearId = fiscalYearId,
        };
        db.Expenses.Add(expense);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند هزینه {number}", fiscalYearId, journal, isAutomatic: true, "Expense", expense.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return expense;
    }

    public Income CreateIncome(int fiscalYearId, DateTime date, int categoryId, int treasuryAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ درآمد باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        var engine = new AccountingEngine();
        var category = db.IncomeCategories.Include(c => c.LedgerAccount).First(c => c.Id == categoryId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        BankHelper.EnsureAccountActive(treasury);

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, description),
            new(category.LedgerAccountId, 0m, amount, description),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var number = db.Incomes.Max(i => (int?)i.IncomeNumber) + 1 ?? 1;
        var income = new Income
        {
            IncomeNumber = number, Date = date, CategoryId = categoryId, TreasuryAccountId = treasuryAccountId,
            Amount = amount, Description = description, FiscalYearId = fiscalYearId,
        };
        db.Incomes.Add(income);
        db.SaveChanges();

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = engine.CreateDocument(docNumber, date, $"سند درآمد {number}", fiscalYearId, journal, isAutomatic: true, "Income", income.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return income;
    }
}

public class CheckService
{
    private readonly string _dbPath;
    public CheckService(string dbPath) => _dbPath = dbPath;

    public List<Check> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Checks.Include(c => c.Customer).Include(c => c.Supplier).Include(c => c.TreasuryAccount)
            .Include(c => c.StatusHistory)
            .Where(c => c.FiscalYearId == fiscalYearId).OrderBy(c => c.DueDate).ToList();
    }

    public List<CheckStatusHistory> GetStatusHistory(int checkId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.CheckStatusHistories
            .Include(h => h.TreasuryAccount)
            .Where(h => h.CheckId == checkId)
            .OrderBy(h => h.Date).ThenBy(h => h.Id)
            .ToList();
    }

    public Check CreateReceived(int fiscalYearId, DateTime issueDate, DateTime dueDate, string checkNumber,
        string? bankName, decimal amount, int customerId, string? description)
    {
        if (string.IsNullOrWhiteSpace(checkNumber)) throw new InvalidOperationException("شماره چک الزامی است.");
        if (amount <= 0m) throw new InvalidOperationException("مبلغ چک باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var customer = db.Customers.First(c => c.Id == customerId);
        var customerParty = customer.PartyId.HasValue
            ? db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value)
            : null;
        if (!customer.IsActive || (customerParty is not null && !customerParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / مشتری «{customer.Name}» غیرفعال است و امکان ثبت چک جدید برای آن وجود ندارد.");
        if (!(customerParty?.AllowCheckReceipt ?? customer.AllowCheckReceipt))
            throw new InvalidOperationException($"دریافت چک از مشتری «{customer.Name}» مجاز نیست.");
        var notesReceivable = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1211");
        var arAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");

        var check = new Check
        {
            Type = CheckType.Received, Status = CheckStatus.InHand, CheckNumber = checkNumber, BankName = bankName,
            Amount = amount, IssueDate = issueDate, DueDate = dueDate, CustomerId = customerId, Description = description,
            FiscalYearId = fiscalYearId,
        };
        db.Checks.Add(check);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(notesReceivable.Id, amount, 0m, $"دریافت چک {checkNumber} از {customer.Name}", CustomerId: customer.Id, PartyId: customer.PartyId),
            new(arAccount.Id, 0m, amount, $"دریافت چک {checkNumber} از {customer.Name}", CustomerId: customer.Id, PartyId: customer.PartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNumber, issueDate, $"دریافت چک {checkNumber} - {customer.Name}", fiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        BankHelper.RecordCheckStatusHistory(db, check.Id, issueDate, null, CheckStatus.InHand, null, doc.Id,
            $"ثبت چک دریافتی {checkNumber} از {customer.Name}");
        db.SaveChanges();
        tx.Commit();
        return check;
    }

    public Check CreatePayable(int fiscalYearId, DateTime issueDate, DateTime dueDate, string checkNumber,
        string? bankName, decimal amount, int supplierId, string? description, int? treasuryAccountId = null, string? username = null)
    {
        if (string.IsNullOrWhiteSpace(checkNumber)) throw new InvalidOperationException("شماره چک الزامی است.");
        if (amount <= 0m) throw new InvalidOperationException("مبلغ چک باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var supplier = db.Suppliers.First(s => s.Id == supplierId);
        var supplierParty = supplier.PartyId.HasValue
            ? db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value)
            : null;
        if (!supplier.IsActive || (supplierParty is not null && !supplierParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / تأمین‌کننده «{supplier.Name}» غیرفعال است و امکان صدور چک جدید برای آن وجود ندارد.");
        var apAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");
        var notesPayable = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2113");

        TreasuryAccount? linkedBank = null;
        if (treasuryAccountId.HasValue)
        {
            linkedBank = db.TreasuryAccounts.FirstOrDefault(t => t.Id == treasuryAccountId.Value)
                ?? throw new InvalidOperationException("حساب بانکی انتخاب‌شده یافت نشد.");
            BankHelper.EnsureAccountActive(linkedBank);
            if (string.IsNullOrWhiteSpace(bankName))
                bankName = linkedBank.BankName ?? linkedBank.Name;
        }

        var check = new Check
        {
            Type = CheckType.Payable, Status = CheckStatus.InHand, CheckNumber = checkNumber, BankName = bankName,
            Amount = amount, IssueDate = issueDate, DueDate = dueDate, SupplierId = supplierId,
            TreasuryAccountId = treasuryAccountId, Description = description,
            FiscalYearId = fiscalYearId,
        };
        db.Checks.Add(check);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(apAccount.Id, amount, 0m, $"صدور چک {checkNumber} برای {supplier.Name}", SupplierId: supplier.Id, PartyId: supplier.PartyId),
            new(notesPayable.Id, 0m, amount, $"صدور چک {checkNumber} برای {supplier.Name}", SupplierId: supplier.Id, PartyId: supplier.PartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);

        var docNumber = PostingGuards.NextDocNumber(db, fiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNumber, issueDate, $"صدور چک پرداختنی {checkNumber} - {supplier.Name}", fiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        BankHelper.RecordCheckStatusHistory(db, check.Id, issueDate, null, CheckStatus.InHand, treasuryAccountId, doc.Id,
            linkedBank is not null
                ? $"صدور چک پرداختنی {checkNumber} از حساب «{linkedBank.Name}» برای {supplier.Name}"
                : $"صدور چک پرداختنی {checkNumber} برای {supplier.Name}", username);
        db.SaveChanges();
        tx.Commit();
        return check;
    }

    public void Deposit(int checkId, int treasuryAccountId, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var check = db.Checks.First(c => c.Id == checkId);
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);
        if (check.Type != CheckType.Received || check.Status != CheckStatus.InHand)
            throw new InvalidOperationException("این چک قابل واریز به بانک نیست.");
        if (db.BankTransactions.Any(t => t.CheckId == check.Id && t.Type == BankTransactionType.CheckDeposit && !t.IsCancelled))
            throw new InvalidOperationException("این چک قبلاً به بانک واگذار شده است.");
        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);

        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        BankHelper.EnsureAccountActive(treasury);
        var inCollection = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "1212");
        var notesReceivable = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "1211");

        var checkPartyId = check.CustomerId.HasValue
            ? db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault()
            : null;
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(inCollection.Id, check.Amount, 0m, $"واگذاری چک {check.CheckNumber} به {treasury.Name}", CustomerId: check.CustomerId, PartyId: checkPartyId),
            new(notesReceivable.Id, 0m, check.Amount, $"واگذاری چک {check.CheckNumber} به {treasury.Name}", CustomerId: check.CustomerId, PartyId: checkPartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);

        var fromStatus = check.Status;
        check.Status = CheckStatus.Deposited;
        check.TreasuryAccountId = treasuryAccountId;

        var docNumber = PostingGuards.NextDocNumber(db, check.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNumber, DateTime.Today, $"واگذاری چک {check.CheckNumber} در جریان وصول", check.FiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        BankHelper.RecordCheckStatusHistory(db, check.Id, DateTime.Today, fromStatus, CheckStatus.Deposited, treasuryAccountId, doc.Id,
            $"واگذاری چک {check.CheckNumber} به «{treasury.Name}»", username);

        if (treasury.Type == TreasuryAccountType.Bank)
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = DateTime.Today,
                TreasuryAccountId = treasury.Id,
                Type = BankTransactionType.CheckDeposit,
                Direction = BankTransactionDirection.In,
                Amount = check.Amount,
                ReferenceNumber = check.CheckNumber,
                Description = $"واگذاری چک دریافتی {check.CheckNumber} (در جریان وصول)",
                PartyId = checkPartyId,
                CustomerId = check.CustomerId,
                AccountingDocumentId = doc.Id,
                CheckId = check.Id,
                FiscalYearId = check.FiscalYearId,
                CreatedBy = string.IsNullOrWhiteSpace(username) ? "system" : username,
                CreatedAt = DateTime.UtcNow,
            });
        }

        db.SaveChanges();
        tx.Commit();
    }

    public void MarkCleared(int checkId, int? treasuryAccountId = null, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var check = db.Checks.First(c => c.Id == checkId);
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);
        if (check.Status != CheckStatus.Deposited && check.Status != CheckStatus.InHand)
            throw new InvalidOperationException("این چک قابل وصول نیست.");
        if (db.BankTransactions.Any(t => t.CheckId == check.Id && (t.Type == BankTransactionType.CheckClear || t.Type == BankTransactionType.CheckCash) && !t.IsCancelled))
            throw new InvalidOperationException("وصول این چک قبلاً ثبت شده است.");
        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);

        var targetTreasuryId = treasuryAccountId ?? check.TreasuryAccountId;
        TreasuryAccount? bank;
        if (targetTreasuryId.HasValue)
        {
            bank = db.TreasuryAccounts.FirstOrDefault(t => t.Id == targetTreasuryId.Value);
        }
        else
        {
            bank = db.TreasuryAccounts
                .Include(t => t.LedgerAccount)
                .FirstOrDefault(t => t.IsActive && t.Type == TreasuryAccountType.Bank && t.LedgerAccount.FiscalYearId == check.FiscalYearId);
        }
        if (bank is null)
            throw new InvalidOperationException("برای وصول چک ابتدا یک حساب بانکی فعال انتخاب کنید.");
        BankHelper.EnsureAccountActive(bank);

        var fromStatus = check.Status;
        List<AccountingEngine.JournalLine> journal;
        string docDesc;
        int? checkPartyId;
        if (check.Type == CheckType.Received)
        {
            checkPartyId = check.CustomerId.HasValue
                ? db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault()
                : (check.SupplierId.HasValue
                    ? db.Suppliers.Where(s => s.Id == check.SupplierId.Value).Select(s => s.PartyId).FirstOrDefault()
                    : null);
            var creditCode = check.Status == CheckStatus.Deposited ? "1212" : "1211";
            var creditAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == creditCode);
            journal = new List<AccountingEngine.JournalLine>
            {
                new(bank.LedgerAccountId, check.Amount, 0m, $"وصول چک {check.CheckNumber} به {bank.Name}"),
                new(creditAcc.Id, 0m, check.Amount, $"وصول چک {check.CheckNumber}", CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
            };
            docDesc = $"وصول چک دریافتی {check.CheckNumber}";
        }
        else
        {
            checkPartyId = check.SupplierId.HasValue
                ? db.Suppliers.Where(s => s.Id == check.SupplierId.Value).Select(s => s.PartyId).FirstOrDefault()
                : (check.CustomerId.HasValue
                    ? db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault()
                    : null);
            var notesPayable = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == "2113");
            journal = new List<AccountingEngine.JournalLine>
            {
                new(notesPayable.Id, check.Amount, 0m, $"پاس شدن چک پرداختنی {check.CheckNumber}", CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
                new(bank.LedgerAccountId, 0m, check.Amount, $"پاس شدن چک پرداختنی {check.CheckNumber} از {bank.Name}"),
            };
            docDesc = $"وصول چک پرداختنی {check.CheckNumber}";
        }

        PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);
        check.Status = CheckStatus.Cleared;
        check.TreasuryAccountId = bank.Id;

        var docNumber = PostingGuards.NextDocNumber(db, check.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNumber, DateTime.Today, docDesc, check.FiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        BankHelper.RecordCheckStatusHistory(db, check.Id, DateTime.Today, fromStatus, CheckStatus.Cleared, bank.Id, doc.Id,
            $"{docDesc} در حساب «{bank.Name}»", username);

        if (bank.Type == TreasuryAccountType.Bank)
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = DateTime.Today,
                TreasuryAccountId = bank.Id,
                Type = BankTransactionType.CheckClear,
                Direction = check.Type == CheckType.Received ? BankTransactionDirection.In : BankTransactionDirection.Out,
                Amount = check.Amount,
                ReferenceNumber = check.CheckNumber,
                Description = docDesc,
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

        db.SaveChanges();
        tx.Commit();
    }

    public void CashCollect(int checkId, int treasuryAccountId, string? description = null, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var check = db.Checks.First(c => c.Id == checkId);
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);
        if (check.Type != CheckType.Received || (check.Status != CheckStatus.InHand && check.Status != CheckStatus.Deposited))
            throw new InvalidOperationException("فقط چک‌های دریافتی در جریان یا واگذارشده قابل نقدکردن هستند.");
        if (db.BankTransactions.Any(t => t.CheckId == check.Id && (t.Type == BankTransactionType.CheckClear || t.Type == BankTransactionType.CheckCash) && !t.IsCancelled))
            throw new InvalidOperationException("این چک قبلاً وصول یا نقد شده است.");
        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);

        var target = db.TreasuryAccounts.FirstOrDefault(t => t.Id == treasuryAccountId)
            ?? throw new InvalidOperationException("حساب مقصد یافت نشد.");
        BankHelper.EnsureAccountActive(target);

        var fromStatus = check.Status;
        var checkPartyId = check.CustomerId.HasValue
            ? db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault()
            : (check.SupplierId.HasValue
                ? db.Suppliers.Where(s => s.Id == check.SupplierId.Value).Select(s => s.PartyId).FirstOrDefault()
                : null);

        var creditCode = check.Status == CheckStatus.Deposited ? "1212" : "1211";
        var creditAcc = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == creditCode);
        var desc = string.IsNullOrWhiteSpace(description) ? $"نقد کردن چک {check.CheckNumber} در «{target.Name}»" : description.Trim();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(target.LedgerAccountId, check.Amount, 0m, desc),
            new(creditAcc.Id, 0m, check.Amount, desc, CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);

        check.Status = CheckStatus.Cleared;
        check.TreasuryAccountId = target.Id;

        var docNumber = PostingGuards.NextDocNumber(db, check.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNumber, DateTime.Today, desc, check.FiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        BankHelper.RecordCheckStatusHistory(db, check.Id, DateTime.Today, fromStatus, CheckStatus.Cleared, target.Id, doc.Id, desc, username);

        if (target.Type == TreasuryAccountType.Bank)
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = DateTime.Today,
                TreasuryAccountId = target.Id,
                Type = BankTransactionType.CheckCash,
                Direction = BankTransactionDirection.In,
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

        db.SaveChanges();
        tx.Commit();
    }

    public void MarkReturned(int checkId, string? reason = null, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var check = db.Checks.First(c => c.Id == checkId);
        PostingGuards.EnsureFiscalYearOpen(db, check.FiscalYearId);
        if (check.Type != CheckType.Received)
            throw new InvalidOperationException("چک پرداختنی برگشت نمی‌خورد.");
        if (check.Status != CheckStatus.InHand && check.Status != CheckStatus.Deposited)
            throw new InvalidOperationException("فقط چک‌های دریافتی در جریان یا واگذارشده قابل برگشت هستند.");
        if (db.BankTransactions.Any(t => t.CheckId == check.Id && t.Type == BankTransactionType.CheckBounce && !t.IsCancelled))
            throw new InvalidOperationException("برگشت این چک قبلاً ثبت شده است.");
        FiscalYearService.EnsureStandardAccounts(db, check.FiscalYearId);

        var isSupplierCheck = !check.CustomerId.HasValue && check.SupplierId.HasValue;
        var partyAccount = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == (isSupplierCheck ? "2111" : "1210"));
        var holdingCode = check.Status == CheckStatus.Deposited ? "1212" : "1211";
        var holdingAccount = db.Accounts.First(a => a.FiscalYearId == check.FiscalYearId && a.Code == holdingCode);

        var checkPartyId = check.CustomerId.HasValue
            ? db.Customers.Where(c => c.Id == check.CustomerId.Value).Select(c => c.PartyId).FirstOrDefault()
            : (check.SupplierId.HasValue
                ? db.Suppliers.Where(s => s.Id == check.SupplierId.Value).Select(s => s.PartyId).FirstOrDefault()
                : null);
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(partyAccount.Id, check.Amount, 0m, $"برگشت چک {check.CheckNumber}", CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
            new(holdingAccount.Id, 0m, check.Amount, $"برگشت چک {check.CheckNumber}", CustomerId: check.CustomerId, SupplierId: check.SupplierId, PartyId: checkPartyId),
        };
        PostingGuards.EnsurePostingAccountsValid(db, check.FiscalYearId, journal);

        var fromStatus = check.Status;
        check.Status = CheckStatus.Returned;
        var docNumber = PostingGuards.NextDocNumber(db, check.FiscalYearId);
        var docDesc = string.IsNullOrWhiteSpace(reason)
            ? $"برگشت چک دریافتی {check.CheckNumber}"
            : $"برگشت چک دریافتی {check.CheckNumber} - {reason.Trim()}";
        var doc = new AccountingEngine().CreateDocument(
            docNumber, DateTime.Today, docDesc, check.FiscalYearId, journal,
            isAutomatic: true, referenceType: "Check", referenceId: check.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        BankHelper.RecordCheckStatusHistory(db, check.Id, DateTime.Today, fromStatus, CheckStatus.Returned, check.TreasuryAccountId, doc.Id, docDesc, username);

        if (check.TreasuryAccountId.HasValue && db.TreasuryAccounts.Any(t => t.Id == check.TreasuryAccountId.Value && t.Type == TreasuryAccountType.Bank))
        {
            db.BankTransactions.Add(new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = DateTime.Today,
                TreasuryAccountId = check.TreasuryAccountId.Value,
                Type = BankTransactionType.CheckBounce,
                Direction = BankTransactionDirection.Out,
                Amount = check.Amount,
                ReferenceNumber = check.CheckNumber,
                Description = docDesc,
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

        db.SaveChanges();
        tx.Commit();
    }

    public List<Check> GetDueSoon(int fiscalYearId, int daysAhead = 7)
    {
        using var db = new NovinDbContext(_dbPath);
        var cutoff = DateTime.Today.AddDays(daysAhead);
        return db.Checks.Where(c => c.FiscalYearId == fiscalYearId && c.DueDate <= cutoff && c.Status == CheckStatus.InHand).ToList();
    }
}

public class ReportService
{
    private readonly string _dbPath;
    public ReportService(string dbPath) => _dbPath = dbPath;

    public record LedgerRow(DateTime Date, int DocNumber, string Description, decimal Debit, decimal Credit, decimal Balance);

    public List<LedgerRow> GetGeneralLedger(int fiscalYearId, int accountId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var account = db.Accounts.First(a => a.Id == accountId);
        var fyStart = db.FiscalYears.Where(f => f.Id == fiscalYearId).Select(f => f.StartDate).FirstOrDefault();
        var allLines = db.DocumentLines.Include(l => l.Document)
            .Where(l => l.AccountId == accountId && l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .OrderBy(l => l.Document!.Date).ThenBy(l => l.Document!.DocumentNumber).ToList();

        var isDebitNature = AccountingEngine.IsDebitNature(account);
        decimal balance = isDebitNature
            ? account.OpeningDebit - account.OpeningCredit
            : account.OpeningCredit - account.OpeningDebit;

        var rows = new List<LedgerRow>();
        IEnumerable<AccountingDocumentLine> lines = allLines;
        if (from.HasValue)
        {
            var priorLines = allLines.Where(l => l.Document!.Date < from.Value).ToList();
            foreach (var p in priorLines)
                balance += isDebitNature ? p.Debit - p.Credit : p.Credit - p.Debit;

            if (priorLines.Count > 0 || balance != 0m)
                rows.Add(new LedgerRow(from.Value, 0, "مانده از قبل", 0m, 0m, balance));

            lines = allLines.Where(l => l.Document!.Date >= from.Value);
        }
        else if (balance != 0m)
        {
            rows.Add(new LedgerRow(fyStart == default ? DateTime.Today : fyStart, 0, "مانده افتتاحیه", account.OpeningDebit, account.OpeningCredit, balance));
        }
        if (to.HasValue)
            lines = lines.Where(l => l.Document!.Date <= to.Value);

        foreach (var line in lines)
        {
            balance += isDebitNature ? line.Debit - line.Credit : line.Credit - line.Debit;
            rows.Add(new LedgerRow(line.Document!.Date, line.Document.DocumentNumber, line.Description, line.Debit, line.Credit, balance));
        }
        return rows;
    }

    public record ProfitLossRow(string Label, decimal Amount);

    public List<ProfitLossRow> GetProfitAndLoss(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed)).ToList();
        var accounts = db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup &&
                        (a.Type == AccountType.Revenue || a.Type == AccountType.Expense))
            .ToList();

        decimal NetOf(Account a)
        {
            var debit = a.OpeningDebit + lines.Where(l => l.AccountId == a.Id).Sum(l => l.Debit);
            var credit = a.OpeningCredit + lines.Where(l => l.AccountId == a.Id).Sum(l => l.Credit);
            return a.Type == AccountType.Revenue ? credit - debit : debit - credit;
        }

        var salesRevenue = accounts.Where(a => a.Type == AccountType.Revenue && a.Code == "4100").Sum(NetOf);
        var salesReturns = accounts.Where(a => a.Type == AccountType.Revenue && a.Code == "4300").Sum(NetOf);
        var otherRevenue = accounts.Where(a => a.Type == AccountType.Revenue && a.Code != "4100" && a.Code != "4300").Sum(NetOf);
        var cogs = accounts.Where(a => a.Type == AccountType.Expense && a.Code == "5100").Sum(NetOf);
        var operating = accounts.Where(a => a.Type == AccountType.Expense && a.Code.StartsWith("52")).Sum(NetOf);
        var financial = accounts.Where(a => a.Type == AccountType.Expense && a.Code.StartsWith("53")).Sum(NetOf);
        var otherExpense = accounts.Where(a => a.Type == AccountType.Expense &&
            a.Code != "5100" && !a.Code.StartsWith("52") && !a.Code.StartsWith("53")).Sum(NetOf);

        var totalRevenue = salesRevenue + salesReturns + otherRevenue;
        var grossProfit = totalRevenue - cogs;
        var operatingProfit = grossProfit - operating;
        var netProfit = operatingProfit - financial - otherExpense;

        var rows = new List<ProfitLossRow>
        {
            new("درآمد فروش", salesRevenue),
        };
        if (salesReturns != 0m)
            rows.Add(new("برگشت از فروش", salesReturns));
        if (otherRevenue != 0m)
            rows.Add(new("سایر درآمدها", otherRevenue));
        rows.Add(new("بهای تمام‌شده کالای فروش رفته", -cogs));
        rows.Add(new("سود ناخالص", grossProfit));
        rows.Add(new("هزینه‌های عملیاتی", -operating));
        rows.Add(new("سود عملیاتی", operatingProfit));
        rows.Add(new("هزینه‌های مالی", -financial));
        if (otherExpense != 0m)
            rows.Add(new("سایر هزینه‌ها", -otherExpense));
        rows.Add(new("سود خالص", netProfit));
        return rows;
    }

    public record BalanceSheetRow(string Code, string Name, decimal Amount);

    public (List<BalanceSheetRow> Assets, List<BalanceSheetRow> Liabilities, List<BalanceSheetRow> Equity, decimal NetProfit) GetBalanceSheet(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed)).ToList();
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup).ToList();

        var assets = new List<BalanceSheetRow>();
        var liabilities = new List<BalanceSheetRow>();
        var equity = new List<BalanceSheetRow>();
        decimal revenueTotal = 0m;
        decimal expenseTotal = 0m;

        foreach (var account in accounts)
        {
            decimal debit = account.OpeningDebit, credit = account.OpeningCredit;
            foreach (var l in lines.Where(l => l.AccountId == account.Id))
            {
                debit += l.Debit;
                credit += l.Credit;
            }
            var net = debit - credit;
            if (net == 0m) continue;

            // Preserve opposite-sign balances (e.g. bank overdraft, debit AP, accumulated deficit)
            // so the balance sheet never silently hides accounts and always satisfies A = L + E + NP.
            switch (account.Type)
            {
                case AccountType.Asset:
                    assets.Add(new BalanceSheetRow(account.Code, account.Name, net));
                    break;
                case AccountType.Liability:
                    liabilities.Add(new BalanceSheetRow(account.Code, account.Name, -net));
                    break;
                case AccountType.Equity:
                    equity.Add(new BalanceSheetRow(account.Code, account.Name, -net));
                    break;
                case AccountType.Revenue:
                    revenueTotal += -net;
                    break;
                case AccountType.Expense:
                    expenseTotal += net;
                    break;
            }
        }

        var netProfit = revenueTotal - expenseTotal;
        return (assets, liabilities, equity, netProfit);
    }
}
