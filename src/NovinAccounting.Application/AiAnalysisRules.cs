using System.Globalization;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Application;

/// <summary>
/// Centralized, transparent thresholds and deterministic intent routing for all 22 analyzers.
/// Zero hidden magic numbers; every rule can be inspected and unit-tested.
/// </summary>
public static class AiAnalysisRules
{
    public const string EngineName = "Novin Rule-Based Financial Engine";
    public const string EngineVersion = "2.0.0-offline";

    // ── Check & Calendar Windows ──
    public const int CheckDueSoonDays = 7;
    public const int CalendarShortDays = 30;
    public const int CalendarMediumDays = 60;
    public const int CalendarLongDays = 90;

    // ── Risk & Anomaly Thresholds ──
    public const decimal HighReturnRatePercent = 10m;
    public const decimal ElevatedReturnRatePercent = 5m;
    public const decimal HighDiscountRatePercent = 15m;
    public const decimal CreditLimitWarningRatio = 0.85m;
    public const decimal ExpenseSpikeMultiplier = 2.0m;
    public const decimal CashDifferenceAlertThreshold = 100_000m;
    public const decimal ConcentrationWarningPercent = 40m;
    public const decimal MinimumUnitCostCoveragePercent = 70m;
    public const decimal LowStockCoverDays = 7m;
    public const decimal OverstockCoverDays = 180m;

    // ── Cross-Sell Minimums ──
    public const int CrossSellMinMultiLineInvoices = 3;
    public const int CrossSellMinPairCoOccurrences = 2;
    public const int CrossSellMaxPairs = 10;

    // ── Aging Buckets (days from invoice date) ──
    public const int AgingCurrentMaxDays = 30;
    public const int AgingBucket31To60 = 60;
    public const int AgingBucket61To90 = 90;

    // ── Display Limits (display-only, NEVER truncating financial calculations!) ──
    public const int TopDisplayItems = 8;

    private static readonly PersianCalendar Pc = new();

    /// <summary>
    /// Maps each of the 8 predefined report cards to its exact set of financial and smart analyzers.
    /// </summary>
    public static IReadOnlyList<AnalyzerKey> ResolveAnalyzersForReport(AiReportType reportType) => reportType switch
    {
        AiReportType.DailySmart =>
        [
            AnalyzerKey.SalesAnalysis,
            AnalyzerKey.PurchaseAnalysis,
            AnalyzerKey.PaymentReceiptAnalysis,
            AnalyzerKey.ChequeAnalysis,
            AnalyzerKey.BankAnalysis,
            AnalyzerKey.CashierAnalysis,
            AnalyzerKey.InventoryAnalysis,
            AnalyzerKey.AccountingAnalysis,
            AnalyzerKey.ExpenseIncomeAnalysis,
            AnalyzerKey.SmartFinancialAlerts,
            AnalyzerKey.FinancialCalendar,
        ],
        AiReportType.SalesAnalysis =>
        [
            AnalyzerKey.SalesAnalysis,
            AnalyzerKey.ProformaAndReturnsAnalysis,
            AnalyzerKey.SalesPerformance,
            AnalyzerKey.CustomerProfitability,
            AnalyzerKey.ProductCrossSell,
            AnalyzerKey.ProformaConversion,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.PurchaseAnalysis =>
        [
            AnalyzerKey.PurchaseAnalysis,
            AnalyzerKey.ProformaAndReturnsAnalysis,
            AnalyzerKey.ProformaConversion,
            AnalyzerKey.CustomerSupplierRisk,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.TreasuryAndBank =>
        [
            AnalyzerKey.PaymentReceiptAnalysis,
            AnalyzerKey.BankAnalysis,
            AnalyzerKey.CashierAnalysis,
            AnalyzerKey.ChequeAnalysis,
            AnalyzerKey.CashflowIntelligence,
            AnalyzerKey.FinancialCalendar,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.InventoryAndGoods =>
        [
            AnalyzerKey.InventoryAnalysis,
            AnalyzerKey.SmartInventory,
            AnalyzerKey.ProductCrossSell,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.PartiesAnalysis =>
        [
            AnalyzerKey.PartyAnalysis,
            AnalyzerKey.ReceivablesPayablesAnalysis,
            AnalyzerKey.CustomerSupplierRisk,
            AnalyzerKey.CustomerProfitability,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.ExpenseAndIncome =>
        [
            AnalyzerKey.ExpenseIncomeAnalysis,
            AnalyzerKey.PaymentReceiptAnalysis,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        AiReportType.FinancialOverview =>
        [
            AnalyzerKey.FinancialOverview,
            AnalyzerKey.AccountingAnalysis,
            AnalyzerKey.SalesAnalysis,
            AnalyzerKey.PurchaseAnalysis,
            AnalyzerKey.ReceivablesPayablesAnalysis,
            AnalyzerKey.ExpenseIncomeAnalysis,
            AnalyzerKey.CashflowIntelligence,
            AnalyzerKey.SmartFinancialAlerts,
        ],
        _ => [AnalyzerKey.FinancialOverview, AnalyzerKey.SmartFinancialAlerts],
    };

    /// <summary>
    /// Rule-based intent detector mapping Persian/English report keywords to the best matching AiReportType.
    /// Zero LLM/embedding involvement.
    /// </summary>
    public static AiReportType DetectIntent(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return AiReportType.FinancialOverview;
        var q = query.Trim().ToLowerInvariant();
        if (q.Contains("روزانه") || q.Contains("امروز") || q.Contains("daily")) return AiReportType.DailySmart;
        if (q.Contains("فروش") || q.Contains("مکمل") || q.Contains("sales") || q.Contains("cross")) return AiReportType.SalesAnalysis;
        if (q.Contains("خرید") || q.Contains("تأمین") || q.Contains("تامین") || q.Contains("purchase")) return AiReportType.PurchaseAnalysis;
        if (q.Contains("بانک") || q.Contains("خزانه") || q.Contains("چک") || q.Contains("نقد") || q.Contains("صندوق") || q.Contains("bank") || q.Contains("cash") || q.Contains("check")) return AiReportType.TreasuryAndBank;
        if (q.Contains("انبار") || q.Contains("کالا") || q.Contains("موجودی") || q.Contains("ضایعات") || q.Contains("inventory")) return AiReportType.InventoryAndGoods;
        if (q.Contains("شخص") || q.Contains("اشخاص") || q.Contains("مشتری") || q.Contains("بدهکار") || q.Contains("طلب") || q.Contains("بدهی") || q.Contains("ریسک") || q.Contains("party")) return AiReportType.PartiesAnalysis;
        if (q.Contains("هزینه") || q.Contains("درآمد") || q.Contains("expense") || q.Contains("income")) return AiReportType.ExpenseAndIncome;
        return AiReportType.FinancialOverview;
    }

    public static (DateTime Start, DateTime End, string LabelJalali) ResolvePeriod(
        AiDatePreset preset,
        FiscalYear fy,
        DateTime? customFrom = null,
        DateTime? customTo = null,
        DateTime? referenceTodayLocal = null)
    {
        var today = (referenceTodayLocal ?? DateTime.Now).Date;
        DateTime start;
        DateTime end;

        switch (preset)
        {
            case AiDatePreset.Today:
                start = today;
                end = EndOfDay(today);
                break;

            case AiDatePreset.Yesterday:
                var y = today.AddDays(-1);
                start = y;
                end = EndOfDay(y);
                break;

            case AiDatePreset.CurrentWeek:
                var daysSinceSaturday = ((int)today.DayOfWeek + 1) % 7;
                start = today.AddDays(-daysSinceSaturday);
                end = EndOfDay(start.AddDays(6));
                break;

            case AiDatePreset.CurrentMonth:
                var (cy, cm, _) = PersianCalendarHelper.ToJalali(today);
                start = PersianCalendarHelper.ToGregorian(cy, cm, 1);
                var daysInCurrentMonth = cm <= 6 ? 31 : (cm <= 11 ? 30 : GetEsfandDays(cy));
                end = EndOfDay(PersianCalendarHelper.ToGregorian(cy, cm, daysInCurrentMonth));
                break;

            case AiDatePreset.PreviousMonth:
                var (py, pm, _) = PersianCalendarHelper.ToJalali(today);
                if (pm == 1) { py--; pm = 12; } else pm--;
                start = PersianCalendarHelper.ToGregorian(py, pm, 1);
                var daysInPrevMonth = pm <= 6 ? 31 : (pm <= 11 ? 30 : GetEsfandDays(py));
                end = EndOfDay(PersianCalendarHelper.ToGregorian(py, pm, daysInPrevMonth));
                break;

            case AiDatePreset.CustomRange:
                var cf = (customFrom ?? fy.StartDate).Date;
                var ct = (customTo ?? cf).Date;
                if (ct < cf) (cf, ct) = (ct, cf);
                start = cf;
                end = EndOfDay(ct);
                break;

            case AiDatePreset.FullFiscalYear:
            default:
                start = fy.StartDate.Date;
                end = EndOfDay(fy.EndDate.Date);
                break;
        }

        var label = start.Date == end.Date
            ? FormatJalali(start)
            : $"{FormatJalali(start)} تا {FormatJalali(end)}";

        return (start, end, label);
    }

    public static DateTime EndOfDay(DateTime date) => date.Date.AddDays(1).AddTicks(-1);

    public static int GetEsfandDays(int jYear) => Pc.IsLeapYear(jYear) ? 30 : 29;

    public static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    public static string FormatRial(decimal amount) =>
        $"{PersianNumberHelper.FormatMoney(AccountingEngine.Round(amount))} ریال";

    public static string FormatCount(int count) =>
        PersianNumberHelper.ToPersianDigits(count.ToString("N0", CultureInfo.InvariantCulture));

    public static string FormatQty(decimal qty) =>
        PersianNumberHelper.ToPersianDigits(qty.ToString("0.##", CultureInfo.InvariantCulture));

    public static string FormatPct(decimal pct) =>
        $"{PersianNumberHelper.ToPersianDigits(decimal.Round(pct, 1).ToString("0.0", CultureInfo.InvariantCulture))}٪";

    public static string BuildChartMoneyLabel(decimal value)
    {
        var abs = Math.Abs(value);
        var sign = value < 0m ? "-" : "";
        if (abs >= 1_000_000_000m)
            return $"{sign}{PersianNumberHelper.ToPersianDigits((abs / 1_000_000_000m).ToString("0.##", CultureInfo.InvariantCulture))} م.ر";
        if (abs >= 1_000_000m)
            return $"{sign}{PersianNumberHelper.ToPersianDigits((abs / 1_000_000m).ToString("0.##", CultureInfo.InvariantCulture))} م.ریال";
        return PersianNumberHelper.FormatMoney(AccountingEngine.Round(value));
    }

    public static int CalculatePeriodDays(DateTime start, DateTime end) =>
        Math.Max(1, (int)(end.Date - start.Date).TotalDays + 1);
}
