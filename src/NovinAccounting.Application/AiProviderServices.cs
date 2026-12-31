using System.Globalization;
using System.Text;
using System.Text.Json;

namespace NovinAccounting.Application;

/// <summary>
/// Saves immutable, versioned report snapshots as JSON files under {DbDir}/AIReports/History/.
/// Never overwrites prior versions and never writes to the SQLite accounting database.
/// </summary>
public sealed class AiReportHistoryStore
{
    private readonly string _historyDir;
    private static readonly JsonSerializerOptions WriteOpts = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions ReadOpts = new() { PropertyNameCaseInsensitive = true };

    public AiReportHistoryStore(string dbPath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(dbPath)) ?? AppContext.BaseDirectory;
        _historyDir = Path.Combine(dir, "AIReports", "History");
        Directory.CreateDirectory(_historyDir);
    }

    public int GetNextVersion(AiReportType reportType, int fiscalYearId, string periodLabel)
    {
        var existing = ListReports(fiscalYearId, reportType)
            .Where(r => string.Equals(r.PeriodLabelJalali, periodLabel, StringComparison.Ordinal))
            .Select(r => r.Version)
            .DefaultIfEmpty(0)
            .Max();
        return existing + 1;
    }

    public string SaveReport(AiGeneratedReport report)
    {
        Directory.CreateDirectory(_historyDir);
        var safeStamp = report.Snapshot.GeneratedAtUtc.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var fileName = $"{report.Snapshot.ReportType}_FY{report.Snapshot.FiscalYearId}_v{report.Version}_{safeStamp}_{report.ReportId[..Math.Min(8, report.ReportId.Length)]}.json";
        var fullPath = Path.Combine(_historyDir, fileName);

        var finalReport = report with { SavedToHistory = true, SavedFilePath = fullPath };
        File.WriteAllText(fullPath, JsonSerializer.Serialize(finalReport, WriteOpts), Encoding.UTF8);
        return fullPath;
    }

    public List<AiSavedReportSummary> ListReports(int? fiscalYearId = null, AiReportType? reportType = null)
    {
        if (!Directory.Exists(_historyDir)) return new();
        var list = new List<AiSavedReportSummary>();

        foreach (var file in Directory.GetFiles(_historyDir, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file, Encoding.UTF8);
                var rep = JsonSerializer.Deserialize<AiGeneratedReport>(json, ReadOpts);
                if (rep?.Snapshot is null) continue;
                if (fiscalYearId.HasValue && rep.Snapshot.FiscalYearId != fiscalYearId.Value) continue;
                if (reportType.HasValue && rep.Snapshot.ReportType != reportType.Value) continue;

                list.Add(new AiSavedReportSummary(
                    ReportId: rep.ReportId,
                    Version: rep.Version,
                    ReportType: rep.Snapshot.ReportType,
                    ReportTitle: rep.Snapshot.ReportTitle,
                    FiscalYearId: rep.Snapshot.FiscalYearId,
                    FiscalYearTitle: rep.Snapshot.FiscalYearTitle,
                    PeriodLabelJalali: rep.Snapshot.PeriodLabelJalali,
                    GeneratedAtUtc: rep.Snapshot.GeneratedAtUtc,
                    SnapshotId: rep.Snapshot.SnapshotId,
                    DataCompleteness: rep.Snapshot.DataCompleteness,
                    AnalysisMode: rep.AnalysisMode,
                    AnalysisModeLabel: rep.AnalysisModeLabel,
                    FilePath: file));
            }
            catch
            {
                // Skip unreadable/legacy history entry without crashing the report center.
            }
        }

        return list.OrderByDescending(x => x.GeneratedAtUtc).ThenByDescending(x => x.Version).ToList();
    }

    public AiGeneratedReport? LoadReport(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
        var full = Path.GetFullPath(filePath);
        if (!full.StartsWith(Path.GetFullPath(_historyDir), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("مسیر فایل گزارش خارج از پوشه مجاز تاریخچه است.");

        var json = File.ReadAllText(full, Encoding.UTF8);
        return JsonSerializer.Deserialize<AiGeneratedReport>(json, ReadOpts);
    }

    public DateTime? GetLastGeneratedAtUtc(int? fiscalYearId = null) =>
        ListReports(fiscalYearId).FirstOrDefault()?.GeneratedAtUtc;
}
