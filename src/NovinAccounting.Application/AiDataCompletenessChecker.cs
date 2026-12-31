namespace NovinAccounting.Application;

/// <summary>
/// Evaluates overall report completeness across all executed analyzers, strictly separating
/// real numeric zero from missing/incomplete data, and creates Persian action guides routed via ShowOnlyPage.
/// </summary>
public static class AiDataCompletenessChecker
{
    public static (AiDataCompleteness Completeness, List<AiMissingDataItem> MissingItems, List<AiActionGuide> ActionGuides)
        Evaluate(AiAccountingDataset ds, IReadOnlyList<AnalysisResult> results)
    {
        var missingItems = new List<AiMissingDataItem>();
        var guideTargets = new HashSet<AiNavigationTarget>();

        foreach (var r in results)
        {
            if (r.Status == AnalyzerStatus.NotAvailable && !string.IsNullOrWhiteSpace(r.UnavailableReason))
            {
                missingItems.Add(new AiMissingDataItem(r.AnalyzerTitle, r.UnavailableReason, "info"));
            }

            foreach (var msg in r.MissingData)
            {
                if (string.IsNullOrWhiteSpace(msg)) continue;
                var sev = r.Status == AnalyzerStatus.Insufficient ? "error" : "warning";
                if (!missingItems.Any(x => x.Message == msg))
                    missingItems.Add(new AiMissingDataItem(r.AnalyzerTitle, msg, sev));
            }

            if (r.Status is AnalyzerStatus.Insufficient or AnalyzerStatus.Partial or AnalyzerStatus.NotAvailable)
            {
                foreach (var target in r.RelatedPageRoutes)
                    guideTargets.Add(target);
            }
        }

        // Distinguish real zero from complete emptiness across the entire fiscal year
        var coreResults = results.Where(r => r.Kind == AnalyzerKind.Financial).ToList();
        var insuffCount = coreResults.Count(r => r.Status == AnalyzerStatus.Insufficient);
        var partialCount = coreResults.Count(r => r.Status == AnalyzerStatus.Partial) +
                           results.Count(r => r.Kind == AnalyzerKind.Smart && r.Status is AnalyzerStatus.Partial or AnalyzerStatus.NotAvailable);

        AiDataCompleteness completeness;
        if (coreResults.Count > 0 && insuffCount == coreResults.Count)
            completeness = AiDataCompleteness.Insufficient;
        else if (insuffCount > 0 || partialCount > 0)
            completeness = AiDataCompleteness.Partial;
        else
            completeness = AiDataCompleteness.Complete;

        var guides = guideTargets
            .Select(BuildActionGuide)
            .Where(g => g is not null)
            .Cast<AiActionGuide>()
            .Take(6)
            .ToList();

        return (completeness, missingItems, guides);
    }

    private static AiActionGuide? BuildActionGuide(AiNavigationTarget target) => target switch
    {
        AiNavigationTarget.Sales => new("ثبت فاکتور فروش", "برای تکمیل تحلیل فروش، سودآوری و هم‌خریدی، فاکتورهای فروش قطعی را ثبت کنید.", "رفتن به فاکتورهای فروش", target),
        AiNavigationTarget.Purchases => new("ثبت فاکتور خرید", "برای به‌روزرسانی بهای میانگین کالا و تحلیل تأمین‌کنندگان فاکتور خرید ثبت کنید.", "رفتن به فاکتورهای خرید", target),
        AiNavigationTarget.SalesReturns => new("بررسی برگشت از فروش", "علت و وضعیت کالاهای برگشتی (سالم/معیوب/ضایعات) را تکمیل یا بررسی کنید.", "رفتن به برگشت از فروش", target),
        AiNavigationTarget.PurchaseReturns => new("بررسی برگشت از خرید", "اسناد برگشت از خرید قطعی را در این بخش مشاهده کنید.", "رفتن به برگشت از خرید", target),
        AiNavigationTarget.Inventory => new("تکمیل اطلاعات انبار و کالا", "کالاهای انباری، حداقل موجودی و بهای میانگین (AverageCost) را تکمیل کنید.", "رفتن به انبار و کالا", target),
        AiNavigationTarget.Documents => new("ثبت یا اصلاح اسناد حسابداری", "اسناد پیش‌نویس یا نامتوازن را بررسی و نهایی کنید.", "رفتن به اسناد حسابداری", target),
        AiNavigationTarget.Accounts => new("بررسی کدینگ حساب‌ها", "ساختار حساب‌های کل و معین و مانده اول دوره را کنترل نمایید.", "رفتن به کدینگ حساب‌ها", target),
        AiNavigationTarget.Parties => new("تکمیل پرونده طرف‌حساب‌ها", "شماره تماس، کد ملی یا کد اقتصادی طرف‌حساب‌های فعال را تکمیل کنید.", "رفتن به طرف حساب", target),
        AiNavigationTarget.Customers => new("مدیریت مشتریان", "سقف اعتبار و اطلاعات تماس مشتریان را بررسی نمایید.", "رفتن به مشتریان", target),
        AiNavigationTarget.Suppliers => new("مدیریت تأمین‌کنندگان", "اطلاعات تماس و مانده تأمین‌کنندگان را بررسی نمایید.", "رفتن به تأمین‌کنندگان", target),
        AiNavigationTarget.Treasury => new("بررسی صندوق و خزانه", "مانده صندوق‌ها و عملیات بستن صندوق را کنترل نمایید.", "رفتن به خزانه‌داری", target),
        AiNavigationTarget.Banks => new("تطبیق بانک و POS", "مغایرت‌های بانکی و تراکنش‌های نامشخص POS را بررسی نمایید.", "رفتن به بانک‌ها", target),
        AiNavigationTarget.Checks => new("مدیریت سررسید چک‌ها", "چک‌های سررسیدگذشته و نزدیک به سررسید را پیگیری کنید.", "رفتن به چک‌ها", target),
        AiNavigationTarget.CheckOperations => new("عملیات چک", "وضعیت چک‌های برگشتی یا واخواست‌شده را پیگیری کنید.", "رفتن به عملیات چک", target),
        AiNavigationTarget.Expenses => new("ثبت هزینه و درآمد", "سرفصل‌های هزینه و درآمد متفرقه را تکمیل نمایید.", "رفتن به هزینه و درآمد", target),
        _ => null,
    };
}
