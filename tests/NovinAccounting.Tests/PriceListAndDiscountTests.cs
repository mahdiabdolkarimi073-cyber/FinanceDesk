using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class PriceListAndDiscountTests : IDisposable
{
    private readonly string _dbPath;

    public PriceListAndDiscountTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-pricelist-{Guid.NewGuid():N}.db");
        new DatabaseInitializationService(_dbPath).Initialize();
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { }
            }
        }
    }

    private (int FyId, Customer C1, Customer C2, Supplier Supplier, Product P1, Product P2, TreasuryAccount Cash) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 5_000_000m);

        using var db = new NovinDbContext(_dbPath);
        var cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);

        var cs = new CustomerSupplierService(_dbPath);
        var c1 = cs.AddCustomer(fy.Id, "C1", "مشتری ویژه", "09120000001", "تهران", creditLimit: 0m);
        var c2 = cs.AddCustomer(fy.Id, "C2", "مشتری عادی", "09120000002", "تهران", creditLimit: 0m);
        var supplier = cs.AddSupplier(fy.Id, "S1", "تأمین‌کننده تست", "02100000001", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var p1 = invSvc.AddProduct(fy.Id, "P1", "مانیتور 24 اینچ", "111001", null, "عدد", salesPrice: 100_000m, minimumStock: 1m);
        var p2 = invSvc.AddProduct(fy.Id, "P2", "کیبورد مکانیکی", "111002", null, "عدد", salesPrice: 50_000m, minimumStock: 1m);

        return (fy.Id, c1, c2, supplier, p1, p2, cash);
    }

    [Fact]
    public void SaleTypes_SeededIdempotently_CanRename_RejectsBlankOrDuplicate()
    {
        var svc = new PriceListService(_dbPath);
        var types1 = svc.GetSaleTypes();
        Assert.Equal(10, types1.Count);
        Assert.Equal(Enumerable.Range(1, 10), types1.Select(t => t.SlotNumber));

        // Calling Initialize again should not duplicate sale types.
        new DatabaseInitializationService(_dbPath).Initialize();
        var types2 = svc.GetSaleTypes();
        Assert.Equal(10, types2.Count);

        var updates = types2.Select(t => new SaleTypeUpdateInput(
            t.Id,
            t.SlotNumber == 1 ? "خرده‌فروشی" : t.SlotNumber == 2 ? "عمده‌فروشی" : t.Name,
            t.SlotNumber != 10)).ToList();
        svc.UpdateSaleTypes(updates);

        var reloaded = svc.GetSaleTypes();
        Assert.Equal("خرده‌فروشی", reloaded.Single(t => t.SlotNumber == 1).Name);
        Assert.Equal("عمده‌فروشی", reloaded.Single(t => t.SlotNumber == 2).Name);
        Assert.False(reloaded.Single(t => t.SlotNumber == 10).IsActive);

        // Blank name rejected
        var blankUpdates = reloaded.Select(t => new SaleTypeUpdateInput(t.Id, t.SlotNumber == 1 ? "  " : t.Name, true)).ToList();
        Assert.Throws<InvalidOperationException>(() => svc.UpdateSaleTypes(blankUpdates));

        // Duplicate name rejected
        var dupUpdates = reloaded.Select(t => new SaleTypeUpdateInput(t.Id, t.SlotNumber <= 2 ? "تکراری" : t.Name, true)).ToList();
        Assert.Throws<InvalidOperationException>(() => svc.UpdateSaleTypes(dupUpdates));
    }

    [Fact]
    public void LastInvoicePurchasePrice_UsesLatestConfirmedOnly_AndReportsMissingHistory()
    {
        var (fyId, _, _, supplier, p1, p2, cash) = SeedBasic();
        var purSvc = new PurchaseService(_dbPath);
        var priceSvc = new PriceListService(_dbPath);

        // Before any purchase invoice
        var initialRows = priceSvc.GetProductPriceRows();
        Assert.False(initialRows.Single(r => r.ProductId == p1.Id).HasPurchaseHistory);
        Assert.Equal(0m, initialRows.Single(r => r.ProductId == p1.Id).LastInvoicePurchasePrice);

        // Older confirmed purchase at 70,000
        purSvc.Create(fyId, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (p1.Id, 5m, 70_000m) }, 0m);

        // Newer confirmed purchase at 82,500
        purSvc.Create(fyId, new DateTime(2026, 4, 15), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (p1.Id, 3m, 82_500m) }, 0m);

        // Even newer CANCELLED purchase at 999,999 — must be ignored!
        var cancelledInv = purSvc.Create(fyId, new DateTime(2026, 4, 20), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (p1.Id, 2m, 999_999m) }, 0m);
        using (var db = new NovinDbContext(_dbPath))
        {
            var entity = db.PurchaseInvoices.First(i => i.Id == cancelledInv.Id);
            entity.Status = InvoiceStatus.Cancelled;
            db.SaveChanges();
        }

        var rows = priceSvc.GetProductPriceRows();
        var p1Row = rows.Single(r => r.ProductId == p1.Id);
        var p2Row = rows.Single(r => r.ProductId == p2.Id);

        Assert.True(p1Row.HasPurchaseHistory);
        Assert.Equal(82_500m, p1Row.LastInvoicePurchasePrice);
        Assert.False(p2Row.HasPurchaseHistory);
        Assert.Equal(0m, p2Row.LastInvoicePurchasePrice);
    }

    [Fact]
    public void ProductSaleTypePrices_IndependentAndFallbackToBase()
    {
        var (_, _, _, _, p1, _, _) = SeedBasic();
        var svc = new PriceListService(_dbPath);
        var st = svc.GetSaleTypes();
        var st1 = st.Single(x => x.SlotNumber == 1);
        var st2 = st.Single(x => x.SlotNumber == 2);

        svc.SetProductPrice(p1.Id, st1.Id, 95_000m);

        Assert.Equal(95_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));
        Assert.Equal(100_000m, svc.GetUnitPriceForSaleType(p1.Id, st2.Id)); // fallback
        Assert.Equal(100_000m, svc.GetUnitPriceForSaleType(p1.Id, null));   // base

        var map1 = svc.GetSaleTypePriceMap(st1.Id);
        Assert.Equal(95_000m, map1[p1.Id]);

        // Clearing override restores fallback
        svc.SetProductPrice(p1.Id, st1.Id, null);
        Assert.Equal(100_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));
    }

    [Fact]
    public void BulkPriceChange_AllFiveMethods_BothBases_AndValidation()
    {
        var (_, _, _, _, p1, p2, _) = SeedBasic();
        var svc = new PriceListService(_dbPath);
        var st1 = svc.GetSaleTypes().Single(x => x.SlotNumber == 1);
        var st2 = svc.GetSaleTypes().Single(x => x.SlotNumber == 2);

        // Set initial override for st1 on p1 = 200,000 (base is 100,000)
        svc.SetProductPrice(p1.Id, st1.Id, 200_000m);

        // 1. IncreasePercent on CurrentPrice: 200,000 -> 220,000
        svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, false, new[] { st1.Id }, PriceChangeMethod.IncreasePercent, PriceChangeBasis.CurrentPrice, 10m));
        Assert.Equal(220_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));

        // 2. IncreaseAmount on BaseSalesPrice: base 100,000 -> 115,000
        svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, false, new[] { st1.Id }, PriceChangeMethod.IncreaseAmount, PriceChangeBasis.BaseSalesPrice, 15_000m));
        Assert.Equal(115_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));

        // 3. DecreasePercent on CurrentPrice: 115,000 -> 92,000 (-20%)
        svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, false, new[] { st1.Id }, PriceChangeMethod.DecreasePercent, PriceChangeBasis.CurrentPrice, 20m));
        Assert.Equal(92_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));

        // 4. DecreaseAmount on CurrentPrice: 92,000 -> 80,000
        svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, false, new[] { st1.Id }, PriceChangeMethod.DecreaseAmount, PriceChangeBasis.CurrentPrice, 12_000m));
        Assert.Equal(80_000m, svc.GetUnitPriceForSaleType(p1.Id, st1.Id));

        // 5. FixedPrice on both base and st2 for p1 & p2
        svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id, p2.Id }, true, new[] { st2.Id }, PriceChangeMethod.FixedPrice, PriceChangeBasis.CurrentPrice, 77_000m));
        Assert.Equal(77_000m, svc.GetUnitPriceForSaleType(p1.Id, null));
        Assert.Equal(77_000m, svc.GetUnitPriceForSaleType(p1.Id, st2.Id));
        Assert.Equal(77_000m, svc.GetUnitPriceForSaleType(p2.Id, null));
        Assert.Equal(77_000m, svc.GetUnitPriceForSaleType(p2.Id, st2.Id));

        // DecreasePercent > 100 rejected
        Assert.Throws<InvalidOperationException>(() => svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, true, Array.Empty<int>(), PriceChangeMethod.DecreasePercent, PriceChangeBasis.CurrentPrice, 120m)));

        // Zero change for percentage/amount rejected
        Assert.Throws<InvalidOperationException>(() => svc.ApplyBulkPriceChange(new BulkPriceChangeRequest(
            new[] { p1.Id }, true, Array.Empty<int>(), PriceChangeMethod.IncreasePercent, PriceChangeBasis.CurrentPrice, 0m)));
    }

    [Fact]
    public void DiscountRules_StandardTieredConditionalCustomerSpecific_DateAndSaleTypeEnforced()
    {
        var (_, c1, c2, _, p1, _, _) = SeedBasic();
        var priceSvc = new PriceListService(_dbPath);
        var discSvc = new DiscountService(_dbPath);
        var st1 = priceSvc.GetSaleTypes().Single(x => x.SlotNumber == 1);
        var st2 = priceSvc.GetSaleTypes().Single(x => x.SlotNumber == 2);

        var start = new DateTime(2026, 5, 1);
        var end = new DateTime(2026, 5, 31);

        // Tiered rule by Quantity: >=5 => 10%, >=10 => 20%
        var tiered = discSvc.SaveRule(new DiscountRuleInput(
            null, "TIER1", "پلکانی تعدادی", DiscountRuleKind.Tiered, DiscountValueType.Percent, 0m,
            start, end, true, Priority: 1, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            ApplyToBasePrice: true, ApplyToAllSaleTypes: false, SaleTypeIds: new[] { st1.Id },
            ApplyToAllCustomers: true, CustomerIds: Array.Empty<int>(),
            Tiers: new[]
            {
                new DiscountTierInput(5m, DiscountValueType.Percent, 10m),
                new DiscountTierInput(10m, DiscountValueType.Percent, 20m),
            },
            null));
        discSvc.AssignRuleToProducts(tiered.Id, new[] { p1.Id });

        // Out of date range -> null
        Assert.Null(discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 4, 30), 10m, 100_000m));
        Assert.Null(discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 6, 1), 10m, 100_000m));

        // Disallowed sale type st2 -> null
        Assert.Null(discSvc.ResolveBestDiscount(p1.Id, c2.Id, st2.Id, new DateTime(2026, 5, 10), 10m, 100_000m));

        // Below first tier -> null
        Assert.Null(discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 4m, 100_000m));

        // First tier matched (qty 6 -> 10% of 600,000 = 60,000)
        var t1 = discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 6m, 100_000m);
        Assert.NotNull(t1);
        Assert.Equal(60_000m, t1!.DiscountAmount);

        // Second tier matched (qty 10 -> 20% of 1,000,000 = 200,000)
        var t2 = discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 10m, 100_000m);
        Assert.NotNull(t2);
        Assert.Equal(200_000m, t2!.DiscountAmount);

        // Conditional rule requiring min invoice amount 2,000,000 with higher priority 10
        var cond = discSvc.SaveRule(new DiscountRuleInput(
            null, "COND1", "شرطی فاکتور بالا", DiscountRuleKind.Conditional, DiscountValueType.FixedAmount, 150_000m,
            start, end, true, Priority: 10, MinQuantity: 2m, MinLineAmount: 200_000m, MinInvoiceAmount: 2_000_000m,
            DiscountTierBasis.Quantity, true, true, Array.Empty<int>(), true, Array.Empty<int>(),
            Array.Empty<DiscountTierInput>(), null));
        discSvc.AssignRuleToProducts(cond.Id, new[] { p1.Id });

        // Invoice subtotal too low -> falls back to tiered rule
        var fallback = discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 5m, 100_000m, invoiceSubTotal: 1_000_000m);
        Assert.Equal(tiered.Id, fallback!.RuleId);

        // Invoice subtotal meets threshold -> conditional beats tiered (priority 10 > 1), single winner only!
        var wonCond = discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 5m, 100_000m, invoiceSubTotal: 2_500_000m);
        Assert.Equal(cond.Id, wonCond!.RuleId);
        Assert.Equal(150_000m, wonCond.DiscountAmount);

        // CustomerSpecific rule with LOWER priority (0) and LOWER amount (5%) still wins ONLY for C1 (prevents double-discounting!)
        var custRule = discSvc.SaveRule(new DiscountRuleInput(
            null, "VIP1", "تخفیف اختصاصی مشتری ویژه", DiscountRuleKind.CustomerSpecific, DiscountValueType.Percent, 5m,
            start, end, true, Priority: 0, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            true, true, Array.Empty<int>(), false, new[] { c1.Id }, Array.Empty<DiscountTierInput>(), null));
        // Per-product override restricts to base price ("0") and st1 only
        discSvc.AssignRuleToProducts(custRule.Id, new[] { p1.Id }, allowedSaleTypeIdsCsv: $"0,{st1.Id}");

        var forVip = discSvc.ResolveBestDiscount(p1.Id, c1.Id, st1.Id, new DateTime(2026, 5, 10), 5m, 100_000m, invoiceSubTotal: 2_500_000m);
        Assert.Equal(custRule.Id, forVip!.RuleId);
        Assert.Equal(25_000m, forVip.DiscountAmount);

        // For C2, VIP rule does not apply
        var forNormal = discSvc.ResolveBestDiscount(p1.Id, c2.Id, st1.Id, new DateTime(2026, 5, 10), 5m, 100_000m, invoiceSubTotal: 2_500_000m);
        Assert.Equal(cond.Id, forNormal!.RuleId);

        // For VIP on st2, per-product override excludes st2 so conditional wins
        var vipSt2 = discSvc.ResolveBestDiscount(p1.Id, c1.Id, st2.Id, new DateTime(2026, 5, 10), 5m, 100_000m, invoiceSubTotal: 2_500_000m);
        Assert.Equal(cond.Id, vipSt2!.RuleId);
    }

    [Fact]
    public void RemoveDiscounts_SpecificExpiredAndAll()
    {
        var (_, _, _, _, p1, p2, _) = SeedBasic();
        var discSvc = new DiscountService(_dbPath);

        var rActive = discSvc.SaveRule(new DiscountRuleInput(
            null, "ACT", "فعال", DiscountRuleKind.Standard, DiscountValueType.Percent, 5m,
            new DateTime(2026, 1, 1), new DateTime(2027, 1, 1), true, 1, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            true, true, Array.Empty<int>(), true, Array.Empty<int>(), Array.Empty<DiscountTierInput>(), null));
        var rExp = discSvc.SaveRule(new DiscountRuleInput(
            null, "EXP", "منقضی", DiscountRuleKind.Standard, DiscountValueType.Percent, 10m,
            new DateTime(2025, 1, 1), new DateTime(2025, 2, 1), true, 1, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            true, true, Array.Empty<int>(), true, Array.Empty<int>(), Array.Empty<DiscountTierInput>(), null));
        var rOther = discSvc.SaveRule(new DiscountRuleInput(
            null, "OTH", "سایر", DiscountRuleKind.Standard, DiscountValueType.Percent, 3m,
            new DateTime(2026, 1, 1), new DateTime(2027, 1, 1), true, 1, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            true, true, Array.Empty<int>(), true, Array.Empty<int>(), Array.Empty<DiscountTierInput>(), null));

        discSvc.AssignRuleToProducts(rActive.Id, new[] { p1.Id, p2.Id });
        discSvc.AssignRuleToProducts(rExp.Id, new[] { p1.Id });
        discSvc.AssignRuleToProducts(rOther.Id, new[] { p1.Id });

        // Remove expired only on p1 as of 2026-06-01
        var removedExp = discSvc.RemoveDiscountsFromProducts(new[] { p1.Id }, ruleId: null, onlyExpired: true, asOfDate: new DateTime(2026, 6, 1));
        Assert.Equal(1, removedExp);

        // Remove specific rule rOther from p1
        var removedSpec = discSvc.RemoveDiscountsFromProducts(new[] { p1.Id }, ruleId: rOther.Id, onlyExpired: false);
        Assert.Equal(1, removedSpec);

        // Remaining on p1 is only rActive
        var priceRows = new PriceListService(_dbPath).GetProductPriceRows(new DateTime(2026, 6, 1));
        Assert.Single(priceRows.Single(r => r.ProductId == p1.Id).Discounts);
        Assert.Equal(rActive.Id, priceRows.Single(r => r.ProductId == p1.Id).Discounts[0].RuleId);

        // Remove all on p1 & p2
        var removedAll = discSvc.RemoveDiscountsFromProducts(new[] { p1.Id, p2.Id });
        Assert.Equal(2, removedAll);
        Assert.All(new PriceListService(_dbPath).GetProductPriceRows(), r => Assert.Empty(r.Discounts));
    }

    [Fact]
    public void SalesService_CreateAdvanced_PersistsSaleTypeAndAppliedDiscount_AndBalancesDocument()
    {
        var (fyId, c1, _, supplier, p1, _, cash) = SeedBasic();
        var purSvc = new PurchaseService(_dbPath);
        purSvc.Create(fyId, new DateTime(2026, 5, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (p1.Id, 10m, 60_000m) }, 0m);

        var priceSvc = new PriceListService(_dbPath);
        var stWholesale = priceSvc.GetSaleTypes().Single(x => x.SlotNumber == 2);
        priceSvc.SetProductPrice(p1.Id, stWholesale.Id, 90_000m);

        var discSvc = new DiscountService(_dbPath);
        var rule = discSvc.SaveRule(new DiscountRuleInput(
            null, "WS10", "تخفیف عمده ۱۰٪", DiscountRuleKind.Standard, DiscountValueType.Percent, 10m,
            new DateTime(2026, 5, 1), new DateTime(2026, 5, 31), true, 5, 0m, 0m, 0m, DiscountTierBasis.Quantity,
            true, false, new[] { stWholesale.Id }, true, Array.Empty<int>(), Array.Empty<DiscountTierInput>(), null));
        discSvc.AssignRuleToProducts(rule.Id, new[] { p1.Id });

        var unitPrice = priceSvc.GetUnitPriceForSaleType(p1.Id, stWholesale.Id);
        var resolved = discSvc.ResolveBestDiscount(p1.Id, c1.Id, stWholesale.Id, new DateTime(2026, 5, 10), 2m, unitPrice);
        Assert.NotNull(resolved);
        Assert.Equal(18_000m, resolved!.DiscountAmount);

        var salesSvc = new SalesService(_dbPath);
        var inv = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 5, 10), c1.Id, cash.Id,
            new List<SalesInvoiceItemInput>
            {
                new(p1.Id, 2m, unitPrice, resolved.DiscountPercent, resolved.DiscountAmount, resolved.RuleId, resolved.Title),
            },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput> { new(SettlementMethod.Cash, 162_000m, cash.Id) },
            null,
            stWholesale.Id);

        var summary = salesSvc.GetSummaryById(inv.Id);
        Assert.NotNull(summary);
        Assert.Equal(stWholesale.Id, summary!.Invoice.SaleTypeId);
        Assert.Equal(stWholesale.Name, summary.Invoice.SaleType!.Name);
        var line = Assert.Single(summary.Invoice.Lines);
        Assert.Equal(rule.Id, line.AppliedDiscountRuleId);
        Assert.Equal("تخفیف عمده ۱۰٪", line.AppliedDiscountTitle);
        Assert.Equal(162_000m, summary.Invoice.Total);

        using var db = new NovinDbContext(_dbPath);
        var doc = db.Documents.Include(d => d.Lines).First(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == inv.Id);
        var debit = doc.Lines.AsEnumerable().Sum(l => l.Debit);
        var credit = doc.Lines.AsEnumerable().Sum(l => l.Credit);
        Assert.Equal(debit, credit);
        Assert.True(debit > 0m);
    }
}
