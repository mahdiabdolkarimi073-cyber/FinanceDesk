namespace NovinAccounting.Application;

/// <summary>
/// Execution status reported independently by each of the 22 rule-based analyzers.
/// </summary>
public enum AnalyzerStatus
{
    Complete = 1,
    Partial = 2,
    Insufficient = 3,
    NotAvailable = 4,
}

public enum AnalyzerKind
{
    Financial = 1,
    Smart = 2,
}

/// <summary>
/// The 22 rule-based &amp; heuristic analyzers (13 financial + 9 smart).
/// </summary>
public enum AnalyzerKey
{
    // ── 13 Deterministic Financial Analyzers ──
    FinancialOverview = 1,
    SalesAnalysis = 2,
    PurchaseAnalysis = 3,
    PaymentReceiptAnalysis = 4,
    ChequeAnalysis = 5,
    BankAnalysis = 6,
    CashierAnalysis = 7,
    ReceivablesPayablesAnalysis = 8,
    AccountingAnalysis = 9,
    PartyAnalysis = 10,
    ExpenseIncomeAnalysis = 11,
    InventoryAnalysis = 12,
    ProformaAndReturnsAnalysis = 13,

    // ── 9 Heuristic Smart Analyzers ──
    SmartFinancialAlerts = 101,
    CustomerSupplierRisk = 102,
    ProductCrossSell = 103,
    SalesPerformance = 104,
    SmartInventory = 105,
    CustomerProfitability = 106,
    FinancialCalendar = 107,
    ProformaConversion = 108,
    CashflowIntelligence = 109,
}

public sealed record AnalyzerCatalogEntry(
    AnalyzerKey Key,
    AnalyzerKind Kind,
    string Title,
    string Description,
    string SchemaSupportLevel, // "کامل" | "جزئی" | "مشروط به داده"
    string SchemaNotes,
    string[] PrimaryTables);

public sealed record AnalyzerStat(
    string Key,
    string Label,
    decimal? NumericValue,
    string FormattedValue,
    string Unit = "",
    bool HasData = true);

/// <summary>
/// Standard output contract for every financial and smart analyzer.
/// Pure deterministic output grounded strictly in verified SQLite facts.
/// </summary>
public sealed record AnalysisResult
{
    public AnalyzerKey AnalyzerKey { get; init; }
    public AnalyzerKind Kind { get; init; }
    public string AnalyzerTitle { get; init; } = "";
    public AnalyzerStatus Status { get; init; } = AnalyzerStatus.Complete;
    public AiDataCompleteness DataCompleteness { get; init; } = AiDataCompleteness.Complete;
    public string Summary { get; init; } = "";
    public List<string> Details { get; init; } = new();
    public List<string> Alerts { get; init; } = new();
    public List<string> Recommendations { get; init; } = new();
    public List<string> PositivePoints { get; init; } = new();
    public List<string> UnusualActivities { get; init; } = new();
    public List<string> MissingData { get; init; } = new();
    public List<AnalyzerStat> Stats { get; init; } = new();
    public List<AiChartSeries> Charts { get; init; } = new();
    public List<AiKpiCard> KpiCards { get; init; } = new();
    public List<string> SourceFactIds { get; init; } = new();
    public List<AiNavigationTarget> RelatedPageRoutes { get; init; } = new();
    public string? UnavailableReason { get; init; }
}

/// <summary>
/// Complete read-only audit payload for a generated report.
/// </summary>
public sealed record AiGeneratedReport(
    string ReportId,
    int Version,
    AiSnapshot Snapshot,
    AiAnalysisMode AnalysisMode,
    string AnalysisModeLabel,
    string EngineName,
    string EngineVersion,
    long ExecutionDurationMs,
    string ExecutiveSummary,
    List<string> KeyHighlights,
    List<string> PositivePoints,
    List<string> Warnings,
    List<string> UnusualActivities,
    List<string> Recommendations,
    List<string> SourceFactIds,
    List<AnalysisResult> AnalyzerResults,
    List<AiNavigationTarget> RelatedPageRoutes,
    bool SavedToHistory,
    string? SavedFilePath,
    string ExecutionScope = "RuleBased-InProcess-Offline");

public static class AnalyzerRegistry
{
    public static IReadOnlyList<AnalyzerCatalogEntry> All { get; } =
    [
        // ── 13 Financial Analyzers ──
        new(AnalyzerKey.FinancialOverview, AnalyzerKind.Financial, "وضعیت کلی مالی",
            "تراز آزمایشی، ترازنامه، صورت سود و زیان و مقایسه با سال مالی قبل (در صورت وجود).",
            "کامل", "از سرویس‌های رسمی AccountingDocumentService و ReportService استفاده می‌شود.",
            ["Accounts", "DocumentLines", "Documents", "FiscalYears"]),
        new(AnalyzerKey.SalesAnalysis, AnalyzerKind.Financial, "تحلیل فروش",
            "فروش ناخالص و خالص، تفکیک نقد/اعتباری/ترکیبی/POS، تخفیف، مالیات، سود ناخالص، پرفروش‌ترین کالاها و مشتریان.",
            "کامل", "فقط فاکتورهای قطعی (Confirmed) در محاسبه فروش قطعی لحاظ می‌شوند؛ پیش‌نویس، معلق و لغوشده جداگانه گزارش می‌شوند.",
            ["SalesInvoices", "SalesInvoiceLines", "SalesInvoiceSettlements", "SalesReturns"]),
        new(AnalyzerKey.PurchaseAnalysis, AnalyzerKind.Financial, "تحلیل خرید",
            "خرید قطعی، هزینه‌های حمل و جانبی، مالیات، تخفیف، برگشت از خرید و برترین تأمین‌کنندگان.",
            "کامل", "فاکتورهای قطعی و برگشت‌های قطعی (با Lines بارگذاری‌شده) بدون سقف تعداد ردیف محاسبه می‌شوند.",
            ["PurchaseInvoices", "PurchaseInvoiceLines", "PurchaseInvoiceSettlements", "PurchaseReturns"]),
        new(AnalyzerKey.PaymentReceiptAnalysis, AnalyzerKind.Financial, "تحلیل دریافت و پرداخت",
            "تفکیک دریافت‌ها و پرداخت‌های تسویه فاکتور، مستقل و انتقال داخلی بین حساب‌ها بدون دوگانه‌شماری.",
            "کامل", "انتقال‌های داخلی با TransferGroupId != null از درآمد/هزینه و جریان بیرونی جدا می‌شوند.",
            ["Receipts", "Payments", "VoucherAllocations"]),
        new(AnalyzerKey.ChequeAnalysis, AnalyzerKind.Financial, "تحلیل چک‌ها",
            "چک‌های دریافتی و پرداختی بر اساس وضعیت، سررسیدگذشته، سررسید نزدیک (۷ و ۳۰ روز)، برگشتی، واخواست و ضمانتی.",
            "کامل", "بر اساس تاریخ سررسید واقعی (DueDate) و نوع چک (Normal / Guarantee).",
            ["Checks", "CheckStatusHistories"]),
        new(AnalyzerKey.BankAnalysis, AnalyzerKind.Financial, "تحلیل بانک و POS",
            "مانده لحظه‌ای حساب‌های بانکی، گردش واریز/برداشت، مغایرت بانکی تطبیق‌نشده و تراکنش‌های POS نامشخص/نیازمند بازیابی.",
            "کامل", "مانده حساب‌ها مستقیماً از TreasuryBalanceHelper محاسبه می‌شود.",
            ["TreasuryAccounts", "BankTransactions", "BankReconciliationEntries", "PosTransactions"]),
        new(AnalyzerKey.CashierAnalysis, AnalyzerKind.Financial, "تحلیل صندوق و صندوق‌دار",
            "مانده و گردش صندوق‌ها، گزارش‌های بستن صندوق، کسری/اضافه صندوق و تحویل به صندوق مرکزی.",
            "مشروط به داده", "در صورت ثبت CashierCloseRecord تحلیل کسری/اضافه کامل است؛ در غیر این صورت فقط گردش نقدی صندوق نمایش داده می‌شود.",
            ["TreasuryAccounts", "CashierProfiles", "CashierCloseRecords", "Receipts", "Payments"]),
        new(AnalyzerKey.ReceivablesPayablesAnalysis, AnalyzerKind.Financial, "تحلیل مطالبات و بدهی‌ها",
            "تطابق مانده کنترل حساب‌های دریافتنی (1210) و پرداختنی (2111)، اسناد باز فروش/خرید و سنی‌سازی.",
            "جزئی", "در ساختار فاکتورها فیلد تاریخ سررسید اعتباری (DueDate) وجود ندارد؛ سنی‌سازی بر مبنای تاریخ فاکتور انجام می‌شود.",
            ["Accounts", "DocumentLines", "SalesInvoices", "PurchaseInvoices", "VoucherAllocations"]),
        new(AnalyzerKey.AccountingAnalysis, AnalyzerKind.Financial, "تحلیل اسناد حسابداری",
            "اسناد ثبت‌شده، پیش‌نویس، ابطال/برگشتی (Reversal)، خودکار در برابر دستی و کنترل توازن بدهکار/بستانکار.",
            "کامل", "قواعد دقیق NovinAccounting برای اسناد Posted و Reversed رعایت می‌شود.",
            ["Documents", "DocumentLines", "Accounts"]),
        new(AnalyzerKey.PartyAnalysis, AnalyzerKind.Financial, "تحلیل اشخاص",
            "مشتریان و تأمین‌کنندگان فعال/غیرفعال، برترین بدهکاران و بستانکاران، سقف اعتبار و نواقص اطلاعات هویتی/تماس.",
            "کامل", "از DisplayName و اطلاعات Party، Customer و Supplier استفاده می‌شود.",
            ["Parties", "PartyPhones", "Customers", "Suppliers", "DocumentLines"]),
        new(AnalyzerKey.ExpenseIncomeAnalysis, AnalyzerKind.Financial, "تحلیل هزینه و درآمد",
            "دسته‌بندی هزینه‌های لغونشده و درآمدها، سهم هر دسته و مقایسه انحراف با میانگین دوره.",
            "کامل", "موجودیت Expense دارای IsCancelled است؛ موجودیت Income در اسکیمای فعلی IsCancelled ندارد.",
            ["Expenses", "ExpenseCategories", "Incomes", "IncomeCategories", "Accounts", "DocumentLines"]),
        new(AnalyzerKey.InventoryAnalysis, AnalyzerKind.Financial, "تحلیل انبار و کالا",
            "موجودی واقعی از InventoryMovements، ارزش ریالی موجودی، موجودی منفی، زیر نقطه سفارش، کالاهای بدون بها و ضایعات.",
            "کامل", "موجودی ابتدا تا شروع بازه و سپس ورود/خروج داخل بازه محاسبه می‌شود.",
            ["Products", "InventoryMovements", "Warehouses", "ScrapInventoryEntries"]),
        new(AnalyzerKey.ProformaAndReturnsAnalysis, AnalyzerKind.Financial, "تحلیل پیش‌فاکتورها و برگشت‌ها",
            "پیش‌فاکتورهای فروش و خرید بر اساس وضعیت، برگشت از فروش/خرید و تفکیک وضعیت کالا (سالم/معیوب/ضایعات).",
            "کامل", "تمام Lines برای محاسبه دقیق Total و TotalCost بارگذاری می‌شوند.",
            ["SalesProformas", "PurchaseProformas", "SalesReturns", "PurchaseReturns"]),

        // ── 9 Smart Heuristic Analyzers ──
        new(AnalyzerKey.SmartFinancialAlerts, AnalyzerKind.Smart, "هشدارهای هوشمند مالی",
            "شناسایی قاعده‌محور ناهنجاری‌های بین‌بخشی: اسناد نامتوازن، موجودی منفی، چک برگشتی/سررسیدگذشته، کسری صندوق، مغایرت بانکی، POS نامشخص.",
            "کامل", "کاملاً قطعی و قانون‌محور با آستانه‌های شفاف در AiAnalysisRules.",
            ["Documents", "Checks", "Products", "InventoryMovements", "BankReconciliationEntries", "CashierCloseRecords", "PosTransactions"]),
        new(AnalyzerKey.CustomerSupplierRisk, AnalyzerKind.Smart, "ارزیابی ریسک مشتریان و تأمین‌کنندگان",
            "امتیازدهی شفاف ریسک بر اساس عبور از سقف اعتبار، چک برگشتی/واخواست، نرخ بالای برگشت کالا و تمرکز مانده باز.",
            "جزئی", "به دلیل نبود فیلد شرط پرداخت/سررسید فاکتور در اسکیمای فعلی، امتیاز ریسک صرفاً مبتنی بر داده‌های موجود است.",
            ["Customers", "Suppliers", "Parties", "Checks", "SalesInvoices", "SalesReturns", "DocumentLines"]),
        new(AnalyzerKey.ProductCrossSell, AnalyzerKind.Smart, "پیشنهاد فروش مکمل (Cross-Sell)",
            "تحلیل هم‌خریدی واقعی کالاها در فاکتورهای قطعی چندقلمی و محاسبه فراوانی و نسبت هم‌بستگی (Lift).",
            "مشروط به داده", "نیازمند حداقل فاکتورهای فروش قطعی چندقلمی مطابق آستانه AiAnalysisRules است.",
            ["SalesInvoices", "SalesInvoiceLines", "Products"]),
        new(AnalyzerKey.SalesPerformance, AnalyzerKind.Smart, "تحلیل عملکرد فروش و فروشندگان",
            "روند زمانی فروش در بازه، میانگین ارزش فاکتور، نسبت تخفیف و تفکیک عملکرد بر اساس SellerPartyId و نوع فروش.",
            "جزئی", "جدول هدف/تارگت فروش (Sales Quota) در دیتابیس وجود ندارد؛ تحقق هدف قابل محاسبه نیست.",
            ["SalesInvoices", "SalesInvoiceLines", "Parties", "SaleTypes"]),
        new(AnalyzerKey.SmartInventory, AnalyzerKind.Smart, "هوشمندی موجودی و سفارش‌گذاری",
            "برآورد روزهای پوشش موجودی بر اساس سرعت خروج واقعی، شناسایی کالاهای راکد و بیش‌موجودی.",
            "جزئی", "فیلد زمان تأمین تأمین‌کننده (Lead Time) در دیتابیس تعریف نشده؛ هشدار بر اساس MinimumStock و مصرف دوره است.",
            ["Products", "InventoryMovements", "ScrapInventoryEntries"]),
        new(AnalyzerKey.CustomerProfitability, AnalyzerKind.Smart, "سودآوری مشتریان",
            "محاسبه سود ناخالص و حاشیه سود هر مشتری بر مبنای قیمت فروش پس از تخفیف منهای بهای تمام‌شده ردیف و برگشت از فروش.",
            "مشروط به داده", "در صورت صفر/نامشخص بودن UnitCost روی ردیف‌های فاکتور، وضعیت به جزئی یا ناکافی تنزل می‌یابد.",
            ["SalesInvoices", "SalesInvoiceLines", "SalesReturns", "SalesReturnLines", "Customers"]),
        new(AnalyzerKey.FinancialCalendar, AnalyzerKind.Smart, "تقویم مالی و تعهدات نزدیک",
            "تجمیع تعهدات و وصولی‌های واقعی در ۳۰/۶۰/۹۰ روز آینده شامل چک‌های سررسیددار و انقضای پیش‌فاکتورهای باز.",
            "جزئی", "اقساط قراردادی/حقوق/اجاره دوره‌ای و تاریخ سررسید فاکتور در اسکیمای فعلی ثبت نمی‌شوند.",
            ["Checks", "SalesProformas", "PurchaseProformas"]),
        new(AnalyzerKey.ProformaConversion, AnalyzerKind.Smart, "نرخ تبدیل پیش‌فاکتور به فاکتور",
            "نرخ تبدیل، میانگین روز تا تبدیل، ارزش تبدیل‌شده در برابر منقضی/لغوشده برای فروش و خرید.",
            "کامل", "مستقیماً از ConvertedSalesInvoiceId/ConvertedAt و ProformaStatus محاسبه می‌شود.",
            ["SalesProformas", "PurchaseProformas"]),
        new(AnalyzerKey.CashflowIntelligence, AnalyzerKind.Smart, "هوشمندی نقدینگی و جریان نقد",
            "جریان نقد تاریخی (بدون انتقال داخلی)، مانده فعلی خزانه و تراز نقدینگی قراردادی با لحاظ چک‌های باز تا ۹۰ روز.",
            "جزئی", "پیش‌بینی فروش/هزینه آتی ثبت‌نشده بدون داده تاریخی/بودجه انجام نمی‌شود و صراحتاً ناموجود اعلام می‌شود.",
            ["TreasuryAccounts", "Receipts", "Payments", "Checks"]),
    ];

    public static AnalyzerCatalogEntry Get(AnalyzerKey key) => All.First(x => x.Key == key);

    public static string GetStatusLabel(AnalyzerStatus status) => status switch
    {
        AnalyzerStatus.Complete => "کامل",
        AnalyzerStatus.Partial => "جزئی",
        AnalyzerStatus.Insufficient => "اطلاعات ناکافی",
        AnalyzerStatus.NotAvailable => "غیرقابل استفاده",
        _ => status.ToString(),
    };

    public static string GetKindLabel(AnalyzerKind kind) => kind switch
    {
        AnalyzerKind.Financial => "تحلیل‌گر مالی",
        AnalyzerKind.Smart => "تحلیل‌گر هوشمند",
        _ => kind.ToString(),
    };
}
