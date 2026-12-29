using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record SalesReturnLineInput(
    int? SalesInvoiceLineId,
    int ProductId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    ReturnItemCondition Condition = ReturnItemCondition.Healthy,
    int? WarehouseId = null,
    string? Description = null);

public sealed record PurchaseReturnLineInput(
    int? PurchaseInvoiceLineId,
    int ProductId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    ReturnItemCondition Condition = ReturnItemCondition.Healthy,
    string? Description = null);

public sealed record ReturnSettlementInput(
    ReturnSettlementMethod Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    string? CheckNumber = null,
    string? BankName = null,
    DateTime? CheckDueDate = null,
    string? ReferenceNumber = null,
    string? Description = null);

public sealed class SalesInvoiceReturnableLine
{
    public int SalesInvoiceLineId { get; init; }
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public string? ProductBarcode { get; init; }
    public string UnitName { get; init; } = "عدد";
    public bool TrackInventory { get; init; }
    public decimal SoldQuantity { get; init; }
    public decimal PreviouslyReturnedQuantity { get; init; }
    public decimal RemainingReturnableQuantity => Math.Max(0m, SoldQuantity - PreviouslyReturnedQuantity);
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal UnitCost { get; init; }
}

public sealed class SalesInvoiceReturnContext
{
    public required SalesInvoice Invoice { get; init; }
    public required Customer Customer { get; init; }
    public decimal CustomerBalance { get; init; }
    public string CustomerBalanceText { get; init; } = "";
    public decimal OriginalSubTotalAfterLineDiscounts { get; init; }
    public decimal RemainingInvoiceDiscount { get; init; }
    public decimal RemainingShipping { get; init; }
    public List<SalesInvoiceReturnableLine> Lines { get; init; } = new();
}

public sealed class PurchaseInvoiceReturnableLine
{
    public int PurchaseInvoiceLineId { get; init; }
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public string? ProductBarcode { get; init; }
    public string UnitName { get; init; } = "عدد";
    public bool TrackInventory { get; init; }
    public decimal PurchasedQuantity { get; init; }
    public decimal PreviouslyReturnedQuantity { get; init; }
    public decimal RemainingReturnableQuantity => Math.Max(0m, PurchasedQuantity - PreviouslyReturnedQuantity);
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal AllocatedInvoiceDiscount { get; init; }
    public decimal AllocatedFreight { get; init; }
    public decimal CurrentStock { get; init; }
}

public sealed class PurchaseInvoiceReturnContext
{
    public required PurchaseInvoice Invoice { get; init; }
    public required Supplier Supplier { get; init; }
    public decimal SupplierBalance { get; init; }
    public string SupplierBalanceText { get; init; } = "";
    public decimal OriginalSubTotalAfterLineDiscounts { get; init; }
    public decimal RemainingInvoiceDiscount { get; init; }
    public decimal RemainingShipping { get; init; }
    public List<PurchaseInvoiceReturnableLine> Lines { get; init; } = new();
}

public sealed class SalesReturnSummaryRow
{
    public required SalesReturn Return { get; init; }
    public int ReturnId => Return.Id;
    public int ReturnNumber => Return.ReturnNumber;
    public DateTime Date => Return.Date;
    public int InvoiceNumber => Return.SalesInvoice?.InvoiceNumber ?? 0;
    public string CustomerName => Return.Customer?.Name ?? "—";
    public string WarehouseName => Return.Warehouse?.Name ?? "—";
    public ReturnStatus Status => Return.Status;
    public string StatusLabel => ReturnHelper.StatusLabel(Return.Status);
    public decimal Total => Return.Total;
    public decimal TotalCost => Return.TotalCost;
    public string Reason => Return.Reason;
    public string SettlementSummary { get; init; } = "—";
    public int? DocumentNumber { get; init; }
}

public sealed class PurchaseReturnSummaryRow
{
    public required PurchaseReturn Return { get; init; }
    public int ReturnId => Return.Id;
    public int ReturnNumber => Return.ReturnNumber;
    public DateTime Date => Return.Date;
    public int InvoiceNumber => Return.PurchaseInvoice?.InvoiceNumber ?? 0;
    public string SupplierName => Return.Supplier?.Name ?? "—";
    public string WarehouseName => Return.Warehouse?.Name ?? "—";
    public ReturnStatus Status => Return.Status;
    public string StatusLabel => ReturnHelper.StatusLabel(Return.Status);
    public decimal Total => Return.Total;
    public string Reason => Return.Reason;
    public string SettlementSummary { get; init; } = "—";
    public int? DocumentNumber { get; init; }
}

public static class ReturnHelper
{
    public const string SalesReturnRefType = "SalesReturn";
    public const string SalesReturnCancelRefType = "SalesReturnCancel";
    public const string PurchaseReturnRefType = "PurchaseReturn";
    public const string PurchaseReturnCancelRefType = "PurchaseReturnCancel";

    public static string StatusLabel(ReturnStatus status) => status switch
    {
        ReturnStatus.Draft => "پیش‌نویس",
        ReturnStatus.Suspended => "معلق",
        ReturnStatus.Confirmed => "قطعی / تأییدشده",
        ReturnStatus.Cancelled => "باطل‌شده",
        _ => "—",
    };

    public static string ConditionLabel(ReturnItemCondition condition) => condition switch
    {
        ReturnItemCondition.Healthy => "سالم",
        ReturnItemCondition.Defective => "معیوب",
        ReturnItemCondition.Scrap => "ضایعاتی",
        _ => "—",
    };

    public static string SettlementMethodLabel(ReturnSettlementMethod method) => method switch
    {
        ReturnSettlementMethod.Credit => "اعتبار / اصلاح مانده",
        ReturnSettlementMethod.Cash => "نقد",
        ReturnSettlementMethod.Pos => "کارتخوان",
        ReturnSettlementMethod.BankTransfer => "حواله بانکی",
        ReturnSettlementMethod.Check => "چک",
        _ => "—",
    };

    public static ReceiptPaymentType ToReceiptPaymentType(ReturnSettlementMethod method) => method switch
    {
        ReturnSettlementMethod.Cash => ReceiptPaymentType.Cash,
        ReturnSettlementMethod.Pos => ReceiptPaymentType.Pos,
        ReturnSettlementMethod.BankTransfer => ReceiptPaymentType.BankTransfer,
        ReturnSettlementMethod.Check => ReceiptPaymentType.Check,
        _ => ReceiptPaymentType.Cash,
    };

    public static void EnsureDefaultWarehouses(NovinDbContext db)
    {
        var changed = false;
        if (!db.Warehouses.Any(w => w.Code == "WH-01"))
        {
            db.Warehouses.Add(new Warehouse
            {
                Code = "WH-01",
                Name = "انبار اصلی",
                IsScrapWarehouse = false,
                IsActive = true,
                Description = "انبار پیش‌فرض کالاهای سالم و قابل فروش",
            });
            changed = true;
        }
        if (!db.Warehouses.Any(w => w.Code == "WH-02"))
        {
            db.Warehouses.Add(new Warehouse
            {
                Code = "WH-02",
                Name = "انبار ضایعات و معیوب",
                IsScrapWarehouse = true,
                IsActive = true,
                Description = "انبار مجزای کالاهای معیوب و ضایعاتی (خارج از موجودی قابل فروش)",
            });
            changed = true;
        }
        if (changed)
            db.SaveChanges();
    }

    internal static Warehouse ResolveScrapWarehouse(NovinDbContext db, int fallbackWarehouseId) =>
        db.Warehouses.FirstOrDefault(w => w.IsScrapWarehouse && w.IsActive)
        ?? db.Warehouses.FirstOrDefault(w => w.IsScrapWarehouse)
        ?? db.Warehouses.First(w => w.Id == fallbackWarehouseId);

    internal static string BuildSettlementSummary(IEnumerable<ReturnSettlementMethod> methods)
    {
        var labels = methods.Distinct().Select(SettlementMethodLabel).ToList();
        return labels.Count == 0 ? "—" : string.Join(" + ", labels);
    }

    internal static decimal[] AllocateProportional(decimal totalToAllocate, IReadOnlyList<decimal> weights)
    {
        var result = new decimal[weights.Count];
        if (totalToAllocate <= 0m || weights.Count == 0) return result;
        var sum = weights.Sum();
        var remaining = totalToAllocate;
        for (int i = 0; i < weights.Count; i++)
        {
            if (i == weights.Count - 1)
            {
                result[i] = remaining;
            }
            else
            {
                var share = sum > 0m
                    ? AccountingEngine.Round(totalToAllocate * weights[i] / sum)
                    : 0m;
                share = Math.Min(remaining, Math.Max(0m, share));
                result[i] = share;
                remaining -= share;
            }
        }
        return result;
    }

    internal static Dictionary<int, decimal> ComputeSalesInvoiceLineUnitCosts(NovinDbContext db, SalesInvoice invoice)
    {
        var issueMovements = db.InventoryMovements
            .Where(m => m.ReferenceType == "SalesInvoice" && m.ReferenceId == invoice.Id && m.Type == InventoryMovementType.Issue)
            .OrderBy(m => m.Id)
            .ToList();
        var productCosts = db.Products
            .Where(p => invoice.Lines.Select(l => l.ProductId).Contains(p.Id))
            .ToDictionary(p => p.Id, p => p.AverageCost);

        var result = new Dictionary<int, decimal>(invoice.Lines.Count);
        foreach (var line in invoice.Lines)
        {
            if (line.UnitCost > 0m)
            {
                result[line.Id] = line.UnitCost;
                continue;
            }
            var matched = issueMovements.FirstOrDefault(m => m.ProductId == line.ProductId && m.Quantity == line.Quantity)
                          ?? issueMovements.FirstOrDefault(m => m.ProductId == line.ProductId);
            if (matched is not null)
            {
                result[line.Id] = matched.UnitPrice;
                issueMovements.Remove(matched);
            }
            else
            {
                result[line.Id] = productCosts.TryGetValue(line.ProductId, out var avg) ? avg : 0m;
            }
        }
        return result;
    }

    internal static Dictionary<int, decimal> ComputeSalesInvoiceReturnedByLine(
        NovinDbContext db, SalesInvoice invoice, int? excludeReturnId = null)
    {
        var confirmedReturns = db.SalesReturns
            .Include(r => r.Lines)
            .Where(r => r.SalesInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .ToList();

        var returned = invoice.Lines.ToDictionary(l => l.Id, _ => 0m);
        foreach (var ret in confirmedReturns)
        {
            foreach (var rLine in ret.Lines)
            {
                if (rLine.SalesInvoiceLineId.HasValue && returned.ContainsKey(rLine.SalesInvoiceLineId.Value))
                {
                    returned[rLine.SalesInvoiceLineId.Value] += rLine.Quantity;
                }
                else
                {
                    var rem = rLine.Quantity;
                    foreach (var invLine in invoice.Lines.Where(l => l.ProductId == rLine.ProductId))
                    {
                        var room = Math.Max(0m, invLine.Quantity - returned[invLine.Id]);
                        if (room <= 0m) continue;
                        var take = Math.Min(rem, room);
                        returned[invLine.Id] += take;
                        rem -= take;
                        if (rem <= 0m) break;
                    }
                }
            }
        }
        return returned;
    }

    internal static Dictionary<int, decimal> ComputePurchaseInvoiceReturnedByLine(
        NovinDbContext db, PurchaseInvoice invoice, int? excludeReturnId = null)
    {
        var confirmedReturns = db.PurchaseReturns
            .Include(r => r.Lines)
            .Where(r => r.PurchaseInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .ToList();

        var returned = invoice.Lines.ToDictionary(l => l.Id, _ => 0m);
        foreach (var ret in confirmedReturns)
        {
            foreach (var rLine in ret.Lines)
            {
                if (rLine.PurchaseInvoiceLineId.HasValue && returned.ContainsKey(rLine.PurchaseInvoiceLineId.Value))
                {
                    returned[rLine.PurchaseInvoiceLineId.Value] += rLine.Quantity;
                }
                else
                {
                    var rem = rLine.Quantity;
                    foreach (var invLine in invoice.Lines.Where(l => l.ProductId == rLine.ProductId))
                    {
                        var room = Math.Max(0m, invLine.Quantity - returned[invLine.Id]);
                        if (room <= 0m) continue;
                        var take = Math.Min(rem, room);
                        returned[invLine.Id] += take;
                        rem -= take;
                        if (rem <= 0m) break;
                    }
                }
            }
        }
        return returned;
    }

    internal static void ValidateSettlements(
        NovinDbContext db,
        decimal total,
        IReadOnlyList<ReturnSettlementInput> settlements,
        CheckType expectedCheckType,
        int defaultTreasuryId)
    {
        if (total == 0m && settlements.Count == 0)
            return;

        if (settlements.Count == 0)
            throw new InvalidOperationException("حداقل یک روش تسویه برای مبلغ برگشتی باید مشخص شود.");

        var sum = 0m;
        var seenCheckKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var treasuryIds = db.TreasuryAccounts.Select(t => t.Id).ToHashSet();
        if (!treasuryIds.Contains(defaultTreasuryId) && treasuryIds.Count > 0)
            defaultTreasuryId = treasuryIds.First();

        foreach (var s in settlements)
        {
            if (s.Amount <= 0m)
                throw new InvalidOperationException("مبلغ هر روش تسویه باید بیشتر از صفر باشد.");
            sum += s.Amount;

            if (s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer)
            {
                var tid = s.TreasuryAccountId ?? defaultTreasuryId;
                if (!treasuryIds.Contains(tid))
                    throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده برای تسویه معتبر نیست.");
            }
            else if (s.Method == ReturnSettlementMethod.Check)
            {
                var checkNum = s.CheckNumber?.Trim();
                if (string.IsNullOrWhiteSpace(checkNum))
                    throw new InvalidOperationException("شماره چک الزامی است.");
                if (!s.CheckDueDate.HasValue)
                    throw new InvalidOperationException("تاریخ سررسید چک الزامی است.");
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var key = $"{checkNum}||{bankName ?? ""}";
                if (!seenCheckKeys.Add(key))
                    throw new InvalidOperationException($"چک شماره «{checkNum}» در این سند برگشتی تکراری است.");
                if (db.Checks.Any(c => c.Type == expectedCheckType && c.CheckNumber == checkNum && c.BankName == bankName))
                    throw new InvalidOperationException($"چک با شماره «{checkNum}» و بانک «{bankName ?? "-"}» قبلاً ثبت شده است.");
            }
        }

        if (sum != total)
            throw new InvalidOperationException($"جمع مبالغ تسویه ({PersianNumberHelper.FormatMoney(sum)}) با مبلغ کل برگشتی ({PersianNumberHelper.FormatMoney(total)}) برابر نیست.");
    }
}

public class WarehouseService
{
    private readonly string _dbPath;
    public WarehouseService(string dbPath) => _dbPath = dbPath;

    public List<Warehouse> GetWarehouses(bool activeOnly = false)
    {
        using var db = new NovinDbContext(_dbPath);
        ReturnHelper.EnsureDefaultWarehouses(db);
        var q = db.Warehouses.AsQueryable();
        if (activeOnly) q = q.Where(w => w.IsActive);
        return q.OrderBy(w => w.Code).ToList();
    }

    public List<ScrapInventoryEntry> GetScrapEntries(int? productId = null, bool includeReversed = false)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.ScrapInventoryEntries
            .Include(s => s.Warehouse)
            .Include(s => s.Product)
            .AsQueryable();
        if (productId.HasValue) q = q.Where(s => s.ProductId == productId.Value);
        if (!includeReversed) q = q.Where(s => !s.IsReversed);
        return q.OrderByDescending(s => s.Date).ThenByDescending(s => s.Id).ToList();
    }
}

public class SalesReturnService
{
    private readonly string _dbPath;
    public SalesReturnService(string dbPath) => _dbPath = dbPath;

    public List<SalesReturnSummaryRow> GetAll(
        int fiscalYearId,
        string? search = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? customerId = null,
        int? salesInvoiceNumber = null,
        ReturnStatus? status = null,
        int? warehouseId = null,
        ReturnSettlementMethod? settlementMethod = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var query = db.SalesReturns
            .Include(r => r.Customer)
            .Include(r => r.SalesInvoice)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .Where(r => r.FiscalYearId == fiscalYearId);

        if (fromDate.HasValue) query = query.Where(r => r.Date >= fromDate.Value.Date);
        if (toDate.HasValue) query = query.Where(r => r.Date <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        if (customerId.HasValue) query = query.Where(r => r.CustomerId == customerId.Value);
        if (salesInvoiceNumber.HasValue) query = query.Where(r => r.SalesInvoice.InvoiceNumber == salesInvoiceNumber.Value);
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (warehouseId.HasValue) query = query.Where(r => r.WarehouseId == warehouseId.Value);
        if (settlementMethod.HasValue) query = query.Where(r => r.Settlements.Any(s => s.Method == settlementMethod.Value));

        var items = query
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.ReturnNumber)
            .ToList();

        var q = InputValidation.NormalizeDigits(search).Trim();
        if (!string.IsNullOrEmpty(q))
        {
            items = items.Where(r =>
                r.ReturnNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || (r.SalesInvoice?.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Customer?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Reason?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Notes?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        var docIds = items.Where(r => r.AccountingDocumentId.HasValue).Select(r => r.AccountingDocumentId!.Value).Distinct().ToList();
        var docNumbers = docIds.Count == 0
            ? new Dictionary<int, int>()
            : db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        return items.Select(r => new SalesReturnSummaryRow
        {
            Return = r,
            SettlementSummary = ReturnHelper.BuildSettlementSummary(r.Settlements.Select(s => s.Method)),
            DocumentNumber = r.AccountingDocumentId.HasValue && docNumbers.TryGetValue(r.AccountingDocumentId.Value, out var dn) ? dn : null,
        }).ToList();
    }

    public SalesReturn? GetById(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesReturns
            .Include(r => r.Customer)
            .Include(r => r.SalesInvoice).ThenInclude(i => i.Lines).ThenInclude(l => l.Product)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .Include(r => r.Lines).ThenInclude(l => l.Warehouse)
            .Include(r => r.Settlements).ThenInclude(s => s.TreasuryAccount)
            .Include(r => r.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(r => r.Id == returnId);
    }

    public List<SalesInvoice> GetConfirmedInvoicesForCustomer(int fiscalYearId, int? customerId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .Where(i => i.FiscalYearId == fiscalYearId && i.Status == InvoiceStatus.Confirmed);
        if (customerId.HasValue) q = q.Where(i => i.CustomerId == customerId.Value);
        return q.OrderByDescending(i => i.Date).ThenByDescending(i => i.InvoiceNumber).ToList();
    }

    public SalesInvoiceReturnContext GetInvoiceReturnContext(int salesInvoiceId, int? excludeReturnId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefault(i => i.Id == salesInvoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش مرجع یافت نشد.");

        var returnedByLine = ReturnHelper.ComputeSalesInvoiceReturnedByLine(db, invoice, excludeReturnId);
        var costsByLine = ReturnHelper.ComputeSalesInvoiceLineUnitCosts(db, invoice);

        decimal bal;
        string balText;
        if (invoice.Customer.PartyId.HasValue)
        {
            var pb = PartyService.ComputePartyBalance(db, invoice.Customer.PartyId.Value);
            bal = pb.NetBalance;
            balText = pb.FormattedSummary;
        }
        else
        {
            bal = db.DocumentLines
                .Where(l => l.CustomerId == invoice.CustomerId
                            && l.AccountId == invoice.Customer.ReceivableAccountId
                            && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
                .Select(l => new { l.Debit, l.Credit })
                .ToList()
                .Sum(l => l.Debit - l.Credit);
            balText = bal == 0m ? "۰ (تسویه)" : $"{PersianNumberHelper.FormatMoney(Math.Abs(bal))} ({(bal > 0m ? "بدهکار" : "بستانکار")})";
        }

        var prevConfirmed = db.SalesReturns
            .Where(r => r.SalesInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .Select(r => new { r.Discount, r.ShippingRefund })
            .ToList();

        var lines = invoice.Lines.Select(l => new SalesInvoiceReturnableLine
        {
            SalesInvoiceLineId = l.Id,
            ProductId = l.ProductId,
            ProductCode = l.Product?.Code ?? "",
            ProductName = l.Product?.Name ?? "",
            ProductBarcode = l.Product?.Barcode,
            UnitName = l.Product?.UnitName ?? "عدد",
            TrackInventory = l.Product?.TrackInventory ?? true,
            SoldQuantity = l.Quantity,
            PreviouslyReturnedQuantity = returnedByLine.TryGetValue(l.Id, out var pq) ? pq : 0m,
            UnitPrice = l.UnitPrice,
            DiscountPercent = l.DiscountPercent,
            DiscountAmount = l.DiscountAmount,
            UnitCost = costsByLine.TryGetValue(l.Id, out var uc) ? uc : 0m,
        }).ToList();

        return new SalesInvoiceReturnContext
        {
            Invoice = invoice,
            Customer = invoice.Customer,
            CustomerBalance = bal,
            CustomerBalanceText = balText,
            OriginalSubTotalAfterLineDiscounts = invoice.SubTotalAfterLineDiscounts,
            RemainingInvoiceDiscount = Math.Max(0m, invoice.Discount - prevConfirmed.Sum(x => x.Discount)),
            RemainingShipping = Math.Max(0m, invoice.ShippingCost - prevConfirmed.Sum(x => x.ShippingRefund)),
            Lines = lines,
        };
    }

    public SalesReturn Create(
        int fiscalYearId,
        DateTime date,
        int customerId,
        int salesInvoiceId,
        int warehouseId,
        string reason,
        string? notes,
        IReadOnlyList<SalesReturnLineInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shippingRefund,
        IReadOnlyList<ReturnSettlementInput>? settlements = null,
        bool confirmImmediately = true)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        ReturnHelper.EnsureDefaultWarehouses(db);
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var invoice = db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefault(i => i.Id == salesInvoiceId)
            ?? throw new InvalidOperationException("فاکتور فروش مرجع یافت نشد.");

        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("امکان ثبت برگشت از فروش برای فاکتور لغوشده وجود ندارد.");
        if (invoice.CustomerId != customerId)
            throw new InvalidOperationException("مشتری انتخاب‌شده با مشتری فاکتور فروش مرجع مطابقت ندارد.");
        if (!db.Warehouses.Any(w => w.Id == warehouseId && w.IsActive))
            throw new InvalidOperationException("انبار مقصد انتخاب‌شده معتبر یا فعال نیست.");

        var normalized = ValidateAndNormalizeSalesLines(
            db, invoice, warehouseId, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shippingRefund,
            excludeReturnId: null);

        var effectiveSettlements = NormalizeDefaultSettlements(normalized.Total, settlements);
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        ReturnHelper.ValidateSettlements(db, normalized.Total, effectiveSettlements, CheckType.Payable, defaultTreasuryId);

        var nextNum = db.SalesReturns.Max(r => (int?)r.ReturnNumber) + 1 ?? 1;
        var entity = new SalesReturn
        {
            ReturnNumber = nextNum,
            Date = date,
            CustomerId = customerId,
            SalesInvoiceId = salesInvoiceId,
            WarehouseId = warehouseId,
            FiscalYearId = fiscalYearId,
            Status = ReturnStatus.Draft,
            Reason = string.IsNullOrWhiteSpace(reason) ? "برگشت از فروش" : reason.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DiscountPercent = invoiceDiscountPercent,
            Discount = normalized.EffectiveInvoiceDiscount,
            TaxRate = taxRate,
            TaxAmount = normalized.TaxAmount,
            ShippingRefund = AccountingEngine.Round(shippingRefund),
            CreatedAt = DateTime.UtcNow,
        };

        foreach (var l in normalized.Lines)
        {
            entity.Lines.Add(new SalesReturnLine
            {
                SalesInvoiceLineId = l.InvoiceLineId,
                ProductId = l.Product.Id,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                UnitCost = l.UnitCost,
                Condition = l.Condition,
                WarehouseId = l.WarehouseId,
                Description = l.Description,
            });
        }
        foreach (var s in effectiveSettlements)
        {
            entity.Settlements.Add(new SalesReturnSettlement
            {
                Method = s.Method,
                Amount = AccountingEngine.Round(s.Amount),
                TreasuryAccountId = s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultTreasuryId)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate?.Date,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
            });
        }

        db.SalesReturns.Add(entity);
        db.SaveChanges();

        if (confirmImmediately)
        {
            ConfirmCore(db, entity);
        }

        tx.Commit();
        return entity;
    }

    public void UpdateDraft(
        int returnId,
        DateTime date,
        int warehouseId,
        string reason,
        string? notes,
        IReadOnlyList<SalesReturnLineInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shippingRefund,
        IReadOnlyList<ReturnSettlementInput>? settlements = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var entity = db.SalesReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از فروش یافت نشد.");

        if (entity.Status is ReturnStatus.Confirmed or ReturnStatus.Cancelled)
            throw new InvalidOperationException("برگشت از فروش قطعی یا باطل‌شده قابل ویرایش نیست. در صورت نیاز آن را با سند معکوس ابطال کنید.");

        PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);
        var invoice = db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .First(i => i.Id == entity.SalesInvoiceId);

        if (!db.Warehouses.Any(w => w.Id == warehouseId && w.IsActive))
            throw new InvalidOperationException("انبار مقصد انتخاب‌شده معتبر یا فعال نیست.");

        var normalized = ValidateAndNormalizeSalesLines(
            db, invoice, warehouseId, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shippingRefund,
            excludeReturnId: entity.Id);

        var effectiveSettlements = NormalizeDefaultSettlements(normalized.Total, settlements);
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        ReturnHelper.ValidateSettlements(db, normalized.Total, effectiveSettlements, CheckType.Payable, defaultTreasuryId);

        entity.Date = date;
        entity.WarehouseId = warehouseId;
        entity.Reason = string.IsNullOrWhiteSpace(reason) ? "برگشت از فروش" : reason.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        entity.DiscountPercent = invoiceDiscountPercent;
        entity.Discount = normalized.EffectiveInvoiceDiscount;
        entity.TaxRate = taxRate;
        entity.TaxAmount = normalized.TaxAmount;
        entity.ShippingRefund = AccountingEngine.Round(shippingRefund);

        db.SalesReturnLines.RemoveRange(entity.Lines);
        entity.Lines.Clear();
        foreach (var l in normalized.Lines)
        {
            entity.Lines.Add(new SalesReturnLine
            {
                SalesInvoiceLineId = l.InvoiceLineId,
                ProductId = l.Product.Id,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                UnitCost = l.UnitCost,
                Condition = l.Condition,
                WarehouseId = l.WarehouseId,
                Description = l.Description,
            });
        }

        db.SalesReturnSettlements.RemoveRange(entity.Settlements);
        entity.Settlements.Clear();
        foreach (var s in effectiveSettlements)
        {
            entity.Settlements.Add(new SalesReturnSettlement
            {
                Method = s.Method,
                Amount = AccountingEngine.Round(s.Amount),
                TreasuryAccountId = s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultTreasuryId)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate?.Date,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
            });
        }

        db.SaveChanges();
        tx.Commit();
    }

    public void Suspend(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.SalesReturns.FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از فروش یافت نشد.");
        if (entity.Status != ReturnStatus.Draft)
            throw new InvalidOperationException("فقط برگشت‌های پیش‌نویس قابل تعلیق هستند.");
        entity.Status = ReturnStatus.Suspended;
        db.SaveChanges();
    }

    public void ResumeToDraft(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.SalesReturns.FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از فروش یافت نشد.");
        if (entity.Status != ReturnStatus.Suspended)
            throw new InvalidOperationException("فقط برگشت‌های معلق قابل بازگردانی به پیش‌نویس هستند.");
        entity.Status = ReturnStatus.Draft;
        db.SaveChanges();
    }

    public void Confirm(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var entity = db.SalesReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از فروش یافت نشد.");

        ConfirmCore(db, entity);
        tx.Commit();
    }

    private static void ConfirmCore(NovinDbContext db, SalesReturn entity)
    {
        if (entity.Status == ReturnStatus.Confirmed)
            throw new InvalidOperationException("این برگشت از فروش قبلاً تأیید شده است.");
        if (entity.Status == ReturnStatus.Cancelled)
            throw new InvalidOperationException("امکان تأیید برگشت از فروش باطل‌شده وجود ندارد.");

        if (db.Documents.Any(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == entity.Id && d.ReversalOfDocumentId == null))
            throw new InvalidOperationException("سند حسابداری این برگشت از فروش قبلاً ثبت شده است.");

        PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, entity.FiscalYearId);

        var invoice = db.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .First(i => i.Id == entity.SalesInvoiceId);

        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("فاکتور فروش مرجع لغو شده است و امکان تأیید برگشت وجود ندارد.");

        // Re-verify returnable quantities strictly inside confirmation transaction (prevents duplicate/over-return).
        var returnedByLine = ReturnHelper.ComputeSalesInvoiceReturnedByLine(db, invoice, excludeReturnId: entity.Id);
        var requestedByInvLine = new Dictionary<int, decimal>();
        foreach (var line in entity.Lines)
        {
            if (!line.SalesInvoiceLineId.HasValue) continue;
            var ilid = line.SalesInvoiceLineId.Value;
            requestedByInvLine[ilid] = (requestedByInvLine.TryGetValue(ilid, out var prev) ? prev : 0m) + line.Quantity;
        }
        foreach (var (ilid, reqQty) in requestedByInvLine)
        {
            var invLine = invoice.Lines.FirstOrDefault(l => l.Id == ilid)
                ?? throw new InvalidOperationException("ردیف فاکتور فروش مرجع یافت نشد.");
            var prevRet = returnedByLine.TryGetValue(ilid, out var pr) ? pr : 0m;
            if (prevRet + reqQty > invLine.Quantity)
                throw new InvalidOperationException($"مقدار برگشتی برای کالای «{invLine.Product?.Name}» از مقدار باقی‌مانده قابل برگشت ({PersianNumberHelper.FormatMoney(invLine.Quantity - prevRet)}) بیشتر است.");
        }

        var total = entity.Total;
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        var settlementInputs = entity.Settlements.Select(s => new ReturnSettlementInput(
            s.Method, s.Amount, s.TreasuryAccountId, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber, s.Description)).ToList();
        ReturnHelper.ValidateSettlements(db, total, settlementInputs, CheckType.Payable, defaultTreasuryId);

        var customer = invoice.Customer;
        var salesReturnAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "4300");
        var arAccount = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == entity.FiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "1210");
        var notesPayableAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "2113");
        var vatPayableAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "2114");
        var freightIncomeAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "4400");
        var cogsAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "5100");
        var wasteExpenseAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "5200");

        var journal = new List<AccountingEngine.JournalLine>();
        var netReturnSales = entity.SubTotalAfterLineDiscounts - entity.Discount;

        if (netReturnSales > 0m)
            journal.Add(new(salesReturnAccount.Id, netReturnSales, 0m, $"برگشت از فروش #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {customer.Name}", CustomerId: customer.Id, PartyId: customer.PartyId));
        if (entity.TaxAmount > 0m)
            journal.Add(new(vatPayableAccount.Id, entity.TaxAmount, 0m, $"اصلاح مالیات بر ارزش افزوده برگشت فروش #{entity.ReturnNumber}"));
        if (entity.ShippingRefund > 0m)
            journal.Add(new(freightIncomeAccount.Id, entity.ShippingRefund, 0m, $"برگشت هزینه حمل - برگشت فروش #{entity.ReturnNumber}"));

        var treasuryMap = db.TreasuryAccounts.ToDictionary(t => t.Id);
        var nextPaymentNumber = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;

        foreach (var s in entity.Settlements)
        {
            var note = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
            if (s.Method == ReturnSettlementMethod.Credit)
            {
                var desc = note ?? $"اعتبار برگشت از فروش #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {customer.Name}";
                journal.Add(new(arAccount.Id, 0m, s.Amount, desc, CustomerId: customer.Id, PartyId: customer.PartyId));
            }
            else if (s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultTreasuryId];
                var methodText = ReturnHelper.SettlementMethodLabel(s.Method);
                var refSuffix = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? "" : $" (پیگیری: {s.ReferenceNumber})";
                var desc = note ?? $"استرداد {methodText} برگشت از فروش #{entity.ReturnNumber} - {customer.Name}{refSuffix}";
                var payment = new Payment
                {
                    PaymentNumber = nextPaymentNumber++,
                    Date = entity.Date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReturnHelper.ToReceiptPaymentType(s.Method),
                    Description = desc,
                    CustomerId = customer.Id,
                    SalesReturnId = entity.Id,
                    FiscalYearId = entity.FiscalYearId,
                };
                db.Payments.Add(payment);
                db.SaveChanges();
                s.PaymentId = payment.Id;
                journal.Add(new(treasury.LedgerAccountId, 0m, s.Amount, desc));
            }
            else if (s.Method == ReturnSettlementMethod.Check)
            {
                var checkNum = s.CheckNumber!.Trim();
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var desc = note ?? $"چک پرداختنی استرداد برگشت فروش #{entity.ReturnNumber} - {customer.Name}";
                var check = new Check
                {
                    Type = CheckType.Payable,
                    Status = CheckStatus.InHand,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    Amount = s.Amount,
                    IssueDate = entity.Date,
                    DueDate = s.CheckDueDate!.Value,
                    CustomerId = customer.Id,
                    Description = desc,
                    FiscalYearId = entity.FiscalYearId,
                };
                db.Checks.Add(check);
                db.SaveChanges();
                s.CheckId = check.Id;
                journal.Add(new(notesPayableAccount.Id, 0m, s.Amount, desc, CustomerId: customer.Id, PartyId: customer.PartyId));
            }
        }

        // Inventory / Scrap & COGS reversal strictly from original invoice UnitCost
        var productIds = entity.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);
        var stockMap = db.InventoryMovements
            .Where(m => productIds.Contains(m.ProductId))
            .ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var healthyCostByInvAccount = new Dictionary<int, decimal>();
        var totalScrapCost = 0m;
        var scrapWh = ReturnHelper.ResolveScrapWarehouse(db, entity.WarehouseId);

        foreach (var line in entity.Lines)
        {
            var product = products[line.ProductId];
            if (!product.TrackInventory) continue;

            var lineCost = AccountingEngine.Round(line.Quantity * line.UnitCost);
            if (line.Condition == ReturnItemCondition.Healthy)
            {
                stockMap.TryGetValue(product.Id, out var currentStock);
                InventoryService.ApplyReceipt(product, line.Quantity, line.UnitCost, currentStock);
                stockMap[product.Id] = currentStock + line.Quantity;

                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id,
                    Type = InventoryMovementType.Receipt,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitCost,
                    Date = entity.Date,
                    Description = $"برگشت از فروش #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - سالم",
                    ReferenceType = ReturnHelper.SalesReturnRefType,
                    ReferenceId = entity.Id,
                });

                if (lineCost > 0m)
                {
                    healthyCostByInvAccount[product.InventoryAccountId] =
                        (healthyCostByInvAccount.TryGetValue(product.InventoryAccountId, out var prev) ? prev : 0m) + lineCost;
                }
            }
            else
            {
                // Defective / Scrap MUST NOT be added to sellable InventoryMovements.
                var targetScrapWhId = line.WarehouseId ?? scrapWh.Id;
                db.ScrapInventoryEntries.Add(new ScrapInventoryEntry
                {
                    WarehouseId = targetScrapWhId,
                    ProductId = product.Id,
                    Condition = line.Condition,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost,
                    Date = entity.Date,
                    Description = $"برگشت از فروش #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {ReturnHelper.ConditionLabel(line.Condition)}",
                    ReferenceType = ReturnHelper.SalesReturnRefType,
                    ReferenceId = entity.Id,
                });
                if (lineCost > 0m)
                    totalScrapCost += lineCost;
            }
        }

        foreach (var (invAccId, cost) in healthyCostByInvAccount)
        {
            journal.Add(new(invAccId, cost, 0m, $"بازگشت موجودی سالم - برگشت از فروش #{entity.ReturnNumber}"));
            journal.Add(new(cogsAccount.Id, 0m, cost, $"کاهش بهای تمام‌شده - برگشت از فروش #{entity.ReturnNumber}"));
        }
        if (totalScrapCost > 0m)
        {
            journal.Add(new(wasteExpenseAccount.Id, totalScrapCost, 0m, $"ضایعات / کالای معیوب برگشتی - برگشت از فروش #{entity.ReturnNumber}"));
            journal.Add(new(cogsAccount.Id, 0m, totalScrapCost, $"انتقال بهای تمام‌شده کالای معیوب/ضایعاتی - برگشت فروش #{entity.ReturnNumber}"));
        }

        if (journal.Count >= 2)
        {
            PostingGuards.EnsurePostingAccountsValid(db, entity.FiscalYearId, journal);
            var docNumber = PostingGuards.NextDocNumber(db, entity.FiscalYearId);
            var doc = new AccountingEngine().CreateDocument(
                docNumber,
                entity.Date,
                $"سند برگشت از فروش #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {customer.Name}",
                entity.FiscalYearId,
                journal,
                isAutomatic: true,
                referenceType: ReturnHelper.SalesReturnRefType,
                referenceId: entity.Id);
            db.Documents.Add(doc);
            db.SaveChanges();
            entity.AccountingDocumentId = doc.Id;
        }

        entity.Status = ReturnStatus.Confirmed;
        entity.ConfirmedAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    public void Cancel(int returnId, string? reason = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var entity = db.SalesReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از فروش یافت نشد.");

        if (entity.Status == ReturnStatus.Cancelled)
            throw new InvalidOperationException("این برگشت از فروش قبلاً باطل شده است.");

        if (entity.Status == ReturnStatus.Confirmed)
        {
            PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);

            var linkedChecks = entity.Settlements.Where(s => s.Check is not null).Select(s => s.Check!).ToList();
            if (linkedChecks.Any(c => c.Status != CheckStatus.InHand && c.Status != CheckStatus.Cancelled))
                throw new InvalidOperationException("چک‌های صادره بابت این برگشت از فروش واگذار یا پاس شده‌اند و امکان ابطال آن وجود ندارد.");

            // Check stock availability before issuing back healthy returned items
            var healthyProductIds = entity.Lines
                .Where(l => l.Condition == ReturnItemCondition.Healthy)
                .Select(l => l.ProductId)
                .Distinct()
                .ToList();
            var products = db.Products.Where(p => healthyProductIds.Contains(p.Id)).ToDictionary(p => p.Id);
            var stockMap = healthyProductIds.Count == 0
                ? new Dictionary<int, decimal>()
                : db.InventoryMovements
                    .Where(m => healthyProductIds.Contains(m.ProductId))
                    .ToList()
                    .GroupBy(m => m.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

            var needByProduct = entity.Lines
                .Where(l => l.Condition == ReturnItemCondition.Healthy && products.TryGetValue(l.ProductId, out var p) && p.TrackInventory)
                .GroupBy(l => l.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            foreach (var (pid, qty) in needByProduct)
            {
                var stock = stockMap.TryGetValue(pid, out var s) ? s : 0m;
                if (stock < qty)
                    throw new InvalidOperationException($"موجودی کافی برای ابطال برگشت کالای «{products[pid].Name}» در انبار وجود ندارد.");
            }

            // Reverse accounting document (never delete historical documents!)
            var origDoc = entity.AccountingDocumentId.HasValue
                ? db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == entity.AccountingDocumentId.Value)
                : db.Documents.Include(d => d.Lines)
                    .FirstOrDefault(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == entity.Id && d.ReversalOfDocumentId == null);

            if (origDoc is not null && !db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id))
            {
                var revNum = PostingGuards.NextDocNumber(db, origDoc.FiscalYearId);
                var reversal = new AccountingEngine().CreateReversal(origDoc, revNum, DateTime.Today);
                origDoc.Status = DocumentStatus.Reversed;
                db.Documents.Add(reversal);
            }

            foreach (var check in linkedChecks)
                check.Status = CheckStatus.Cancelled;

            // Preserve payment history by marking IsCancelled = true (never delete!)
            var linkedPayments = db.Payments.Where(p => p.SalesReturnId == entity.Id && !p.IsCancelled).ToList();
            foreach (var p in linkedPayments)
                p.IsCancelled = true;

            // Reverse healthy inventory receipts with Issue movements
            foreach (var line in entity.Lines.Where(l => l.Condition == ReturnItemCondition.Healthy))
            {
                if (!products.TryGetValue(line.ProductId, out var product) || !product.TrackInventory) continue;
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id,
                    Type = InventoryMovementType.Issue,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitCost,
                    Date = DateTime.Today,
                    Description = $"ابطال برگشت از فروش #{entity.ReturnNumber}",
                    ReferenceType = ReturnHelper.SalesReturnCancelRefType,
                    ReferenceId = entity.Id,
                });
            }

            // Mark scrap entries reversed (preserving audit trail)
            var scrapEntries = db.ScrapInventoryEntries
                .Where(s => s.ReferenceType == ReturnHelper.SalesReturnRefType && s.ReferenceId == entity.Id && !s.IsReversed)
                .ToList();
            foreach (var se in scrapEntries)
            {
                se.IsReversed = true;
                se.ReversedAt = DateTime.UtcNow;
            }
        }

        entity.Status = ReturnStatus.Cancelled;
        entity.CancelledAt = DateTime.UtcNow;
        entity.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        db.SaveChanges();
        tx.Commit();
    }

    private static List<ReturnSettlementInput> NormalizeDefaultSettlements(
        decimal total, IReadOnlyList<ReturnSettlementInput>? settlements)
    {
        if (settlements is not null && settlements.Count > 0)
            return settlements.ToList();
        return total > 0m
            ? new List<ReturnSettlementInput> { new(ReturnSettlementMethod.Credit, total) }
            : new List<ReturnSettlementInput>();
    }

    private static (
        List<(int InvoiceLineId, Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, decimal UnitCost, ReturnItemCondition Condition, int? WarehouseId, string? Description)> Lines,
        decimal EffectiveInvoiceDiscount,
        decimal TaxAmount,
        decimal Total)
        ValidateAndNormalizeSalesLines(
            NovinDbContext db,
            SalesInvoice invoice,
            int headerWarehouseId,
            IReadOnlyList<SalesReturnLineInput> items,
            decimal invoiceDiscountPercent,
            decimal invoiceDiscountAmount,
            decimal taxRate,
            decimal shippingRefund,
            int? excludeReturnId)
    {
        if (items.Count == 0)
            throw new InvalidOperationException("برگشت از فروش باید حداقل یک قلم کالا داشته باشد.");
        if (invoiceDiscountPercent < 0m || invoiceDiscountPercent > 100m)
            throw new InvalidOperationException("درصد تخفیف کل باید بین ۰ تا ۱۰۰ باشد.");
        if (invoiceDiscountAmount < 0m)
            throw new InvalidOperationException("مبلغ تخفیف کل نمی‌تواند منفی باشد.");
        if (taxRate < 0m || taxRate > 100m)
            throw new InvalidOperationException("نرخ مالیات باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (shippingRefund < 0m)
            throw new InvalidOperationException("مبلغ برگشت هزینه حمل نمی‌تواند منفی باشد.");

        var returnedByLine = ReturnHelper.ComputeSalesInvoiceReturnedByLine(db, invoice, excludeReturnId);
        var costsByLine = ReturnHelper.ComputeSalesInvoiceLineUnitCosts(db, invoice);
        var usedByInvLine = new Dictionary<int, decimal>();

        var result = new List<(int, Product, decimal, decimal, decimal, decimal, decimal, ReturnItemCondition, int?, string?)>();
        var subTotalAfterLines = 0m;

        foreach (var item in items)
        {
            if (item.Quantity <= 0m)
                throw new InvalidOperationException("تعداد برگشتی باید بیشتر از صفر باشد.");

            SalesInvoiceLine? srcLine = item.SalesInvoiceLineId.HasValue
                ? invoice.Lines.FirstOrDefault(l => l.Id == item.SalesInvoiceLineId.Value)
                : invoice.Lines.FirstOrDefault(l => l.ProductId == item.ProductId);

            if (srcLine is null)
                throw new InvalidOperationException("کالای انتخاب‌شده در فاکتور فروش مرجع وجود ندارد.");
            if (srcLine.ProductId != item.ProductId)
                throw new InvalidOperationException("عدم تطابق کالا با ردیف فاکتور فروش مرجع.");

            var prevReturned = returnedByLine.TryGetValue(srcLine.Id, out var pr) ? pr : 0m;
            var alreadyUsedHere = usedByInvLine.TryGetValue(srcLine.Id, out var uh) ? uh : 0m;
            var remaining = srcLine.Quantity - prevReturned - alreadyUsedHere;
            if (item.Quantity > remaining)
                throw new InvalidOperationException($"مقدار برگشتی کالای «{srcLine.Product?.Name}» ({PersianNumberHelper.FormatMoney(item.Quantity)}) از مقدار باقی‌مانده قابل برگشت ({PersianNumberHelper.FormatMoney(Math.Max(0m, remaining))}) بیشتر است.");
            usedByInvLine[srcLine.Id] = alreadyUsedHere + item.Quantity;

            var unitPrice = item.UnitPrice >= 0m ? item.UnitPrice : srcLine.UnitPrice;
            var gross = item.Quantity * unitPrice;
            var discAmt = item.DiscountPercent > 0m && item.DiscountAmount == 0m
                ? AccountingEngine.Round(gross * item.DiscountPercent / 100m)
                : AccountingEngine.Round(item.DiscountAmount);
            if (discAmt < 0m || discAmt > gross)
                throw new InvalidOperationException($"تخفیف ردیف کالای «{srcLine.Product?.Name}» نامعتبر است.");

            var unitCost = costsByLine.TryGetValue(srcLine.Id, out var uc) ? uc : 0m;
            int? lineWh = item.Condition == ReturnItemCondition.Healthy
                ? (item.WarehouseId ?? headerWarehouseId)
                : (item.WarehouseId ?? ReturnHelper.ResolveScrapWarehouse(db, headerWarehouseId).Id);

            subTotalAfterLines += gross - discAmt;
            result.Add((srcLine.Id, srcLine.Product!, item.Quantity, unitPrice, item.DiscountPercent, discAmt, unitCost, item.Condition, lineWh, string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim()));
        }

        var prevConfirmed = db.SalesReturns
            .Where(r => r.SalesInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .Select(r => new { r.Discount, r.ShippingRefund })
            .ToList();
        var remInvDiscount = Math.Max(0m, invoice.Discount - prevConfirmed.Sum(x => x.Discount));
        var remShipping = Math.Max(0m, invoice.ShippingCost - prevConfirmed.Sum(x => x.ShippingRefund));

        var effectiveInvDisc = invoiceDiscountPercent > 0m && invoiceDiscountAmount == 0m
            ? AccountingEngine.Round(subTotalAfterLines * invoiceDiscountPercent / 100m)
            : AccountingEngine.Round(invoiceDiscountAmount);
        if (effectiveInvDisc > subTotalAfterLines)
            throw new InvalidOperationException("مبلغ تخفیف کل برگشتی نمی‌تواند بیشتر از جمع خالص اقلام باشد.");
        if (invoice.Discount > 0m && effectiveInvDisc > remInvDiscount)
            throw new InvalidOperationException($"مبلغ تخفیف کل برگشتی نمی‌تواند از تخفیف باقی‌مانده فاکتور مرجع ({PersianNumberHelper.FormatMoney(remInvDiscount)}) بیشتر باشد.");
        if (shippingRefund > remShipping)
            throw new InvalidOperationException($"مبلغ برگشت هزینه حمل نمی‌تواند از هزینه حمل باقی‌مانده فاکتور مرجع ({PersianNumberHelper.FormatMoney(remShipping)}) بیشتر باشد.");

        var net = subTotalAfterLines - effectiveInvDisc;
        var taxAmount = AccountingEngine.Round(net * taxRate / 100m);
        var total = net + taxAmount + AccountingEngine.Round(shippingRefund);
        return (result, effectiveInvDisc, taxAmount, total);
    }
}

public class PurchaseReturnService
{
    private readonly string _dbPath;
    public PurchaseReturnService(string dbPath) => _dbPath = dbPath;

    public List<PurchaseReturnSummaryRow> GetAll(
        int fiscalYearId,
        string? search = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? supplierId = null,
        int? purchaseInvoiceNumber = null,
        ReturnStatus? status = null,
        int? warehouseId = null,
        ReturnSettlementMethod? settlementMethod = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var query = db.PurchaseReturns
            .Include(r => r.Supplier)
            .Include(r => r.PurchaseInvoice)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .Where(r => r.FiscalYearId == fiscalYearId);

        if (fromDate.HasValue) query = query.Where(r => r.Date >= fromDate.Value.Date);
        if (toDate.HasValue) query = query.Where(r => r.Date <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        if (supplierId.HasValue) query = query.Where(r => r.SupplierId == supplierId.Value);
        if (purchaseInvoiceNumber.HasValue) query = query.Where(r => r.PurchaseInvoice.InvoiceNumber == purchaseInvoiceNumber.Value);
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (warehouseId.HasValue) query = query.Where(r => r.WarehouseId == warehouseId.Value);
        if (settlementMethod.HasValue) query = query.Where(r => r.Settlements.Any(s => s.Method == settlementMethod.Value));

        var items = query
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.ReturnNumber)
            .ToList();

        var q = InputValidation.NormalizeDigits(search).Trim();
        if (!string.IsNullOrEmpty(q))
        {
            items = items.Where(r =>
                r.ReturnNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || (r.PurchaseInvoice?.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Supplier?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Reason?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (r.Notes?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        var docIds = items.Where(r => r.AccountingDocumentId.HasValue).Select(r => r.AccountingDocumentId!.Value).Distinct().ToList();
        var docNumbers = docIds.Count == 0
            ? new Dictionary<int, int>()
            : db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        return items.Select(r => new PurchaseReturnSummaryRow
        {
            Return = r,
            SettlementSummary = ReturnHelper.BuildSettlementSummary(r.Settlements.Select(s => s.Method)),
            DocumentNumber = r.AccountingDocumentId.HasValue && docNumbers.TryGetValue(r.AccountingDocumentId.Value, out var dn) ? dn : null,
        }).ToList();
    }

    public PurchaseReturn? GetById(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseReturns
            .Include(r => r.Supplier)
            .Include(r => r.PurchaseInvoice).ThenInclude(i => i.Lines).ThenInclude(l => l.Product)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .Include(r => r.Settlements).ThenInclude(s => s.TreasuryAccount)
            .Include(r => r.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(r => r.Id == returnId);
    }

    public List<PurchaseInvoice> GetConfirmedInvoicesForSupplier(int fiscalYearId, int? supplierId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .Where(i => i.FiscalYearId == fiscalYearId && i.Status == InvoiceStatus.Confirmed);
        if (supplierId.HasValue) q = q.Where(i => i.SupplierId == supplierId.Value);
        return q.OrderByDescending(i => i.Date).ThenByDescending(i => i.InvoiceNumber).ToList();
    }

    public PurchaseInvoiceReturnContext GetInvoiceReturnContext(int purchaseInvoiceId, int? excludeReturnId = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var invoice = db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefault(i => i.Id == purchaseInvoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید مرجع یافت نشد.");

        var returnedByLine = ReturnHelper.ComputePurchaseInvoiceReturnedByLine(db, invoice, excludeReturnId);
        var productIds = invoice.Lines.Select(l => l.ProductId).Distinct().ToList();
        var stockMap = db.InventoryMovements
            .Where(m => productIds.Contains(m.ProductId))
            .ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var invWeights = invoice.Lines.Select(l => l.LineTotal).ToList();
        var invDiscAlloc = ReturnHelper.AllocateProportional(invoice.Discount, invWeights);
        var freightAlloc = ReturnHelper.AllocateProportional(
            invoice.ShippingCost + invoice.OtherCharges,
            invoice.Lines.Select((l, idx) => (l.Product?.TrackInventory ?? true) ? Math.Max(0m, l.LineTotal - invDiscAlloc[idx]) : 0m).ToList());

        decimal bal;
        string balText;
        if (invoice.Supplier.PartyId.HasValue)
        {
            var pb = PartyService.ComputePartyBalance(db, invoice.Supplier.PartyId.Value);
            bal = pb.NetBalance;
            balText = pb.FormattedSummary;
        }
        else
        {
            bal = db.DocumentLines
                .Where(l => l.SupplierId == invoice.SupplierId
                            && l.AccountId == invoice.Supplier.PayableAccountId
                            && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
                .Select(l => new { l.Debit, l.Credit })
                .ToList()
                .Sum(l => l.Debit - l.Credit);
            balText = bal == 0m ? "۰ (تسویه)" : $"{PersianNumberHelper.FormatMoney(Math.Abs(bal))} ({(bal > 0m ? "بدهکار" : "بستانکار")})";
        }

        var prevConfirmed = db.PurchaseReturns
            .Where(r => r.PurchaseInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .Select(r => new { r.Discount, r.ShippingRefund })
            .ToList();

        var lines = invoice.Lines.Select((l, idx) => new PurchaseInvoiceReturnableLine
        {
            PurchaseInvoiceLineId = l.Id,
            ProductId = l.ProductId,
            ProductCode = l.Product?.Code ?? "",
            ProductName = l.Product?.Name ?? "",
            ProductBarcode = l.Product?.Barcode,
            UnitName = l.Product?.UnitName ?? "عدد",
            TrackInventory = l.Product?.TrackInventory ?? true,
            PurchasedQuantity = l.Quantity,
            PreviouslyReturnedQuantity = returnedByLine.TryGetValue(l.Id, out var pq) ? pq : 0m,
            UnitPrice = l.UnitPrice,
            DiscountPercent = l.DiscountPercent,
            DiscountAmount = l.DiscountAmount,
            AllocatedInvoiceDiscount = invDiscAlloc[idx],
            AllocatedFreight = freightAlloc[idx],
            CurrentStock = stockMap.TryGetValue(l.ProductId, out var st) ? st : 0m,
        }).ToList();

        return new PurchaseInvoiceReturnContext
        {
            Invoice = invoice,
            Supplier = invoice.Supplier,
            SupplierBalance = bal,
            SupplierBalanceText = balText,
            OriginalSubTotalAfterLineDiscounts = invoice.SubTotalAfterLineDiscounts,
            RemainingInvoiceDiscount = Math.Max(0m, invoice.Discount - prevConfirmed.Sum(x => x.Discount)),
            RemainingShipping = Math.Max(0m, invoice.ShippingCost - prevConfirmed.Sum(x => x.ShippingRefund)),
            Lines = lines,
        };
    }

    public PurchaseReturn Create(
        int fiscalYearId,
        DateTime date,
        int supplierId,
        int purchaseInvoiceId,
        int warehouseId,
        string reason,
        string? notes,
        IReadOnlyList<PurchaseReturnLineInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shippingRefund,
        IReadOnlyList<ReturnSettlementInput>? settlements = null,
        bool confirmImmediately = true)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        ReturnHelper.EnsureDefaultWarehouses(db);
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);

        var invoice = db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefault(i => i.Id == purchaseInvoiceId)
            ?? throw new InvalidOperationException("فاکتور خرید مرجع یافت نشد.");

        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("امکان ثبت برگشت از خرید برای فاکتور لغوشده وجود ندارد.");
        if (invoice.SupplierId != supplierId)
            throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده با تأمین‌کننده فاکتور خرید مرجع مطابقت ندارد.");
        if (!db.Warehouses.Any(w => w.Id == warehouseId && w.IsActive))
            throw new InvalidOperationException("انبار مبدأ انتخاب‌شده معتبر یا فعال نیست.");

        var normalized = ValidateAndNormalizePurchaseLines(
            db, invoice, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shippingRefund,
            excludeReturnId: null);

        var effectiveSettlements = NormalizeDefaultSettlements(normalized.Total, settlements);
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        ReturnHelper.ValidateSettlements(db, normalized.Total, effectiveSettlements, CheckType.Received, defaultTreasuryId);

        var nextNum = db.PurchaseReturns.Max(r => (int?)r.ReturnNumber) + 1 ?? 1;
        var entity = new PurchaseReturn
        {
            ReturnNumber = nextNum,
            Date = date,
            SupplierId = supplierId,
            PurchaseInvoiceId = purchaseInvoiceId,
            WarehouseId = warehouseId,
            FiscalYearId = fiscalYearId,
            Status = ReturnStatus.Draft,
            Reason = string.IsNullOrWhiteSpace(reason) ? "برگشت از خرید" : reason.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DiscountPercent = invoiceDiscountPercent,
            Discount = normalized.EffectiveInvoiceDiscount,
            TaxRate = taxRate,
            TaxAmount = normalized.TaxAmount,
            ShippingRefund = AccountingEngine.Round(shippingRefund),
            CreatedAt = DateTime.UtcNow,
        };

        foreach (var l in normalized.Lines)
        {
            entity.Lines.Add(new PurchaseReturnLine
            {
                PurchaseInvoiceLineId = l.InvoiceLineId,
                ProductId = l.Product.Id,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                AllocatedInvoiceDiscount = l.AllocInvDisc,
                AllocatedFreight = l.AllocFreight,
                Condition = l.Condition,
                Description = l.Description,
            });
        }
        foreach (var s in effectiveSettlements)
        {
            entity.Settlements.Add(new PurchaseReturnSettlement
            {
                Method = s.Method,
                Amount = AccountingEngine.Round(s.Amount),
                TreasuryAccountId = s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultTreasuryId)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate?.Date,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
            });
        }

        db.PurchaseReturns.Add(entity);
        db.SaveChanges();

        if (confirmImmediately)
        {
            ConfirmCore(db, entity);
        }

        tx.Commit();
        return entity;
    }

    public void UpdateDraft(
        int returnId,
        DateTime date,
        int warehouseId,
        string reason,
        string? notes,
        IReadOnlyList<PurchaseReturnLineInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shippingRefund,
        IReadOnlyList<ReturnSettlementInput>? settlements = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var entity = db.PurchaseReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از خرید یافت نشد.");

        if (entity.Status is ReturnStatus.Confirmed or ReturnStatus.Cancelled)
            throw new InvalidOperationException("برگشت از خرید قطعی یا باطل‌شده قابل ویرایش نیست. در صورت نیاز آن را با سند معکوس ابطال کنید.");

        PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);
        var invoice = db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .First(i => i.Id == entity.PurchaseInvoiceId);

        if (!db.Warehouses.Any(w => w.Id == warehouseId && w.IsActive))
            throw new InvalidOperationException("انبار مبدأ انتخاب‌شده معتبر یا فعال نیست.");

        var normalized = ValidateAndNormalizePurchaseLines(
            db, invoice, items,
            invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shippingRefund,
            excludeReturnId: entity.Id);

        var effectiveSettlements = NormalizeDefaultSettlements(normalized.Total, settlements);
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        ReturnHelper.ValidateSettlements(db, normalized.Total, effectiveSettlements, CheckType.Received, defaultTreasuryId);

        entity.Date = date;
        entity.WarehouseId = warehouseId;
        entity.Reason = string.IsNullOrWhiteSpace(reason) ? "برگشت از خرید" : reason.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        entity.DiscountPercent = invoiceDiscountPercent;
        entity.Discount = normalized.EffectiveInvoiceDiscount;
        entity.TaxRate = taxRate;
        entity.TaxAmount = normalized.TaxAmount;
        entity.ShippingRefund = AccountingEngine.Round(shippingRefund);

        db.PurchaseReturnLines.RemoveRange(entity.Lines);
        entity.Lines.Clear();
        foreach (var l in normalized.Lines)
        {
            entity.Lines.Add(new PurchaseReturnLine
            {
                PurchaseInvoiceLineId = l.InvoiceLineId,
                ProductId = l.Product.Id,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                AllocatedInvoiceDiscount = l.AllocInvDisc,
                AllocatedFreight = l.AllocFreight,
                Condition = l.Condition,
                Description = l.Description,
            });
        }

        db.PurchaseReturnSettlements.RemoveRange(entity.Settlements);
        entity.Settlements.Clear();
        foreach (var s in effectiveSettlements)
        {
            entity.Settlements.Add(new PurchaseReturnSettlement
            {
                Method = s.Method,
                Amount = AccountingEngine.Round(s.Amount),
                TreasuryAccountId = s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer
                    ? (s.TreasuryAccountId ?? defaultTreasuryId)
                    : null,
                CheckNumber = string.IsNullOrWhiteSpace(s.CheckNumber) ? null : s.CheckNumber.Trim(),
                BankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim(),
                CheckDueDate = s.CheckDueDate?.Date,
                ReferenceNumber = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? null : s.ReferenceNumber.Trim(),
                Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim(),
            });
        }

        db.SaveChanges();
        tx.Commit();
    }

    public void Suspend(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.PurchaseReturns.FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از خرید یافت نشد.");
        if (entity.Status != ReturnStatus.Draft)
            throw new InvalidOperationException("فقط برگشت‌های پیش‌نویس قابل تعلیق هستند.");
        entity.Status = ReturnStatus.Suspended;
        db.SaveChanges();
    }

    public void ResumeToDraft(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.PurchaseReturns.FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از خرید یافت نشد.");
        if (entity.Status != ReturnStatus.Suspended)
            throw new InvalidOperationException("فقط برگشت‌های معلق قابل بازگردانی به پیش‌نویس هستند.");
        entity.Status = ReturnStatus.Draft;
        db.SaveChanges();
    }

    public void Confirm(int returnId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var entity = db.PurchaseReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از خرید یافت نشد.");

        ConfirmCore(db, entity);
        tx.Commit();
    }

    private static void ConfirmCore(NovinDbContext db, PurchaseReturn entity)
    {
        if (entity.Status == ReturnStatus.Confirmed)
            throw new InvalidOperationException("این برگشت از خرید قبلاً تأیید شده است.");
        if (entity.Status == ReturnStatus.Cancelled)
            throw new InvalidOperationException("امکان تأیید برگشت از خرید باطل‌شده وجود ندارد.");

        if (db.Documents.Any(d => d.ReferenceType == ReturnHelper.PurchaseReturnRefType && d.ReferenceId == entity.Id && d.ReversalOfDocumentId == null))
            throw new InvalidOperationException("سند حسابداری این برگشت از خرید قبلاً ثبت شده است.");

        PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, entity.FiscalYearId);

        var invoice = db.PurchaseInvoices
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .First(i => i.Id == entity.PurchaseInvoiceId);

        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("فاکتور خرید مرجع لغو شده است و امکان تأیید برگشت وجود ندارد.");

        // Re-verify returnable quantities inside confirmation transaction
        var returnedByLine = ReturnHelper.ComputePurchaseInvoiceReturnedByLine(db, invoice, excludeReturnId: entity.Id);
        var requestedByInvLine = new Dictionary<int, decimal>();
        foreach (var line in entity.Lines)
        {
            if (!line.PurchaseInvoiceLineId.HasValue) continue;
            var ilid = line.PurchaseInvoiceLineId.Value;
            requestedByInvLine[ilid] = (requestedByInvLine.TryGetValue(ilid, out var prev) ? prev : 0m) + line.Quantity;
        }
        foreach (var (ilid, reqQty) in requestedByInvLine)
        {
            var invLine = invoice.Lines.FirstOrDefault(l => l.Id == ilid)
                ?? throw new InvalidOperationException("ردیف فاکتور خرید مرجع یافت نشد.");
            var prevRet = returnedByLine.TryGetValue(ilid, out var pr) ? pr : 0m;
            if (prevRet + reqQty > invLine.Quantity)
                throw new InvalidOperationException($"مقدار برگشتی برای کالای «{invLine.Product?.Name}» از مقدار باقی‌مانده قابل برگشت ({PersianNumberHelper.FormatMoney(invLine.Quantity - prevRet)}) بیشتر است.");
        }

        // Verify warehouse stock availability for tracked goods
        var productIds = entity.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);
        var stockMap = db.InventoryMovements
            .Where(m => productIds.Contains(m.ProductId))
            .ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var needByProduct = entity.Lines
            .Where(l => products[l.ProductId].TrackInventory)
            .GroupBy(l => l.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        foreach (var (pid, qty) in needByProduct)
        {
            var stock = stockMap.TryGetValue(pid, out var st) ? st : 0m;
            if (stock < qty)
                throw new InvalidOperationException($"موجودی کافی برای مرجوع کردن کالای «{products[pid].Name}» در انبار وجود ندارد (موجودی فعلی: {PersianNumberHelper.FormatMoney(stock)}).");
        }

        var total = entity.Total;
        var defaultTreasuryId = db.TreasuryAccounts.Where(t => t.IsActive).Select(t => t.Id).FirstOrDefault();
        var settlementInputs = entity.Settlements.Select(s => new ReturnSettlementInput(
            s.Method, s.Amount, s.TreasuryAccountId, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber, s.Description)).ToList();
        ReturnHelper.ValidateSettlements(db, total, settlementInputs, CheckType.Received, defaultTreasuryId);

        var supplier = invoice.Supplier;
        var apAccount = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == entity.FiscalYearId)
            ?? db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "2111");
        var notesReceivableAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "1211");
        var vatExpenseAccount = db.Accounts.First(a => a.FiscalYearId == entity.FiscalYearId && a.Code == "5400");

        var journal = new List<AccountingEngine.JournalLine>();
        var treasuryMap = db.TreasuryAccounts.ToDictionary(t => t.Id);
        var nextReceiptNumber = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;

        foreach (var s in entity.Settlements)
        {
            var note = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
            if (s.Method == ReturnSettlementMethod.Credit)
            {
                var desc = note ?? $"کاهش بدهی / اعتبار برگشت از خرید #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {supplier.Name}";
                journal.Add(new(apAccount.Id, s.Amount, 0m, desc, SupplierId: supplier.Id, PartyId: supplier.PartyId));
            }
            else if (s.Method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer)
            {
                var treasury = treasuryMap[s.TreasuryAccountId ?? defaultTreasuryId];
                var methodText = ReturnHelper.SettlementMethodLabel(s.Method);
                var refSuffix = string.IsNullOrWhiteSpace(s.ReferenceNumber) ? "" : $" (پیگیری: {s.ReferenceNumber})";
                var desc = note ?? $"دریافت {methodText} برگشت از خرید #{entity.ReturnNumber} - {supplier.Name}{refSuffix}";
                var receipt = new Receipt
                {
                    ReceiptNumber = nextReceiptNumber++,
                    Date = entity.Date,
                    TreasuryAccountId = treasury.Id,
                    Amount = s.Amount,
                    Type = ReturnHelper.ToReceiptPaymentType(s.Method),
                    Description = desc,
                    SupplierId = supplier.Id,
                    PurchaseReturnId = entity.Id,
                    FiscalYearId = entity.FiscalYearId,
                };
                db.Receipts.Add(receipt);
                db.SaveChanges();
                s.ReceiptId = receipt.Id;
                journal.Add(new(treasury.LedgerAccountId, s.Amount, 0m, desc));
            }
            else if (s.Method == ReturnSettlementMethod.Check)
            {
                var checkNum = s.CheckNumber!.Trim();
                var bankName = string.IsNullOrWhiteSpace(s.BankName) ? null : s.BankName.Trim();
                var desc = note ?? $"چک دریافتی بابت برگشت از خرید #{entity.ReturnNumber} - {supplier.Name}";
                var check = new Check
                {
                    Type = CheckType.Received,
                    Status = CheckStatus.InHand,
                    CheckNumber = checkNum,
                    BankName = bankName,
                    Amount = s.Amount,
                    IssueDate = entity.Date,
                    DueDate = s.CheckDueDate!.Value,
                    SupplierId = supplier.Id,
                    Description = desc,
                    FiscalYearId = entity.FiscalYearId,
                };
                db.Checks.Add(check);
                db.SaveChanges();
                s.CheckId = check.Id;
                journal.Add(new(notesReceivableAccount.Id, s.Amount, 0m, desc, SupplierId: supplier.Id, PartyId: supplier.PartyId));
            }
        }

        // Inventory Issue & AverageCost adjustment
        var creditByInventoryAccount = new Dictionary<int, decimal>();
        foreach (var line in entity.Lines)
        {
            var product = products[line.ProductId];
            var netInvVal = line.NetInventoryValue;
            if (netInvVal > 0m)
            {
                creditByInventoryAccount[product.InventoryAccountId] =
                    (creditByInventoryAccount.TryGetValue(product.InventoryAccountId, out var prev) ? prev : 0m) + netInvVal;
            }

            if (product.TrackInventory)
            {
                stockMap.TryGetValue(product.Id, out var currentStock);
                var unitCost = line.Quantity > 0m ? netInvVal / line.Quantity : 0m;
                var newQty = currentStock - line.Quantity;
                var newTotalCost = (currentStock * product.AverageCost) - netInvVal;
                if (newQty > 0m && newTotalCost >= 0m)
                    product.AverageCost = AccountingEngine.Round(newTotalCost / newQty);
                stockMap[product.Id] = newQty;

                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id,
                    Type = InventoryMovementType.Issue,
                    Quantity = line.Quantity,
                    UnitPrice = unitCost,
                    Date = entity.Date,
                    Description = $"برگشت از خرید #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {ReturnHelper.ConditionLabel(line.Condition)}",
                    ReferenceType = ReturnHelper.PurchaseReturnRefType,
                    ReferenceId = entity.Id,
                });
            }
        }

        foreach (var (invAccId, amt) in creditByInventoryAccount)
        {
            journal.Add(new(invAccId, 0m, amt, $"کاهش موجودی کالا - برگشت از خرید #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber})"));
        }
        if (entity.TaxAmount > 0m)
        {
            journal.Add(new(vatExpenseAccount.Id, 0m, entity.TaxAmount, $"اصلاح مالیات بر ارزش افزوده برگشت خرید #{entity.ReturnNumber}"));
        }

        if (journal.Count >= 2)
        {
            PostingGuards.EnsurePostingAccountsValid(db, entity.FiscalYearId, journal);
            var docNumber = PostingGuards.NextDocNumber(db, entity.FiscalYearId);
            var doc = new AccountingEngine().CreateDocument(
                docNumber,
                entity.Date,
                $"سند برگشت از خرید #{entity.ReturnNumber} (فاکتور {invoice.InvoiceNumber}) - {supplier.Name}",
                entity.FiscalYearId,
                journal,
                isAutomatic: true,
                referenceType: ReturnHelper.PurchaseReturnRefType,
                referenceId: entity.Id);
            db.Documents.Add(doc);
            db.SaveChanges();
            entity.AccountingDocumentId = doc.Id;
        }

        entity.Status = ReturnStatus.Confirmed;
        entity.ConfirmedAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    public void Cancel(int returnId, string? reason = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var entity = db.PurchaseReturns
            .Include(r => r.Lines)
            .Include(r => r.Settlements).ThenInclude(s => s.Check)
            .FirstOrDefault(r => r.Id == returnId)
            ?? throw new InvalidOperationException("برگشت از خرید یافت نشد.");

        if (entity.Status == ReturnStatus.Cancelled)
            throw new InvalidOperationException("این برگشت از خرید قبلاً باطل شده است.");

        if (entity.Status == ReturnStatus.Confirmed)
        {
            PostingGuards.EnsureFiscalYearOpen(db, entity.FiscalYearId);

            var linkedChecks = entity.Settlements.Where(s => s.Check is not null).Select(s => s.Check!).ToList();
            if (linkedChecks.Any(c => c.Status != CheckStatus.InHand && c.Status != CheckStatus.Cancelled))
                throw new InvalidOperationException("چک‌های دریافتی بابت این برگشت از خرید واگذار یا وصول شده‌اند و امکان ابطال آن وجود ندارد.");

            var origDoc = entity.AccountingDocumentId.HasValue
                ? db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == entity.AccountingDocumentId.Value)
                : db.Documents.Include(d => d.Lines)
                    .FirstOrDefault(d => d.ReferenceType == ReturnHelper.PurchaseReturnRefType && d.ReferenceId == entity.Id && d.ReversalOfDocumentId == null);

            if (origDoc is not null && !db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id))
            {
                var revNum = PostingGuards.NextDocNumber(db, origDoc.FiscalYearId);
                var reversal = new AccountingEngine().CreateReversal(origDoc, revNum, DateTime.Today);
                origDoc.Status = DocumentStatus.Reversed;
                db.Documents.Add(reversal);
            }

            foreach (var check in linkedChecks)
                check.Status = CheckStatus.Cancelled;

            // Preserve receipt history by marking IsCancelled = true (never delete!)
            var linkedReceipts = db.Receipts.Where(r => r.PurchaseReturnId == entity.Id && !r.IsCancelled).ToList();
            foreach (var r in linkedReceipts)
                r.IsCancelled = true;

            // Restore inventory receipts & weighted average cost
            var productIds = entity.Lines.Select(l => l.ProductId).Distinct().ToList();
            var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);
            var stockMap = db.InventoryMovements
                .Where(m => productIds.Contains(m.ProductId))
                .ToList()
                .GroupBy(m => m.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

            foreach (var line in entity.Lines)
            {
                var product = products[line.ProductId];
                if (!product.TrackInventory) continue;
                stockMap.TryGetValue(product.Id, out var currentStock);
                var unitCost = line.InventoryUnitCost;
                InventoryService.ApplyReceipt(product, line.Quantity, unitCost, currentStock);
                stockMap[product.Id] = currentStock + line.Quantity;

                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id,
                    Type = InventoryMovementType.Receipt,
                    Quantity = line.Quantity,
                    UnitPrice = unitCost,
                    Date = DateTime.Today,
                    Description = $"ابطال برگشت از خرید #{entity.ReturnNumber}",
                    ReferenceType = ReturnHelper.PurchaseReturnCancelRefType,
                    ReferenceId = entity.Id,
                });
            }
        }

        entity.Status = ReturnStatus.Cancelled;
        entity.CancelledAt = DateTime.UtcNow;
        entity.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        db.SaveChanges();
        tx.Commit();
    }

    private static List<ReturnSettlementInput> NormalizeDefaultSettlements(
        decimal total, IReadOnlyList<ReturnSettlementInput>? settlements)
    {
        if (settlements is not null && settlements.Count > 0)
            return settlements.ToList();
        return total > 0m
            ? new List<ReturnSettlementInput> { new(ReturnSettlementMethod.Credit, total) }
            : new List<ReturnSettlementInput>();
    }

    private static (
        List<(int InvoiceLineId, Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, decimal AllocInvDisc, decimal AllocFreight, ReturnItemCondition Condition, string? Description)> Lines,
        decimal EffectiveInvoiceDiscount,
        decimal TaxAmount,
        decimal Total)
        ValidateAndNormalizePurchaseLines(
            NovinDbContext db,
            PurchaseInvoice invoice,
            IReadOnlyList<PurchaseReturnLineInput> items,
            decimal invoiceDiscountPercent,
            decimal invoiceDiscountAmount,
            decimal taxRate,
            decimal shippingRefund,
            int? excludeReturnId)
    {
        if (items.Count == 0)
            throw new InvalidOperationException("برگشت از خرید باید حداقل یک قلم کالا داشته باشد.");
        if (invoiceDiscountPercent < 0m || invoiceDiscountPercent > 100m)
            throw new InvalidOperationException("درصد تخفیف کل باید بین ۰ تا ۱۰۰ باشد.");
        if (invoiceDiscountAmount < 0m)
            throw new InvalidOperationException("مبلغ تخفیف کل نمی‌تواند منفی باشد.");
        if (taxRate < 0m || taxRate > 100m)
            throw new InvalidOperationException("نرخ مالیات باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (shippingRefund < 0m)
            throw new InvalidOperationException("مبلغ برگشت هزینه حمل نمی‌تواند منفی باشد.");

        var returnedByLine = ReturnHelper.ComputePurchaseInvoiceReturnedByLine(db, invoice, excludeReturnId);
        var usedByInvLine = new Dictionary<int, decimal>();

        var temp = new List<(int InvoiceLineId, Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, decimal NetLine, ReturnItemCondition Condition, string? Description)>();
        var subTotalAfterLines = 0m;

        foreach (var item in items)
        {
            if (item.Quantity <= 0m)
                throw new InvalidOperationException("تعداد برگشتی باید بیشتر از صفر باشد.");

            PurchaseInvoiceLine? srcLine = item.PurchaseInvoiceLineId.HasValue
                ? invoice.Lines.FirstOrDefault(l => l.Id == item.PurchaseInvoiceLineId.Value)
                : invoice.Lines.FirstOrDefault(l => l.ProductId == item.ProductId);

            if (srcLine is null)
                throw new InvalidOperationException("کالای انتخاب‌شده در فاکتور خرید مرجع وجود ندارد.");
            if (srcLine.ProductId != item.ProductId)
                throw new InvalidOperationException("عدم تطابق کالا با ردیف فاکتور خرید مرجع.");

            var prevReturned = returnedByLine.TryGetValue(srcLine.Id, out var pr) ? pr : 0m;
            var alreadyUsedHere = usedByInvLine.TryGetValue(srcLine.Id, out var uh) ? uh : 0m;
            var remaining = srcLine.Quantity - prevReturned - alreadyUsedHere;
            if (item.Quantity > remaining)
                throw new InvalidOperationException($"مقدار برگشتی کالای «{srcLine.Product?.Name}» ({PersianNumberHelper.FormatMoney(item.Quantity)}) از مقدار باقی‌مانده قابل برگشت ({PersianNumberHelper.FormatMoney(Math.Max(0m, remaining))}) بیشتر است.");
            usedByInvLine[srcLine.Id] = alreadyUsedHere + item.Quantity;

            var unitPrice = item.UnitPrice >= 0m ? item.UnitPrice : srcLine.UnitPrice;
            var gross = item.Quantity * unitPrice;
            var discAmt = item.DiscountPercent > 0m && item.DiscountAmount == 0m
                ? AccountingEngine.Round(gross * item.DiscountPercent / 100m)
                : AccountingEngine.Round(item.DiscountAmount);
            if (discAmt < 0m || discAmt > gross)
                throw new InvalidOperationException($"تخفیف ردیف کالای «{srcLine.Product?.Name}» نامعتبر است.");

            var netLine = gross - discAmt;
            subTotalAfterLines += netLine;
            temp.Add((srcLine.Id, srcLine.Product!, item.Quantity, unitPrice, item.DiscountPercent, discAmt, netLine, item.Condition, string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim()));
        }

        var prevConfirmed = db.PurchaseReturns
            .Where(r => r.PurchaseInvoiceId == invoice.Id
                        && r.Status == ReturnStatus.Confirmed
                        && (!excludeReturnId.HasValue || r.Id != excludeReturnId.Value))
            .Select(r => new { r.Discount, r.ShippingRefund })
            .ToList();
        var remInvDiscount = Math.Max(0m, invoice.Discount - prevConfirmed.Sum(x => x.Discount));
        var remShipping = Math.Max(0m, invoice.ShippingCost - prevConfirmed.Sum(x => x.ShippingRefund));

        var effectiveInvDisc = invoiceDiscountPercent > 0m && invoiceDiscountAmount == 0m
            ? AccountingEngine.Round(subTotalAfterLines * invoiceDiscountPercent / 100m)
            : AccountingEngine.Round(invoiceDiscountAmount);
        if (effectiveInvDisc > subTotalAfterLines)
            throw new InvalidOperationException("مبلغ تخفیف کل برگشتی نمی‌تواند بیشتر از جمع خالص اقلام باشد.");
        if (invoice.Discount > 0m && effectiveInvDisc > remInvDiscount)
            throw new InvalidOperationException($"مبلغ تخفیف کل برگشتی نمی‌تواند از تخفیف باقی‌مانده فاکتور مرجع ({PersianNumberHelper.FormatMoney(remInvDiscount)}) بیشتر باشد.");
        if (shippingRefund > remShipping)
            throw new InvalidOperationException($"مبلغ برگشت هزینه حمل نمی‌تواند از هزینه حمل باقی‌مانده فاکتور مرجع ({PersianNumberHelper.FormatMoney(remShipping)}) بیشتر باشد.");

        var allocInvDisc = ReturnHelper.AllocateProportional(effectiveInvDisc, temp.Select(t => t.NetLine).ToList());
        var allocFreight = ReturnHelper.AllocateProportional(
            AccountingEngine.Round(shippingRefund),
            temp.Select((t, idx) => t.Product.TrackInventory ? Math.Max(0m, t.NetLine - allocInvDisc[idx]) : 0m).ToList());

        var result = temp.Select((t, idx) => (
            t.InvoiceLineId, t.Product, t.Qty, t.UnitPrice, t.DiscPct, t.DiscAmt,
            allocInvDisc[idx], allocFreight[idx], t.Condition, t.Description)).ToList();

        var net = subTotalAfterLines - effectiveInvDisc;
        var taxAmount = AccountingEngine.Round(net * taxRate / 100m);
        var total = net + taxAmount + AccountingEngine.Round(shippingRefund);
        return (result, effectiveInvDisc, taxAmount, total);
    }
}
