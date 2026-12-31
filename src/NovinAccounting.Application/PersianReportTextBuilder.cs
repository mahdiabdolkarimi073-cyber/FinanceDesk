using System.Text;

namespace NovinAccounting.Application;

/// <summary>
/// Pure template-based Persian narrative builder.
/// Every sentence is assembled deterministically from verified AnalysisResult outputs.
/// Zero LLM calls, zero hallucinated numbers.
/// </summary>
public static class PersianReportTextBuilder
{
    public static (
        string ExecutiveSummary,
        List<string> Highlights,
        List<string> Positives,
        List<string> Warnings,
        List<string> Unusual,
        List<string> Recommendations)
        BuildNarrative(AiAccountingDataset ds, AiReportCatalogEntry entry, AiDataCompleteness completeness, IReadOnlyList<AnalysisResult> results)
    {
        var sb = new StringBuilder();
        sb.Append($"این گزارش «{entry.Title}» برای {ds.FiscalYear.Title} ");
        sb.Append($"در بازه زمانی {ds.PeriodLabelJalali} توسط موتور تحلیل قانون‌محور داخلی (۱۰۰٪ آفلاین و بدون استفاده از مدل زبانی یا API خارجی) تولید شده است. ");

        var available = results.Where(r => r.Status is AnalyzerStatus.Complete or AnalyzerStatus.Partial).ToList();
        var naCount = results.Count(r => r.Status == AnalyzerStatus.NotAvailable);
        var insuffCount = results.Count(r => r.Status == AnalyzerStatus.Insufficient);

        sb.Append($"از مجموع {AiAnalysisRules.FormatCount(results.Count)} تحلیل‌گر اجراشده، ");
        sb.Append($"{AiAnalysisRules.FormatCount(available.Count)} مورد دارای خروجی تحلیلی");
        if (insuffCount > 0) sb.Append($"، {AiAnalysisRules.FormatCount(insuffCount)} مورد با اطلاعات ناکافی");
        if (naCount > 0) sb.Append($" و {AiAnalysisRules.FormatCount(naCount)} مورد غیرقابل استفاده در وضعیت فعلی داده");
        sb.Append(" بودند. ");

        if (completeness == AiDataCompleteness.Partial)
            sb.Append("به‌دلیل ناقص بودن برخی فیلدها یا نبود داده تکمیلی، بخش‌هایی از گزارش به صورت «جزئی» ارائه شده است.");
        else if (completeness == AiDataCompleteness.Insufficient)
            sb.Append("اطلاعات ثبت‌شده در پایگاه داده برای نتیجه‌گیری کامل مالی در این بازه کافی نیست.");

        var primarySummaries = results
            .Where(r => r.Kind == AnalyzerKind.Financial && r.Status is AnalyzerStatus.Complete or AnalyzerStatus.Partial && !string.IsNullOrWhiteSpace(r.Summary))
            .Take(2)
            .Select(r => r.Summary)
            .ToList();
        if (primarySummaries.Count > 0)
        {
            sb.Append(' ');
            sb.Append(string.Join(" ", primarySummaries));
        }

        var highlights = results
            .Where(r => !string.IsNullOrWhiteSpace(r.Summary) && r.Status is AnalyzerStatus.Complete or AnalyzerStatus.Partial)
            .Select(r => $"{r.AnalyzerTitle}: {r.Summary}")
            .Distinct()
            .ToList();

        var positives = results.SelectMany(r => r.PositivePoints).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        var warnings = results.SelectMany(r => r.Alerts).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        var unusual = results.SelectMany(r => r.UnusualActivities).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        var recs = results.SelectMany(r => r.Recommendations).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();

        return (sb.ToString().Trim(), highlights, positives, warnings, unusual, recs);
    }
}
