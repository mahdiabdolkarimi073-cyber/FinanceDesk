namespace NovinAccounting.Application;

public enum AiReportType
{
    DailySmart = 1,
    SalesAnalysis = 2,
    PurchaseAnalysis = 3,
    TreasuryAndBank = 4,
    InventoryAndGoods = 5,
    PartiesAnalysis = 6,
    ExpenseAndIncome = 7,
    FinancialOverview = 8,
}

public enum AiDatePreset
{
    Today = 1,
    Yesterday = 2,
    CurrentWeek = 3,
    CurrentMonth = 4,
    PreviousMonth = 5,
    CustomRange = 6,
    FullFiscalYear = 7,
}

public enum AiDataCompleteness
{
    Complete = 1,
    Partial = 2,
    Insufficient = 3,
}

public enum AiAnalysisMode
{
    RuleBasedOffline = 1,
    RuleBasedPartialData = 2,
    RuleBasedInsufficientData = 3,
}

public enum AiProgressStage
{
    Preparing = 1,
    ReadingDatabase = 2,
    RunningAnalyzers = 3,
    CheckingCompleteness = 4,
    BuildingNarrative = 5,
    SavingHistory = 6,
    Completed = 7,
}

public sealed record AiProgressReport(
    AiProgressStage Stage,
    string Message,
    double ProgressRatio);

public enum AiNavigationTarget
{
    None = 0,
    Dashboard = 1,
    Documents = 2,
    Accounts = 3,
    Sales = 4,
    SalesReturns = 5,
    Purchases = 6,
    PurchaseReturns = 7,
    ReceiptVouchers = 8,
    PaymentVouchers = 9,
    Treasury = 10,
    Banks = 11,
    Checks = 12,
    CheckOperations = 13,
    Inventory = 14,
    Parties = 15,
    Customers = 16,
    Suppliers = 17,
    Expenses = 18,
    ExpenseSheet = 19,
    Reports = 20,
    FiscalYears = 21,
}

public sealed record AiReportCatalogEntry(
    AiReportType Type,
    string Title,
    string ShortDescription,
    string IconGlyph,
    AiDatePreset DefaultPreset,
    string[] SupportedSources,
    AiDatePreset[] AllowedPresets);

public sealed record ExistingReportAuditEntry(
    string ReportName,
    string ServiceName,
    string MethodName,
    string SourceTables,
    string Notes);

public sealed record AiReportRequest(
    AiReportType ReportType,
    int FiscalYearId,
    AiDatePreset DatePreset,
    DateTime? CustomFrom = null,
    DateTime? CustomTo = null,
    bool SaveToHistory = true,
    string Username = "system");

public sealed record AiFactItem(
    string FactId,
    string Category,
    string Label,
    decimal? NumericValue,
    string FormattedValue,
    string Unit,
    string SourceService,
    bool HasData = true);

public sealed record AiKpiCard(
    string FactId,
    string Label,
    string ValueText,
    string? SubText = null,
    string Tone = "neutral"); // "primary", "positive", "warning", "danger", "neutral"

public sealed record AiChartPoint(
    string Label,
    decimal Value,
    string ValueText,
    string? FactId = null);

public sealed record AiChartSeries(
    string ChartId,
    string Title,
    string Kind, // "bar", "horizontal_bar", "grouped_comparison"
    string UnitLabel,
    List<AiChartPoint> Points,
    string? SecondarySeriesLabel = null,
    List<AiChartPoint>? SecondaryPoints = null);

public sealed record AiMissingDataItem(
    string Category,
    string Message,
    string Severity = "warning"); // "warning" | "info" | "error"

public sealed record AiActionGuide(
    string Title,
    string Description,
    string ButtonLabel,
    AiNavigationTarget Target);

public sealed record AiSnapshot(
    string SnapshotId,
    AiReportType ReportType,
    string ReportTitle,
    int FiscalYearId,
    string FiscalYearTitle,
    bool FiscalYearIsClosed,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    string PeriodLabelJalali,
    DateTime GeneratedAtUtc,
    AiDataCompleteness DataCompleteness,
    List<AiFactItem> Facts,
    List<AiKpiCard> KpiCards,
    List<AiChartSeries> Charts,
    List<AiMissingDataItem> MissingData,
    List<AiActionGuide> ActionGuides,
    List<string> DataSourcesUsed,
    List<string> DeterministicHighlights,
    List<string> DeterministicPositivePoints,
    List<string> DeterministicWarnings,
    List<string> DeterministicUnusualActivities,
    List<string> DeterministicRecommendations,
    string DeterministicSummary);

public sealed record AiSavedReportSummary(
    string ReportId,
    int Version,
    AiReportType ReportType,
    string ReportTitle,
    int FiscalYearId,
    string FiscalYearTitle,
    string PeriodLabelJalali,
    DateTime GeneratedAtUtc,
    string SnapshotId,
    AiDataCompleteness DataCompleteness,
    AiAnalysisMode AnalysisMode,
    string AnalysisModeLabel,
    string FilePath);

public static class AiReportCatalog
{
    private static readonly AiDatePreset[] StandardPresets =
    [
        AiDatePreset.Today,
        AiDatePreset.Yesterday,
        AiDatePreset.CurrentWeek,
        AiDatePreset.CurrentMonth,
        AiDatePreset.PreviousMonth,
        AiDatePreset.CustomRange,
        AiDatePreset.FullFiscalYear,
    ];

    private static readonly AiDatePreset[] DailyPresets =
    [
        AiDatePreset.Today,
        AiDatePreset.Yesterday,
        AiDatePreset.CustomRange,
    ];

    public static IReadOnlyList<AiReportCatalogEntry> Entries { get; } =
    [
        new(
            AiReportType.DailySmart,
            "گزارش روزانه هوشمند",
            "خلاصه کامل فعالیت‌های یک روز مشخص شامل فروش، خرید، دریافت و پرداخت، صندوق، بانک، انبار، اسناد و چک‌ها",
            "\uE787",
            AiDatePreset.Today,
            ["SalesInvoices", "SalesReturns", "PurchaseInvoices", "PurchaseReturns", "Receipts", "Payments", "BankTransactions", "Expenses", "Incomes", "InventoryMovements", "Documents", "Checks"],
            DailyPresets),
        new(
            AiReportType.SalesAnalysis,
            "تحلیل هوشمند فروش",
            "بررسی فروش خالص، تعداد و میانگین فاکتور، فروش نقدی/اعتباری/POS، تخفیف، مالیات، برگشت‌ها، سودآوری مشتریان و فروش مکمل",
            "\uE7BF",
            AiDatePreset.CurrentMonth,
            ["SalesInvoices", "SalesInvoiceLines", "SalesInvoiceSettlements", "SalesReturns", "SalesProformas", "Products"],
            StandardPresets),
        new(
            AiReportType.PurchaseAnalysis,
            "تحلیل هوشمند خرید",
            "تحلیل خرید قطعی، هزینه‌های جانبی، تخفیف‌ها، پرداخت‌های خرید، برگشت از خرید، نرخ تبدیل پیش‌فاکتور و ریسک تأمین‌کنندگان",
            "\uE719",
            AiDatePreset.CurrentMonth,
            ["PurchaseInvoices", "PurchaseInvoiceLines", "PurchaseInvoiceSettlements", "PurchaseReturns", "PurchaseProformas", "Products"],
            StandardPresets),
        new(
            AiReportType.TreasuryAndBank,
            "تحلیل خزانه و بانک",
            "گردش و مانده صندوق و بانک، صندوق‌دارها، دریافت/پرداخت، انتقال وجه، چک‌ها، تقویم مالی و هوشمندی نقدینگی",
            "\uE8C7",
            AiDatePreset.CurrentMonth,
            ["TreasuryAccounts", "Receipts", "Payments", "BankTransactions", "BankReconciliationEntries", "CashierCloseRecords", "Checks", "PosTransactions"],
            StandardPresets),
        new(
            AiReportType.InventoryAndGoods,
            "تحلیل انبار و کالا",
            "موجودی واقعی، ورود و خروج، کالاهای کم‌موجودی، ضایعات، ارزش موجودی، روزهای پوشش، کالاهای راکد و فروش مکمل",
            "\uE7B8",
            AiDatePreset.FullFiscalYear,
            ["Products", "InventoryMovements", "Warehouses", "ScrapInventoryEntries", "SalesInvoiceLines"],
            StandardPresets),
        new(
            AiReportType.PartiesAnalysis,
            "تحلیل اشخاص",
            "مشتریان بدهکار و بستانکار، تأمین‌کنندگان، تطابق کنترل حساب‌ها (1210/2111)، سنی‌سازی، امتیاز ریسک و سودآوری مشتریان",
            "\uE716",
            AiDatePreset.FullFiscalYear,
            ["Parties", "Customers", "Suppliers", "DocumentLines", "SalesInvoices", "PurchaseInvoices", "Checks"],
            StandardPresets),
        new(
            AiReportType.ExpenseAndIncome,
            "تحلیل هزینه و درآمد",
            "دسته‌بندی هزینه‌ها و درآمدها، مقایسه با میانگین دوره، حذف انتقال‌های داخلی و شناسایی جهش‌های غیرعادی",
            "\uE9D2",
            AiDatePreset.CurrentMonth,
            ["Expenses", "ExpenseCategories", "Incomes", "IncomeCategories", "Receipts", "Payments", "DocumentLines"],
            StandardPresets),
        new(
            AiReportType.FinancialOverview,
            "تحلیل وضعیت کلی مالی",
            "تراز آزمایشی، ترازنامه، سود و زیان، مقایسه با سال مالی قبل، کنترل اسناد، نقدینگی و هشدارهای بین‌بخشی",
            "\uE9D9",
            AiDatePreset.FullFiscalYear,
            ["Accounts", "DocumentLines", "Documents", "FiscalYears", "AccountingDocumentService", "ReportService"],
            [AiDatePreset.FullFiscalYear, AiDatePreset.CurrentMonth, AiDatePreset.PreviousMonth, AiDatePreset.CustomRange]),
    ];

    public static AiReportCatalogEntry GetEntry(AiReportType type) =>
        Entries.First(e => e.Type == type);

    public static string GetPresetLabel(AiDatePreset preset) => preset switch
    {
        AiDatePreset.Today => "امروز",
        AiDatePreset.Yesterday => "دیروز",
        AiDatePreset.CurrentWeek => "هفته جاری",
        AiDatePreset.CurrentMonth => "ماه جاری",
        AiDatePreset.PreviousMonth => "ماه گذشته",
        AiDatePreset.CustomRange => "بازه دلخواه",
        AiDatePreset.FullFiscalYear => "کل سال مالی",
        _ => preset.ToString(),
    };

    public static string GetCompletenessLabel(AiDataCompleteness c) => c switch
    {
        AiDataCompleteness.Complete => "کامل",
        AiDataCompleteness.Partial => "جزئی (داده ناقص)",
        AiDataCompleteness.Insufficient => "اطلاعات ناکافی",
        _ => c.ToString(),
    };

    public static string GetAnalysisModeLabel(AiAnalysisMode mode) => mode switch
    {
        AiAnalysisMode.RuleBasedOffline => "موتور تحلیل قانون‌محور داخلی (۱۰۰٪ آفلاین — بدون مدل زبانی و بدون API)",
        AiAnalysisMode.RuleBasedPartialData => "موتور تحلیل قانون‌محور داخلی (گزارش جزئی — بخشی از داده‌ها ناقص است)",
        AiAnalysisMode.RuleBasedInsufficientData => "موتور تحلیل قانون‌محور داخلی (داده کافی برای تحلیل کامل موجود نیست)",
        _ => mode.ToString(),
    };

    /// <summary>
    /// Authoritative audit map of all 30 existing reporting capabilities preserved across NovinAccounting.
    /// </summary>
    public static IReadOnlyList<ExistingReportAuditEntry> ExistingReportsAudit { get; } =
    [
        new("داشبورد مالی", "DashboardService", "GetSummary", "Documents, SalesInvoices, PurchaseInvoices, Checks, Products", "خلاصه KPI داشبورد اصلی"),
        new("دفتر روزنامه", "FiscalYearManagementService", "GetJournalReport", "Documents, DocumentLines, Accounts, Parties, Customers, Suppliers", "تفکیک‌شده بر اساس سال مالی"),
        new("دفتر کل", "ReportService", "GetGeneralLedger", "DocumentLines, Documents, Accounts", "مانده گردش حساب‌های کل"),
        new("دفتر معین", "FiscalYearManagementService", "GetSubsidiaryLedger", "DocumentLines, Documents, Accounts, Parties, Customers, Suppliers", "شامل گردش و مانده رونده"),
        new("تراز آزمایشی", "AccountingDocumentService", "GetTrialBalance", "Accounts, DocumentLines, Documents", "گردش و مانده بدهکار/بستانکار"),
        new("ترازنامه", "ReportService", "GetBalanceSheet", "Accounts, DocumentLines, Documents", "تطابق A = L + E + NP"),
        new("صورت سود و زیان", "ReportService", "GetProfitAndLoss", "Accounts, DocumentLines, Documents", "فروش، برگشت، COGS و سود خالص"),
        new("گزارش فروش", "SalesService / FiscalYearManagementService", "GetSummaries / GetSalesReport", "SalesInvoices, SalesInvoiceLines, SalesInvoiceSettlements, Customers", "فروش قطعی و وضعیت‌ها"),
        new("گزارش خرید", "PurchaseService / FiscalYearManagementService", "GetSummaries / GetPurchaseReport", "PurchaseInvoices, PurchaseInvoiceLines, PurchaseInvoiceSettlements, Suppliers", "خرید قطعی و هزینه‌های جانبی"),
        new("گزارش برگشت از فروش", "SalesReturnService", "GetAll", "SalesReturns, SalesReturnLines, SalesReturnSettlements", "شامل وضعیت کالا (سالم/معیوب/ضایعات)"),
        new("گزارش برگشت از خرید", "PurchaseReturnService", "GetAll", "PurchaseReturns, PurchaseReturnLines, PurchaseReturnSettlements", "تعدیل موجودی و بدهی تأمین‌کننده"),
        new("گردش حساب اشخاص", "FiscalYearManagementService / PartyService", "GetPartyTurnoverReport / GetPartyHistory", "Parties, Customers, Suppliers, DocumentLines", "تفکیک بدهکار/بستانکار"),
        new("گزارش مشتریان و تأمین‌کنندگان", "CustomerSupplierService", "GetCustomerBalances / GetSupplierBalances", "Customers, Suppliers, DocumentLines", "مانده حساب‌های دریافتنی/پرداختنی"),
        new("گزارش صندوق", "TreasuryVoucherReportService / CashierService", "GetCashBoxTurnover / GetReport", "TreasuryAccounts, Receipts, Payments", "گردش و مانده صندوق"),
        new("گزارش بانک", "BankReportService", "GetAccountTurnoverReport / GetAllBankBalancesReport / GetDailySummaryReport / GetMonthlySummaryReport", "Banks, TreasuryAccounts, BankTransactions", "گردش و مانده حساب‌های بانکی"),
        new("گزارش مغایرت بانکی", "BankReconciliationService", "GetEntries / GetUnmatchedSystemTransactions", "BankReconciliationEntries, BankTransactions", "اقلام تطبیق‌نشده و دارای مغایرت"),
        new("گزارش دریافت و پرداخت", "TreasuryVoucherReportService / FiscalYearManagementService", "GetDailyReceipts / GetDailyPayments / GetReceiptsPaymentsReport", "Receipts, Payments, VoucherAllocations", "جدا از فروش و خرید"),
        new("گزارش انتقال وجه", "BankReportService / TreasuryVoucherReportService", "GetTransfersReport / GetAccountTransfers", "BankTransactions, Receipts, Payments", "حذف اثر انتقال داخلی از درآمد/هزینه"),
        new("گزارش چک‌ها", "CheckService / CheckOperationsService", "GetAll / GetDueSoon / GetFilteredChecks / GetOpeningChecks", "Checks, CheckStatusHistories", "سررسید، واگذاری، وصول و برگشتی"),
        new("گزارش انبار و کالا", "InventoryItemService / FiscalYearManagementService", "GetProductsWithStock / GetLowStock / GetInventoryReport", "Products, InventoryMovements, ProductCategories", "موجودی واقعی و بهای میانگین"),
        new("گزارش انبار ضایعات", "WarehouseService", "GetScrapEntries", "Warehouses, ScrapInventoryEntries", "اقلام معیوب و ضایعاتی"),
        new("گزارش هزینه و درآمد", "ExpenseIncomeService / ExpenseSheetService", "GetExpenses / GetIncomes / GetReport", "Expenses, ExpenseCategories, Incomes, IncomeCategories", "دسته‌بندی‌شده بر اساس سال مالی"),
        new("گزارش خزانه‌داری", "FiscalYearManagementService / TreasuryService", "GetTreasuryReport / GetAccountsWithBalances", "TreasuryAccounts, Accounts, DocumentLines", "مانده دفتر کل و تجمیعی"),
        new("گزارش تسویه حساب", "CounterpartySettlementService", "GetOpenDocuments / GetPartySettlementHistory", "SalesInvoices, PurchaseInvoices, VoucherAllocations", "مطالبات و بدهی‌های باز"),
        new("گزارش تهاتر", "AccountOffsetService", "GetAll / GetDetails", "AccountOffsets, AccountOffsetLines", "تهاتر بین طرف‌حساب‌ها"),
        new("گزارش صندوق‌دار و بستن صندوق", "CashierService / CashierCloseService", "GetReport / ComputePreview / GetHistory", "CashierProfiles, CashierCloseRecords", "مغایرت و تحویل صندوق"),
        new("گزارش دارایی‌های ثابت", "FixedAssetService / FixedAssetDisposalService", "GetAll / GetDetails", "FixedAssets, AssetGroups, FixedAssetDisposals", "ورود، استهلاک و خروج دارایی"),
        new("گزارش POS", "PosReportService / PosTransactionService", "GetTerminalTurnoverReport / GetByPspReport / GetDailySummaryReport", "PosTerminals, PosTransactions", "تراکنش‌های موفق/نامشخص/بازیابی‌نشده"),
        new("گزارش پیش‌فاکتورها", "SalesProformaService / PurchaseProformaService", "GetAll", "SalesProformas, PurchaseProformas", "پیش‌فاکتورهای باز و تبدیل‌شده"),
        new("مقایسه چندساله", "FiscalYearManagementService", "GetMultiYearTrialBalance / GetMultiYearProfitLoss", "FiscalYears, Accounts, DocumentLines", "مقایسه سال‌های مالی جداگانه"),
    ];
}
