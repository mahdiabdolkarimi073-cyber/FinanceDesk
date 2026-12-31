using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Application;

/// <summary>
/// The 13 deterministic financial analyzers ported and localized from the reference architecture
/// directly onto NovinAccounting's real SQLite schema (EF Core AsNoTracking, zero LLM, zero truncation).
/// </summary>
public static class FinancialAnalyzers
{
    public static AnalysisResult Run(AnalyzerKey key, AiAccountingDataset ds) => key switch
    {
        AnalyzerKey.FinancialOverview => AnalyzeFinancialOverview(ds),
        AnalyzerKey.SalesAnalysis => AnalyzeSales(ds),
        AnalyzerKey.PurchaseAnalysis => AnalyzePurchases(ds),
        AnalyzerKey.PaymentReceiptAnalysis => AnalyzePaymentsReceipts(ds),
        AnalyzerKey.ChequeAnalysis => AnalyzeChecks(ds),
        AnalyzerKey.BankAnalysis => AnalyzeBanks(ds),
        AnalyzerKey.CashierAnalysis => AnalyzeCashiers(ds),
        AnalyzerKey.ReceivablesPayablesAnalysis => AnalyzeReceivablesPayables(ds),
        AnalyzerKey.AccountingAnalysis => AnalyzeAccounting(ds),
        AnalyzerKey.PartyAnalysis => AnalyzeParties(ds),
        AnalyzerKey.ExpenseIncomeAnalysis => AnalyzeExpenseIncome(ds),
        AnalyzerKey.InventoryAnalysis => AnalyzeInventory(ds),
        AnalyzerKey.ProformaAndReturnsAnalysis => AnalyzeProformasAndReturns(ds),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "تحلیل‌گر مالی ناشناخته است."),
    };

    // ─────────────────────────────────────────────────────────────────────────
    // 1. FinancialOverview
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeFinancialOverview(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var recs = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();
        var charts = new List<AiChartSeries>();

        var hasData = ds.DocumentsInFy.Count > 0 || ds.Accounts.Any(a => a.OpeningDebit != 0m || a.OpeningCredit != 0m);
        if (!hasData)
        {
            missing.Add("هیچ سند حسابداری یا مانده اول دوره در این سال مالی ثبت نشده است.");
            return MakeInsufficient(AnalyzerKey.FinancialOverview, AnalyzerKind.Financial,
                "برای تولید تصویر وضعیت کلی مالی، هنوز سند حسابداری یا مانده افتتاحیه‌ای ثبت نشده است.",
                missing, [AiNavigationTarget.Documents, AiNavigationTarget.Accounts]);
        }

        var totalAssets = ds.BalanceSheetAssets.Sum(a => a.Amount);
        var totalLiabilities = ds.BalanceSheetLiabilities.Sum(l => l.Amount);
        var totalEquity = ds.BalanceSheetEquity.Sum(e => e.Amount);
        var netProfit = ds.BalanceSheetNetProfit;
        var eqCheckDiff = totalAssets - (totalLiabilities + totalEquity + netProfit);

        var salesRev = ds.ProfitAndLoss.FirstOrDefault(r => r.Label == "درآمد فروش")?.Amount ?? 0m;
        var grossProfit = ds.ProfitAndLoss.FirstOrDefault(r => r.Label == "سود ناخالص")?.Amount ?? 0m;
        var operatingProfit = ds.ProfitAndLoss.FirstOrDefault(r => r.Label == "سود عملیاتی")?.Amount ?? 0m;
        var cogs = Math.Abs(ds.ProfitAndLoss.FirstOrDefault(r => r.Label == "بهای تمام‌شده کالای فروش رفته")?.Amount ?? 0m);

        var fAssets = ds.AddFact("fin.total_assets", "ترازنامه", "جمع دارایی‌ها", totalAssets, AiAnalysisRules.FormatRial(totalAssets), "ریال", "ReportService.GetBalanceSheet");
        var fLiab = ds.AddFact("fin.total_liabilities", "ترازنامه", "جمع بدهی‌ها", totalLiabilities, AiAnalysisRules.FormatRial(totalLiabilities), "ریال", "ReportService.GetBalanceSheet");
        var fEq = ds.AddFact("fin.total_equity", "ترازنامه", "حقوق صاحبان سهام", totalEquity, AiAnalysisRules.FormatRial(totalEquity), "ریال", "ReportService.GetBalanceSheet");
        var fNp = ds.AddFact("fin.net_profit", "سود و زیان", "سود (زیان) خالص", netProfit, AiAnalysisRules.FormatRial(netProfit), "ریال", "ReportService.GetProfitAndLoss");
        var fGp = ds.AddFact("fin.gross_profit", "سود و زیان", "سود ناخالص", grossProfit, AiAnalysisRules.FormatRial(grossProfit), "ریال", "ReportService.GetProfitAndLoss");
        var fRev = ds.AddFact("fin.sales_revenue", "سود و زیان", "درآمد فروش (دفتر کل)", salesRev, AiAnalysisRules.FormatRial(salesRev), "ریال", "ReportService.GetProfitAndLoss");
        factIds.AddRange([fAssets, fLiab, fEq, fNp, fGp, fRev]);

        stats.Add(new("total_assets", "جمع دارایی‌ها", totalAssets, AiAnalysisRules.FormatRial(totalAssets), "ریال"));
        stats.Add(new("total_liabilities", "جمع بدهی‌ها", totalLiabilities, AiAnalysisRules.FormatRial(totalLiabilities), "ریال"));
        stats.Add(new("total_equity", "حقوق صاحبان سهام", totalEquity, AiAnalysisRules.FormatRial(totalEquity), "ریال"));
        stats.Add(new("sales_revenue", "درآمد فروش", salesRev, AiAnalysisRules.FormatRial(salesRev), "ریال"));
        stats.Add(new("gross_profit", "سود ناخالص", grossProfit, AiAnalysisRules.FormatRial(grossProfit), "ریال"));
        stats.Add(new("operating_profit", "سود عملیاتی", operatingProfit, AiAnalysisRules.FormatRial(operatingProfit), "ریال"));
        stats.Add(new("net_profit", "سود (زیان) خالص", netProfit, AiAnalysisRules.FormatRial(netProfit), "ریال"));

        kpis.Add(new(fAssets, "جمع دارایی‌ها", AiAnalysisRules.FormatRial(totalAssets), null, "primary"));
        kpis.Add(new(fLiab, "جمع بدهی‌ها", AiAnalysisRules.FormatRial(totalLiabilities), null, "warning"));
        kpis.Add(new(fEq, "حقوق صاحبان سهام", AiAnalysisRules.FormatRial(totalEquity), null, "neutral"));
        kpis.Add(new(fNp, netProfit >= 0m ? "سود خالص سال مالی" : "زیان خالص سال مالی", AiAnalysisRules.FormatRial(netProfit), null, netProfit >= 0m ? "positive" : "danger"));

        details.Add($"جمع دارایی‌ها {AiAnalysisRules.FormatRial(totalAssets)}، جمع بدهی‌ها {AiAnalysisRules.FormatRial(totalLiabilities)} و حقوق صاحبان سهام (بدون سود دوره) {AiAnalysisRules.FormatRial(totalEquity)} است.");
        details.Add($"درآمد فروش دفتر کل {AiAnalysisRules.FormatRial(salesRev)}، بهای تمام‌شده کالای فروش‌رفته {AiAnalysisRules.FormatRial(cogs)} و سود ناخالص {AiAnalysisRules.FormatRial(grossProfit)} است.");

        if (salesRev > 0m)
        {
            var grossMargin = (grossProfit / salesRev) * 100m;
            var netMargin = (netProfit / salesRev) * 100m;
            details.Add($"حاشیه سود ناخالص {AiAnalysisRules.FormatPct(grossMargin)} و حاشیه سود خالص {AiAnalysisRules.FormatPct(netMargin)} محاسبه شد.");
            stats.Add(new("gross_margin_pct", "حاشیه سود ناخالص", decimal.Round(grossMargin, 2), AiAnalysisRules.FormatPct(grossMargin), "٪"));
            stats.Add(new("net_margin_pct", "حاشیه سود خالص", decimal.Round(netMargin, 2), AiAnalysisRules.FormatPct(netMargin), "٪"));
        }

        if (Math.Abs(eqCheckDiff) > 1m)
        {
            alerts.Add($"معادله اساسی ترازنامه (A = L + E + NP) دارای اختلاف {AiAnalysisRules.FormatRial(eqCheckDiff)} است؛ اسناد نامتوازن یا مانده افتتاحیه بررسی شوند.");
        }
        else
        {
            positives.Add("معادله ترازنامه (دارایی = بدهی + حقوق صاحبان سهام + سود دوره) کاملاً متوازن است.");
        }

        if (netProfit < 0m)
        {
            alerts.Add($"دوره جاری با زیان خالص {AiAnalysisRules.FormatRial(Math.Abs(netProfit))} مواجه است.");
            recs.Add("ساختار هزینه‌های عملیاتی و بهای تمام‌شده را با صورت سود و زیان تطبیق دهید.");
        }
        else if (netProfit > 0m)
        {
            positives.Add($"سال مالی تا این لحظه دارای سود خالص {AiAnalysisRules.FormatRial(netProfit)} است.");
        }

        if (totalAssets > 0m && totalLiabilities / totalAssets > 0.7m)
        {
            alerts.Add($"نسبت بدهی به دارایی {AiAnalysisRules.FormatPct((totalLiabilities / totalAssets) * 100m)} است که نشان‌دهنده اهرم مالی بالاست.");
        }

        if (ds.PreviousYearNetProfit.HasValue && ds.PreviousFiscalYear is not null)
        {
            var prevNp = ds.PreviousYearNetProfit.Value;
            var diff = netProfit - prevNp;
            var fPrevNp = ds.AddFact("fin.prev_fy_net_profit", "مقایسه چندساله", $"سود خالص {ds.PreviousFiscalYear.Title}", prevNp, AiAnalysisRules.FormatRial(prevNp), "ریال", "ReportService.GetProfitAndLoss");
            factIds.Add(fPrevNp);
            details.Add($"مقایسه با {ds.PreviousFiscalYear.Title}: سود خالص سال قبل {AiAnalysisRules.FormatRial(prevNp)} (تغییر: {AiAnalysisRules.FormatRial(diff)}).");
            if (ds.PreviousYearSalesRevenue.HasValue && ds.PreviousYearSalesRevenue.Value > 0m && salesRev > 0m)
            {
                var growth = ((salesRev - ds.PreviousYearSalesRevenue.Value) / ds.PreviousYearSalesRevenue.Value) * 100m;
                details.Add($"تغییر درآمد فروش نسبت به سال مالی قبل: {AiAnalysisRules.FormatPct(growth)}.");
            }
        }
        else
        {
            missing.Add("سال مالی قبلی برای مقایسه چندساله در پایگاه داده وجود ندارد.");
        }

        var tbDebit = ds.TrialBalance.Sum(r => r.BalanceDebit);
        var tbCredit = ds.TrialBalance.Sum(r => r.BalanceCredit);
        if (Math.Abs(tbDebit - tbCredit) > 1m)
        {
            alerts.Add($"تراز آزمایشی دارای اختلاف مانده بدهکار/بستانکار به مبلغ {AiAnalysisRules.FormatRial(tbDebit - tbCredit)} است.");
        }

        charts.Add(new AiChartSeries(
            "bs_summary", "ترکیب کلان ترازنامه (ریال)", "bar", "ریال",
            [
                new("دارایی‌ها", totalAssets, AiAnalysisRules.BuildChartMoneyLabel(totalAssets), fAssets),
                new("بدهی‌ها", totalLiabilities, AiAnalysisRules.BuildChartMoneyLabel(totalLiabilities), fLiab),
                new("حقوق صاحبان سهام", totalEquity, AiAnalysisRules.BuildChartMoneyLabel(totalEquity), fEq),
                new("سود (زیان) خالص", netProfit, AiAnalysisRules.BuildChartMoneyLabel(netProfit), fNp),
            ]));

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.FinancialOverview,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.FinancialOverview).Title,
            Status = missing.Count == 0 || (ds.PreviousFiscalYear is null && missing.Count == 1) ? AnalyzerStatus.Complete : AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"وضعیت کلی {ds.FiscalYear.Title}: دارایی {AiAnalysisRules.FormatRial(totalAssets)}، بدهی {AiAnalysisRules.FormatRial(totalLiabilities)} و سود/زیان خالص {AiAnalysisRules.FormatRial(netProfit)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Recommendations = recs,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Reports, AiNavigationTarget.Documents, AiNavigationTarget.Accounts],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 2. SalesAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeSales(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var recs = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();
        var charts = new List<AiChartSeries>();

        var confirmed = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        var drafts = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Draft).ToList();
        var suspended = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Suspended).ToList();
        var cancelled = ds.SalesInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Cancelled).ToList();
        var confirmedReturns = ds.SalesReturnsInPeriod.Where(r => r.Status == ReturnStatus.Confirmed).ToList();

        if (confirmed.Count == 0 && confirmedReturns.Count == 0)
        {
            var note = drafts.Count > 0 || suspended.Count > 0
                ? $"هیچ فاکتور فروش قطعی ثبت نشده است، اما {AiAnalysisRules.FormatCount(drafts.Count)} پیش‌نویس و {AiAnalysisRules.FormatCount(suspended.Count)} فاکتور معلق وجود دارد."
                : "در این بازه زمانی هیچ فاکتور فروش قطعی ثبت نشده است (مقدار واقعی فروش صفر یا بدون ثبت فاکتور).";
            missing.Add(note);
            var fZero = ds.AddFact("sales.confirmed_count", "فروش", "تعداد فاکتور فروش قطعی", 0m, "۰", "فاکتور", "SalesInvoices", true);
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.SalesAnalysis,
                Kind = AnalyzerKind.Financial,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.SalesAnalysis).Title,
                Status = ds.SalesInvoicesInFy.Count == 0 ? AnalyzerStatus.Insufficient : AnalyzerStatus.Complete,
                DataCompleteness = ds.SalesInvoicesInFy.Count == 0 ? AiDataCompleteness.Insufficient : AiDataCompleteness.Complete,
                Summary = note,
                Details = [$"پیش‌نویس: {AiAnalysisRules.FormatCount(drafts.Count)} | معلق: {AiAnalysisRules.FormatCount(suspended.Count)} | لغوشده: {AiAnalysisRules.FormatCount(cancelled.Count)}"],
                MissingData = missing,
                Stats = [new("confirmed_count", "فاکتور قطعی", 0m, "۰", "فاکتور")],
                KpiCards = [new(fZero, "فروش قطعی بازه", AiAnalysisRules.FormatRial(0m), "بدون فاکتور قطعی", "neutral")],
                SourceFactIds = [fZero],
                RelatedPageRoutes = [AiNavigationTarget.Sales],
            };
        }

        // Exact untruncated sums over all confirmed invoices & returns (Lines are eager-loaded!)
        var grossSales = confirmed.Sum(i => i.Total);
        var salesBeforeTax = confirmed.Sum(i => i.SubTotalAfterLineDiscounts - i.Discount);
        var totalDiscounts = confirmed.Sum(i => i.TotalDiscount);
        var totalTax = confirmed.Sum(i => i.TaxAmount + i.DutiesAmount);
        var totalShipping = confirmed.Sum(i => i.ShippingCost + i.OtherCharges);
        var totalCost = confirmed.Sum(i => i.TotalCost);
        var returnsTotal = confirmedReturns.Sum(r => r.Total);
        var returnsCost = confirmedReturns.Sum(r => r.TotalCost);
        var netSales = grossSales - returnsTotal;
        var netProfitEst = (salesBeforeTax - confirmedReturns.Sum(r => r.SubTotalAfterLineDiscounts - r.Discount)) - (totalCost - returnsCost);
        var avgInvoice = confirmed.Count > 0 ? grossSales / confirmed.Count : 0m;

        var cashTotal = confirmed.Where(i => i.Type == InvoiceType.Cash).Sum(i => i.Total);
        var creditTotal = confirmed.Where(i => i.Type == InvoiceType.Credit).Sum(i => i.Total);
        var mixedTotal = confirmed.Where(i => i.Type == InvoiceType.Mixed).Sum(i => i.Total);
        var posSettlement = confirmed.SelectMany(i => i.Settlements).Where(s => s.Method == SettlementMethod.Pos).Sum(s => s.Amount);

        var allLines = confirmed.SelectMany(i => i.Lines).ToList();
        var linesWithCost = allLines.Count(l => l.UnitCost > 0m);
        var costCoveragePct = allLines.Count > 0 ? (decimal)linesWithCost / allLines.Count * 100m : 0m;

        var fNet = ds.AddFact("sales.net_total", "فروش", "فروش خالص (پس از برگشت)", netSales, AiAnalysisRules.FormatRial(netSales), "ریال", "SalesInvoices/SalesReturns");
        var fGross = ds.AddFact("sales.gross_total", "فروش", "فروش قطعی ناخالص", grossSales, AiAnalysisRules.FormatRial(grossSales), "ریال", "SalesInvoices");
        var fCount = ds.AddFact("sales.confirmed_count", "فروش", "تعداد فاکتور قطعی", confirmed.Count, AiAnalysisRules.FormatCount(confirmed.Count), "فاکتور", "SalesInvoices");
        var fAvg = ds.AddFact("sales.avg_invoice", "فروش", "میانگین هر فاکتور", avgInvoice, AiAnalysisRules.FormatRial(avgInvoice), "ریال", "SalesInvoices");
        var fRet = ds.AddFact("sales.returns_total", "فروش", "جمع برگشت از فروش قطعی", returnsTotal, AiAnalysisRules.FormatRial(returnsTotal), "ریال", "SalesReturns");
        var fDisc = ds.AddFact("sales.discount_total", "فروش", "جمع تخفیف‌ها", totalDiscounts, AiAnalysisRules.FormatRial(totalDiscounts), "ریال", "SalesInvoices");
        var fTax = ds.AddFact("sales.tax_total", "فروش", "جمع مالیات و عوارض", totalTax, AiAnalysisRules.FormatRial(totalTax), "ریال", "SalesInvoices");
        var fGp = ds.AddFact("sales.estimated_gross_profit", "فروش", "سود ناخالص تخمینی (بر اساس UnitCost ردیف)", netProfitEst, AiAnalysisRules.FormatRial(netProfitEst), "ریال", "SalesInvoiceLines", costCoveragePct > 0m);
        factIds.AddRange([fNet, fGross, fCount, fAvg, fRet, fDisc, fTax, fGp]);

        stats.Add(new("confirmed_count", "تعداد فاکتور قطعی", confirmed.Count, AiAnalysisRules.FormatCount(confirmed.Count), "فاکتور"));
        stats.Add(new("gross_sales", "فروش قطعی ناخالص", grossSales, AiAnalysisRules.FormatRial(grossSales), "ریال"));
        stats.Add(new("returns_total", "برگشت از فروش قطعی", returnsTotal, AiAnalysisRules.FormatRial(returnsTotal), "ریال"));
        stats.Add(new("net_sales", "فروش خالص", netSales, AiAnalysisRules.FormatRial(netSales), "ریال"));
        stats.Add(new("avg_invoice", "میانگین فاکتور", avgInvoice, AiAnalysisRules.FormatRial(avgInvoice), "ریال"));
        stats.Add(new("discount_total", "جمع تخفیف‌ها", totalDiscounts, AiAnalysisRules.FormatRial(totalDiscounts), "ریال"));
        stats.Add(new("tax_total", "مالیات و عوارض", totalTax, AiAnalysisRules.FormatRial(totalTax), "ریال"));
        stats.Add(new("pos_settlement", "تسویه کارتخوان (POS)", posSettlement, AiAnalysisRules.FormatRial(posSettlement), "ریال"));
        stats.Add(new("cost_coverage_pct", "پوشش بهای تمام‌شده ردیف‌ها", decimal.Round(costCoveragePct, 1), AiAnalysisRules.FormatPct(costCoveragePct), "٪"));

        kpis.Add(new(fNet, "فروش خالص بازه", AiAnalysisRules.FormatRial(netSales), $"{AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور قطعی", "primary"));
        kpis.Add(new(fAvg, "میانگین هر فاکتور", AiAnalysisRules.FormatRial(avgInvoice), null, "neutral"));
        kpis.Add(new(fRet, "برگشت از فروش", AiAnalysisRules.FormatRial(returnsTotal), $"{AiAnalysisRules.FormatCount(confirmedReturns.Count)} برگشتی قطعی", returnsTotal > 0m ? "warning" : "neutral"));
        kpis.Add(new(fGp, "سود ناخالص فاکتورها", costCoveragePct > 0m ? AiAnalysisRules.FormatRial(netProfitEst) : "نامشخص", $"پوشش بها: {AiAnalysisRules.FormatPct(costCoveragePct)}", costCoveragePct >= AiAnalysisRules.MinimumUnitCostCoveragePercent ? "positive" : "warning"));

        details.Add($"ترکیب نوع فاکتورها — نقدی: {AiAnalysisRules.FormatRial(cashTotal)} | اعتباری: {AiAnalysisRules.FormatRial(creditTotal)} | ترکیبی: {AiAnalysisRules.FormatRial(mixedTotal)}.");
        details.Add($"تخفیف کل: {AiAnalysisRules.FormatRial(totalDiscounts)} | مالیات و عوارض: {AiAnalysisRules.FormatRial(totalTax)} | حمل و سایر: {AiAnalysisRules.FormatRial(totalShipping)}.");
        if (posSettlement > 0m)
            details.Add($"مجموع تسویه‌های کارتخوان (POS) متصل به فاکتورهای قطعی: {AiAnalysisRules.FormatRial(posSettlement)}.");
        if (drafts.Count > 0 || suspended.Count > 0 || cancelled.Count > 0)
            details.Add($"فاکتورهای خارج از محاسبه فروش قطعی — پیش‌نویس: {AiAnalysisRules.FormatCount(drafts.Count)} | معلق: {AiAnalysisRules.FormatCount(suspended.Count)} | لغوشده: {AiAnalysisRules.FormatCount(cancelled.Count)}.");

        var returnRate = grossSales > 0m ? (returnsTotal / grossSales) * 100m : 0m;
        if (returnRate >= AiAnalysisRules.HighReturnRatePercent)
        {
            alerts.Add($"نرخ برگشت از فروش {AiAnalysisRules.FormatPct(returnRate)} است که بالاتر از آستانه {AiAnalysisRules.FormatPct(AiAnalysisRules.HighReturnRatePercent)} می‌باشد.");
            recs.Add("علت‌های اصلی برگشت کالا (معیوب/کیفیت/خطای ارسال) را در بخش برگشت از فروش بررسی کنید.");
        }
        else if (returnRate >= AiAnalysisRules.ElevatedReturnRatePercent)
        {
            alerts.Add($"نرخ برگشت از فروش {AiAnalysisRules.FormatPct(returnRate)} نیاز به پایش دارد.");
        }

        var grossSub = confirmed.Sum(i => i.GrossSubTotal);
        if (grossSub > 0m && (totalDiscounts / grossSub) * 100m >= AiAnalysisRules.HighDiscountRatePercent)
        {
            alerts.Add($"نسبت تخفیف به فروش ناخالص {AiAnalysisRules.FormatPct((totalDiscounts / grossSub) * 100m)} است.");
        }

        if (costCoveragePct < AiAnalysisRules.MinimumUnitCostCoveragePercent)
        {
            missing.Add($"بهای تمام‌شده (UnitCost) فقط در {AiAnalysisRules.FormatPct(costCoveragePct)} از ردیف‌های فروش ثبت شده؛ سود ناخالص فاکتورها جزئی است.");
        }

        // Top products chart (display top N only; calculations above were untruncated)
        var topProducts = allLines
            .GroupBy(l => l.Product?.Name ?? $"کالا #{l.ProductId}")
            .Select(g => new { Name = g.Key, Amount = g.Sum(l => l.LineTotal), Qty = g.Sum(l => l.Quantity) })
            .OrderByDescending(x => x.Amount)
            .Take(AiAnalysisRules.TopDisplayItems)
            .ToList();

        if (topProducts.Count > 0)
        {
            details.Add($"پرفروش‌ترین کالا: «{topProducts[0].Name}» با مبلغ {AiAnalysisRules.FormatRial(topProducts[0].Amount)} ({AiAnalysisRules.FormatQty(topProducts[0].Qty)} واحد).");
            charts.Add(new AiChartSeries(
                "sales_top_products", "پرفروش‌ترین کالاهای بازه (ریال)", "horizontal_bar", "ریال",
                topProducts.Select(p => new AiChartPoint(p.Name, p.Amount, AiAnalysisRules.BuildChartMoneyLabel(p.Amount))).ToList()));
        }

        var topCustomers = confirmed
            .GroupBy(i => i.Customer?.Name ?? $"مشتری #{i.CustomerId}")
            .Select(g => new { Name = g.Key, Amount = g.Sum(i => i.Total), Count = g.Count() })
            .OrderByDescending(x => x.Amount)
            .Take(AiAnalysisRules.TopDisplayItems)
            .ToList();
        if (topCustomers.Count > 0)
        {
            details.Add($"برترین مشتری بازه: «{topCustomers[0].Name}» ({AiAnalysisRules.FormatCount(topCustomers[0].Count)} فاکتور، جمع {AiAnalysisRules.FormatRial(topCustomers[0].Amount)}).");
            var topShare = grossSales > 0m ? (topCustomers[0].Amount / grossSales) * 100m : 0m;
            if (topShare >= AiAnalysisRules.ConcentrationWarningPercent && confirmed.Select(i => i.CustomerId).Distinct().Count() >= 3)
                alerts.Add($"تمرکز بالای فروش: {AiAnalysisRules.FormatPct(topShare)} از فروش به یک مشتری («{topCustomers[0].Name}») وابسته است.");
        }

        positives.Add($"فروش قطعی بازه از طریق {AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور به جمع خالص {AiAnalysisRules.FormatRial(netSales)} رسید.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.SalesAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.SalesAnalysis).Title,
            Status = missing.Count > 0 ? AnalyzerStatus.Partial : AnalyzerStatus.Complete,
            DataCompleteness = missing.Count > 0 ? AiDataCompleteness.Partial : AiDataCompleteness.Complete,
            Summary = $"فروش خالص بازه {AiAnalysisRules.FormatRial(netSales)} ({AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور قطعی، برگشت: {AiAnalysisRules.FormatRial(returnsTotal)}).",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Recommendations = recs,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Sales, AiNavigationTarget.SalesReturns],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3. PurchaseAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzePurchases(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var recs = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();
        var charts = new List<AiChartSeries>();

        var confirmed = ds.PurchaseInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        var drafts = ds.PurchaseInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Draft).ToList();
        var cancelled = ds.PurchaseInvoicesInPeriod.Where(i => i.Status == InvoiceStatus.Cancelled).ToList();
        var confirmedReturns = ds.PurchaseReturnsInPeriod.Where(r => r.Status == ReturnStatus.Confirmed).ToList();

        if (confirmed.Count == 0 && confirmedReturns.Count == 0)
        {
            missing.Add("در این بازه زمانی هیچ فاکتور خرید قطعی ثبت نشده است.");
            var fZero = ds.AddFact("purchase.confirmed_count", "خرید", "تعداد فاکتور خرید قطعی", 0m, "۰", "فاکتور", "PurchaseInvoices", true);
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.PurchaseAnalysis,
                Kind = AnalyzerKind.Financial,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.PurchaseAnalysis).Title,
                Status = ds.PurchaseInvoicesInFy.Count == 0 ? AnalyzerStatus.Insufficient : AnalyzerStatus.Complete,
                DataCompleteness = ds.PurchaseInvoicesInFy.Count == 0 ? AiDataCompleteness.Insufficient : AiDataCompleteness.Complete,
                Summary = "در این بازه زمانی فاکتور خرید قطعی ثبت نشده است.",
                Details = [$"پیش‌نویس: {AiAnalysisRules.FormatCount(drafts.Count)} | لغوشده: {AiAnalysisRules.FormatCount(cancelled.Count)}"],
                MissingData = missing,
                Stats = [new("confirmed_count", "فاکتور خرید قطعی", 0m, "۰", "فاکتور")],
                KpiCards = [new(fZero, "خرید قطعی بازه", AiAnalysisRules.FormatRial(0m), "بدون فاکتور قطعی", "neutral")],
                SourceFactIds = [fZero],
                RelatedPageRoutes = [AiNavigationTarget.Purchases],
            };
        }

        var grossPurchase = confirmed.Sum(i => i.Total);
        var returnsTotal = confirmedReturns.Sum(r => r.Total); // Lines are eager-loaded!
        var netPurchase = grossPurchase - returnsTotal;
        var extraCharges = confirmed.Sum(i => i.ShippingCost + i.OtherCharges);
        var taxTotal = confirmed.Sum(i => i.TaxAmount + i.DutiesAmount);
        var discountTotal = confirmed.Sum(i => i.TotalDiscount);
        var avgInvoice = confirmed.Count > 0 ? grossPurchase / confirmed.Count : 0m;

        var fNet = ds.AddFact("purchase.net_total", "خرید", "خرید خالص (پس از برگشت)", netPurchase, AiAnalysisRules.FormatRial(netPurchase), "ریال", "PurchaseInvoices/PurchaseReturns");
        var fGross = ds.AddFact("purchase.gross_total", "خرید", "خرید قطعی ناخالص", grossPurchase, AiAnalysisRules.FormatRial(grossPurchase), "ریال", "PurchaseInvoices");
        var fRet = ds.AddFact("purchase.returns_total", "خرید", "برگشت از خرید قطعی", returnsTotal, AiAnalysisRules.FormatRial(returnsTotal), "ریال", "PurchaseReturns");
        var fExtra = ds.AddFact("purchase.extra_charges", "خرید", "هزینه حمل و جانبی خرید", extraCharges, AiAnalysisRules.FormatRial(extraCharges), "ریال", "PurchaseInvoices");
        var fCnt = ds.AddFact("purchase.confirmed_count", "خرید", "تعداد فاکتور خرید قطعی", confirmed.Count, AiAnalysisRules.FormatCount(confirmed.Count), "فاکتور", "PurchaseInvoices");
        factIds.AddRange([fNet, fGross, fRet, fExtra, fCnt]);

        stats.Add(new("confirmed_count", "فاکتور خرید قطعی", confirmed.Count, AiAnalysisRules.FormatCount(confirmed.Count), "فاکتور"));
        stats.Add(new("gross_purchase", "خرید ناخالص", grossPurchase, AiAnalysisRules.FormatRial(grossPurchase), "ریال"));
        stats.Add(new("returns_total", "برگشت از خرید", returnsTotal, AiAnalysisRules.FormatRial(returnsTotal), "ریال"));
        stats.Add(new("net_purchase", "خرید خالص", netPurchase, AiAnalysisRules.FormatRial(netPurchase), "ریال"));
        stats.Add(new("extra_charges", "حمل و هزینه‌های جانبی", extraCharges, AiAnalysisRules.FormatRial(extraCharges), "ریال"));
        stats.Add(new("tax_total", "مالیات و عوارض خرید", taxTotal, AiAnalysisRules.FormatRial(taxTotal), "ریال"));
        stats.Add(new("discount_total", "تخفیف دریافتی خرید", discountTotal, AiAnalysisRules.FormatRial(discountTotal), "ریال"));

        kpis.Add(new(fNet, "خرید خالص بازه", AiAnalysisRules.FormatRial(netPurchase), $"{AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور قطعی", "primary"));
        kpis.Add(new(fRet, "برگشت از خرید", AiAnalysisRules.FormatRial(returnsTotal), $"{AiAnalysisRules.FormatCount(confirmedReturns.Count)} برگشتی قطعی", returnsTotal > 0m ? "warning" : "neutral"));
        kpis.Add(new(fExtra, "حمل و جانبی", AiAnalysisRules.FormatRial(extraCharges), null, "neutral"));

        details.Add($"میانگین هر فاکتور خرید {AiAnalysisRules.FormatRial(avgInvoice)}، تخفیف دریافتی {AiAnalysisRules.FormatRial(discountTotal)} و مالیات/عوارض {AiAnalysisRules.FormatRial(taxTotal)} است.");

        var returnRate = grossPurchase > 0m ? (returnsTotal / grossPurchase) * 100m : 0m;
        if (returnRate >= AiAnalysisRules.HighReturnRatePercent)
            alerts.Add($"نرخ برگشت از خرید {AiAnalysisRules.FormatPct(returnRate)} است؛ کیفیت تأمین‌کنندگان را بررسی کنید.");

        var topSuppliers = confirmed
            .GroupBy(i => i.Supplier?.Name ?? $"تأمین‌کننده #{i.SupplierId}")
            .Select(g => new { Name = g.Key, Amount = g.Sum(i => i.Total), Count = g.Count() })
            .OrderByDescending(x => x.Amount)
            .Take(AiAnalysisRules.TopDisplayItems)
            .ToList();

        if (topSuppliers.Count > 0)
        {
            details.Add($"بزرگ‌ترین تأمین‌کننده بازه: «{topSuppliers[0].Name}» ({AiAnalysisRules.FormatCount(topSuppliers[0].Count)} فاکتور، {AiAnalysisRules.FormatRial(topSuppliers[0].Amount)}).");
            charts.Add(new AiChartSeries(
                "purchase_top_suppliers", "برترین تأمین‌کنندگان بازه (ریال)", "horizontal_bar", "ریال",
                topSuppliers.Select(s => new AiChartPoint(s.Name, s.Amount, AiAnalysisRules.BuildChartMoneyLabel(s.Amount))).ToList()));
            var share = grossPurchase > 0m ? (topSuppliers[0].Amount / grossPurchase) * 100m : 0m;
            if (share >= AiAnalysisRules.ConcentrationWarningPercent && topSuppliers.Count >= 3)
                alerts.Add($"تمرکز تأمین: {AiAnalysisRules.FormatPct(share)} از خرید از یک تأمین‌کننده («{topSuppliers[0].Name}») انجام شده است.");
        }

        if (discountTotal > 0m)
            positives.Add($"تخفیف دریافتی از تأمین‌کنندگان در بازه معادل {AiAnalysisRules.FormatRial(discountTotal)} بوده است.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.PurchaseAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.PurchaseAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"خرید خالص بازه {AiAnalysisRules.FormatRial(netPurchase)} ({AiAnalysisRules.FormatCount(confirmed.Count)} فاکتور قطعی، برگشت: {AiAnalysisRules.FormatRial(returnsTotal)}).",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Recommendations = recs,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Purchases, AiNavigationTarget.PurchaseReturns],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 4. PaymentReceiptAnalysis (zero double-counting; excludes internal transfers)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzePaymentsReceipts(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();

        var activeReceipts = ds.ReceiptsInPeriod.Where(r => !r.IsCancelled).ToList();
        var activePayments = ds.PaymentsInPeriod.Where(p => !p.IsCancelled).ToList();

        var transferReceipts = activeReceipts.Where(r => !string.IsNullOrEmpty(r.TransferGroupId)).ToList();
        var transferPayments = activePayments.Where(p => !string.IsNullOrEmpty(p.TransferGroupId)).ToList();

        var externalReceipts = activeReceipts.Where(r => string.IsNullOrEmpty(r.TransferGroupId)).ToList();
        var externalPayments = activePayments.Where(p => string.IsNullOrEmpty(p.TransferGroupId)).ToList();

        var receiptsTotal = externalReceipts.Sum(r => r.Amount);
        var paymentsTotal = externalPayments.Sum(p => p.Amount);
        var netFlow = receiptsTotal - paymentsTotal;
        var transferVolume = transferPayments.Sum(p => p.Amount);

        var invoiceLinkedReceipts = externalReceipts.Where(r => r.SalesInvoiceId.HasValue).Sum(r => r.Amount);
        var invoiceLinkedPayments = externalPayments.Where(p => p.PurchaseInvoiceId.HasValue).Sum(p => p.Amount);

        var fRec = ds.AddFact("treasury.receipts_external", "دریافت و پرداخت", "جمع دریافت‌های بیرونی (بدون انتقال داخلی)", receiptsTotal, AiAnalysisRules.FormatRial(receiptsTotal), "ریال", "Receipts");
        var fPay = ds.AddFact("treasury.payments_external", "دریافت و پرداخت", "جمع پرداخت‌های بیرونی (بدون انتقال داخلی)", paymentsTotal, AiAnalysisRules.FormatRial(paymentsTotal), "ریال", "Payments");
        var fNet = ds.AddFact("treasury.net_external_flow", "دریافت و پرداخت", "خالص جریان نقدی بازه", netFlow, AiAnalysisRules.FormatRial(netFlow), "ریال", "Receipts/Payments");
        var fTr = ds.AddFact("treasury.internal_transfers", "دریافت و پرداخت", "حجم انتقال داخلی بین حساب‌ها", transferVolume, AiAnalysisRules.FormatRial(transferVolume), "ریال", "Payments(TransferGroupId)");
        factIds.AddRange([fRec, fPay, fNet, fTr]);

        stats.Add(new("receipts_total", "دریافت بیرونی", receiptsTotal, AiAnalysisRules.FormatRial(receiptsTotal), "ریال"));
        stats.Add(new("payments_total", "پرداخت بیرونی", paymentsTotal, AiAnalysisRules.FormatRial(paymentsTotal), "ریال"));
        stats.Add(new("net_flow", "خالص جریان نقدی", netFlow, AiAnalysisRules.FormatRial(netFlow), "ریال"));
        stats.Add(new("internal_transfers", "انتقال داخلی (حذف‌شده از سود/زیان)", transferVolume, AiAnalysisRules.FormatRial(transferVolume), "ریال"));

        kpis.Add(new(fRec, "دریافت‌های بیرونی", AiAnalysisRules.FormatRial(receiptsTotal), $"{AiAnalysisRules.FormatCount(externalReceipts.Count)} رسید", "positive"));
        kpis.Add(new(fPay, "پرداخت‌های بیرونی", AiAnalysisRules.FormatRial(paymentsTotal), $"{AiAnalysisRules.FormatCount(externalPayments.Count)} پرداخت", "warning"));
        kpis.Add(new(fNet, "خالص جریان نقدی", AiAnalysisRules.FormatRial(netFlow), null, netFlow >= 0m ? "positive" : "danger"));

        details.Add($"دریافت متصل به فاکتور فروش: {AiAnalysisRules.FormatRial(invoiceLinkedReceipts)} (جدا از فروش جدید محاسبه شده تا دوگانه‌شماری رخ ندهد).");
        details.Add($"پرداخت متصل به فاکتور خرید: {AiAnalysisRules.FormatRial(invoiceLinkedPayments)} (جدا از خرید جدید).");
        details.Add($"انتقال داخلی بین حساب‌ها: {AiAnalysisRules.FormatCount(transferPayments.Count)} عملیات پرداخت / {AiAnalysisRules.FormatCount(transferReceipts.Count)} رسید دریافت به حجم {AiAnalysisRules.FormatRial(transferVolume)} (از درآمد و هزینه جدا شده است).");

        var recByMethod = externalReceipts
            .GroupBy(r => r.Type)
            .Select(g => $"{ReceiptTypeLabel(g.Key)}: {AiAnalysisRules.FormatRial(g.Sum(x => x.Amount))}");
        if (externalReceipts.Count > 0)
            details.Add($"تفکیک روش دریافت: {string.Join(" | ", recByMethod)}");

        if (netFlow < 0m)
            alerts.Add($"خروجی نقدی بازه از ورودی نقدی بیشتر است (تراز منفی: {AiAnalysisRules.FormatRial(Math.Abs(netFlow))}).");
        else if (netFlow > 0m)
            positives.Add($"جریان نقدی بازه مثبت است ({AiAnalysisRules.FormatRial(netFlow)} مازاد دریافت بر پرداخت).");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.PaymentReceiptAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.PaymentReceiptAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"دریافت بیرونی {AiAnalysisRules.FormatRial(receiptsTotal)}، پرداخت بیرونی {AiAnalysisRules.FormatRial(paymentsTotal)}، خالص جریان نقدی {AiAnalysisRules.FormatRial(netFlow)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Stats = stats,
            KpiCards = kpis,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.ReceiptVouchers, AiNavigationTarget.PaymentVouchers, AiNavigationTarget.Treasury],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 5. ChequeAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeChecks(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var recs = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();

        var checks = ds.ChecksInFy.Where(c => c.Status != CheckStatus.Cancelled).ToList();
        if (checks.Count == 0)
        {
            var f0 = ds.AddFact("checks.total_count", "چک‌ها", "تعداد چک‌های ثبت‌شده", 0m, "۰", "فقره", "Checks", true);
            return new AnalysisResult
            {
                AnalyzerKey = AnalyzerKey.ChequeAnalysis,
                Kind = AnalyzerKind.Financial,
                AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ChequeAnalysis).Title,
                Status = AnalyzerStatus.Complete,
                DataCompleteness = AiDataCompleteness.Complete,
                Summary = "در این سال مالی هیچ چکی ثبت نشده است.",
                Stats = [new("total_count", "تعداد چک", 0m, "۰", "فقره")],
                KpiCards = [new(f0, "چک‌های ثبت‌شده", "۰ فقره", null, "neutral")],
                SourceFactIds = [f0],
                RelatedPageRoutes = [AiNavigationTarget.Checks, AiNavigationTarget.CheckOperations],
            };
        }

        var today = ds.ReferenceToday;
        var soonEnd = today.AddDays(AiAnalysisRules.CheckDueSoonDays);

        bool IsOpenReceived(Check c) => c.Type == CheckType.Received && c.Status is CheckStatus.InHand or CheckStatus.Deposited;
        bool IsOpenPayable(Check c) => c.Type == CheckType.Payable && c.Status is CheckStatus.InHand or CheckStatus.Deposited;

        var openRecv = checks.Where(IsOpenReceived).ToList();
        var openPay = checks.Where(IsOpenPayable).ToList();
        var overdueRecv = openRecv.Where(c => c.DueDate.Date < today).ToList();
        var overduePay = openPay.Where(c => c.DueDate.Date < today).ToList();
        var dueSoonRecv = openRecv.Where(c => c.DueDate.Date >= today && c.DueDate.Date <= soonEnd).ToList();
        var dueSoonPay = openPay.Where(c => c.DueDate.Date >= today && c.DueDate.Date <= soonEnd).ToList();
        var returnedOrProtested = checks.Where(c => c.Status is CheckStatus.Returned or CheckStatus.Protested).ToList();
        var guaranteeChecks = checks.Where(c => c.CheckKind == CheckKind.Guarantee).ToList();

        var fOpenRecv = ds.AddFact("checks.open_received", "چک‌ها", "چک‌های دریافتی باز", openRecv.Sum(c => c.Amount), AiAnalysisRules.FormatRial(openRecv.Sum(c => c.Amount)), "ریال", "Checks");
        var fOpenPay = ds.AddFact("checks.open_payable", "چک‌ها", "چک‌های پرداختی باز", openPay.Sum(c => c.Amount), AiAnalysisRules.FormatRial(openPay.Sum(c => c.Amount)), "ریال", "Checks");
        var fOverdue = ds.AddFact("checks.overdue_count", "چک‌ها", "تعداد چک‌های سررسیدگذشته", overdueRecv.Count + overduePay.Count, AiAnalysisRules.FormatCount(overdueRecv.Count + overduePay.Count), "فقره", "Checks");
        var fBounced = ds.AddFact("checks.returned_protested_count", "چک‌ها", "چک‌های برگشتی/واخواست", returnedOrProtested.Count, AiAnalysisRules.FormatCount(returnedOrProtested.Count), "فقره", "Checks");
        factIds.AddRange([fOpenRecv, fOpenPay, fOverdue, fBounced]);

        stats.Add(new("open_received_amount", "مبلغ چک دریافتی باز", openRecv.Sum(c => c.Amount), AiAnalysisRules.FormatRial(openRecv.Sum(c => c.Amount)), "ریال"));
        stats.Add(new("open_payable_amount", "مبلغ چک پرداختی باز", openPay.Sum(c => c.Amount), AiAnalysisRules.FormatRial(openPay.Sum(c => c.Amount)), "ریال"));
        stats.Add(new("overdue_count", "چک‌های سررسیدگذشته", overdueRecv.Count + overduePay.Count, AiAnalysisRules.FormatCount(overdueRecv.Count + overduePay.Count), "فقره"));
        stats.Add(new("returned_protested", "چک‌های برگشتی/واخواست", returnedOrProtested.Count, AiAnalysisRules.FormatCount(returnedOrProtested.Count), "فقره"));

        kpis.Add(new(fOpenRecv, "چک‌های دریافتی باز", AiAnalysisRules.FormatRial(openRecv.Sum(c => c.Amount)), $"{AiAnalysisRules.FormatCount(openRecv.Count)} فقره", "primary"));
        kpis.Add(new(fOpenPay, "چک‌های پرداختی باز", AiAnalysisRules.FormatRial(openPay.Sum(c => c.Amount)), $"{AiAnalysisRules.FormatCount(openPay.Count)} فقره", "warning"));
        kpis.Add(new(fOverdue, "سررسیدگذشته", $"{AiAnalysisRules.FormatCount(overdueRecv.Count + overduePay.Count)} فقره", null, (overdueRecv.Count + overduePay.Count) > 0 ? "danger" : "positive"));
        kpis.Add(new(fBounced, "برگشتی / واخواست", $"{AiAnalysisRules.FormatCount(returnedOrProtested.Count)} فقره", null, returnedOrProtested.Count > 0 ? "danger" : "positive"));

        details.Add($"در ۷ روز آینده: {AiAnalysisRules.FormatCount(dueSoonRecv.Count)} چک دریافتی ({AiAnalysisRules.FormatRial(dueSoonRecv.Sum(c => c.Amount))}) و {AiAnalysisRules.FormatCount(dueSoonPay.Count)} چک پرداختی ({AiAnalysisRules.FormatRial(dueSoonPay.Sum(c => c.Amount))}).");
        if (guaranteeChecks.Count > 0)
            details.Add($"چک‌های ضمانتی ثبت‌شده: {AiAnalysisRules.FormatCount(guaranteeChecks.Count)} فقره به مبلغ {AiAnalysisRules.FormatRial(guaranteeChecks.Sum(c => c.Amount))}.");

        if (overdueRecv.Count > 0)
        {
            alerts.Add($"{AiAnalysisRules.FormatCount(overdueRecv.Count)} فقره چک دریافتی سررسیدگذشته به مبلغ {AiAnalysisRules.FormatRial(overdueRecv.Sum(c => c.Amount))} وجود دارد.");
            recs.Add("پیگیری واگذاری یا وصول چک‌های دریافتی سررسیدگذشته در اولویت قرار گیرد.");
        }
        if (overduePay.Count > 0)
        {
            alerts.Add($"{AiAnalysisRules.FormatCount(overduePay.Count)} فقره چک پرداختی سررسیدگذشته به مبلغ {AiAnalysisRules.FormatRial(overduePay.Sum(c => c.Amount))} ثبت شده است.");
        }
        if (returnedOrProtested.Count > 0)
        {
            alerts.Add($"{AiAnalysisRules.FormatCount(returnedOrProtested.Count)} فقره چک برگشتی یا واخواست‌شده به مبلغ {AiAnalysisRules.FormatRial(returnedOrProtested.Sum(c => c.Amount))} وجود دارد.");
        }
        else if (overdueRecv.Count == 0 && overduePay.Count == 0)
        {
            positives.Add("هیچ چک سررسیدگذشته، برگشتی یا واخواست‌شده‌ای در سال مالی مشاهده نشد.");
        }

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ChequeAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ChequeAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"چک دریافتی باز: {AiAnalysisRules.FormatRial(openRecv.Sum(c => c.Amount))} ({AiAnalysisRules.FormatCount(openRecv.Count)} فقره) | پرداختی باز: {AiAnalysisRules.FormatRial(openPay.Sum(c => c.Amount))} | برگشتی/واخواست: {AiAnalysisRules.FormatCount(returnedOrProtested.Count)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Recommendations = recs,
            Stats = stats,
            KpiCards = kpis,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Checks, AiNavigationTarget.CheckOperations],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 6. BankAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeBanks(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();
        var charts = new List<AiChartSeries>();

        var bankAccounts = ds.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank).ToList();
        var totalBankBal = ds.SumTreasuryByType(TreasuryAccountType.Bank);
        var activeTx = ds.BankTransactionsInPeriod.Where(t => !t.IsCancelled).ToList();
        var inTotal = activeTx.Where(t => t.Direction == BankTransactionDirection.In).Sum(t => t.Amount);
        var outTotal = activeTx.Where(t => t.Direction == BankTransactionDirection.Out).Sum(t => t.Amount);

        var unmatchedRecon = ds.BankReconciliationEntries
            .Where(e => e.Status is BankReconciliationStatus.Unmatched or BankReconciliationStatus.ReviewedDiscrepancy)
            .ToList();
        var posProblem = ds.PosTransactionsInFy
            .Where(p => p.Status == PosTransactionStatus.Unknown || p.RequiresRecovery)
            .ToList();

        var fBal = ds.AddFact("bank.total_balance", "بانک", "جمع مانده حساب‌های بانکی", totalBankBal, AiAnalysisRules.FormatRial(totalBankBal), "ریال", "TreasuryBalanceHelper");
        var fIn = ds.AddFact("bank.tx_in", "بانک", "واریزهای بانکی بازه", inTotal, AiAnalysisRules.FormatRial(inTotal), "ریال", "BankTransactions");
        var fOut = ds.AddFact("bank.tx_out", "بانک", "برداشت‌های بانکی بازه", outTotal, AiAnalysisRules.FormatRial(outTotal), "ریال", "BankTransactions");
        var fRecon = ds.AddFact("bank.unmatched_recon_count", "بانک", "اقلام تطبیق‌نشده مغایرت بانکی", unmatchedRecon.Count, AiAnalysisRules.FormatCount(unmatchedRecon.Count), "مورد", "BankReconciliationEntries");
        factIds.AddRange([fBal, fIn, fOut, fRecon]);

        stats.Add(new("bank_accounts_count", "تعداد حساب‌های بانکی", bankAccounts.Count, AiAnalysisRules.FormatCount(bankAccounts.Count), "حساب"));
        stats.Add(new("bank_balance", "مانده کل بانک‌ها", totalBankBal, AiAnalysisRules.FormatRial(totalBankBal), "ریال"));
        stats.Add(new("bank_in", "واریز بازه", inTotal, AiAnalysisRules.FormatRial(inTotal), "ریال"));
        stats.Add(new("bank_out", "برداشت بازه", outTotal, AiAnalysisRules.FormatRial(outTotal), "ریال"));
        stats.Add(new("unmatched_recon", "مغایرت‌های بانکی باز", unmatchedRecon.Count, AiAnalysisRules.FormatCount(unmatchedRecon.Count), "مورد"));

        kpis.Add(new(fBal, "مانده کل حساب‌های بانکی", AiAnalysisRules.FormatRial(totalBankBal), $"{AiAnalysisRules.FormatCount(bankAccounts.Count)} حساب", totalBankBal >= 0m ? "primary" : "danger"));
        kpis.Add(new(fRecon, "مغایرت بانکی باز", $"{AiAnalysisRules.FormatCount(unmatchedRecon.Count)} مورد", null, unmatchedRecon.Count > 0 ? "warning" : "positive"));

        var points = new List<AiChartPoint>();
        foreach (var acc in bankAccounts)
        {
            var bal = ds.TreasuryBalances.TryGetValue(acc.Id, out var b) ? b : 0m;
            if (bal < 0m)
                alerts.Add($"حساب بانکی «{acc.Name}» دارای مانده منفی ({AiAnalysisRules.FormatRial(bal)}) است.");
            points.Add(new AiChartPoint(acc.Name, bal, AiAnalysisRules.BuildChartMoneyLabel(bal)));
        }
        if (points.Count > 0)
        {
            charts.Add(new AiChartSeries("bank_balances", "مانده هر حساب بانکی (ریال)", "horizontal_bar", "ریال", points));
        }

        details.Add($"گردش بانکی بازه: {AiAnalysisRules.FormatCount(activeTx.Count)} تراکنش (واریز: {AiAnalysisRules.FormatRial(inTotal)} | برداشت: {AiAnalysisRules.FormatRial(outTotal)}).");
        if (unmatchedRecon.Count > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(unmatchedRecon.Count)} قلم صورت‌حساب بانکی به مبلغ کل {AiAnalysisRules.FormatRial(unmatchedRecon.Sum(e => e.Amount))} هنوز تطبیق نشده یا دارای مغایرت است.");
        else
            positives.Add("هیچ قلم تطبیق‌نشده‌ای در مغایرت بانکی ثبت نشده است.");

        if (posProblem.Count > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(posProblem.Count)} تراکنش کارتخوان (POS) در وضعیت نامشخص یا نیازمند بازیابی قرار دارد.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.BankAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.BankAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"مانده کل {AiAnalysisRules.FormatCount(bankAccounts.Count)} حساب بانکی: {AiAnalysisRules.FormatRial(totalBankBal)} | مغایرت‌های باز: {AiAnalysisRules.FormatCount(unmatchedRecon.Count)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            Stats = stats,
            KpiCards = kpis,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Banks, AiNavigationTarget.Treasury],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 7. CashierAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeCashiers(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();

        var cashAccounts = ds.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Cash).ToList();
        var totalCash = ds.SumTreasuryByType(TreasuryAccountType.Cash);
        var cashIds = cashAccounts.Select(c => c.Id).ToHashSet();
        var cashReceipts = ds.ReceiptsInPeriod.Where(r => !r.IsCancelled && cashIds.Contains(r.TreasuryAccountId)).Sum(r => r.Amount);
        var cashPayments = ds.PaymentsInPeriod.Where(p => !p.IsCancelled && cashIds.Contains(p.TreasuryAccountId)).Sum(p => p.Amount);

        var fCash = ds.AddFact("cashier.total_cash_balance", "صندوق", "مانده کل صندوق‌ها", totalCash, AiAnalysisRules.FormatRial(totalCash), "ریال", "TreasuryBalanceHelper");
        factIds.Add(fCash);
        stats.Add(new("total_cash", "مانده کل صندوق‌ها", totalCash, AiAnalysisRules.FormatRial(totalCash), "ریال"));
        stats.Add(new("cash_receipts", "ورودی صندوق بازه", cashReceipts, AiAnalysisRules.FormatRial(cashReceipts), "ریال"));
        stats.Add(new("cash_payments", "خروجی صندوق بازه", cashPayments, AiAnalysisRules.FormatRial(cashPayments), "ریال"));
        kpis.Add(new(fCash, "مانده کل صندوق‌ها", AiAnalysisRules.FormatRial(totalCash), $"{AiAnalysisRules.FormatCount(cashAccounts.Count)} صندوق", totalCash >= 0m ? "primary" : "danger"));

        details.Add($"گردش نقدی صندوق‌ها در بازه: ورودی {AiAnalysisRules.FormatRial(cashReceipts)} | خروجی {AiAnalysisRules.FormatRial(cashPayments)}.");
        foreach (var c in cashAccounts)
        {
            var bal = ds.TreasuryBalances.TryGetValue(c.Id, out var b) ? b : 0m;
            if (bal < 0m)
                alerts.Add($"صندوق «{c.Name}» دارای مانده منفی ({AiAnalysisRules.FormatRial(bal)}) است.");
        }

        var activeCloses = ds.CashierClosesInPeriod.Where(c => !c.IsCancelled).ToList();
        var status = AnalyzerStatus.Complete;
        if (ds.CashierProfiles.Count == 0 || activeCloses.Count == 0)
        {
            status = AnalyzerStatus.Partial;
            missing.Add("هیچ سابقه بستن صندوق (CashierCloseRecord) در بازه ثبت نشده؛ تحلیل کسری/اضافه صندوق‌دارها در دسترس نیست.");
        }
        else
        {
            var totalDiff = activeCloses.Sum(c => c.DifferenceAmount);
            var totalHandover = activeCloses.Sum(c => c.HandoverAmount);
            var shortages = activeCloses.Where(c => c.DifferenceAmount < 0m).ToList();
            var fDiff = ds.AddFact("cashier.close_diff_total", "صندوق", "جمع مغایرت بستن صندوق", totalDiff, AiAnalysisRules.FormatRial(totalDiff), "ریال", "CashierCloseRecords");
            factIds.Add(fDiff);
            stats.Add(new("close_count", "تعداد بستن صندوق", activeCloses.Count, AiAnalysisRules.FormatCount(activeCloses.Count), "مورد"));
            stats.Add(new("diff_total", "جمع مغایرت صندوق", totalDiff, AiAnalysisRules.FormatRial(totalDiff), "ریال"));
            details.Add($"تعداد بستن صندوق: {AiAnalysisRules.FormatCount(activeCloses.Count)} | تحویل به صندوق مرکزی: {AiAnalysisRules.FormatRial(totalHandover)} | خالص مغایرت: {AiAnalysisRules.FormatRial(totalDiff)}.");
            if (shortages.Count > 0)
            {
                var shortAbs = Math.Abs(shortages.Sum(s => s.DifferenceAmount));
                if (shortAbs >= AiAnalysisRules.CashDifferenceAlertThreshold)
                    alerts.Add($"کسری صندوق در {AiAnalysisRules.FormatCount(shortages.Count)} نوبت بستن صندوق به جمع {AiAnalysisRules.FormatRial(shortAbs)} ثبت شده است.");
            }
            else
            {
                positives.Add("در تمام بستن‌های صندوق این بازه کسری ثبت نشده است.");
            }
        }

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.CashierAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.CashierAnalysis).Title,
            Status = status,
            DataCompleteness = status == AnalyzerStatus.Complete ? AiDataCompleteness.Complete : AiDataCompleteness.Partial,
            Summary = $"مانده کل صندوق‌ها {AiAnalysisRules.FormatRial(totalCash)} | تعداد بستن صندوق بازه: {AiAnalysisRules.FormatCount(activeCloses.Count)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Treasury],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 8. ReceivablesPayablesAnalysis (GL 1210/2111 reconciled with open invoices)
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeReceivablesPayables(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();

        var arGl = ds.GetGlBalance("1210", AccountType.Asset);
        var apGl = ds.GetGlBalance("2111", AccountType.Liability);
        var netWorkingArAp = arGl - apGl;

        var fAr = ds.AddFact("arap.ar_gl_1210", "مطالبات و بدهی‌ها", "مانده حساب کنترل دریافتنی (1210)", arGl, AiAnalysisRules.FormatRial(arGl), "ریال", "DocumentLines/1210");
        var fAp = ds.AddFact("arap.ap_gl_2111", "مطالبات و بدهی‌ها", "مانده حساب کنترل پرداختنی (2111)", apGl, AiAnalysisRules.FormatRial(apGl), "ریال", "DocumentLines/2111");
        factIds.AddRange([fAr, fAp]);

        stats.Add(new("ar_gl_1210", "مطالبات (کد 1210)", arGl, AiAnalysisRules.FormatRial(arGl), "ریال"));
        stats.Add(new("ap_gl_2111", "بدهی‌ها (کد 2111)", apGl, AiAnalysisRules.FormatRial(apGl), "ریال"));
        stats.Add(new("net_ar_ap", "خالص مطالبات منهای بدهی", netWorkingArAp, AiAnalysisRules.FormatRial(netWorkingArAp), "ریال"));

        kpis.Add(new(fAr, "مطالبات کل (1210)", AiAnalysisRules.FormatRial(arGl), null, "primary"));
        kpis.Add(new(fAp, "بدهی به تأمین‌کنندگان (2111)", AiAnalysisRules.FormatRial(apGl), null, "warning"));

        // Compute open sales & purchase invoices strictly matching TreasuryBalanceHelper logic:
        // Math.Max(invSettled, directReceipts/Payments) + allocs (AccountOffsetId == null) + offsets + credit returns only.
        var salesDirectReceipts = ds.ReceiptsInFy
            .Where(r => r.SalesInvoiceId.HasValue && !r.IsCancelled)
            .GroupBy(r => r.SalesInvoiceId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var salesAlloc = ds.VoucherAllocationsInFy
            .Where(a => a.SalesInvoiceId.HasValue && a.AccountOffsetId == null)
            .GroupBy(a => a.SalesInvoiceId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.AllocatedAmount));
        var salesOffsets = ds.AccountOffsetLinesInFy
            .Where(l => l.TargetType == "SalesInvoice" && l.TargetId.HasValue)
            .GroupBy(l => l.TargetId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var salesCreditReturns = ds.SalesReturnsInFy
            .Where(r => r.Status == ReturnStatus.Confirmed)
            .GroupBy(r => r.SalesInvoiceId)
            .ToDictionary(g => g.Key, g => g.Sum(r =>
            {
                if (r.Settlements.Count == 0) return r.Total;
                var refundedNonCredit = r.Settlements.Where(s => s.Method != ReturnSettlementMethod.Credit).Sum(s => s.Amount);
                return Math.Max(0m, r.Total - refundedNonCredit);
            }));

        decimal b0_30 = 0m, b31_60 = 0m, b61_90 = 0m, b90p = 0m;
        int openSalesCount = 0;
        var today = ds.ReferenceToday;
        foreach (var inv in ds.SalesInvoicesInFy.Where(i => i.Status == InvoiceStatus.Confirmed))
        {
            var invSettled = inv.Settlements.Where(s => s.Method != SettlementMethod.Credit).Sum(s => s.Amount);
            var direct = salesDirectReceipts.GetValueOrDefault(inv.Id);
            var settled = Math.Max(invSettled, direct)
                          + salesAlloc.GetValueOrDefault(inv.Id)
                          + salesOffsets.GetValueOrDefault(inv.Id)
                          + salesCreditReturns.GetValueOrDefault(inv.Id);
            var remain = inv.Total - settled;
            if (remain <= 1m) continue;
            openSalesCount++;
            var age = (int)(today - inv.Date.Date).TotalDays;
            if (age <= AiAnalysisRules.AgingCurrentMaxDays) b0_30 += remain;
            else if (age <= AiAnalysisRules.AgingBucket31To60) b31_60 += remain;
            else if (age <= AiAnalysisRules.AgingBucket61To90) b61_90 += remain;
            else b90p += remain;
        }

        var purchDirectPayments = ds.PaymentsInFy
            .Where(p => p.PurchaseInvoiceId.HasValue && !p.IsCancelled)
            .GroupBy(p => p.PurchaseInvoiceId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var purchAlloc = ds.VoucherAllocationsInFy
            .Where(a => a.PurchaseInvoiceId.HasValue && a.AccountOffsetId == null)
            .GroupBy(a => a.PurchaseInvoiceId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.AllocatedAmount));
        var purchOffsets = ds.AccountOffsetLinesInFy
            .Where(l => l.TargetType == "PurchaseInvoice" && l.TargetId.HasValue)
            .GroupBy(l => l.TargetId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var purchCreditReturns = ds.PurchaseReturnsInFy
            .Where(r => r.Status == ReturnStatus.Confirmed)
            .GroupBy(r => r.PurchaseInvoiceId)
            .ToDictionary(g => g.Key, g => g.Sum(r =>
            {
                if (r.Settlements.Count == 0) return r.Total;
                var refundedNonCredit = r.Settlements.Where(s => s.Method != ReturnSettlementMethod.Credit).Sum(s => s.Amount);
                return Math.Max(0m, r.Total - refundedNonCredit);
            }));

        int openPurchCount = 0;
        decimal openPurchTotal = 0m;
        foreach (var inv in ds.PurchaseInvoicesInFy.Where(i => i.Status == InvoiceStatus.Confirmed))
        {
            var invSettled = inv.Settlements.Where(s => s.Method != SettlementMethod.Credit).Sum(s => s.Amount);
            var direct = purchDirectPayments.GetValueOrDefault(inv.Id);
            var settled = Math.Max(invSettled, direct)
                          + purchAlloc.GetValueOrDefault(inv.Id)
                          + purchOffsets.GetValueOrDefault(inv.Id)
                          + purchCreditReturns.GetValueOrDefault(inv.Id);
            var remain = inv.Total - settled;
            if (remain <= 1m) continue;
            openPurchCount++;
            openPurchTotal += remain;
        }

        details.Add($"سنی‌سازی فاکتورهای باز فروش ({AiAnalysisRules.FormatCount(openSalesCount)} فاکتور): ۰-۳۰ روز: {AiAnalysisRules.FormatRial(b0_30)} | ۳۱-۶۰ روز: {AiAnalysisRules.FormatRial(b31_60)} | ۶۱-۹۰ روز: {AiAnalysisRules.FormatRial(b61_90)} | بیش از ۹۰ روز: {AiAnalysisRules.FormatRial(b90p)}.");
        details.Add($"فاکتورهای باز خرید: {AiAnalysisRules.FormatCount(openPurchCount)} فاکتور به مانده تقریبی {AiAnalysisRules.FormatRial(openPurchTotal)}.");
        if (b90p > 0m)
            alerts.Add($"مبلغ {AiAnalysisRules.FormatRial(b90p)} از مطالبات فاکتورهای فروش بیش از ۹۰ روز از تاریخ صدور آن گذشته است.");

        missing.Add("در جدول فاکتورها فیلد تاریخ سررسید پرداخت (DueDate) وجود ندارد؛ سنی‌سازی بر مبنای تاریخ صدور فاکتور محاسبه شده است.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ReceivablesPayablesAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ReceivablesPayablesAnalysis).Title,
            Status = AnalyzerStatus.Partial,
            DataCompleteness = AiDataCompleteness.Partial,
            Summary = $"مطالبات دفتر کل (1210): {AiAnalysisRules.FormatRial(arGl)} | بدهی دفتر کل (2111): {AiAnalysisRules.FormatRial(apGl)} | بیش از ۹۰ روز (فروش باز): {AiAnalysisRules.FormatRial(b90p)}.",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Parties, AiNavigationTarget.Customers, AiNavigationTarget.Suppliers],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 9. AccountingAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeAccounting(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var unusual = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();

        var docsFy = ds.DocumentsInFy;
        var docsPeriod = docsFy.Where(d => d.Date >= ds.PeriodStart && d.Date <= ds.PeriodEnd).ToList();
        var postedCount = docsPeriod.Count(d => d.Status == DocumentStatus.Posted);
        var draftCount = docsPeriod.Count(d => d.Status == DocumentStatus.Draft);
        var reversedCount = docsPeriod.Count(d => d.Status == DocumentStatus.Reversed);
        var reversalEntries = docsPeriod.Count(d => d.ReversalOfDocumentId.HasValue);
        var autoCount = docsPeriod.Count(d => d.IsAutomatic);
        var manualCount = docsPeriod.Count - autoCount;

        var unbalancedPosted = docsFy.Where(d => d.Status == DocumentStatus.Posted && !d.IsBalanced).ToList();

        var fPosted = ds.AddFact("acc.posted_docs", "اسناد حسابداری", "تعداد اسناد ثبت‌شده بازه", postedCount, AiAnalysisRules.FormatCount(postedCount), "سند", "Documents");
        var fUnbal = ds.AddFact("acc.unbalanced_docs", "اسناد حسابداری", "تعداد اسناد نامتوازن سال مالی", unbalancedPosted.Count, AiAnalysisRules.FormatCount(unbalancedPosted.Count), "سند", "Documents");
        factIds.AddRange([fPosted, fUnbal]);

        stats.Add(new("posted_docs", "اسناد قطعی بازه", postedCount, AiAnalysisRules.FormatCount(postedCount), "سند"));
        stats.Add(new("draft_docs", "اسناد پیش‌نویس بازه", draftCount, AiAnalysisRules.FormatCount(draftCount), "سند"));
        stats.Add(new("reversed_docs", "اسناد برگشت‌خورده (Reversed)", reversedCount, AiAnalysisRules.FormatCount(reversedCount), "سند"));
        stats.Add(new("reversal_entries", "اسناد معکوس‌کننده", reversalEntries, AiAnalysisRules.FormatCount(reversalEntries), "سند"));
        stats.Add(new("unbalanced_docs", "اسناد نامتوازن", unbalancedPosted.Count, AiAnalysisRules.FormatCount(unbalancedPosted.Count), "سند"));

        details.Add($"در بازه جاری: {AiAnalysisRules.FormatCount(postedCount)} سند ثبت‌شده، {AiAnalysisRules.FormatCount(draftCount)} پیش‌نویس، {AiAnalysisRules.FormatCount(reversedCount)} سند برگشت‌خورده و {AiAnalysisRules.FormatCount(reversalEntries)} سند معکوس‌کننده ثبت شده است.");
        details.Add($"تفکیک تولید اسناد: {AiAnalysisRules.FormatCount(autoCount)} خودکار | {AiAnalysisRules.FormatCount(manualCount)} دستی.");

        if (unbalancedPosted.Count > 0)
        {
            alerts.Add($"هشدار بحرانی: {AiAnalysisRules.FormatCount(unbalancedPosted.Count)} سند قطعی در سال مالی نامتوازن است (شماره‌ها: {string.Join("، ", unbalancedPosted.Take(5).Select(d => d.DocumentNumber))}).");
            unusual.Add("وجود سند ثبت‌شده نامتوازن باعث اختلال در ترازنامه و تراز آزمایشی می‌شود.");
        }
        else if (docsFy.Count > 0)
        {
            positives.Add("تمام اسناد حسابداری ثبت‌شده در سال مالی کاملاً متوازن هستند.");
        }

        if (draftCount > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(draftCount)} سند پیش‌نویس در بازه وجود دارد که هنوز در گزارش‌های رسمی لحاظ نشده‌اند.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.AccountingAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.AccountingAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = docsFy.Count > 0 ? AiDataCompleteness.Complete : AiDataCompleteness.Insufficient,
            Summary = $"اسناد بازه: {AiAnalysisRules.FormatCount(postedCount)} قطعی، {AiAnalysisRules.FormatCount(draftCount)} پیش‌نویس، {AiAnalysisRules.FormatCount(reversedCount)} برگشت‌خورده | نامتوازن: {AiAnalysisRules.FormatCount(unbalancedPosted.Count)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            UnusualActivities = unusual,
            Stats = stats,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Documents, AiNavigationTarget.Accounts],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 10. PartyAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeParties(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var charts = new List<AiChartSeries>();

        var activeParties = ds.Parties.Where(p => p.IsActive).ToList();
        var missingPhone = activeParties.Count(p => p.Phones.Count == 0);
        var missingNationalOrEco = activeParties.Count(p => string.IsNullOrWhiteSpace(p.NationalId) && string.IsNullOrWhiteSpace(p.EconomicCode));

        // Compute customer balances directly on control account 1210 (consistent with GL!)
        var custBalList = new List<(Customer Customer, decimal Balance)>();
        foreach (var c in ds.Customers)
        {
            var bal = ds.DocumentLinesInFy
                .Where(l => l.CustomerId == c.Id && l.Account.Code == "1210")
                .Sum(l => l.Debit - l.Credit);
            if (bal != 0m) custBalList.Add((c, bal));
        }

        // Compute supplier balances directly on control account 2111 (consistent with GL!)
        var supBalList = new List<(Supplier Supplier, decimal Balance)>();
        foreach (var s in ds.Suppliers)
        {
            var bal = ds.DocumentLinesInFy
                .Where(l => l.SupplierId == s.Id && l.Account.Code == "2111")
                .Sum(l => l.Credit - l.Debit);
            if (bal != 0m) supBalList.Add((s, bal));
        }

        var topDebtors = custBalList.Where(x => x.Balance > 0m).OrderByDescending(x => x.Balance).Take(AiAnalysisRules.TopDisplayItems).ToList();
        var overCredit = custBalList.Where(x => x.Customer.CreditLimit > 0m && x.Balance > x.Customer.CreditLimit).ToList();

        var fParties = ds.AddFact("parties.active_count", "اشخاص", "تعداد طرف‌حساب‌های فعال", activeParties.Count, AiAnalysisRules.FormatCount(activeParties.Count), "نفر", "Parties");
        var fCustCnt = ds.AddFact("parties.customers_count", "اشخاص", "تعداد مشتریان", ds.Customers.Count, AiAnalysisRules.FormatCount(ds.Customers.Count), "نفر", "Customers");
        var fSupCnt = ds.AddFact("parties.suppliers_count", "اشخاص", "تعداد تأمین‌کنندگان", ds.Suppliers.Count, AiAnalysisRules.FormatCount(ds.Suppliers.Count), "نفر", "Suppliers");
        factIds.AddRange([fParties, fCustCnt, fSupCnt]);

        stats.Add(new("active_parties", "طرف‌حساب‌های فعال", activeParties.Count, AiAnalysisRules.FormatCount(activeParties.Count), "نفر"));
        stats.Add(new("debtor_customers", "مشتریان دارای مانده بدهکار", custBalList.Count(x => x.Balance > 0m), AiAnalysisRules.FormatCount(custBalList.Count(x => x.Balance > 0m)), "نفر"));
        stats.Add(new("creditor_suppliers", "تأمین‌کنندگان بستانکار", supBalList.Count(x => x.Balance > 0m), AiAnalysisRules.FormatCount(supBalList.Count(x => x.Balance > 0m)), "نفر"));
        stats.Add(new("over_credit_count", "مشتریان بالای سقف اعتبار", overCredit.Count, AiAnalysisRules.FormatCount(overCredit.Count), "نفر"));

        details.Add($"مشتریان: {AiAnalysisRules.FormatCount(ds.Customers.Count)} | تأمین‌کنندگان: {AiAnalysisRules.FormatCount(ds.Suppliers.Count)} | طرف‌حساب‌های فعال: {AiAnalysisRules.FormatCount(activeParties.Count)}.");
        if (topDebtors.Count > 0)
        {
            details.Add($"بزرگ‌ترین بدهکار: «{topDebtors[0].Customer.Name}» با مانده {AiAnalysisRules.FormatRial(topDebtors[0].Balance)}.");
            charts.Add(new AiChartSeries(
                "top_debtors", "بزرگ‌ترین مشتریان بدهکار (حساب 1210 - ریال)", "horizontal_bar", "ریال",
                topDebtors.Select(x => new AiChartPoint(x.Customer.Name, x.Balance, AiAnalysisRules.BuildChartMoneyLabel(x.Balance))).ToList()));
        }

        if (overCredit.Count > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(overCredit.Count)} مشتری از سقف اعتبار تعیین‌شده عبور کرده‌اند.");

        if (missingPhone > 0)
            missing.Add($"{AiAnalysisRules.FormatCount(missingPhone)} طرف‌حساب فعال فاقد شماره تماس ثبت‌شده هستند.");
        if (missingNationalOrEco > 0)
            missing.Add($"{AiAnalysisRules.FormatCount(missingNationalOrEco)} طرف‌حساب فعال فاقد کد ملی یا کد اقتصادی هستند.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.PartyAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.PartyAnalysis).Title,
            Status = missing.Count > 0 ? AnalyzerStatus.Partial : AnalyzerStatus.Complete,
            DataCompleteness = missing.Count > 0 ? AiDataCompleteness.Partial : AiDataCompleteness.Complete,
            Summary = $"{AiAnalysisRules.FormatCount(custBalList.Count(x => x.Balance > 0m))} مشتری بدهکار، {AiAnalysisRules.FormatCount(supBalList.Count(x => x.Balance > 0m))} تأمین‌کننده بستانکار، {AiAnalysisRules.FormatCount(overCredit.Count)} عبور از سقف اعتبار.",
            Details = details,
            Alerts = alerts,
            MissingData = missing,
            Stats = stats,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Parties, AiNavigationTarget.Customers, AiNavigationTarget.Suppliers],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 11. ExpenseIncomeAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeExpenseIncome(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var unusual = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();
        var charts = new List<AiChartSeries>();

        var activeExpenses = ds.ExpensesInPeriod.Where(e => !e.IsCancelled).ToList();
        var incomes = ds.IncomesInPeriod; // Income has no IsCancelled property in schema

        var expTotal = activeExpenses.Sum(e => e.Amount);
        var incTotal = incomes.Sum(i => i.Amount);
        var net = incTotal - expTotal;

        var fExp = ds.AddFact("expinc.expenses_total", "هزینه و درآمد", "جمع هزینه‌های لغونشده بازه", expTotal, AiAnalysisRules.FormatRial(expTotal), "ریال", "Expenses");
        var fInc = ds.AddFact("expinc.incomes_total", "هزینه و درآمد", "جمع درآمدهای متفرقه بازه", incTotal, AiAnalysisRules.FormatRial(incTotal), "ریال", "Incomes");
        factIds.AddRange([fExp, fInc]);

        stats.Add(new("expenses_total", "جمع هزینه‌ها", expTotal, AiAnalysisRules.FormatRial(expTotal), "ریال"));
        stats.Add(new("incomes_total", "جمع درآمدها", incTotal, AiAnalysisRules.FormatRial(incTotal), "ریال"));
        stats.Add(new("net_other", "خالص درآمد منهای هزینه", net, AiAnalysisRules.FormatRial(net), "ریال"));

        kpis.Add(new(fExp, "هزینه‌های بازه", AiAnalysisRules.FormatRial(expTotal), $"{AiAnalysisRules.FormatCount(activeExpenses.Count)} فقره", "warning"));
        kpis.Add(new(fInc, "درآمدهای متفرقه بازه", AiAnalysisRules.FormatRial(incTotal), $"{AiAnalysisRules.FormatCount(incomes.Count)} فقره", "positive"));

        var byCat = activeExpenses
            .GroupBy(e => e.Category?.Name ?? "سایر هزینه‌ها")
            .Select(g => new { Name = g.Key, Amount = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        if (byCat.Count > 0)
        {
            details.Add($"بزرگ‌ترین سرفصل هزینه: «{byCat[0].Name}» با مبلغ {AiAnalysisRules.FormatRial(byCat[0].Amount)} ({AiAnalysisRules.FormatPct(expTotal > 0m ? byCat[0].Amount / expTotal * 100m : 0m)} از کل).");
            charts.Add(new AiChartSeries(
                "expense_by_category", "هزینه‌ها به تفکیک دسته (ریال)", "horizontal_bar", "ریال",
                byCat.Take(AiAnalysisRules.TopDisplayItems).Select(c => new AiChartPoint(c.Name, c.Amount, AiAnalysisRules.BuildChartMoneyLabel(c.Amount))).ToList()));
        }

        // Flag unusual single expense spikes vs mean of FY expenses
        var fyActiveExp = ds.ExpensesInFy.Where(e => !e.IsCancelled).ToList();
        if (fyActiveExp.Count >= 5)
        {
            var avgExp = fyActiveExp.Average(e => e.Amount);
            var spikes = activeExpenses.Where(e => e.Amount >= avgExp * AiAnalysisRules.ExpenseSpikeMultiplier).ToList();
            foreach (var sp in spikes.Take(3))
            {
                unusual.Add($"هزینه غیرعادی «{sp.Category?.Name ?? sp.Description}» به مبلغ {AiAnalysisRules.FormatRial(sp.Amount)} (بیش از ۲ برابر میانگین {AiAnalysisRules.FormatRial(avgExp)}).");
            }
        }

        if (activeExpenses.Count == 0 && incomes.Count == 0)
        {
            details.Add("در این بازه زمانی هزینه یا درآمد متفرقه‌ای ثبت نشده است.");
        }
        else if (incTotal >= expTotal && expTotal > 0m)
        {
            positives.Add("درآمدهای متفرقه بازه بیشتر از هزینه‌های ثبت‌شده است.");
        }

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ExpenseIncomeAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ExpenseIncomeAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"هزینه‌های بازه: {AiAnalysisRules.FormatRial(expTotal)} ({AiAnalysisRules.FormatCount(activeExpenses.Count)} فقره) | درآمدهای متفرقه: {AiAnalysisRules.FormatRial(incTotal)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            UnusualActivities = unusual,
            Stats = stats,
            KpiCards = kpis,
            Charts = charts,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Expenses, AiNavigationTarget.ExpenseSheet],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 12. InventoryAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeInventory(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var positives = new List<string>();
        var missing = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();
        var kpis = new List<AiKpiCard>();

        var tracked = ds.Products.Where(p => p.TrackInventory).ToList();
        if (tracked.Count == 0)
        {
            missing.Add("هیچ کالای قابل‌کنترل موجودی (TrackInventory) در سیستم تعریف نشده است.");
            return MakeInsufficient(AnalyzerKey.InventoryAnalysis, AnalyzerKind.Financial,
                "هنوز کالای انباری در سیستم تعریف نشده است.", missing, [AiNavigationTarget.Inventory]);
        }

        var stockByProduct = ds.InventoryMovementsUpToEnd
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        decimal totalValue = 0m;
        int negativeCount = 0;
        int lowCount = 0;
        int zeroCostWithStock = 0;

        foreach (var p in tracked)
        {
            var qty = stockByProduct.TryGetValue(p.Id, out var q) ? q : 0m;
            if (qty < 0m) negativeCount++;
            if (p.MinimumStock > 0m && qty < p.MinimumStock) lowCount++;
            if (qty > 0m && p.AverageCost <= 0m) zeroCostWithStock++;
            if (qty > 0m && p.AverageCost > 0m) totalValue += qty * p.AverageCost;
        }

        var inQty = ds.InventoryMovementsInPeriod.Where(m => m.Type == InventoryMovementType.Receipt).Sum(m => m.Quantity);
        var outQty = ds.InventoryMovementsInPeriod.Where(m => m.Type == InventoryMovementType.Issue).Sum(m => m.Quantity);
        var scrapValue = ds.ScrapEntriesInPeriod.Sum(s => s.Quantity * s.UnitCost);

        var fVal = ds.AddFact("inv.total_value", "انبار", "ارزش تقریبی موجودی (بهای میانگین)", totalValue, AiAnalysisRules.FormatRial(totalValue), "ریال", "Products/InventoryMovements");
        var fNeg = ds.AddFact("inv.negative_count", "انبار", "کالاهای دارای موجودی منفی", negativeCount, AiAnalysisRules.FormatCount(negativeCount), "قلم", "InventoryMovements");
        var fLow = ds.AddFact("inv.low_stock_count", "انبار", "کالاهای زیر حداقل موجودی", lowCount, AiAnalysisRules.FormatCount(lowCount), "قلم", "Products/InventoryMovements");
        factIds.AddRange([fVal, fNeg, fLow]);

        stats.Add(new("tracked_products", "کالاهای انباری", tracked.Count, AiAnalysisRules.FormatCount(tracked.Count), "قلم"));
        stats.Add(new("total_value", "ارزش موجودی", totalValue, AiAnalysisRules.FormatRial(totalValue), "ریال"));
        stats.Add(new("negative_count", "موجودی منفی", negativeCount, AiAnalysisRules.FormatCount(negativeCount), "قلم"));
        stats.Add(new("low_stock_count", "زیر حداقل موجودی", lowCount, AiAnalysisRules.FormatCount(lowCount), "قلم"));
        stats.Add(new("scrap_value", "ارزش ضایعات بازه", scrapValue, AiAnalysisRules.FormatRial(scrapValue), "ریال"));

        kpis.Add(new(fVal, "ارزش موجودی انبار", AiAnalysisRules.FormatRial(totalValue), $"{AiAnalysisRules.FormatCount(tracked.Count)} کالا", "primary"));
        kpis.Add(new(fNeg, "موجودی منفی", $"{AiAnalysisRules.FormatCount(negativeCount)} کالا", null, negativeCount > 0 ? "danger" : "positive"));
        kpis.Add(new(fLow, "زیر نقطه سفارش", $"{AiAnalysisRules.FormatCount(lowCount)} کالا", null, lowCount > 0 ? "warning" : "positive"));

        details.Add($"گردش بازه انبار: ورود {AiAnalysisRules.FormatQty(inQty)} واحد | خروج {AiAnalysisRules.FormatQty(outQty)} واحد.");
        if (scrapValue > 0m)
            alerts.Add($"ارزش ضایعات ثبت‌شده در بازه برابر {AiAnalysisRules.FormatRial(scrapValue)} است.");
        if (negativeCount > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(negativeCount)} کالا دارای موجودی منفی هستند که نیازمند اصلاح کاردکس انبار است.");
        if (lowCount > 0)
            alerts.Add($"{AiAnalysisRules.FormatCount(lowCount)} کالا زیر حداقل موجودی (MinimumStock) قرار دارند.");
        if (zeroCostWithStock > 0)
            missing.Add($"{AiAnalysisRules.FormatCount(zeroCostWithStock)} کالای دارای موجودی مثبت فاقد بهای میانگین (AverageCost) هستند.");
        if (negativeCount == 0 && lowCount == 0)
            positives.Add("هیچ کالایی دارای موجودی منفی یا زیر حداقل موجودی نیست.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.InventoryAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.InventoryAnalysis).Title,
            Status = missing.Count > 0 ? AnalyzerStatus.Partial : AnalyzerStatus.Complete,
            DataCompleteness = missing.Count > 0 ? AiDataCompleteness.Partial : AiDataCompleteness.Complete,
            Summary = $"ارزش موجودی {AiAnalysisRules.FormatRial(totalValue)} | منفی: {AiAnalysisRules.FormatCount(negativeCount)} | کم‌موجودی: {AiAnalysisRules.FormatCount(lowCount)}.",
            Details = details,
            Alerts = alerts,
            PositivePoints = positives,
            MissingData = missing,
            Stats = stats,
            KpiCards = kpis,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.Inventory],
        };
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 13. ProformaAndReturnsAnalysis
    // ─────────────────────────────────────────────────────────────────────────
    private static AnalysisResult AnalyzeProformasAndReturns(AiAccountingDataset ds)
    {
        var details = new List<string>();
        var alerts = new List<string>();
        var stats = new List<AnalyzerStat>();
        var factIds = new List<string>();

        var sp = ds.SalesProformasInPeriod;
        var pp = ds.PurchaseProformasInPeriod;
        var sr = ds.SalesReturnsInPeriod.Where(r => r.Status == ReturnStatus.Confirmed).ToList();
        var pr = ds.PurchaseReturnsInPeriod.Where(r => r.Status == ReturnStatus.Confirmed).ToList();

        var srHealthy = sr.SelectMany(r => r.Lines).Where(l => l.Condition == ReturnItemCondition.Healthy).Sum(l => l.LineTotal);
        var srDefective = sr.SelectMany(r => r.Lines).Where(l => l.Condition == ReturnItemCondition.Defective).Sum(l => l.LineTotal);
        var srScrap = sr.SelectMany(r => r.Lines).Where(l => l.Condition == ReturnItemCondition.Scrap).Sum(l => l.LineTotal);

        var fSp = ds.AddFact("pf.sales_proforma_count", "پیش‌فاکتور و برگشت", "پیش‌فاکتورهای فروش بازه", sp.Count, AiAnalysisRules.FormatCount(sp.Count), "عدد", "SalesProformas");
        var fSr = ds.AddFact("pf.sales_return_total", "پیش‌فاکتور و برگشت", "جمع برگشت از فروش قطعی", sr.Sum(r => r.Total), AiAnalysisRules.FormatRial(sr.Sum(r => r.Total)), "ریال", "SalesReturns");
        var fPr = ds.AddFact("pf.purchase_return_total", "پیش‌فاکتور و برگشت", "جمع برگشت از خرید قطعی", pr.Sum(r => r.Total), AiAnalysisRules.FormatRial(pr.Sum(r => r.Total)), "ریال", "PurchaseReturns");
        factIds.AddRange([fSp, fSr, fPr]);

        stats.Add(new("sales_proformas", "پیش‌فاکتور فروش", sp.Count, AiAnalysisRules.FormatCount(sp.Count), "عدد"));
        stats.Add(new("purchase_proformas", "پیش‌فاکتور خرید", pp.Count, AiAnalysisRules.FormatCount(pp.Count), "عدد"));
        stats.Add(new("sales_returns_total", "برگشت از فروش قطعی", sr.Sum(r => r.Total), AiAnalysisRules.FormatRial(sr.Sum(r => r.Total)), "ریال"));
        stats.Add(new("purchase_returns_total", "برگشت از خرید قطعی", pr.Sum(r => r.Total), AiAnalysisRules.FormatRial(pr.Sum(r => r.Total)), "ریال"));

        details.Add($"پیش‌فاکتور فروش بازه: {AiAnalysisRules.FormatCount(sp.Count)} عدد (باز: {AiAnalysisRules.FormatCount(sp.Count(x => x.Status == ProformaStatus.Registered))} | تبدیل‌شده: {AiAnalysisRules.FormatCount(sp.Count(x => x.Status == ProformaStatus.Converted))} | منقضی: {AiAnalysisRules.FormatCount(sp.Count(x => x.Status == ProformaStatus.Expired))}).");
        details.Add($"پیش‌فاکتور خرید بازه: {AiAnalysisRules.FormatCount(pp.Count)} عدد (تبدیل‌شده: {AiAnalysisRules.FormatCount(pp.Count(x => x.Status == ProformaStatus.Converted))}).");
        details.Add($"برگشت از فروش ({AiAnalysisRules.FormatCount(sr.Count)} سند): سالم {AiAnalysisRules.FormatRial(srHealthy)} | معیوب {AiAnalysisRules.FormatRial(srDefective)} | ضایعات {AiAnalysisRules.FormatRial(srScrap)}.");
        details.Add($"برگشت از خرید ({AiAnalysisRules.FormatCount(pr.Count)} سند): {AiAnalysisRules.FormatRial(pr.Sum(r => r.Total))}.");

        if (srDefective + srScrap > 0m)
            alerts.Add($"مبلغ {AiAnalysisRules.FormatRial(srDefective + srScrap)} از کالاهای برگشتی از فروش معیوب یا ضایعاتی بوده است.");

        return new AnalysisResult
        {
            AnalyzerKey = AnalyzerKey.ProformaAndReturnsAnalysis,
            Kind = AnalyzerKind.Financial,
            AnalyzerTitle = AnalyzerRegistry.Get(AnalyzerKey.ProformaAndReturnsAnalysis).Title,
            Status = AnalyzerStatus.Complete,
            DataCompleteness = AiDataCompleteness.Complete,
            Summary = $"پیش‌فاکتور فروش: {AiAnalysisRules.FormatCount(sp.Count)} | خرید: {AiAnalysisRules.FormatCount(pp.Count)} | برگشت فروش: {AiAnalysisRules.FormatRial(sr.Sum(r => r.Total))} | برگشت خرید: {AiAnalysisRules.FormatRial(pr.Sum(r => r.Total))}.",
            Details = details,
            Alerts = alerts,
            Stats = stats,
            SourceFactIds = factIds,
            RelatedPageRoutes = [AiNavigationTarget.SalesReturns, AiNavigationTarget.PurchaseReturns],
        };
    }

    private static string ReceiptTypeLabel(ReceiptPaymentType t) => t switch
    {
        ReceiptPaymentType.Cash => "نقدی",
        ReceiptPaymentType.BankTransfer => "حواله بانکی",
        ReceiptPaymentType.Check => "چک",
        ReceiptPaymentType.Pos => "کارتخوان",
        _ => t.ToString(),
    };

    internal static AnalysisResult MakeInsufficient(
        AnalyzerKey key,
        AnalyzerKind kind,
        string summary,
        List<string> missing,
        List<AiNavigationTarget> routes) => new()
    {
        AnalyzerKey = key,
        Kind = kind,
        AnalyzerTitle = AnalyzerRegistry.Get(key).Title,
        Status = AnalyzerStatus.Insufficient,
        DataCompleteness = AiDataCompleteness.Insufficient,
        Summary = summary,
        MissingData = missing,
        RelatedPageRoutes = routes,
    };
}
