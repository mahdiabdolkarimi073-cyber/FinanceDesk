using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Application;

/// <summary>
/// The 9 deterministic heuristic smart analyzers.
/// ZERO LLM, ZERO ML/neural networks, ZERO fabricated forecasts.
/// When real prerequisite schema fields or sufficient data are absent, the analyzer
/// honestly reports Partial, Insufficient, or NotAvailable with an explicit Persian explanation.
/// </summary>
public static class SmartAnalyzers
{
    public static AnalysisResult Run(AnalyzerKey key, AiAccountingDataset ds) => key switch
    {
        AnalyzerKey.SmartFinancialAlerts => AnalyzeSmartAlerts(ds),
        AnalyzerKey.CustomerSupplierRisk => AnalyzeCustomerSupplierRisk(ds),
        AnalyzerKey.ProductCrossSell => AnalyzeProductCrossSell(ds),
        AnalyzerKey.SalesPerformance => AnalyzeSalesPerformance(ds),
        AnalyzerKey.SmartInventory => AnalyzeSmartInventory(ds),
        AnalyzerKey.CustomerProfitability => AnalyzeCustomerProfitability(ds),
        AnalyzerKey.FinancialCalendar => AnalyzeFinancialCalendar(ds),
        AnalyzerKey.ProformaConversion => AnalyzeProformaConversion(ds),
        AnalyzerKey.CashflowIntelligence => AnalyzeCashflowIntelligence(ds),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "تحلیل‌گر هوشمند ناشناخته است."),
    };

    // ─────────────────────────────────────────────────────────────────────────
    // 1. SmartFinancialAlerts (cross-domain rule-based anomaly detection)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeSmartAlerts(AiAccountingDataset ds)
    {
        var alerts = new List<string>();
        var unusual = new List<string>();
        var recs = new List<string>();
        var positives = new List<string>();
        var routes = new List<AiNavigationTarget>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();

        int alertCount = 0;

        // Rule A: Unbalanced posted accounting documents
        var unbal = ds.DocumentsInFy.Where(d => d.Status == DocumentStatus.Posted && !d.IsBalanced).ToList();
        if (unbal.Count > 0)
        {
            alertCount++;
            alerts.Add($"[بحرانی] {AiAnalysisRules.FormatCount(unbal.Count)} سند حسابداری ثبت‌شده نامتوازن است.");
            unusual.Add($"عدم توازن بدهکار و بستانکار در اسناد: {string.Join("، ", unbal.Take(5).Select(d => d.DocumentNumber))}");
            routes.Add(AiNavigationTarget.Documents);
        }

        // Rule B: Returned/protested or overdue checks
        var bounced = ds.ChecksInFy.Where(c => c.Status is CheckStatus.Returned or CheckStatus.Protested).ToList();
        if (bounced.Count > 0)
        {
            alertCount++;
            alerts.Add($"[بالا] {AiAnalysisRules.FormatCount(bounced.Count)} فقره چک برگشتی یا واخواست به مبلغ {AiAnalysisRules.FormatRial(bounced.Sum(c => c.Amount))}.");
            recs.Add("برای چک‌های برگشتی، پیگیری حقوقی یا صدور سند برگشت/جایگزینی انجام شود.");
            routes.Add(AiNavigationTarget.CheckOperations);
        }
        var overdueChecks = ds.ChecksInFy.Where(c => c.Status is CheckStatus.InHand or CheckStatus.Deposited && c.DueDate.Date < ds.ReferenceToday).ToList();
        if (overdueChecks.Count > 0)
        {
            alertCount++;
            alerts.Add($"[بالا] {AiAnalysisRules.FormatCount(overdueChecks.Count)} فقره چک سررسیدگذشته به مبلغ {AiAnalysisRules.FormatRial(overdueChecks.Sum(c => c.Amount))}.");
            routes.Add(AiNavigationTarget.Checks);
        }

        // Rule C: Negative inventory stock
        if (ds.Products.Count > 0 && ds.InventoryMovementsUpToEnd.Count > 0)
        {
            var stock = ds.InventoryMovementsUpToEnd
                .GroupBy(m => m.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));
            var neg = ds.Products.Where(p => p.TrackInventory && stock.TryGetValue(p.Id, out var q) && q < 0m).ToList();
            if (neg.Count > 0)
            {
                alertCount++;
                alerts.Add($"[بالا] {AiAnalysisRules.FormatCount(neg.Count)} کالای انباری دارای موجودی منفی هستند.");
                routes.Add(AiNavigationTarget.Inventory);
            }
        }

        // Rule D: Negative treasury/bank balances
        foreach (var acc in ds.TreasuryAccounts.Where(a => a.IsActive))
        {
            if (ds.TreasuryBalances.TryGetValue(acc.Id, out var bal) && bal < 0m)
            {
                alertCount++;
                alerts.Add($"[بالا] حساب خزانه «{acc.Name}» دارای مانده منفی ({AiAnalysisRules.FormatRial(bal)}) است.");
                routes.Add(acc.Type == TreasuryAccountType.Bank ? AiNavigationTarget.Banks : AiNavigationTarget.Treasury);
            }
        }

        // Rule E: Unmatched bank reconciliation entries
        var reconOpen = ds.BankReconciliationEntries.Count(e => e.Status is BankReconciliationStatus.Unmatched or BankReconciliationStatus.ReviewedDiscrepancy);
        if (reconOpen > 0)
        {
            alertCount++;
            alerts.Add($"[متوسط] {AiAnalysisRules.FormatCount(reconOpen)} قلم در مغایرت بانکی هنوز تطبیق نشده است.");
            routes.Add(AiNavigationTarget.Banks);
        }

        // Rule F: POS transactions requiring recovery
        var posRecovery = ds.PosTransactionsInFy.Count(p => p.RequiresRecovery || p.Status == PosTransactionStatus.Unknown);
        if (posRecovery > 0)
        {
            alertCount++;
            alerts.Add($"[متوسط] {AiAnalysisRules.FormatCount(posRecovery)} تراکنش کارتخوان (POS) نامشخص یا نیازمند بازیابی است.");
            routes.Add(AiNavigationTarget.Banks);
        }

        // Rule G: Cashier shortages above threshold
        var shortageSum = Math.Abs(ds.CashierClosesInPeriod.Where(c => !c.IsCancelled && c.DifferenceAmount < 0m).Sum(c => c.DifferenceAmount));
        if (shortageSum >= AiAnalysisRules.CashDifferenceAlertThreshold)
        {
            alertCount++;
            alerts.Add($"[متوسط] کسری تجمعی بستن صندوق در بازه به مبلغ {AiAnalysisRules.FormatRial(shortageSum)} رسید.");
            routes.Add(AiNavigationTarget.Treasury);
        }

        // Rule H: Credit limit breaches
        if (ds.Customers.Count > 0 && ds.DocumentLinesInFy.Count > 0)
        {
            var overCount = 0;
            foreach (var c in ds.Customers.Where(c => c.CreditLimit > 0m))
            {
                var bal = ds.DocumentLinesInFy.Where(l => l.CustomerId == c.Id && l.Account.Code == "1210").Sum(l => l.Debit - l.Credit);
                if (bal > c.CreditLimit) overCount++;
            }
            if (overCount > 0)
            {
                alertCount++;
                alerts.Add($"[متوسط] {AiAnalysisRules.FormatCount(overCount)} مشتری از سقف اعتبار مجاز خود عبور کرده‌اند.");
                routes.Add(AiNavigationTarget.Customers);
            }
        }

        // Rule I: High sales return ratio
        var confSales = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Confirmed).Sum(i => i.Total);
        var confReturns = ds.SalesReturnsInPeriod.Where(r => r.Status == ReturnStatus.Confirmed).Sum(r => r.Total);
        if (confSales > 0m && (confReturns / confSales) * 100m >= AiAnalysisRules.HighReturnRatePercent)
        {
            alertCount++;
            alerts.Add($"[متوسط] نرخ برگشت از فروش در بازه ({AiAnalysisRules.FormatPct(confReturns / confSales * 100m)}) از آستانه هشدار عبور کرده است.");
            routes.Add(AiNavigationTarget.SalesReturns);
        }

        if (alertCount == 0)
            positives.Add("بر اساس قواعد کنترلی فعال، هیچ هشدار مالی بحرانی یا متوسطی در داده‌های بارگذاری‌شده شناسایی نشد.");

        var fCnt = ds.AddFact("smart.alerts_count", "هشدارهای هوشمند", "تعداد هشدارهای شناسایی‌شده", alertCount, AiAnalysisRules.FormatCount(alertCount), "هشدار", "SmartFinancialAlerts");
        factIds.Add(fCnt);
        stats.Add(new("alerts_count", "تعداد هشدارهای فعال", alertCount, AiAnalysisRules.FormatCount(alertCount), "هشدار"));

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.SmartFinancialAlerts,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.SmartFinancialAlerts).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = alertCount == 0
                ? "هیچ هشدار مالی قاعده‌محور شناسایی نشد."
                : $"{AiAnalysisRules.FormatCount(alertCount)} هشدار هوشمند مالی در بخش‌های بررسی‌شده شناسایی شد.",
            Alerts = alerts,
            UnusualActivities = unusual,
            Recommendations = recs,
            PositivePoints = positives,
            Stats = stats,
            SourceFactIds = factIds,
            RelatedPageRoutes = routes.Distinct().ToList(),
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 2. CustomerSupplierRisk (Partial — no explicit payment-term DueDate column)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeCustomerSupplierRisk(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var missing = new List<string>
        {
            "فیلد شرط تسویه/سررسید قراردادی فاکتورها در اسکیمای فعلی وجود ندارد؛ امتیازدهی ریسک بر اساس سقف اعتبار، چک‌های برگشتی/واخواست و نسبت برگشت کالا محاسبه شده است."
        };
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();

        if (ds.Customers.Count == 0 && ds.Suppliers.Count == 0)
        {
            return FinancialAnalyzers.MakeInsufficient(AnalyzerKey.CustomerSupplierRisk, AnalyzerKind.Smart,
                "مشتری یا تأمین‌کننده‌ای برای ارزیابی ریسک ثبت نشده است.", missing, [AiNavigationTarget.Parties]);
        }

        var risky = new List<(string Name, string Role, int Score, string Reasons)>();

        foreach (var c in ds.Customers)
        {
            int score = 0;
            var reasons = new List<string>();
            var ar = ds.DocumentLinesInFy.Where(l => l.CustomerId == c.Id && l.Account.Code == "1210").Sum(l => l.Debit - l.Credit);
            if (c.CreditLimit > 0m && ar > c.CreditLimit)
            {
                score += 40;
                reasons.Add("عبور از سقف اعتبار");
            }
            else if (c.CreditLimit > 0m && ar >= c.CreditLimit * AiAnalysisRules.CreditLimitWarningRatio)
            {
                score += 20;
                reasons.Add("نزدیکی به سقف اعتبار");
            }

            var bounced = ds.ChecksInFy.Count(ch => ch.CustomerId == c.Id && ch.Status is CheckStatus.Returned or CheckStatus.Protested);
            if (bounced > 0)
            {
                score += Math.Min(45, bounced * 25);
                reasons.Add($"{AiAnalysisRules.FormatCount(bounced)} چک برگشتی/واخواست");
            }

            var salesSum = ds.SalesInvoicesInFy.Where(i => i.CustomerId == c.Id && i.Status == InvoiceStatus.Confirmed).Sum(i => i.Total);
            var retSum = ds.SalesReturnsInFy.Where(r => r.CustomerId == c.Id && r.Status == ReturnStatus.Confirmed).Sum(r => r.Total);
            if (salesSum > 0m && (retSum / salesSum) * 100m >= AiAnalysisRules.HighReturnRatePercent)
            {
                score += 20;
                reasons.Add($"برگشت بالا ({AiAnalysisRules.FormatPct(retSum / salesSum * 100m)})");
            }

            if (score > 0)
                risky.Add((c.Name, "مشتری", Math.Min(100, score), string.Join("، ", reasons)));
        }

        foreach (var s in ds.Suppliers)
        {
            int score = 0;
            var reasons = new List<string>();
            var pSum = ds.PurchaseInvoicesInFy.Where(i => i.SupplierId == s.Id && i.Status == InvoiceStatus.Confirmed).Sum(i => i.Total);
            var prSum = ds.PurchaseReturnsInFy.Where(r => r.SupplierId == s.Id && r.Status == ReturnStatus.Confirmed).Sum(r => r.Total);
            if (pSum > 0m && (prSum / pSum) * 100m >= AiAnalysisRules.HighReturnRatePercent)
            {
                score += 30;
                reasons.Add($"نرخ برگشت خرید بالا ({AiAnalysisRules.FormatPct(prSum / pSum * 100m)})");
            }

            var bounced = ds.ChecksInFy.Count(ch => ch.SupplierId == s.Id && ch.Status is CheckStatus.Returned or CheckStatus.Protested);
            if (bounced > 0)
            {
                score += 35;
                reasons.Add($"{AiAnalysisRules.FormatCount(bounced)} چک مشکل‌دار");
            }

            if (score > 0)
                risky.Add((s.Name, "تأمین‌کننده", Math.Min(100, score), string.Join("، ", reasons)));
        }

        var ordered = risky.OrderByDescending(x => x.Score).Take(AiAnalysisRules.TopDisplayItems).ToList();
        var highRiskCount = risky.Count(x => x.Score >= 40);

        var fRisk = ds.AddFact("smart.high_risk_parties", "ریسک اشخاص", "تعداد طرف‌حساب‌های پرریسک", highRiskCount, AiAnalysisRules.FormatCount(highRiskCount), "نفر", "CustomerSupplierRisk");
        factIds.Add(fRisk);
        stats.Add(new("risky_parties_total", "دارای شاخص ریسک", risky.Count, AiAnalysisRules.FormatCount(risky.Count), "نفر"));
        stats.Add(new("high_risk_count", "پرریسک (امتیاز ≥ ۴۰)", highRiskCount, AiAnalysisRules.FormatCount(highRiskCount), "نفر"));

        foreach (var r in ordered)
        {
            details.Add($"{r.Role} «{r.Name}» — امتیاز ریسک {AiAnalysisRules.FormatCount(r.Score)} از ۱۰۰ ({r.Reasons}).");
            if (r.Score >= 40)
                alerts.Add($"طرف‌حساب پرریسک: {r.Role} «{r.Name}» (امتیاز {AiAnalysisRules.FormatCount(r.Score)}): {r.Reasons}.");
        }

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.CustomerSupplierRisk,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.CustomerSupplierRisk).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = risky.Count == 0
                ? "هیچ مشتری یا تأمین‌کننده‌ای با نشانه‌های ریسک اعتباری/چکی شناسایی نشد."
                : $"{AiAnalysisRules.FormatCount(risky.Count)} طرف‌حساب دارای شاخص ریسک (از جمله {AiAnalysisRules.FormatCount(highRiskCount)} پرریسک).",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            Stats = stats,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Parties, AiNavigationTarget.Customers, AiNavigationTarget.Suppliers],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3. ProductCrossSell (real market-basket co-occurrence)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeProductCrossSell(AiAccountingDataset ds)
    {
        var confirmed = ds.SalesInvoicesInFy.Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        var multiLineInvoices = confirmed
            .Select(i => i.Lines.Select(l => l.ProductId).Distinct().OrderBy(id => id).ToList())
            .Where(ids => ids.Count >= 2)
            .ToList();

        if (multiLineInvoices.Count < AiAnalysisRules.CrossSellMinMultiLineInvoices)
        {
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.ProductCrossSell,
                Kind = AnalyzerKind.Smart,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ProductCrossSell).Title,
                Status = AnalyzerStatus.NotAvailable,
                DataCompleteness = AiDataCompleteness.Insufficient,
                UnavailableReason = $"برای استخراج الگوهای واقعی هم‌خریدی، حداقل {AiAnalysisRules.FormatCount(AiAnalysisRules.CrossSellMinMultiLineInvoices)} فاکتور فروش قطعی چندقلمی نیاز است (موجود: {AiAnalysisRules.FormatCount(multiLineInvoices.Count)}).",
                Summary = "داده کافی برای تحلیل هم‌خریدی و پیشنهاد فروش مکمل وجود ندارد.",
                MissingData = [$"تعداد فاکتورهای قطعی چندقلمی کمتر از آستانه ({AiAnalysisRules.FormatCount(AiAnalysisRules.CrossSellMinMultiLineInvoices)}) است."],
                RelatedPageRoutes = [AiNavigationTarget.Sales],
            };
        }

        var prodNames = ds.Products.ToDictionary(p => p.Id, p => p.Name);
        var productFreq = new Dictionary<int, int>();
        var pairFreq = new Dictionary<(int A, int B), int>();

        foreach (var basket in multiLineInvoices)
        {
            foreach (var pid in basket)
                productFreq[pid] = productFreq.GetValueOrDefault(pid) + 1;
            for (int i = 0; i < basket.Count; i++)
            {
                for (int j = i + 1; j < basket.Count; j++)
                {
                    var pair = (basket[i], basket[j]);
                    pairFreq[pair] = pairFreq.GetValueOrDefault(pair) + 1;
                }
            }
        }

        var totalBaskets = (decimal)multiLineInvoices.Count;
        var pairs = pairFreq
            .Where(kv => kv.Value >= AiAnalysisRules.CrossSellMinPairCoOccurrences)
            .Select(kv =>
            {
                var pA = productFreq[kv.Key.A] / totalBaskets;
                var pB = productFreq[kv.Key.B] / totalBaskets;
                var pAB = kv.Value / totalBaskets;
                var lift = (pA * pB) > 0m ? pAB / (pA * pB) : 0m;
                return new
                {
                    NameA = prodNames.TryGetValue(kv.Key.A, out var na) ? na : $"کالا #{kv.Key.A}",
                    NameB = prodNames.TryGetValue(kv.Key.B, out var nb) ? nb : $"کالا #{kv.Key.B}",
                    Count = kv.Value,
                    SupportPct = pAB * 100m,
                    Lift = lift,
                };
            })
            .OrderByDescending(x => x.Count)
            .ThenByDescending(x => x.Lift)
            .Take(AiAnalysisRules.CrossSellMaxPairs)
            .ToList();

        if (pairs.Count == 0)
        {
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.ProductCrossSell,
                Kind = AnalyzerKind.Smart,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ProductCrossSell).Title,
                Status = AnalyzerStatus.Insufficient,
                DataCompleteness = AiDataCompleteness.Insufficient,
                Summary = "در بین فاکتورهای چندقلمی موجود، هیچ زوج کالایی به حداقل تکرار هم‌خریدی نرسید.",
                RelatedPageRoutes = [AiNavigationTarget.Sales],
            };
        }

        var details = pairs.Select(p =>
            $"«{p.NameA}» + «{p.NameB}»: {AiAnalysisRules.FormatCount(p.Count)} بار هم‌خریدی (پشتیبانی: {AiAnalysisRules.FormatPct(p.SupportPct)} | Lift: {PersianNumberHelper.ToPersianDigits(decimal.Round(p.Lift, 2).ToString())}).").ToList();

        var fTop = ds.AddFact("smart.cross_sell_pairs", "فروش مکمل", "تعداد زوج کالاهای هم‌خرید شناسایی‌شده", pairs.Count, AiAnalysisRules.FormatCount(pairs.Count), "زوج", "ProductCrossSell");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ProductCrossSell,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ProductCrossSell).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"{AiAnalysisRules.FormatCount(pairs.Count)} الگوی هم‌خریدی واقعی از میان {AiAnalysisRules.FormatCount(multiLineInvoices.Count)} فاکتور چندقلمی استخراج شد.",
            Details = details,
            Recommendations = [$"پیشنهاد بسته ترکیبی (Bundle) برای «{pairs[0].NameA}» و «{pairs[0].NameB}» بر اساس بیشترین تکرار خرید مشترک."],
            Stats = [new("cross_sell_pairs", "زوج کالای هم‌خرید", pairs.Count, AiAnalysisRules.FormatCount(pairs.Count), "زوج")],
            SourceFactIds = [fTop],
            RelatedPageRoutes = [AiNavigationTarget.Sales, AiNavigationTarget.Inventory],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 4. SalesPerformance (uses real SellerPartyId & SaleType; no quota table!)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeSalesPerformance(AiAccountingDataset ds)
    {
        var confirmed = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        if (confirmed.Count == 0)
        {
            return FinancialAnalyzers.MakeInsufficient(AnalyzerKey.SalesPerformance, AnalyzerKind.Smart,
                "فاکتور فروش قطعی در این بازه برای ارزیابی عملکرد وجود ندارد.",
                ["هیچ فاکتور فروش قطعی در بازه انتخابی ثبت نشده است."], [AiNavigationTarget.Sales]);
        }

        var details = new List<string>();
        var missing = new List<string>
        {
            "جدول هدف/تارگت فروش (Sales Quota) در دیتابیس وجود ندارد؛ درصد تحقق هدف فروش قابل محاسبه نیست."
        };
        var charts = new List<AiChartSeries>();

        // Trend by Jalali month or day
        var periodDays = AiAnalysisRules.CalculatePeriodDays(ds.PeriodStart, ds.PeriodEnd);
        var trendPoints = periodDays <= 31
            ? confirmed.GroupBy(i => i.Date.Date).OrderBy(g => g.Key)
                .Select(g => new AiChartPoint(AiAnalysisRules.FormatJalali(g.Key), g.Sum(x => x.Total), AiAnalysisRules.BuildChartMoneyLabel(g.Sum(x => x.Total)))).ToList()
            : confirmed.GroupBy(i => { var (y, m, _) = PersianCalendarHelper.ToJalali(i.Date); return (y, m); })
                .OrderBy(g => g.Key.y).ThenBy(g => g.Key.m)
                .Select(g => new AiChartPoint(PersianNumberHelper.ToPersianDigits($"{g.Key.y:0000}/{g.Key.m:00}"), g.Sum(x => x.Total), AiAnalysisRules.BuildChartMoneyLabel(g.Sum(x => x.Total)))).ToList();

        if (trendPoints.Count > 1)
        {
            charts.Add(new AiChartSeries("sales_trend", "روند زمانی فروش قطعی (ریال)", "bar", "ریال", trendPoints));
        }

        var withSeller = confirmed.Where(i => i.SellerPartyId.HasValue).ToList();
        if (withSeller.Count > 0)
        {
            var bySeller = withSeller
                .GroupBy(i => i.SellerParty?.DisplayName ?? ds.ResolvePartyDisplayName(i.SellerPartyId, null, null))
                .Select(g => new { Name = g.Key, Total = g.Sum(x => x.Total), Count = g.Count() })
                .OrderByDescending(x => x.Total)
                .ToList();
            details.Add($"فروش دارای فروشنده مشخص: {AiAnalysisRules.FormatCount(withSeller.Count)} از {AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور.");
            foreach (var s in bySeller.Take(AiAnalysisRules.TopDisplayItems))
                details.Add($"فروشنده «{s.Name}»: {AiAnalysisRules.FormatCount(s.Count)} فاکتور، {AiAnalysisRules.FormatRial(s.Total)}.");
        }
        else
        {
            missing.Add("روی فاکتورهای این بازه فروشنده‌ای (SellerPartyId) انتخاب نشده است؛ مقایسه عملکرد فروشندگان غیرممکن است.");
        }

        var bySaleType = confirmed.Where(i => i.SaleTypeId.HasValue)
            .GroupBy(i => i.SaleType?.Name ?? ds.SaleTypes.FirstOrDefault(st => st.Id == i.SaleTypeId)?.Name ?? $"نوع #{i.SaleTypeId}")
            .Select(g => $"{g.Key}: {AiAnalysisRules.FormatRial(g.Sum(x => x.Total))}")
            .ToList();
        if (bySaleType.Count > 0)
            details.Add($"تفکیک بر اساس نوع فروش: {string.Join(" | ", bySaleType)}");

        var avgPerDay = confirmed.Sum(i => i.Total) / periodDays;
        details.Add($"میانگین فروش روزانه در بازه ({AiAnalysisRules.FormatCount(periodDays)} روز): {AiAnalysisRules.FormatRial(avgPerDay)}.");

        var fAvgDay = ds.AddFact("smart.sales_avg_per_day", "عملکرد فروش", "میانگین فروش روزانه", avgPerDay, AiAnalysisRules.FormatRial(avgPerDay), "ریال/روز", "SalesPerformance");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.SalesPerformance,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.SalesPerformance).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = $"میانگین فروش روزانه: {AiAnalysisRules.FormatRial(avgPerDay)} | فاکتورهای دارای فروشنده ثبت‌شده: {AiAnalysisRules.FormatCount(withSeller.Count)} از {AiAnalysisRules.FormatCount(confirmed.Count)}.",
            Details = details,
            MissingData = missing,
            Charts = charts,
            Stats = [new("avg_daily_sales", "میانگین فروش روزانه", avgPerDay, AiAnalysisRules.FormatRial(avgPerDay), "ریال/روز")],
            SourceFactIds = [fAvgDay],
            RelatedPageRoutes = [AiNavigationTarget.Sales],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 5. SmartInventory (velocity-based DaysOfCover; no supplier lead-time field)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeSmartInventory(AiAccountingDataset ds)
    {
        var tracked = ds.Products.Where(p => p.TrackInventory).ToList();
        if (tracked.Count == 0 || ds.InventoryMovementsUpToEnd.Count == 0)
        {
            return FinancialAnalyzers.MakeInsufficient(AnalyzerKey.SmartInventory, AnalyzerKind.Smart,
                "برای تحلیل سرعت گردش موجودی، کالا یا حرکت انبار کافی ثبت نشده است.",
                ["حرکت‌های انبار (InventoryMovements) برای محاسبه نرخ مصرف موجود نیستند."], [AiNavigationTarget.Inventory]);
        }

        var missing = new List<string>
        {
            "زمان تأمین تأمین‌کننده (Lead Time) در ساختار کالا/تأمین‌کننده ذخیره نمی‌شود؛ برآورد سفارش‌گذاری بر اساس نرخ خروج واقعی بازه و MinimumStock انجام شده است."
        };
        var details = new List<string>();
        var alerts = new List<string>();
        var recs = new List<string>();

        var periodDays = AiAnalysisRules.CalculatePeriodDays(ds.PeriodStart, ds.PeriodEnd);
        var stockByProduct = ds.InventoryMovementsUpToEnd
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));
        var issueByProduct = ds.InventoryMovementsInPeriod
            .Where(m => m.Type == InventoryMovementType.Issue)
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Quantity));

        var stockoutRisk = new List<(string Name, decimal Qty, decimal DaysLeft)>();
        var stagnant = new List<(string Name, decimal Qty, decimal Value)>();
        var overstock = new List<(string Name, decimal Qty, decimal DaysCover)>();

        foreach (var p in tracked)
        {
            var qty = stockByProduct.GetValueOrDefault(p.Id);
            var issued = issueByProduct.GetValueOrDefault(p.Id);
            if (qty > 0m && issued == 0m)
            {
                stagnant.Add((p.Name, qty, qty * p.AverageCost));
            }
            else if (qty > 0m && issued > 0m)
            {
                var dailyRate = issued / periodDays;
                if (dailyRate > 0m)
                {
                    var cover = qty / dailyRate;
                    if (cover <= AiAnalysisRules.LowStockCoverDays)
                        stockoutRisk.Add((p.Name, qty, cover));
                    else if (cover >= AiAnalysisRules.OverstockCoverDays)
                        overstock.Add((p.Name, qty, cover));
                }
            }
        }

        if (stockoutRisk.Count > 0)
        {
            alerts.Add($"{AiAnalysisRules.FormatCount(stockoutRisk.Count)} کالا در معرض اتمام موجودی در کمتر از {AiAnalysisRules.FormatCount((int)AiAnalysisRules.LowStockCoverDays)} روز آینده هستند.");
            details.Add($"در معرض اتمام: {string.Join("، ", stockoutRisk.OrderBy(x => x.DaysLeft).Take(5).Select(x => $"{x.Name} ({AiAnalysisRules.FormatQty(x.DaysLeft)} روز)"))}");
            recs.Add("سفارش خرید فوری برای کالاهای دارای پوشش کمتر از ۷ روز ثبت شود.");
        }
        if (stagnant.Count > 0)
        {
            var stagVal = stagnant.Sum(x => x.Value);
            details.Add($"کالاهای راکد (موجودی مثبت بدون خروج در بازه): {AiAnalysisRules.FormatCount(stagnant.Count)} قلم به ارزش تقریبی {AiAnalysisRules.FormatRial(stagVal)}.");
        }
        if (overstock.Count > 0)
        {
            details.Add($"کالاهای بیش‌موجودی (بیش از ۱۸۰ روز پوشش): {AiAnalysisRules.FormatCount(overstock.Count)} قلم.");
        }

        var fRisk = ds.AddFact("smart.inv_stockout_risk", "هوشمندی موجودی", "کالاهای در معرض اتمام", stockoutRisk.Count, AiAnalysisRules.FormatCount(stockoutRisk.Count), "قلم", "SmartInventory");
        var fStag = ds.AddFact("smart.inv_stagnant", "هوشمندی موجودی", "کالاهای راکد بازه", stagnant.Count, AiAnalysisRules.FormatCount(stagnant.Count), "قلم", "SmartInventory");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.SmartInventory,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.SmartInventory).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = $"در معرض اتمام: {AiAnalysisRules.FormatCount(stockoutRisk.Count)} | راکد: {AiAnalysisRules.FormatCount(stagnant.Count)} | بیش‌موجودی: {AiAnalysisRules.FormatCount(overstock.Count)}.",
            Details = details,
            Alerts = alerts,
            Recommendations = recs,
            MissingData = missing,
            Stats =
            [
                new("stockout_risk", "در معرض اتمام", stockoutRisk.Count, AiAnalysisRules.FormatCount(stockoutRisk.Count), "قلم"),
                new("stagnant_count", "کالاهای راکد", stagnant.Count, AiAnalysisRules.FormatCount(stagnant.Count), "قلم"),
                new("overstock_count", "بیش‌موجودی", overstock.Count, AiAnalysisRules.FormatCount(overstock.Count), "قلم"),
            ],
            SourceFactIds = [fRisk, fStag],
            RelatedPageRoutes = [AiNavigationTarget.Inventory, AiNavigationTarget.Purchases],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 6. CustomerProfitability (strictly gated by real UnitCost coverage)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeCustomerProfitability(AiAccountingDataset ds)
    {
        var confirmed = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        if (confirmed.Count == 0)
        {
            return FinancialAnalyzers.MakeInsufficient(AnalyzerKey.CustomerProfitability, AnalyzerKind.Smart,
                "فاکتور فروش قطعی برای محاسبه سودآوری مشتریان در این بازه وجود ندارد.",
                ["هیچ فاکتور فروش قطعی در بازه انتخابی ثبت نشده است."], [AiNavigationTarget.Sales]);
        }

        var allLines = confirmed.SelectMany(i => i.Lines).ToList();
        var withCost = allLines.Count(l => l.UnitCost > 0m);
        var coveragePct = allLines.Count > 0 ? (decimal)withCost / allLines.Count * 100m : 0m;

        if (withCost == 0)
        {
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.CustomerProfitability,
                Kind = AnalyzerKind.Smart,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.CustomerProfitability).Title,
                Status = AnalyzerStatus.NotAvailable,
                DataCompleteness = AiDataCompleteness.Insufficient,
                UnavailableReason = "روی هیچ‌یک از ردیف‌های فاکتور فروش این بازه بهای تمام‌شده (UnitCost) ثبت نشده است؛ برای جلوگیری از گزارش سود ۱۰۰ درصدی غیرواقعی، تحلیل متوقف شد.",
                Summary = "بهای تمام‌شده کالا در ردیف‌های فروش موجود نیست؛ سودآوری مشتریان قابل محاسبه نیست.",
                MissingData = ["فیلد UnitCost روی ردیف‌های فروش صفر است."],
                RelatedPageRoutes = [AiNavigationTarget.Inventory, AiNavigationTarget.Purchases],
            };
        }

        var returnsByCust = ds.SalesReturnsInPeriod
            .Where(r => r.Status == ReturnStatus.Confirmed)
            .GroupBy(r => r.CustomerId)
            .ToDictionary(g => g.Key, g => (
                NetRev: g.Sum(r => r.SubTotalAfterLineDiscounts - r.Discount),
                Cost: g.Sum(r => r.TotalCost)));

        var rows = confirmed
            .GroupBy(i => i.CustomerId)
            .Select(g =>
            {
                var name = g.First().Customer?.Name ?? $"مشتری #{g.Key}";
                var rev = g.Sum(i => i.SubTotalAfterLineDiscounts - i.Discount);
                var cost = g.Sum(i => i.TotalCost);
                if (returnsByCust.TryGetValue(g.Key, out var ret))
                {
                    rev -= ret.NetRev;
                    cost -= ret.Cost;
                }
                var profit = rev - cost;
                var margin = rev > 0m ? (profit / rev) * 100m : 0m;
                return new { Name = name, Revenue = rev, Cost = cost, Profit = profit, Margin = margin };
            })
            .OrderByDescending(x => x.Profit)
            .ToList();

        var isPartial = coveragePct < AiAnalysisRules.MinimumUnitCostCoveragePercent;
        var missing = new List<string>();
        if (isPartial)
            missing.Add($"بهای تمام‌شده (UnitCost) فقط در {AiAnalysisRules.FormatPct(coveragePct)} از ردیف‌های فروش ثبت شده است؛ نتایج سودآوری جزئی هستند.");

        var details = rows.Take(AiAnalysisRules.TopDisplayItems)
            .Select(r => $"«{r.Name}»: سود ناخالص {AiAnalysisRules.FormatRial(r.Profit)} از فروش خالص {AiAnalysisRules.FormatRial(r.Revenue)} (حاشیه: {AiAnalysisRules.FormatPct(r.Margin)}).")
            .ToList();

        var alerts = new List<string>();
        var negativeProfit = rows.Where(r => r.Profit < 0m).ToList();
        if (negativeProfit.Count > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(negativeProfit.Count)} مشتری در این بازه دارای سود ناخالص منفی هستند (ضررده).");

        var totalProfit = rows.Sum(r => r.Profit);
        var fProf = ds.AddFact("smart.customer_profit_total", "سودآوری مشتریان", "جمع سود ناخالص مشتریان", totalProfit, AiAnalysisRules.FormatRial(totalProfit), "ریال", "CustomerProfitability");

        var chart = new AiChartSeries(
            "top_profitable_customers", "پرسودترین مشتریان بازه (سود ناخالص - ریال)", "horizontal_bar", "ریال",
            rows.Take(AiAnalysisRules.TopDisplayItems).Select(r => new AiChartPoint(r.Name, r.Profit, AiAnalysisRules.BuildChartMoneyLabel(r.Profit))).ToList());

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.CustomerProfitability,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.CustomerProfitability).Title,
            Status = isPartial ? AnalyzerStatus.Partial : AnalyzerStatus.Complete,
            DataCompleteness = isPartial ? AiDataCompleteness.Partial : AiDataCompleteness.Complete,
            Summary = $"پرسودترین مشتری: «{rows[0].Name}» ({AiAnalysisRules.FormatRial(rows[0].Profit)}) | پوشش بهای تمام‌شده: {AiAnalysisRules.FormatPct(coveragePct)}.",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            Charts = [chart],
            Stats =
            [
                new("cost_coverage_pct", "پوشش UnitCost", decimal.Round(coveragePct, 1), AiAnalysisRules.FormatPct(coveragePct), "٪"),
                new("total_customer_profit", "جمع سود ناخالص مشتریان", totalProfit, AiAnalysisRules.FormatRial(totalProfit), "ریال"),
                new("loss_customers", "مشتریان با حاشیه منفی", negativeProfit.Count, AiAnalysisRules.FormatCount(negativeProfit.Count), "نفر"),
            ],
            SourceFactIds = [fProf],
            RelatedPageRoutes = [AiNavigationTarget.Customers, AiNavigationTarget.Sales],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 7. FinancialCalendar (upcoming 30/60/90 days from real Checks & Proformas)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeFinancialCalendar(AiAccountingDataset ds)
    {
        var today = ds.ReferenceToday;
        var d30 = today.AddDays(AiAnalysisRules.CalendarShortDays);
        var d60 = today.AddDays(AiAnalysisRules.CalendarMediumDays);
        var d90 = today.AddDays(AiAnalysisRules.CalendarLongDays);

        var openChecks = ds.ChecksInFy.Where(c => c.Status is CheckStatus.InHand or CheckStatus.Deposited).ToList();
        var recv30 = openChecks.Where(c => c.Type == CheckType.Received && c.DueDate.Date >= today && c.DueDate.Date <= d30).Sum(c => c.Amount);
        var pay30 = openChecks.Where(c => c.Type == CheckType.Payable && c.DueDate.Date >= today && c.DueDate.Date <= d30).Sum(c => c.Amount);
        var recv60 = openChecks.Where(c => c.Type == CheckType.Received && c.DueDate.Date > d30 && c.DueDate.Date <= d60).Sum(c => c.Amount);
        var pay60 = openChecks.Where(c => c.Type == CheckType.Payable && c.DueDate.Date > d30 && c.DueDate.Date <= d60).Sum(c => c.Amount);
        var recv90 = openChecks.Where(c => c.Type == CheckType.Received && c.DueDate.Date > d60 && c.DueDate.Date <= d90).Sum(c => c.Amount);
        var pay90 = openChecks.Where(c => c.Type == CheckType.Payable && c.DueDate.Date > d60 && c.DueDate.Date <= d90).Sum(c => c.Amount);

        var expiringSalesPf = ds.SalesProformasInFy
            .Count(p => p.Status == ProformaStatus.Registered && p.ValidUntil.Date >= today && p.ValidUntil.Date <= d30);
        var expiringPurchPf = ds.PurchaseProformasInFy
            .Count(p => p.Status == ProformaStatus.Registered && p.ValidUntil.Date >= today && p.ValidUntil.Date <= d30);

        var missing = new List<string>
        {
            "تعهدات دوره‌ای (حقوق، اجاره، اقساط) و تاریخ سررسید فاکتورهای اعتباری در دیتابیس ثبت نمی‌شوند؛ تقویم مالی مبتنی بر چک‌های سررسیددار و انقضای پیش‌فاکتورها است."
        };
        var details = new List<string>
        {
            $"۳۰ روز آینده: چک دریافتی {AiAnalysisRules.FormatRial(recv30)} | چک پرداختی {AiAnalysisRules.FormatRial(pay30)} (خالص: {AiAnalysisRules.FormatRial(recv30 - pay30)}).",
            $"۳۱ تا ۶۰ روز آینده: چک دریافتی {AiAnalysisRules.FormatRial(recv60)} | چک پرداختی {AiAnalysisRules.FormatRial(pay60)}.",
            $"۶۱ تا ۹۰ روز آینده: چک دریافتی {AiAnalysisRules.FormatRial(recv90)} | چک پرداختی {AiAnalysisRules.FormatRial(pay90)}.",
        };
        if (expiringSalesPf > 0 || expiringPurchPf > 0)
            details.Add($"پیش‌فاکتورهای نزدیک به انقضا (۳۰ روز آینده): {AiAnalysisRules.FormatCount(expiringSalesPf)} فروش | {AiAnalysisRules.FormatCount(expiringPurchPf)} خرید.");

        var alerts = new List<string>();
        if (pay30 > recv30)
            alerts.Add($"در ۳۰ روز آینده تعهد چک پرداختی ({AiAnalysisRules.FormatRial(pay30)}) بیشتر از چک دریافتی ({AiAnalysisRules.FormatRial(recv30)}) است.");

        var fNet30 = ds.AddFact("smart.cal_net_30", "تقویم مالی", "خالص چک‌های سررسیددار ۳۰ روز آینده", recv30 - pay30, AiAnalysisRules.FormatRial(recv30 - pay30), "ریال", "FinancialCalendar");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.FinancialCalendar,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.FinancialCalendar).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = $"خالص جریان چک ۳۰ روز آینده: {AiAnalysisRules.FormatRial(recv30 - pay30)} | پیش‌فاکتور در آستانه انقضا: {AiAnalysisRules.FormatCount(expiringSalesPf + expiringPurchPf)}.",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            Stats =
            [
                new("net_check_30", "خالص چک ۳۰ روز", recv30 - pay30, AiAnalysisRules.FormatRial(recv30 - pay30), "ریال"),
                new("net_check_60", "خالص چک ۳۱-۶۰ روز", recv60 - pay60, AiAnalysisRules.FormatRial(recv60 - pay60), "ریال"),
                new("net_check_90", "خالص چک ۶۱-۹۰ روز", recv90 - pay90, AiAnalysisRules.FormatRial(recv90 - pay90), "ریال"),
            ],
            SourceFactIds = [fNet30],
            RelatedPageRoutes = [AiNavigationTarget.Checks],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 8. ProformaConversion (real conversion rate & lead days)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeProformaConversion(AiAccountingDataset ds)
    {
        var sp = ds.SalesProformasInFy.Where(p => p.Status != ProformaStatus.Draft).ToList();
        var pp = ds.PurchaseProformasInFy.Where(p => p.Status != ProformaStatus.Draft).ToList();

        if (sp.Count == 0 && pp.Count == 0)
        {
            return FinancialAnalyzers.MakeInsufficient(AnalyzerKey.ProformaConversion, AnalyzerKind.Smart,
                "پیش‌فاکتور ثبت‌شده‌ای برای محاسبه نرخ تبدیل در این سال مالی وجود ندارد.",
                ["هیچ پیش‌فاکتور فروش یا خریدی ثبت نشده است."], [AiNavigationTarget.Sales]);
        }

        var spConv = sp.Where(p => p.Status == ProformaStatus.Converted).ToList();
        var spRate = sp.Count > 0 ? (decimal)spConv.Count / sp.Count * 100m : 0m;
        var spAvgDays = spConv.Where(p => p.ConvertedAt.HasValue).Select(p => Math.Max(0, (p.ConvertedAt!.Value.Date - p.IssueDate.Date).TotalDays)).DefaultIfEmpty(0).Average();

        var ppConv = pp.Where(p => p.Status == ProformaStatus.Converted).ToList();
        var ppRate = pp.Count > 0 ? (decimal)ppConv.Count / pp.Count * 100m : 0m;

        var details = new List<string>();
        if (sp.Count > 0)
            details.Add($"فروش: {AiAnalysisRules.FormatCount(spConv.Count)} از {AiAnalysisRules.FormatCount(sp.Count)} پیش‌فاکتور تبدیل شده ({AiAnalysisRules.FormatPct(spRate)}) | ارزش تبدیل‌شده: {AiAnalysisRules.FormatRial(spConv.Sum(x => x.Total))} | منقضی: {AiAnalysisRules.FormatCount(sp.Count(x => x.Status == ProformaStatus.Expired))} | میانگین زمان تبدیل: {PersianNumberHelper.ToPersianDigits(Math.Round(spAvgDays, 1).ToString())} روز.");
        if (pp.Count > 0)
            details.Add($"خرید: {AiAnalysisRules.FormatCount(ppConv.Count)} از {AiAnalysisRules.FormatCount(pp.Count)} پیش‌فاکتور تبدیل شده ({AiAnalysisRules.FormatPct(ppRate)}).");

        var fRate = ds.AddFact("smart.proforma_conv_rate", "تبدیل پیش‌فاکتور", "نرخ تبدیل پیش‌فاکتور فروش", decimal.Round(spRate, 1), AiAnalysisRules.FormatPct(spRate), "٪", "ProformaConversion");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ProformaConversion,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ProformaConversion).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"نرخ تبدیل پیش‌فاکتور فروش: {AiAnalysisRules.FormatPct(spRate)} | پیش‌فاکتور خرید: {AiAnalysisRules.FormatPct(ppRate)}.",
            Details = details,
            Stats =
            [
                new("sales_conv_rate", "نرخ تبدیل فروش", decimal.Round(spRate, 1), AiAnalysisRules.FormatPct(spRate), "٪"),
                new("purchase_conv_rate", "نرخ تبدیل خرید", decimal.Round(ppRate, 1), AiAnalysisRules.FormatPct(ppRate), "٪"),
            ],
            SourceFactIds = [fRate],
            RelatedPageRoutes = [AiNavigationTarget.Sales, AiNavigationTarget.Purchases],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 9. CashflowIntelligence (real treasury + contractual checks; no fake forecast)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeCashflowIntelligence(AiAccountingDataset ds)
    {
        var currentCash = ds.SumTreasuryByType(TreasuryAccountType.Cash);
        var currentBank = ds.SumTreasuryByType(TreasuryAccountType.Bank);
        var totalLiquidity = currentCash + currentBank;

        var extIn = ds.ReceiptsInPeriod.Where(r => !r.IsCancelled && string.IsNullOrEmpty(r.TransferGroupId)).Sum(r => r.Amount);
        var extOut = ds.PaymentsInPeriod.Where(p => !p.IsCancelled && string.IsNullOrEmpty(p.TransferGroupId)).Sum(p => p.Amount);
        var netHist = extIn - extOut;

        var today = ds.ReferenceToday;
        var d30 = today.AddDays(AiAnalysisRules.CalendarShortDays);
        var d90 = today.AddDays(AiAnalysisRules.CalendarLongDays);

        var openChecks = ds.ChecksInFy.Where(c => c.Status is CheckStatus.InHand or CheckStatus.Deposited).ToList();
        var checkNet30 = openChecks.Where(c => c.DueDate.Date >= today && c.DueDate.Date <= d30)
            .Sum(c => c.Type == CheckType.Received ? c.Amount : -c.Amount);
        var checkNet90 = openChecks.Where(c => c.DueDate.Date >= today && c.DueDate.Date <= d90)
            .Sum(c => c.Type == CheckType.Received ? c.Amount : -c.Amount);

        var projected30 = totalLiquidity + checkNet30;
        var projected90 = totalLiquidity + checkNet90;

        var alerts = new List<string>();
        if (projected30 < 0m)
            alerts.Add($"تراز نقدینگی قراردادی ۳۰ روز آینده (موجودی فعلی + چک‌های ثبت‌شده) منفی است: {AiAnalysisRules.FormatRial(projected30)}.");
        if (projected90 < 0m)
            alerts.Add($"تراز نقدینگی قراردادی ۹۰ روز آینده منفی است: {AiAnalysisRules.FormatRial(projected90)}.");

        var missing = new List<string>
        {
            "فروش، خرید و هزینه‌های آتی ثبت‌نشده در محاسبه لحاظ نمی‌شوند؛ تراز آتی صرفاً بر مبنای موجودی فعلی خزانه و چک‌های ثبت‌شده است (بدون پیش‌بینی فرضی)."
        };

        var details = new List<string>
        {
            $"موجودی فعلی خزانه: {AiAnalysisRules.FormatRial(totalLiquidity)} (صندوق: {AiAnalysisRules.FormatRial(currentCash)} | بانک: {AiAnalysisRules.FormatRial(currentBank)}).",
            $"جریان نقد واقعی بازه (بدون انتقال داخلی): ورودی {AiAnalysisRules.FormatRial(extIn)} | خروجی {AiAnalysisRules.FormatRial(extOut)} | خالص {AiAnalysisRules.FormatRial(netHist)}.",
            $"نقدینگی قراردادی با لحاظ چک‌های باز تا ۳۰ روز: {AiAnalysisRules.FormatRial(projected30)} | تا ۹۰ روز: {AiAnalysisRules.FormatRial(projected90)}.",
        };

        var fLiq = ds.AddFact("smart.total_liquidity", "هوشمندی نقدینگی", "نقدینگی فعلی (صندوق + بانک)", totalLiquidity, AiAnalysisRules.FormatRial(totalLiquidity), "ریال", "CashflowIntelligence");
        var fProj30 = ds.AddFact("smart.projected_30", "هوشمندی نقدینگی", "تراز نقدینگی قراردادی ۳۰ روز", projected30, AiAnalysisRules.FormatRial(projected30), "ریال", "CashflowIntelligence");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.CashflowIntelligence,
            Kind = AnalyzerKind.Smart,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.CashflowIntelligence).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = $"نقدینگی فعلی: {AiAnalysisRules.FormatRial(totalLiquidity)} | خالص جریان بازه: {AiAnalysisRules.FormatRial(netHist)} | تراز قراردادی ۳۰ روز: {AiAnalysisRules.FormatRial(projected30)}.",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            KpiCards = [new(fLiq, "نقدینگی فعلی (صندوق + بانک)", AiAnalysisRules.FormatRial(totalLiquidity), null, totalLiquidity >= 0m ? "primary" : "danger")],
            Stats =
            [
                new("total_liquidity", "نقدینگی فعلی", totalLiquidity, AiAnalysisRules.FormatRial(totalLiquidity), "ریال"),
                new("net_hist_flow", "خالص جریان نقد بازه", netHist, AiAnalysisRules.FormatRial(netHist), "ریال"),
                new("projected_30", "تراز قراردادی ۳۰ روز", projected30, AiAnalysisRules.FormatRial(projected30), "ریال"),
                new("projected_90", "تراز قراردادی ۹۰ روز", projected90, AiAnalysisRules.FormatRial(projected90), "ریال"),
            ],
            SourceFactIds = [fLiq, fProj30],
            RelatedPageRoutes = [AiNavigationTarget.Treasury, AiNavigationTarget.Banks, AiNavigationTarget.Checks],
        };
    }
}
