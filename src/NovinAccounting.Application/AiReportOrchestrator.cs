using System.Diagnostics;

namespace NovinAccounting.Application;

/// <summary>
/// Orchestrates the pure C# Rule-Based &amp; Heuristic Financial Intelligence Engine.
/// Pipeline:
/// 1. Resolve relevant subset of the 22 analyzers (or execute any single analyzer directly for testing).
/// 2. Load targeted, read-only, untruncated data from SQLite via AccountingDataReader (AsNoTracking).
/// 3. Execute deterministic financial analyzers (13) and heuristic smart analyzers (9).
/// 4. Evaluate completeness and build Persian action guides routed through ShowOnlyPage.
/// 5. Compose formal Persian narrative via PersianReportTextBuilder.
/// 6. Save immutable versioned snapshot to {DbDir}/AIReports/History/ (ZERO SQLite writes).
/// </summary>
public sealed class AiReportOrchestrator
{
    private readonly AccountingDataReader _reader;
    private readonly AiReportHistoryStore _historyStore;

    public AiReportOrchestrator(string dbPath, AiReportHistoryStore? historyStore = null)
    {
        _reader = new AccountingDataReader(dbPath);
        _historyStore = historyStore ?? new AiReportHistoryStore(dbPath);
    }

    public AiReportHistoryStore HistoryStore => _historyStore;

    /// <summary>
    /// Executes a single analyzer independently on the specified fiscal year and Jalali range.
    /// Useful for targeted diagnostics and unit tests across all 22 analyzers.
    /// </summary>
    public AnalysisResult RunSingleAnalyzer(
        AnalyzerKey analyzerKey,
        int fiscalYearId,
        AiDatePreset preset = AiDatePreset.FullFiscalYear,
        DateTime? customFrom = null,
        DateTime? customTo = null,
        DateTime? referenceTodayLocal = null)
    {
        var req = new AiReportRequest(AiReportType.FinancialOverview, fiscalYearId, preset, customFrom, customTo, SaveToHistory: false);
        var ds = _reader.LoadDataset(req, [analyzerKey], referenceTodayLocal);
        return ExecuteAnalyzer(analyzerKey, ds);
    }

    public Task<AiGeneratedReport> GenerateReportAsync(
        AiReportRequest request,
        DateTime? referenceTodayLocal = null,
        IProgress<AiProgressReport>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() => GenerateReport(request, referenceTodayLocal, progress, ct), ct);
    }

    public AiGeneratedReport GenerateReport(
        AiReportRequest request,
        DateTime? referenceTodayLocal = null,
        IProgress<AiProgressReport>? progress = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        ct.ThrowIfCancellationRequested();

        progress?.Report(new AiProgressReport(AiProgressStage.Preparing, "در حال آماده‌سازی قوانین تحلیل...", 0.08));
        var entry = AiReportCatalog.GetEntry(request.ReportType);
        var analyzerKeys = AiAnalysisRules.ResolveAnalyzersForReport(request.ReportType);

        ct.ThrowIfCancellationRequested();
        progress?.Report(new AiProgressReport(AiProgressStage.ReadingDatabase, "در حال خواندن اطلاعات واقعی از SQLite (فقط‌خواندنی)...", 0.25));
        var ds = _reader.LoadDataset(request, analyzerKeys, referenceTodayLocal);

        var results = new List<AnalysisResult>(analyzerKeys.Count);
        for (int i = 0; i < analyzerKeys.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var key = analyzerKeys[i];
            var meta = AnalyzerRegistry.Get(key);
            var ratio = 0.35 + (0.40 * (i + 1) / Math.Max(1, analyzerKeys.Count));
            progress?.Report(new AiProgressReport(AiProgressStage.RunningAnalyzers, $"در حال اجرای «{meta.Title}»...", ratio));
            results.Add(ExecuteAnalyzer(key, ds));
        }

        ct.ThrowIfCancellationRequested();
        progress?.Report(new AiProgressReport(AiProgressStage.CheckingCompleteness, "در حال ارزیابی کامل‌بودن داده‌ها و تولید راهنمای اقدام...", 0.82));
        var (completeness, missingItems, actionGuides) = AiDataCompletenessChecker.Evaluate(ds, results);

        progress?.Report(new AiProgressReport(AiProgressStage.BuildingNarrative, "در حال تدوین متن رسمی گزارش فارسی...", 0.90));
        var (summary, highlights, positives, warnings, unusual, recs) =
            PersianReportTextBuilder.BuildNarrative(ds, entry, completeness, results);

        var kpis = results.SelectMany(r => r.KpiCards).Take(8).ToList();
        var charts = results.SelectMany(r => r.Charts).Where(c => c.Points.Count > 0).ToList();
        var relatedRoutes = results.SelectMany(r => r.RelatedPageRoutes).Distinct().ToList();
        var sourceFactIds = ds.CollectedFacts.Where(f => f.HasData).Select(f => f.FactId).Distinct().ToList();

        var snapshotId = $"SNP-{ds.FiscalYear.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
        var snapshot = new AiSnapshot(
            SnapshotId: snapshotId,
            ReportType: request.ReportType,
            ReportTitle: entry.Title,
            FiscalYearId: ds.FiscalYear.Id,
            FiscalYearTitle: ds.FiscalYear.Title,
            FiscalYearIsClosed: ds.FiscalYear.IsClosed,
            PeriodStart: ds.PeriodStart,
            PeriodEnd: ds.PeriodEnd,
            PeriodLabelJalali: ds.PeriodLabelJalali,
            GeneratedAtUtc: ds.GeneratedAtUtc,
            DataCompleteness: completeness,
            Facts: ds.CollectedFacts,
            KpiCards: kpis,
            Charts: charts,
            MissingData: missingItems,
            ActionGuides: actionGuides,
            DataSourcesUsed: ds.LoadedSources.OrderBy(s => s).ToList(),
            DeterministicHighlights: highlights,
            DeterministicPositivePoints: positives,
            DeterministicWarnings: warnings,
            DeterministicUnusualActivities: unusual,
            DeterministicRecommendations: recs,
            DeterministicSummary: summary);

        var mode = completeness switch
        {
            AiDataCompleteness.Complete => AiAnalysisMode.RuleBasedOffline,
            AiDataCompleteness.Partial => AiAnalysisMode.RuleBasedPartialData,
            _ => AiAnalysisMode.RuleBasedInsufficientData,
        };

        var version = _historyStore.GetNextVersion(request.ReportType, ds.FiscalYear.Id, ds.PeriodLabelJalali);
        var reportId = Guid.NewGuid().ToString("N");
        sw.Stop();

        var report = new AiGeneratedReport(
            ReportId: reportId,
            Version: version,
            Snapshot: snapshot,
            AnalysisMode: mode,
            AnalysisModeLabel: AiReportCatalog.GetAnalysisModeLabel(mode),
            EngineName: AiAnalysisRules.EngineName,
            EngineVersion: AiAnalysisRules.EngineVersion,
            ExecutionDurationMs: sw.ElapsedMilliseconds,
            ExecutiveSummary: summary,
            KeyHighlights: highlights,
            PositivePoints: positives,
            Warnings: warnings,
            UnusualActivities: unusual,
            Recommendations: recs,
            SourceFactIds: sourceFactIds,
            AnalyzerResults: results,
            RelatedPageRoutes: relatedRoutes,
            SavedToHistory: false,
            SavedFilePath: null,
            ExecutionScope: "RuleBased-InProcess-Offline");

        if (request.SaveToHistory)
        {
            progress?.Report(new AiProgressReport(AiProgressStage.SavingHistory, "در حال ذخیره نسخه جدید گزارش در تاریخچه...", 0.96));
            var savedPath = _historyStore.SaveReport(report);
            report = report with { SavedToHistory = true, SavedFilePath = savedPath };
        }

        progress?.Report(new AiProgressReport(AiProgressStage.Completed, "گزارش هوشمند آماده شد", 1.0));
        return report;
    }

    private static AnalysisResult ExecuteAnalyzer(AnalyzerKey key, AiAccountingDataset ds)
    {
        var meta = AnalyzerRegistry.Get(key);
        return meta.Kind == AnalyzerKind.Financial
            ? FinancialAnalyzers.Run(key, ds)
            : SmartAnalyzers.Run(key, ds);
    }
}
