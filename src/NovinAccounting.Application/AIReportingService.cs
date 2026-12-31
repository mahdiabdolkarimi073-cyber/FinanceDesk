using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Application;

/// <summary>
/// Thin facade over AiReportOrchestrator for the pure C# Rule-Based &amp; Heuristic
/// Financial Intelligence Engine (22 analyzers: 13 financial + 9 smart).
/// ZERO LLM, ZERO LLamaSharp, ZERO GGUF, ZERO API/HTTP, ZERO internet, ZERO SQLite writes.
/// </summary>
public sealed class AIReportingService
{
    private readonly AiReportOrchestrator _orchestrator;

    public AIReportingService(string dbPath, AiReportHistoryStore? historyStore = null)
    {
        _orchestrator = new AiReportOrchestrator(dbPath, historyStore);
    }

    public AiReportHistoryStore HistoryStore => _orchestrator.HistoryStore;
    public AiReportOrchestrator Orchestrator => _orchestrator;

    public static (DateTime Start, DateTime End, string LabelJalali) ResolvePeriod(
        AiDatePreset preset,
        FiscalYear fy,
        DateTime? customFrom = null,
        DateTime? customTo = null,
        DateTime? referenceTodayLocal = null) =>
        AiAnalysisRules.ResolvePeriod(preset, fy, customFrom, customTo, referenceTodayLocal);

    public Task<AiGeneratedReport> GenerateReportAsync(
        AiReportRequest request,
        DateTime? referenceTodayLocal = null,
        IProgress<AiProgressReport>? progress = null,
        CancellationToken ct = default) =>
        _orchestrator.GenerateReportAsync(request, referenceTodayLocal, progress, ct);

    public AiGeneratedReport GenerateReport(
        AiReportRequest request,
        DateTime? referenceTodayLocal = null,
        IProgress<AiProgressReport>? progress = null,
        CancellationToken ct = default) =>
        _orchestrator.GenerateReport(request, referenceTodayLocal, progress, ct);

    public AnalysisResult RunSingleAnalyzer(
        AnalyzerKey analyzerKey,
        int fiscalYearId,
        AiDatePreset preset = AiDatePreset.FullFiscalYear,
        DateTime? customFrom = null,
        DateTime? customTo = null,
        DateTime? referenceTodayLocal = null) =>
        _orchestrator.RunSingleAnalyzer(analyzerKey, fiscalYearId, preset, customFrom, customTo, referenceTodayLocal);
}
