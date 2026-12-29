using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record SaleTypeUpdateInput(int Id, string Name, bool IsActive);

public sealed record ProductDiscountBadge(
    int RuleId,
    string Code,
    string Title,
    DiscountRuleKind Kind,
    string Summary,
    DateTime StartDate,
    DateTime EndDate,
    bool IsCurrentlyValid);

public sealed class ProductPriceRow
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Barcode { get; init; }
    public int? CategoryId { get; init; }
    public string CategoryName { get; init; } = "—";
    public string UnitName { get; init; } = "عدد";
    /// <summary>Read-only: strictly derived from the latest confirmed PurchaseInvoiceLine.</summary>
    public decimal LastInvoicePurchasePrice { get; init; }
    public bool HasPurchaseHistory { get; init; }
    public decimal BaseSalesPrice { get; init; }
    /// <summary>Length 10 array indexed by SlotNumber - 1 (null if not overridden).</summary>
    public decimal?[] SaleTypePrices { get; init; } = new decimal?[10];
    public List<ProductDiscountBadge> Discounts { get; init; } = new();

    public bool HasAnyDiscount => Discounts.Count > 0;
    public bool HasActiveDiscount => Discounts.Any(d => d.IsCurrentlyValid);
    public string DiscountBadgeText => Discounts.Count == 0
        ? "—"
        : Discounts.Count == 1
            ? $"{Discounts[0].Title} ({Discounts[0].Summary})"
            : $"{Discounts[0].Title} +{PersianNumberHelper.ToPersianDigits((Discounts.Count - 1).ToString())}";
}

public sealed record BulkPriceChangeRequest(
    IReadOnlyList<int> ProductIds,
    bool ApplyToBasePrice,
    IReadOnlyList<int> TargetSaleTypeIds,
    PriceChangeMethod Method,
    PriceChangeBasis Basis,
    decimal Value);

public sealed record DiscountTierInput(
    decimal MinThreshold,
    DiscountValueType ValueType,
    decimal Value);

public sealed record DiscountRuleInput(
    int? Id,
    string Code,
    string Title,
    DiscountRuleKind Kind,
    DiscountValueType ValueType,
    decimal Value,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    int Priority,
    decimal MinQuantity,
    decimal MinLineAmount,
    decimal MinInvoiceAmount,
    DiscountTierBasis TierBasis,
    bool ApplyToBasePrice,
    bool ApplyToAllSaleTypes,
    IReadOnlyList<int> SaleTypeIds,
    bool ApplyToAllCustomers,
    IReadOnlyList<int> CustomerIds,
    IReadOnlyList<DiscountTierInput> Tiers,
    string? Notes);

public sealed record ResolvedDiscount(
    int RuleId,
    string Code,
    string Title,
    DiscountRuleKind Kind,
    decimal DiscountPercent,
    decimal DiscountAmount,
    string BadgeText);

public class PriceListService
{
    public const int SaleTypeSlotCount = 10;
    private readonly string _dbPath;

    public PriceListService(string dbPath) => _dbPath = dbPath;

    public static void EnsureDefaultSaleTypes(NovinDbContext db)
    {
        var existingSlots = db.SaleTypes.Select(t => t.SlotNumber).ToHashSet();
        var changed = false;
        for (var slot = 1; slot <= SaleTypeSlotCount; slot++)
        {
            if (existingSlots.Contains(slot)) continue;
            db.SaleTypes.Add(new SaleType
            {
                SlotNumber = slot,
                Name = $"نوع فروش {PersianNumberHelper.ToPersianDigits(slot.ToString())}",
                IsActive = true,
            });
            changed = true;
        }
        if (changed) db.SaveChanges();
    }

    public List<SaleType> GetSaleTypes()
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultSaleTypes(db);
        return db.SaleTypes.OrderBy(t => t.SlotNumber).ToList();
    }

    public void UpdateSaleTypes(IReadOnlyList<SaleTypeUpdateInput> updates)
    {
        if (updates.Count == 0) return;
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultSaleTypes(db);

        var normalizedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var map = db.SaleTypes.ToDictionary(t => t.Id);
        foreach (var u in updates)
        {
            if (!map.TryGetValue(u.Id, out var entity))
                throw new InvalidOperationException("نوع فروش انتخاب‌شده یافت نشد.");
            var name = u.Name?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException($"نام نوع فروش شماره {entity.SlotNumber} نمی‌تواند خالی باشد.");
            if (!normalizedNames.Add(name))
                throw new InvalidOperationException($"نام «{name}» برای بیش از یک نوع فروش تکرار شده است.");
            entity.Name = name;
            entity.IsActive = u.IsActive;
        }
        db.SaveChanges();
    }

    public List<ProductPriceRow> GetProductPriceRows(DateTime? asOfDate = null)
    {
        var today = (asOfDate ?? DateTime.Today).Date;
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultSaleTypes(db);

        var saleTypes = db.SaleTypes.OrderBy(t => t.SlotNumber).ToList();
        var slotById = saleTypes.ToDictionary(t => t.Id, t => t.SlotNumber);

        var products = db.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Code)
            .ToList();

        // Read-only last purchase price strictly from confirmed PurchaseInvoice history
        var lastPurchaseMap = db.PurchaseInvoiceLines
            .Include(l => l.PurchaseInvoice)
            .Where(l => l.PurchaseInvoice.Status == InvoiceStatus.Confirmed)
            .OrderByDescending(l => l.PurchaseInvoice.Date)
            .ThenByDescending(l => l.PurchaseInvoice.InvoiceNumber)
            .ThenByDescending(l => l.Id)
            .AsEnumerable()
            .GroupBy(l => l.ProductId)
            .ToDictionary(g => g.Key, g => g.First().UnitPrice);

        var priceMap = db.ProductSalePrices
            .AsEnumerable()
            .GroupBy(sp => sp.ProductId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var ruleLinks = db.DiscountRuleProducts
            .Include(rp => rp.DiscountRule)
            .ThenInclude(r => r.Tiers)
            .AsEnumerable()
            .GroupBy(rp => rp.ProductId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = new List<ProductPriceRow>(products.Count);
        foreach (var p in products)
        {
            var prices = new decimal?[SaleTypeSlotCount];
            if (priceMap.TryGetValue(p.Id, out var spList))
            {
                foreach (var sp in spList)
                {
                    if (slotById.TryGetValue(sp.SaleTypeId, out var slot) && slot >= 1 && slot <= SaleTypeSlotCount)
                        prices[slot - 1] = sp.Price;
                }
            }

            var badges = new List<ProductDiscountBadge>();
            if (ruleLinks.TryGetValue(p.Id, out var links))
            {
                foreach (var link in links.OrderByDescending(l => l.DiscountRule.IsActive).ThenByDescending(l => l.DiscountRule.Priority))
                {
                    var r = link.DiscountRule;
                    var effStart = (link.StartDateOverride ?? r.StartDate).Date;
                    var effEnd = (link.EndDateOverride ?? r.EndDate).Date;
                    var isValid = r.IsActive && effStart <= today && today <= effEnd;
                    badges.Add(new ProductDiscountBadge(
                        r.Id, r.Code, r.Title, r.Kind,
                        DiscountService.FormatRuleSummary(r),
                        effStart, effEnd, isValid));
                }
            }

            var hasPurchase = lastPurchaseMap.TryGetValue(p.Id, out var lastPrice);
            rows.Add(new ProductPriceRow
            {
                ProductId = p.Id,
                Code = p.Code,
                Name = p.Name,
                Barcode = p.Barcode,
                CategoryId = p.CategoryId,
                CategoryName = p.Category?.Name ?? "—",
                UnitName = p.UnitName,
                LastInvoicePurchasePrice = hasPurchase ? lastPrice : 0m,
                HasPurchaseHistory = hasPurchase,
                BaseSalesPrice = p.SalesPrice,
                SaleTypePrices = prices,
                Discounts = badges,
            });
        }
        return rows;
    }

    public void SetProductPrice(int productId, int? saleTypeId, decimal? price)
    {
        if (price.HasValue && price.Value < 0m)
            throw new InvalidOperationException("قیمت فروش نمی‌تواند منفی باشد.");

        using var db = new NovinDbContext(_dbPath);
        if (!saleTypeId.HasValue)
        {
            if (!price.HasValue)
                throw new InvalidOperationException("قیمت اصلی فروش نمی‌تواند خالی باشد.");
            var product = db.Products.FirstOrDefault(p => p.Id == productId)
                ?? throw new InvalidOperationException("کالای موردنظر یافت نشد.");
            product.SalesPrice = AccountingEngine.Round(price.Value);
            db.SaveChanges();
            return;
        }

        if (!db.SaleTypes.Any(t => t.Id == saleTypeId.Value))
            throw new InvalidOperationException("نوع فروش معتبر نیست.");
        if (!db.Products.Any(p => p.Id == productId))
            throw new InvalidOperationException("کالای موردنظر یافت نشد.");

        var existing = db.ProductSalePrices.FirstOrDefault(sp => sp.ProductId == productId && sp.SaleTypeId == saleTypeId.Value);
        if (!price.HasValue)
        {
            if (existing is not null)
            {
                db.ProductSalePrices.Remove(existing);
                db.SaveChanges();
            }
            return;
        }

        var rounded = AccountingEngine.Round(price.Value);
        if (existing is null)
        {
            db.ProductSalePrices.Add(new ProductSalePrice
            {
                ProductId = productId,
                SaleTypeId = saleTypeId.Value,
                Price = rounded,
            });
        }
        else
        {
            existing.Price = rounded;
        }
        db.SaveChanges();
    }

    public int ApplyBulkPriceChange(BulkPriceChangeRequest req)
    {
        if (req.ProductIds.Count == 0)
            throw new InvalidOperationException("حداقل یک کالا برای تغییر گروهی قیمت انتخاب کنید.");
        if (!req.ApplyToBasePrice && req.TargetSaleTypeIds.Count == 0)
            throw new InvalidOperationException("حداقل یک نوع فروش (یا قیمت اصلی) را برای اعمال تغییر انتخاب کنید.");
        if (req.Value < 0m)
            throw new InvalidOperationException("مقدار تغییر قیمت نمی‌تواند منفی باشد.");
        if (req.Method == PriceChangeMethod.DecreasePercent && req.Value > 100m)
            throw new InvalidOperationException("درصد کاهش قیمت نمی‌تواند بیشتر از ۱۰۰ درصد باشد.");
        if (req.Method is PriceChangeMethod.IncreasePercent or PriceChangeMethod.IncreaseAmount or PriceChangeMethod.DecreasePercent or PriceChangeMethod.DecreaseAmount
            && req.Value == 0m)
            throw new InvalidOperationException("مقدار افزایش یا کاهش قیمت باید بیشتر از صفر باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var distinctIds = req.ProductIds.Distinct().ToList();
        var products = db.Products.Where(p => distinctIds.Contains(p.Id)).ToList();
        if (products.Count == 0)
            throw new InvalidOperationException("کالای معتبری یافت نشد.");

        var targetStIds = req.TargetSaleTypeIds.Distinct().ToList();
        if (targetStIds.Count > 0)
        {
            var validStIds = db.SaleTypes.Where(t => targetStIds.Contains(t.Id)).Select(t => t.Id).ToHashSet();
            if (validStIds.Count != targetStIds.Count)
                throw new InvalidOperationException("یکی از انواع فروش انتخاب‌شده معتبر نیست.");
        }

        var existingPrices = db.ProductSalePrices
            .Where(sp => distinctIds.Contains(sp.ProductId) && targetStIds.Contains(sp.SaleTypeId))
            .ToList()
            .ToDictionary(sp => (sp.ProductId, sp.SaleTypeId));

        var updatedCells = 0;

        foreach (var prod in products)
        {
            var originalBase = prod.SalesPrice;

            if (req.ApplyToBasePrice)
            {
                var nextBase = ComputeNewPrice(originalBase, req.Method, req.Value);
                prod.SalesPrice = nextBase;
                updatedCells++;
            }

            foreach (var stId in targetStIds)
            {
                existingPrices.TryGetValue((prod.Id, stId), out var existing);
                var currentVal = existing?.Price ?? originalBase;
                var sourcePrice = req.Basis == PriceChangeBasis.BaseSalesPrice ? originalBase : currentVal;
                var nextPrice = ComputeNewPrice(sourcePrice, req.Method, req.Value);

                if (existing is null)
                {
                    var sp = new ProductSalePrice
                    {
                        ProductId = prod.Id,
                        SaleTypeId = stId,
                        Price = nextPrice,
                    };
                    db.ProductSalePrices.Add(sp);
                    existingPrices[(prod.Id, stId)] = sp;
                }
                else
                {
                    existing.Price = nextPrice;
                }
                updatedCells++;
            }
        }

        db.SaveChanges();
        tx.Commit();
        return updatedCells;
    }

    public static decimal ComputeNewPrice(decimal basisPrice, PriceChangeMethod method, decimal value)
    {
        var result = method switch
        {
            PriceChangeMethod.IncreasePercent => basisPrice * (1m + value / 100m),
            PriceChangeMethod.IncreaseAmount => basisPrice + value,
            PriceChangeMethod.DecreasePercent => basisPrice * (1m - value / 100m),
            PriceChangeMethod.DecreaseAmount => basisPrice - value,
            PriceChangeMethod.FixedPrice => value,
            _ => basisPrice,
        };
        return Math.Max(0m, AccountingEngine.Round(result));
    }

    public decimal GetUnitPriceForSaleType(int productId, int? saleTypeId)
    {
        using var db = new NovinDbContext(_dbPath);
        if (saleTypeId.HasValue)
        {
            var overridePrice = db.ProductSalePrices
                .Where(sp => sp.ProductId == productId && sp.SaleTypeId == saleTypeId.Value)
                .Select(sp => (decimal?)sp.Price)
                .FirstOrDefault();
            if (overridePrice.HasValue) return overridePrice.Value;
        }
        return db.Products.Where(p => p.Id == productId).Select(p => p.SalesPrice).FirstOrDefault();
    }

    public Dictionary<int, decimal> GetSaleTypePriceMap(int? saleTypeId)
    {
        using var db = new NovinDbContext(_dbPath);
        var basePrices = db.Products.ToDictionary(p => p.Id, p => p.SalesPrice);
        if (!saleTypeId.HasValue) return basePrices;
        var overrides = db.ProductSalePrices.Where(sp => sp.SaleTypeId == saleTypeId.Value).ToList();
        foreach (var ov in overrides)
            basePrices[ov.ProductId] = ov.Price;
        return basePrices;
    }
}

public class DiscountService
{
    private readonly string _dbPath;

    public DiscountService(string dbPath) => _dbPath = dbPath;

    public static string GetKindLabel(DiscountRuleKind kind) => kind switch
    {
        DiscountRuleKind.Standard => "تخفیف عادی",
        DiscountRuleKind.Tiered => "تخفیف پلکانی",
        DiscountRuleKind.Conditional => "تخفیف شرطی",
        DiscountRuleKind.CustomerSpecific => "اختصاصی مشتریان",
        _ => "—",
    };

    public static string FormatRuleSummary(DiscountRule rule)
    {
        if (rule.Kind == DiscountRuleKind.Tiered && rule.Tiers.Count > 0)
        {
            var best = rule.Tiers.OrderByDescending(t => t.MinThreshold).First();
            var unit = best.ValueType == DiscountValueType.Percent ? "٪" : " ریال";
            return $"پلکانی تا {PersianNumberHelper.ToPersianDigits(best.Value.ToString("0.##"))}{unit}";
        }
        return rule.ValueType == DiscountValueType.Percent
            ? $"{PersianNumberHelper.ToPersianDigits(rule.Value.ToString("0.##"))}٪"
            : $"{PersianNumberHelper.FormatMoney(rule.Value)} ریال";
    }

    public List<DiscountRule> GetAllRules()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.DiscountRules
            .Include(r => r.Tiers)
            .Include(r => r.Products).ThenInclude(p => p.Product)
            .Include(r => r.SaleTypes).ThenInclude(s => s.SaleType)
            .Include(r => r.Customers).ThenInclude(c => c.Customer)
            .OrderByDescending(r => r.IsActive)
            .ThenByDescending(r => r.Priority)
            .ThenByDescending(r => r.Id)
            .ToList();
    }

    public DiscountRule? GetRuleById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.DiscountRules
            .Include(r => r.Tiers)
            .Include(r => r.Products).ThenInclude(p => p.Product)
            .Include(r => r.SaleTypes).ThenInclude(s => s.SaleType)
            .Include(r => r.Customers).ThenInclude(c => c.Customer)
            .FirstOrDefault(r => r.Id == id);
    }

    public DiscountRule SaveRule(DiscountRuleInput input)
    {
        var code = input.Code?.Trim() ?? "";
        var title = input.Title?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("کد تخفیف الزامی است.");
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("عنوان تخفیف الزامی است.");
        if (input.EndDate.Date < input.StartDate.Date)
            throw new InvalidOperationException("تاریخ پایان تخفیف نمی‌تواند قبل از تاریخ شروع باشد.");
        if (input.MinQuantity < 0m || input.MinLineAmount < 0m || input.MinInvoiceAmount < 0m)
            throw new InvalidOperationException("شروط حداقل مقدار تخفیف نمی‌توانند منفی باشند.");

        if (input.Kind == DiscountRuleKind.Tiered)
        {
            if (input.Tiers.Count == 0)
                throw new InvalidOperationException("برای تخفیف پلکانی حداقل یک پله تعریف کنید.");
            var seenThresholds = new HashSet<decimal>();
            foreach (var t in input.Tiers)
            {
                if (t.MinThreshold <= 0m)
                    throw new InvalidOperationException("آستانه هر پله باید بیشتر از صفر باشد.");
                if (!seenThresholds.Add(t.MinThreshold))
                    throw new InvalidOperationException($"آستانه پله {t.MinThreshold} تکراری است.");
                if (t.Value <= 0m)
                    throw new InvalidOperationException("مقدار تخفیف هر پله باید بیشتر از صفر باشد.");
                if (t.ValueType == DiscountValueType.Percent && t.Value > 100m)
                    throw new InvalidOperationException("درصد تخفیف پله نمی‌تواند بیشتر از ۱۰۰ درصد باشد.");
            }
        }
        else
        {
            if (input.Value <= 0m)
                throw new InvalidOperationException("مقدار تخفیف باید بیشتر از صفر باشد.");
            if (input.ValueType == DiscountValueType.Percent && input.Value > 100m)
                throw new InvalidOperationException("درصد تخفیف نمی‌تواند بیشتر از ۱۰۰ درصد باشد.");
        }

        if (input.Kind == DiscountRuleKind.CustomerSpecific && input.CustomerIds.Count == 0)
            throw new InvalidOperationException("برای تخفیف اختصاصی مشتریان حداقل یک مشتری انتخاب کنید.");

        if (!input.ApplyToAllSaleTypes && !input.ApplyToBasePrice && input.SaleTypeIds.Count == 0)
            throw new InvalidOperationException("حداقل یک نوع فروش (یا قیمت اصلی) را برای شمول تخفیف انتخاب کنید.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var duplicateCode = db.DiscountRules.Any(r => r.Code == code && (!input.Id.HasValue || r.Id != input.Id.Value));
        if (duplicateCode)
            throw new InvalidOperationException($"کد تخفیف «{code}» قبلاً ثبت شده است.");

        DiscountRule rule;
        if (input.Id.HasValue)
        {
            rule = db.DiscountRules
                .Include(r => r.Tiers)
                .Include(r => r.SaleTypes)
                .Include(r => r.Customers)
                .FirstOrDefault(r => r.Id == input.Id.Value)
                ?? throw new InvalidOperationException("قانون تخفیف موردنظر یافت نشد.");

            db.DiscountRuleTiers.RemoveRange(rule.Tiers);
            db.DiscountRuleSaleTypes.RemoveRange(rule.SaleTypes);
            db.DiscountRuleCustomers.RemoveRange(rule.Customers);
            rule.Tiers.Clear();
            rule.SaleTypes.Clear();
            rule.Customers.Clear();
        }
        else
        {
            rule = new DiscountRule();
            db.DiscountRules.Add(rule);
        }

        var applyAllCustomers = input.Kind != DiscountRuleKind.CustomerSpecific && input.ApplyToAllCustomers && input.CustomerIds.Count == 0;

        rule.Code = code;
        rule.Title = title;
        rule.Kind = input.Kind;
        rule.ValueType = input.ValueType;
        rule.Value = input.Kind == DiscountRuleKind.Tiered ? 0m : AccountingEngine.Round(input.Value);
        rule.StartDate = input.StartDate.Date;
        rule.EndDate = input.EndDate.Date;
        rule.IsActive = input.IsActive;
        rule.Priority = input.Priority;
        rule.MinQuantity = input.MinQuantity;
        rule.MinLineAmount = AccountingEngine.Round(input.MinLineAmount);
        rule.MinInvoiceAmount = AccountingEngine.Round(input.MinInvoiceAmount);
        rule.TierBasis = input.TierBasis;
        rule.ApplyToBasePrice = input.ApplyToBasePrice;
        rule.ApplyToAllSaleTypes = input.ApplyToAllSaleTypes;
        rule.ApplyToAllCustomers = applyAllCustomers;
        rule.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        if (input.Kind == DiscountRuleKind.Tiered)
        {
            foreach (var t in input.Tiers.OrderBy(x => x.MinThreshold))
            {
                rule.Tiers.Add(new DiscountRuleTier
                {
                    MinThreshold = t.MinThreshold,
                    ValueType = t.ValueType,
                    Value = AccountingEngine.Round(t.Value),
                });
            }
        }

        if (!input.ApplyToAllSaleTypes)
        {
            foreach (var stId in input.SaleTypeIds.Distinct())
            {
                rule.SaleTypes.Add(new DiscountRuleSaleType { SaleTypeId = stId });
            }
        }

        if (!applyAllCustomers)
        {
            foreach (var cId in input.CustomerIds.Distinct())
            {
                rule.Customers.Add(new DiscountRuleCustomer { CustomerId = cId });
            }
        }

        db.SaveChanges();
        tx.Commit();
        return rule;
    }

    public void ToggleRuleActive(int ruleId, bool isActive)
    {
        using var db = new NovinDbContext(_dbPath);
        var rule = db.DiscountRules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException("قانون تخفیف یافت نشد.");
        rule.IsActive = isActive;
        db.SaveChanges();
    }

    public void DeleteRule(int ruleId)
    {
        using var db = new NovinDbContext(_dbPath);
        var rule = db.DiscountRules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException("قانون تخفیف یافت نشد.");
        db.DiscountRules.Remove(rule);
        db.SaveChanges();
    }

    public int AssignRuleToProducts(
        int ruleId,
        IReadOnlyList<int> productIds,
        DateTime? startDateOverride = null,
        DateTime? endDateOverride = null,
        string? allowedSaleTypeIdsCsv = null)
    {
        if (productIds.Count == 0)
            throw new InvalidOperationException("حداقل یک کالا انتخاب کنید.");
        if (startDateOverride.HasValue && endDateOverride.HasValue && endDateOverride.Value.Date < startDateOverride.Value.Date)
            throw new InvalidOperationException("تاریخ پایان نمی‌تواند قبل از تاریخ شروع باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var rule = db.DiscountRules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException("قانون تخفیف انتخاب‌شده یافت نشد.");

        var effStart = startDateOverride?.Date ?? rule.StartDate.Date;
        var effEnd = endDateOverride?.Date ?? rule.EndDate.Date;
        if (effEnd < effStart)
            throw new InvalidOperationException("بازه تاریخ اختصاص‌یافته نامعتبر است.");

        var distinctIds = productIds.Distinct().ToList();
        var validProdIds = db.Products.Where(p => distinctIds.Contains(p.Id)).Select(p => p.Id).ToList();
        var existingLinks = db.DiscountRuleProducts
            .Where(rp => rp.DiscountRuleId == ruleId && validProdIds.Contains(rp.ProductId))
            .ToDictionary(rp => rp.ProductId);

        var normCsv = string.IsNullOrWhiteSpace(allowedSaleTypeIdsCsv) ? null : allowedSaleTypeIdsCsv.Trim();

        foreach (var pid in validProdIds)
        {
            if (existingLinks.TryGetValue(pid, out var link))
            {
                link.StartDateOverride = startDateOverride?.Date;
                link.EndDateOverride = endDateOverride?.Date;
                link.AllowedSaleTypeIds = normCsv;
            }
            else
            {
                db.DiscountRuleProducts.Add(new DiscountRuleProduct
                {
                    DiscountRuleId = ruleId,
                    ProductId = pid,
                    StartDateOverride = startDateOverride?.Date,
                    EndDateOverride = endDateOverride?.Date,
                    AllowedSaleTypeIds = normCsv,
                });
            }
        }

        db.SaveChanges();
        tx.Commit();
        return validProdIds.Count;
    }

    public int RemoveDiscountsFromProducts(
        IReadOnlyList<int> productIds,
        int? ruleId = null,
        bool onlyExpired = false,
        DateTime? asOfDate = null)
    {
        if (productIds.Count == 0)
            throw new InvalidOperationException("حداقل یک کالا انتخاب کنید.");

        var today = (asOfDate ?? DateTime.Today).Date;
        using var db = new NovinDbContext(_dbPath);
        var distinctIds = productIds.Distinct().ToList();

        var query = db.DiscountRuleProducts
            .Include(rp => rp.DiscountRule)
            .Where(rp => distinctIds.Contains(rp.ProductId));

        if (ruleId.HasValue)
            query = query.Where(rp => rp.DiscountRuleId == ruleId.Value);

        var candidates = query.ToList();
        if (onlyExpired)
        {
            candidates = candidates
                .Where(rp => (rp.EndDateOverride ?? rp.DiscountRule.EndDate).Date < today)
                .ToList();
        }

        if (candidates.Count == 0) return 0;
        db.DiscountRuleProducts.RemoveRange(candidates);
        db.SaveChanges();
        return candidates.Count;
    }

    public ResolvedDiscount? ResolveBestDiscount(
        int productId,
        int? customerId,
        int? saleTypeId,
        DateTime invoiceDate,
        decimal quantity,
        decimal unitPrice,
        decimal invoiceSubTotal = 0m)
    {
        var rules = GetAllRules();
        return ResolveBestDiscountFromCache(rules, productId, customerId, saleTypeId, invoiceDate, quantity, unitPrice, invoiceSubTotal);
    }

    /// <summary>
    /// Deterministically picks at most ONE active, eligible discount rule for a sales invoice line.
    /// Prevents double-discounting and conflicting overlaps.
    /// Ranking: CustomerSpecific DESC -> Priority DESC -> EffectiveDiscountAmount DESC -> RuleId DESC.
    /// </summary>
    public static ResolvedDiscount? ResolveBestDiscountFromCache(
        IReadOnlyList<DiscountRule> allRules,
        int productId,
        int? customerId,
        int? saleTypeId,
        DateTime invoiceDate,
        decimal quantity,
        decimal unitPrice,
        decimal invoiceSubTotal = 0m)
    {
        if (quantity <= 0m || unitPrice < 0m) return null;
        var gross = quantity * unitPrice;
        if (gross <= 0m) return null;

        var date = invoiceDate.Date;
        var effectiveInvSub = invoiceSubTotal > 0m ? invoiceSubTotal : gross;

        (bool IsCustSpec, int Priority, decimal Amount, int RuleId, ResolvedDiscount Result)? best = null;

        foreach (var rule in allRules)
        {
            if (!rule.IsActive) continue;
            var link = rule.Products.FirstOrDefault(p => p.ProductId == productId);
            if (link is null) continue;

            // Date range check (strictly Jalali date converted to Gregorian .Date)
            var start = (link.StartDateOverride ?? rule.StartDate).Date;
            var end = (link.EndDateOverride ?? rule.EndDate).Date;
            if (date < start || date > end) continue;

            // Sale type scope check
            if (!IsSaleTypeEligible(rule, link, saleTypeId)) continue;

            // Customer scope check
            var isCustSpecific = !rule.ApplyToAllCustomers || rule.Kind == DiscountRuleKind.CustomerSpecific;
            if (isCustSpecific)
            {
                if (!customerId.HasValue || !rule.Customers.Any(c => c.CustomerId == customerId.Value))
                    continue;
            }

            // Conditional minimums check
            if (rule.MinQuantity > 0m && quantity < rule.MinQuantity) continue;
            if (rule.MinLineAmount > 0m && gross < rule.MinLineAmount) continue;
            if (rule.MinInvoiceAmount > 0m && effectiveInvSub < rule.MinInvoiceAmount) continue;

            // Calculate discount amount
            decimal discPct = 0m;
            decimal discAmt = 0m;
            string tierSuffix = "";

            if (rule.Kind == DiscountRuleKind.Tiered)
            {
                var metric = rule.TierBasis == DiscountTierBasis.Quantity ? quantity : gross;
                var tier = rule.Tiers
                    .Where(t => metric >= t.MinThreshold)
                    .OrderByDescending(t => t.MinThreshold)
                    .FirstOrDefault();
                if (tier is null) continue;

                if (tier.ValueType == DiscountValueType.Percent)
                {
                    discPct = Math.Min(100m, tier.Value);
                    discAmt = AccountingEngine.Round(gross * discPct / 100m);
                }
                else
                {
                    discAmt = Math.Min(gross, AccountingEngine.Round(tier.Value));
                }
                tierSuffix = $" (پله ≥{PersianNumberHelper.ToPersianDigits(tier.MinThreshold.ToString("0.##"))})";
            }
            else
            {
                if (rule.ValueType == DiscountValueType.Percent)
                {
                    discPct = Math.Min(100m, rule.Value);
                    discAmt = AccountingEngine.Round(gross * discPct / 100m);
                }
                else
                {
                    discAmt = Math.Min(gross, AccountingEngine.Round(rule.Value));
                }
            }

            if (discAmt <= 0m) continue;

            var badge = $"{rule.Title}{tierSuffix}";
            var candidate = (isCustSpecific, rule.Priority, discAmt, rule.Id,
                new ResolvedDiscount(rule.Id, rule.Code, rule.Title, rule.Kind, discPct, discAmt, badge));

            if (best is null || IsBetter(candidate, best.Value))
                best = candidate;
        }

        return best?.Result;
    }

    private static bool IsBetter(
        (bool IsCustSpec, int Priority, decimal Amount, int RuleId, ResolvedDiscount Result) a,
        (bool IsCustSpec, int Priority, decimal Amount, int RuleId, ResolvedDiscount Result) b)
    {
        if (a.IsCustSpec != b.IsCustSpec) return a.IsCustSpec;
        if (a.Priority != b.Priority) return a.Priority > b.Priority;
        if (a.Amount != b.Amount) return a.Amount > b.Amount;
        return a.RuleId > b.RuleId;
    }

    private static bool IsSaleTypeEligible(DiscountRule rule, DiscountRuleProduct link, int? saleTypeId)
    {
        if (!string.IsNullOrWhiteSpace(link.AllowedSaleTypeIds))
        {
            var tokens = link.AllowedSaleTypeIds
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var key = saleTypeId.HasValue ? saleTypeId.Value.ToString() : "0";
            return tokens.Contains(key, StringComparer.Ordinal);
        }

        if (!saleTypeId.HasValue) return rule.ApplyToBasePrice;
        return rule.ApplyToAllSaleTypes || rule.SaleTypes.Any(s => s.SaleTypeId == saleTypeId.Value);
    }
}
