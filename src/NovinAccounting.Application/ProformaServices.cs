using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record PurchaseInvoiceItemInput(
    int ProductId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m);

public sealed record ProformaItemInput(
    int ProductId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    string? Description = null);

public static class ProformaHelper
{
    public static ProformaStatus EffectiveStatus(ProformaStatus storedStatus, DateTime validUntil, DateTime? asOfDate = null)
    {
        var today = (asOfDate ?? DateTime.Today).Date;
        if (storedStatus is ProformaStatus.Draft or ProformaStatus.Registered && validUntil.Date < today)
            return ProformaStatus.Expired;
        return storedStatus;
    }

    public static string StatusLabel(ProformaStatus status) => status switch
    {
        ProformaStatus.Draft => "پیش‌نویس",
        ProformaStatus.Registered => "ثبت‌شده",
        ProformaStatus.Expired => "منقضی‌شده",
        ProformaStatus.Converted => "تبدیل‌شده به فاکتور",
        ProformaStatus.Cancelled => "باطل‌شده",
        _ => "—",
    };

    internal static (
        List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, string? Description)> Lines,
        decimal EffectiveInvDiscount,
        decimal TaxAmount)
        ValidateAndCompute(
            NovinDbContext db,
            DateTime issueDate,
            DateTime validUntil,
            IReadOnlyList<ProformaItemInput> items,
            decimal invoiceDiscountPercent,
            decimal invoiceDiscountAmount,
            decimal taxRate,
            decimal shipping)
    {
        if (validUntil.Date < issueDate.Date)
            throw new InvalidOperationException("تاریخ اعتبار نمی‌تواند قبل از تاریخ صدور باشد.");
        if (items.Count == 0)
            throw new InvalidOperationException("پیش‌فاکتور باید حداقل یک قلم کالا داشته باشد.");
        if (invoiceDiscountPercent < 0m || invoiceDiscountPercent > 100m)
            throw new InvalidOperationException("درصد تخفیف کل پیش‌فاکتور باید بین ۰ تا ۱۰۰ باشد.");
        if (invoiceDiscountAmount < 0m)
            throw new InvalidOperationException("مبلغ تخفیف کل پیش‌فاکتور نمی‌تواند منفی باشد.");
        if (taxRate < 0m || taxRate > 100m)
            throw new InvalidOperationException("نرخ مالیات باید بین ۰ تا ۱۰۰ درصد باشد.");
        if (shipping < 0m)
            throw new InvalidOperationException("هزینه حمل نمی‌تواند منفی باشد.");

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => productIds.Contains(p.Id)).ToDictionary(p => p.Id);

        var normalized = new List<(Product Product, decimal Qty, decimal UnitPrice, decimal DiscPct, decimal DiscAmt, string? Description)>(items.Count);
        var subTotalAfterLines = 0m;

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

            var gross = item.Quantity * item.UnitPrice;
            var discAmt = item.DiscountPercent > 0m && item.DiscountAmount == 0m
                ? AccountingEngine.Round(gross * item.DiscountPercent / 100m)
                : AccountingEngine.Round(item.DiscountAmount);
            if (discAmt > gross)
                throw new InvalidOperationException($"تخفیف ردیف کالای «{product.Name}» نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");

            subTotalAfterLines += gross - discAmt;
            var desc = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
            normalized.Add((product, item.Quantity, item.UnitPrice, item.DiscountPercent, discAmt, desc));
        }

        var effectiveInvDiscount = invoiceDiscountPercent > 0m && invoiceDiscountAmount == 0m
            ? AccountingEngine.Round(subTotalAfterLines * invoiceDiscountPercent / 100m)
            : AccountingEngine.Round(invoiceDiscountAmount);
        if (effectiveInvDiscount > subTotalAfterLines)
            throw new InvalidOperationException("مبلغ تخفیف کل پیش‌فاکتور نمی‌تواند بیشتر از جمع خالص اقلام باشد.");

        var net = subTotalAfterLines - effectiveInvDiscount;
        var taxAmount = AccountingEngine.Round(net * taxRate / 100m);
        return (normalized, effectiveInvDiscount, taxAmount);
    }
}

public class SalesProformaService
{
    private readonly string _dbPath;
    public SalesProformaService(string dbPath) => _dbPath = dbPath;

    public List<SalesProforma> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesProformas
            .Include(p => p.Customer)
            .Include(p => p.Lines)
            .Include(p => p.ConvertedSalesInvoice)
            .Where(p => p.FiscalYearId == fiscalYearId)
            .OrderByDescending(p => p.IssueDate)
            .ThenByDescending(p => p.ProformaNumber)
            .ToList();
    }

    public SalesProforma? GetById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesProformas
            .Include(p => p.Customer)
            .Include(p => p.Lines)
            .Include(p => p.ConvertedSalesInvoice)
            .FirstOrDefault(p => p.Id == id);
    }

    public SalesProforma Create(
        int fiscalYearId,
        DateTime issueDate,
        DateTime validUntil,
        int customerId,
        IReadOnlyList<ProformaItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        string? notes,
        ProformaStatus status = ProformaStatus.Registered)
    {
        if (status is not (ProformaStatus.Draft or ProformaStatus.Registered))
            throw new InvalidOperationException("وضعیت اولیه پیش‌فاکتور فقط می‌تواند پیش‌نویس یا ثبت‌شده باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        if (!db.FiscalYears.Any(f => f.Id == fiscalYearId))
            throw new InvalidOperationException("سال مالی یافت نشد.");
        var customer = db.Customers.FirstOrDefault(c => c.Id == customerId)
            ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
        var customerParty = customer.PartyId.HasValue ? db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value) : null;
        if (!customer.IsActive || (customerParty is not null && !customerParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / مشتری «{customer.Name}» غیرفعال است و امکان ثبت پیش‌فاکتور جدید وجود ندارد.");

        var (normalized, effectiveInvDiscount, taxAmount) = ProformaHelper.ValidateAndCompute(
            db, issueDate, validUntil, items, invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping);

        var nextNumber = db.SalesProformas.Max(p => (int?)p.ProformaNumber) + 1 ?? 1;
        var proforma = new SalesProforma
        {
            ProformaNumber = nextNumber,
            IssueDate = issueDate.Date,
            ValidUntil = validUntil.Date,
            CustomerId = customerId,
            FiscalYearId = fiscalYearId,
            Status = status,
            DiscountPercent = invoiceDiscountPercent,
            Discount = effectiveInvDiscount,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            ShippingCost = AccountingEngine.Round(shipping),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var l in normalized)
        {
            proforma.Lines.Add(new SalesProformaLine
            {
                ProductId = l.Product.Id,
                ProductCodeSnapshot = l.Product.Code,
                ProductNameSnapshot = l.Product.Name,
                UnitNameSnapshot = l.Product.UnitName,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                Description = l.Description,
            });
        }

        // Strict accounting rule: NO AccountingDocument, NO InventoryMovement, NO Receipt, NO customer balance impact.
        db.SalesProformas.Add(proforma);
        db.SaveChanges();
        tx.Commit();
        return proforma;
    }

    public SalesProforma Update(
        int proformaId,
        DateTime issueDate,
        DateTime validUntil,
        int customerId,
        IReadOnlyList<ProformaItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        string? notes,
        ProformaStatus status)
    {
        if (status is not (ProformaStatus.Draft or ProformaStatus.Registered))
            throw new InvalidOperationException("وضعیت پیش‌فاکتور فقط می‌تواند پیش‌نویس یا ثبت‌شده باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.SalesProformas.Include(p => p.Lines).FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور فروش یافت نشد.");

        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedSalesInvoiceId.HasValue)
            throw new InvalidOperationException("پیش‌فاکتور تبدیل‌شده به فاکتور قابل ویرایش نیست.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("پیش‌فاکتور باطل‌شده قابل ویرایش نیست.");
        var customer = db.Customers.FirstOrDefault(c => c.Id == customerId)
            ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
        var customerParty = customer.PartyId.HasValue ? db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value) : null;
        if (!customer.IsActive || (customerParty is not null && !customerParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / مشتری «{customer.Name}» غیرفعال است و امکان ثبت پیش‌فاکتور جدید وجود ندارد.");

        var (normalized, effectiveInvDiscount, taxAmount) = ProformaHelper.ValidateAndCompute(
            db, issueDate, validUntil, items, invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping);

        proforma.IssueDate = issueDate.Date;
        proforma.ValidUntil = validUntil.Date;
        proforma.CustomerId = customerId;
        proforma.Status = status;
        proforma.DiscountPercent = invoiceDiscountPercent;
        proforma.Discount = effectiveInvDiscount;
        proforma.TaxRate = taxRate;
        proforma.TaxAmount = taxAmount;
        proforma.ShippingCost = AccountingEngine.Round(shipping);
        proforma.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        db.SalesProformaLines.RemoveRange(proforma.Lines);
        proforma.Lines.Clear();
        foreach (var l in normalized)
        {
            proforma.Lines.Add(new SalesProformaLine
            {
                ProductId = l.Product.Id,
                ProductCodeSnapshot = l.Product.Code,
                ProductNameSnapshot = l.Product.Name,
                UnitNameSnapshot = l.Product.UnitName,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                Description = l.Description,
            });
        }

        db.SaveChanges();
        tx.Commit();
        return proforma;
    }

    public void Cancel(int proformaId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.SalesProformas.FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور فروش یافت نشد.");
        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedSalesInvoiceId.HasValue)
            throw new InvalidOperationException("پیش‌فاکتور تبدیل‌شده به فاکتور قابل ابطال نیست.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("این پیش‌فاکتور قبلاً باطل شده است.");
        proforma.Status = ProformaStatus.Cancelled;
        db.SaveChanges();
        tx.Commit();
    }

    public SalesInvoice ConvertToSalesInvoice(
        int proformaId,
        DateTime invoiceDate,
        int defaultCashAccountId,
        IReadOnlyList<SalesSettlementInput>? settlements = null,
        InvoiceType fallbackType = InvoiceType.Credit)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.SalesProformas.Include(p => p.Lines).FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور فروش یافت نشد.");

        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedSalesInvoiceId.HasValue)
            throw new InvalidOperationException("این پیش‌فاکتور قبلاً به فاکتور فروش تبدیل شده است.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("پیش‌فاکتور باطل‌شده قابل تبدیل به فاکتور نیست.");
        if (proforma.Status == ProformaStatus.Draft)
            throw new InvalidOperationException("پیش‌فاکتور پیش‌نویس ابتدا باید به وضعیت «ثبت‌شده» تغییر یابد.");
        if (ProformaHelper.EffectiveStatus(proforma.Status, proforma.ValidUntil, invoiceDate) == ProformaStatus.Expired)
        {
            proforma.Status = ProformaStatus.Expired;
            db.SaveChanges();
            tx.Commit();
            throw new InvalidOperationException("تاریخ اعتبار این پیش‌فاکتور منقضی شده است. ابتدا تاریخ اعتبار را تمدید کنید.");
        }

        var items = proforma.Lines.Select(l => new SalesInvoiceItemInput(
            l.ProductId, l.Quantity, l.UnitPrice, l.DiscountPercent, l.DiscountAmount)).ToList();

        var invoice = SalesService.CreateAdvancedCore(
            db,
            proforma.FiscalYearId,
            invoiceDate,
            proforma.CustomerId,
            defaultCashAccountId,
            items,
            proforma.DiscountPercent,
            proforma.Discount,
            proforma.TaxRate,
            proforma.ShippingCost,
            settlements,
            fallbackType);

        proforma.Status = ProformaStatus.Converted;
        proforma.ConvertedSalesInvoiceId = invoice.Id;
        proforma.ConvertedAt = DateTime.Now;
        db.SaveChanges();
        tx.Commit();
        return invoice;
    }
}

public class PurchaseProformaService
{
    private readonly string _dbPath;
    public PurchaseProformaService(string dbPath) => _dbPath = dbPath;

    public List<PurchaseProforma> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseProformas
            .Include(p => p.Supplier)
            .Include(p => p.Lines)
            .Include(p => p.ConvertedPurchaseInvoice)
            .Where(p => p.FiscalYearId == fiscalYearId)
            .OrderByDescending(p => p.IssueDate)
            .ThenByDescending(p => p.ProformaNumber)
            .ToList();
    }

    public PurchaseProforma? GetById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseProformas
            .Include(p => p.Supplier)
            .Include(p => p.Lines)
            .Include(p => p.ConvertedPurchaseInvoice)
            .FirstOrDefault(p => p.Id == id);
    }

    public PurchaseProforma Create(
        int fiscalYearId,
        DateTime issueDate,
        DateTime validUntil,
        int supplierId,
        IReadOnlyList<ProformaItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        string? notes,
        ProformaStatus status = ProformaStatus.Registered)
    {
        if (status is not (ProformaStatus.Draft or ProformaStatus.Registered))
            throw new InvalidOperationException("وضعیت اولیه پیش‌فاکتور فقط می‌تواند پیش‌نویس یا ثبت‌شده باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        if (!db.FiscalYears.Any(f => f.Id == fiscalYearId))
            throw new InvalidOperationException("سال مالی یافت نشد.");
        var supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId)
            ?? throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده یافت نشد.");
        var supplierParty = supplier.PartyId.HasValue ? db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value) : null;
        if (!supplier.IsActive || (supplierParty is not null && !supplierParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / تأمین‌کننده «{supplier.Name}» غیرفعال است و امکان ثبت پیش‌فاکتور جدید وجود ندارد.");

        var (normalized, effectiveInvDiscount, taxAmount) = ProformaHelper.ValidateAndCompute(
            db, issueDate, validUntil, items, invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping);

        var nextNumber = db.PurchaseProformas.Max(p => (int?)p.ProformaNumber) + 1 ?? 1;
        var proforma = new PurchaseProforma
        {
            ProformaNumber = nextNumber,
            IssueDate = issueDate.Date,
            ValidUntil = validUntil.Date,
            SupplierId = supplierId,
            FiscalYearId = fiscalYearId,
            Status = status,
            DiscountPercent = invoiceDiscountPercent,
            Discount = effectiveInvDiscount,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            ShippingCost = AccountingEngine.Round(shipping),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var l in normalized)
        {
            proforma.Lines.Add(new PurchaseProformaLine
            {
                ProductId = l.Product.Id,
                ProductCodeSnapshot = l.Product.Code,
                ProductNameSnapshot = l.Product.Name,
                UnitNameSnapshot = l.Product.UnitName,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                Description = l.Description,
            });
        }

        // Strict accounting rule: NO AccountingDocument, NO InventoryMovement, NO Payment, NO supplier balance impact.
        db.PurchaseProformas.Add(proforma);
        db.SaveChanges();
        tx.Commit();
        return proforma;
    }

    public PurchaseProforma Update(
        int proformaId,
        DateTime issueDate,
        DateTime validUntil,
        int supplierId,
        IReadOnlyList<ProformaItemInput> items,
        decimal invoiceDiscountPercent,
        decimal invoiceDiscountAmount,
        decimal taxRate,
        decimal shipping,
        string? notes,
        ProformaStatus status)
    {
        if (status is not (ProformaStatus.Draft or ProformaStatus.Registered))
            throw new InvalidOperationException("وضعیت پیش‌فاکتور فقط می‌تواند پیش‌نویس یا ثبت‌شده باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.PurchaseProformas.Include(p => p.Lines).FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور خرید یافت نشد.");

        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedPurchaseInvoiceId.HasValue)
            throw new InvalidOperationException("پیش‌فاکتور تبدیل‌شده به فاکتور قابل ویرایش نیست.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("پیش‌فاکتور باطل‌شده قابل ویرایش نیست.");
        var supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId)
            ?? throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده یافت نشد.");
        var supplierParty = supplier.PartyId.HasValue ? db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value) : null;
        if (!supplier.IsActive || (supplierParty is not null && !supplierParty.IsActive))
            throw new InvalidOperationException($"طرف حساب / تأمین‌کننده «{supplier.Name}» غیرفعال است و امکان ثبت پیش‌فاکتور جدید وجود ندارد.");

        var (normalized, effectiveInvDiscount, taxAmount) = ProformaHelper.ValidateAndCompute(
            db, issueDate, validUntil, items, invoiceDiscountPercent, invoiceDiscountAmount, taxRate, shipping);

        proforma.IssueDate = issueDate.Date;
        proforma.ValidUntil = validUntil.Date;
        proforma.SupplierId = supplierId;
        proforma.Status = status;
        proforma.DiscountPercent = invoiceDiscountPercent;
        proforma.Discount = effectiveInvDiscount;
        proforma.TaxRate = taxRate;
        proforma.TaxAmount = taxAmount;
        proforma.ShippingCost = AccountingEngine.Round(shipping);
        proforma.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        db.PurchaseProformaLines.RemoveRange(proforma.Lines);
        proforma.Lines.Clear();
        foreach (var l in normalized)
        {
            proforma.Lines.Add(new PurchaseProformaLine
            {
                ProductId = l.Product.Id,
                ProductCodeSnapshot = l.Product.Code,
                ProductNameSnapshot = l.Product.Name,
                UnitNameSnapshot = l.Product.UnitName,
                Quantity = l.Qty,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscPct,
                DiscountAmount = l.DiscAmt,
                Description = l.Description,
            });
        }

        db.SaveChanges();
        tx.Commit();
        return proforma;
    }

    public void Cancel(int proformaId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.PurchaseProformas.FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور خرید یافت نشد.");
        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedPurchaseInvoiceId.HasValue)
            throw new InvalidOperationException("پیش‌فاکتور تبدیل‌شده به فاکتور قابل ابطال نیست.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("این پیش‌فاکتور قبلاً باطل شده است.");
        proforma.Status = ProformaStatus.Cancelled;
        db.SaveChanges();
        tx.Commit();
    }

    public PurchaseInvoice ConvertToPurchaseInvoice(
        int proformaId,
        DateTime invoiceDate,
        InvoiceType type,
        int cashAccountId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var proforma = db.PurchaseProformas.Include(p => p.Lines).FirstOrDefault(p => p.Id == proformaId)
            ?? throw new InvalidOperationException("پیش‌فاکتور خرید یافت نشد.");

        if (proforma.Status == ProformaStatus.Converted || proforma.ConvertedPurchaseInvoiceId.HasValue)
            throw new InvalidOperationException("این پیش‌فاکتور قبلاً به فاکتور خرید تبدیل شده است.");
        if (proforma.Status == ProformaStatus.Cancelled)
            throw new InvalidOperationException("پیش‌فاکتور باطل‌شده قابل تبدیل به فاکتور نیست.");
        if (proforma.Status == ProformaStatus.Draft)
            throw new InvalidOperationException("پیش‌فاکتور پیش‌نویس ابتدا باید به وضعیت «ثبت‌شده» تغییر یابد.");
        if (ProformaHelper.EffectiveStatus(proforma.Status, proforma.ValidUntil, invoiceDate) == ProformaStatus.Expired)
        {
            proforma.Status = ProformaStatus.Expired;
            db.SaveChanges();
            tx.Commit();
            throw new InvalidOperationException("تاریخ اعتبار این پیش‌فاکتور منقضی شده است. ابتدا تاریخ اعتبار را تمدید کنید.");
        }

        var items = proforma.Lines.Select(l => new PurchaseInvoiceItemInput(
            l.ProductId, l.Quantity, l.UnitPrice, l.DiscountPercent, l.DiscountAmount)).ToList();

        var invoice = PurchaseService.CreateAdvancedCore(
            db,
            proforma.FiscalYearId,
            invoiceDate,
            proforma.SupplierId,
            type,
            cashAccountId,
            items,
            proforma.DiscountPercent,
            proforma.Discount,
            proforma.TaxRate,
            proforma.ShippingCost);

        proforma.Status = ProformaStatus.Converted;
        proforma.ConvertedPurchaseInvoiceId = invoice.Id;
        proforma.ConvertedAt = DateTime.Now;
        db.SaveChanges();
        tx.Commit();
        return invoice;
    }
}
