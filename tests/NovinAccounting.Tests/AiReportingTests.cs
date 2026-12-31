using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class AiReportingTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public AiReportingTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novin-rb-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "novin.db");

        var init = new DatabaseInitializationService(_dbPath);
        init.Initialize();
        init.CreateDefaultAdmin("admin", "StrongPass!123");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    private (FiscalYear Fy, TreasuryAccount Cash, TreasuryAccount Bank, Customer Cust, Supplier Sup, Product Prod1, Product Prod2, int WhId) SeedBase(
        string title = "سال مالی ۱۴۰۵", int jalaliYear = 1405, bool makeDefault = true)
    {
        var fy = new FiscalYearService(_dbPath).Create(
            title,
            PersianCalendarHelper.StartOfJalaliYear(jalaliYear),
            PersianCalendarHelper.EndOfJalaliYear(jalaliYear),
            makeDefault: makeDefault,
            openingCashBalance: 100_000_000m);

        TreasuryAccount cash;
        TreasuryAccount bank;
        using (var db = new NovinDbContext(_dbPath))
        {
            cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
            bank = db.TreasuryAccounts.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank) ?? cash;
        }

        var cs = new CustomerSupplierService(_dbPath);
        var cust = cs.AddCustomer(fy.Id, $"C-{jalaliYear}", "مشتری نمونه", "09121112233", "تهران", 50_000_000m);
        var sup = cs.AddSupplier(fy.Id, $"S-{jalaliYear}", "تأمین‌کننده نمونه", "02188887777", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var p1 = invSvc.AddProduct(fy.Id, $"P1-{jalaliYear}", "کالای اول", $"11{jalaliYear}01", null, "عدد", 2_000_000m, 5m);
        var p2 = invSvc.AddProduct(fy.Id, $"P2-{jalaliYear}", "کالای دوم", $"11{jalaliYear}02", null, "عدد", 3_000_000m, 5m);
        var whId = new WarehouseService(_dbPath).GetWarehouses().First(w => !w.IsScrapWarehouse).Id;

        return (fy, cash, bank, cust, sup, p1, p2, whId);
    }

    private SalesInvoice InsertConfirmedSale(
        int fyId, int custId, int cashId, DateTime date, InvoiceType type,
        params (int ProductId, decimal Qty, decimal Price, decimal Cost)[] lines)
    {
        using var db = new NovinDbContext(_dbPath);
        var nextNum = db.SalesInvoices.Where(x => x.FiscalYearId == fyId).Select(x => x.InvoiceNumber).DefaultIfEmpty(0).Max() + 1;
        var inv = new SalesInvoice
        {
            FiscalYearId = fyId,
            InvoiceNumber = nextNum,
            CustomerId = custId,
            CashAccountId = cashId,
            Date = date,
            Type = type,
            Status = InvoiceStatus.Confirmed,
            Lines = lines.Select(l => new SalesInvoiceLine
            {
                ProductId = l.ProductId,
                Quantity = l.Qty,
                UnitPrice = l.Price,
                UnitCost = l.Cost,
            }).ToList(),
        };
        db.SalesInvoices.Add(inv);
        db.SaveChanges();
        return inv;
    }

    [Fact]
    public void Registry_ContainsExactly22Analyzers_13Financial_9Smart()
    {
        Assert.Equal(22, AnalyzerRegistry.All.Count);
        Assert.Equal(13, AnalyzerRegistry.All.Count(a => a.Kind == AnalyzerKind.Financial));
        Assert.Equal(9, AnalyzerRegistry.All.Count(a => a.Kind == AnalyzerKind.Smart));
        Assert.Equal(22, AnalyzerRegistry.All.Select(a => a.Key).Distinct().Count());
    }

    [Fact]
    public void IntentDetector_RoutesPersianKeywordsDeterministically()
    {
        Assert.Equal(AiReportType.DailySmart, AiAnalysisRules.DetectIntent("گزارش امروز"));
        Assert.Equal(AiReportType.SalesAnalysis, AiAnalysisRules.DetectIntent("تحلیل فروش مکمل"));
        Assert.Equal(AiReportType.PurchaseAnalysis, AiAnalysisRules.DetectIntent("خرید و تأمین‌کننده"));
        Assert.Equal(AiReportType.TreasuryAndBank, AiAnalysisRules.DetectIntent("وضعیت چک و بانک"));
        Assert.Equal(AiReportType.InventoryAndGoods, AiAnalysisRules.DetectIntent("موجودی انبار"));
        Assert.Equal(AiReportType.PartiesAnalysis, AiAnalysisRules.DetectIntent("ریسک مشتریان و مطالبات"));
        Assert.Equal(AiReportType.ExpenseAndIncome, AiAnalysisRules.DetectIntent("هزینه و درآمد"));
        Assert.Equal(AiReportType.FinancialOverview, AiAnalysisRules.DetectIntent("ترازنامه و سود و زیان"));
    }

    [Fact]
    public void All22Analyzers_HandleEmptyFiscalYearGracefully_WithZeroDbWrites()
    {
        var s = SeedBase();
        var svc = new AIReportingService(_dbPath);

        long CountRows(string table)
        {
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
            return Convert.ToInt64(cmd.ExecuteScalar());
        }

        var docsBefore = CountRows("Documents");
        var salesBefore = CountRows("SalesInvoices");
        var checksBefore = CountRows("Checks");

        foreach (var entry in AnalyzerRegistry.All)
        {
            var res = svc.RunSingleAnalyzer(entry.Key, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: s.Fy.StartDate.AddDays(10));
            Assert.Equal(entry.Key, res.AnalyzerKey);
            Assert.False(string.IsNullOrWhiteSpace(res.AnalyzerTitle));
            Assert.False(string.IsNullOrWhiteSpace(res.Summary));
        }

        Assert.Equal(docsBefore, CountRows("Documents"));
        Assert.Equal(salesBefore, CountRows("SalesInvoices"));
        Assert.Equal(checksBefore, CountRows("Checks"));
    }

    [Fact]
    public void SalesAndPurchaseAnalyzers_IncludeReturnLinesAndExcludeDrafts()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(15);
        var inv = InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Cash, (s.Prod1.Id, 10m, 1_000_000m, 600_000m));

        using (var db = new NovinDbContext(_dbPath))
        {
            // Draft invoice must NOT be counted in confirmed sales
            db.SalesInvoices.Add(new SalesInvoice
            {
                FiscalYearId = s.Fy.Id, InvoiceNumber = 999, CustomerId = s.Cust.Id, CashAccountId = s.Cash.Id,
                Date = day, Type = InvoiceType.Cash, Status = InvoiceStatus.Draft,
                Lines = [new SalesInvoiceLine { ProductId = s.Prod1.Id, Quantity = 5m, UnitPrice = 9_999_999m, UnitCost = 0m }],
            });
            // Confirmed SalesReturn of 2 units = 2,000,000
            db.SalesReturns.Add(new SalesReturn
            {
                FiscalYearId = s.Fy.Id, ReturnNumber = 1, CustomerId = s.Cust.Id, SalesInvoiceId = inv.Id,
                WarehouseId = s.WhId, Date = day, Status = ReturnStatus.Confirmed, Reason = "معیوب",
                Lines = [new SalesReturnLine { ProductId = s.Prod1.Id, Quantity = 2m, UnitPrice = 1_000_000m, UnitCost = 600_000m, Condition = ReturnItemCondition.Defective }],
            });
            // Confirmed PurchaseInvoice of 5 units = 3,000,000 + 200,000 shipping = 3,200,000
            var pInv = new PurchaseInvoice
            {
                FiscalYearId = s.Fy.Id, InvoiceNumber = 1, SupplierId = s.Sup.Id, CashAccountId = s.Cash.Id,
                Date = day, Type = InvoiceType.Credit, Status = InvoiceStatus.Confirmed, ShippingCost = 200_000m,
                Lines = [new PurchaseInvoiceLine { ProductId = s.Prod1.Id, Quantity = 5m, UnitPrice = 600_000m }],
            };
            db.PurchaseInvoices.Add(pInv);
            db.SaveChanges();

            // Confirmed PurchaseReturn of 1 unit = 600,000 (requires Include(Lines)!)
            db.PurchaseReturns.Add(new PurchaseReturn
            {
                FiscalYearId = s.Fy.Id, ReturnNumber = 1, SupplierId = s.Sup.Id, PurchaseInvoiceId = pInv.Id,
                WarehouseId = s.WhId, Date = day, Status = ReturnStatus.Confirmed, Reason = "برگشت به تأمین‌کننده",
                Lines = [new PurchaseReturnLine { ProductId = s.Prod1.Id, Quantity = 1m, UnitPrice = 600_000m }],
            });
            db.SaveChanges();
        }

        var svc = new AIReportingService(_dbPath);
        var salesRes = svc.RunSingleAnalyzer(AnalyzerKey.SalesAnalysis, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(10_000_000m, salesRes.Stats.First(x => x.Key == "gross_sales").NumericValue);
        Assert.Equal(2_000_000m, salesRes.Stats.First(x => x.Key == "returns_total").NumericValue);
        Assert.Equal(8_000_000m, salesRes.Stats.First(x => x.Key == "net_sales").NumericValue);

        var purchRes = svc.RunSingleAnalyzer(AnalyzerKey.PurchaseAnalysis, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(3_200_000m, purchRes.Stats.First(x => x.Key == "gross_purchase").NumericValue);
        Assert.Equal(600_000m, purchRes.Stats.First(x => x.Key == "returns_total").NumericValue);
        Assert.Equal(2_600_000m, purchRes.Stats.First(x => x.Key == "net_purchase").NumericValue);

        var pfRetRes = svc.RunSingleAnalyzer(AnalyzerKey.ProformaAndReturnsAnalysis, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(2_000_000m, pfRetRes.Stats.First(x => x.Key == "sales_returns_total").NumericValue);
        Assert.Equal(600_000m, pfRetRes.Stats.First(x => x.Key == "purchase_returns_total").NumericValue);
    }

    [Fact]
    public void LargeDataset_Over500SalesInvoices_IsNeverTruncated()
    {
        var s = SeedBase();
        var baseDate = s.Fy.StartDate.AddDays(1);
        using (var db = new NovinDbContext(_dbPath))
        {
            for (int i = 1; i <= 550; i++)
            {
                db.SalesInvoices.Add(new SalesInvoice
                {
                    FiscalYearId = s.Fy.Id,
                    InvoiceNumber = i,
                    CustomerId = s.Cust.Id,
                    CashAccountId = s.Cash.Id,
                    Date = baseDate,
                    Type = InvoiceType.Cash,
                    Status = InvoiceStatus.Confirmed,
                    Lines = [new SalesInvoiceLine { ProductId = s.Prod1.Id, Quantity = 1m, UnitPrice = 100_000m, UnitCost = 60_000m }],
                });
            }
            db.SaveChanges();
        }

        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.SalesAnalysis, s.Fy.Id, AiDatePreset.CustomRange, baseDate, baseDate);
        Assert.Equal(550m, res.Stats.First(x => x.Key == "confirmed_count").NumericValue);
        Assert.Equal(55_000_000m, res.Stats.First(x => x.Key == "gross_sales").NumericValue);
    }

    [Fact]
    public void PaymentReceiptAnalysis_ExcludesInternalTransfers()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(5);
        using (var db = new NovinDbContext(_dbPath))
        {
            db.Receipts.Add(new Receipt
            {
                FiscalYearId = s.Fy.Id, ReceiptNumber = 1, Date = day, TreasuryAccountId = s.Cash.Id,
                Amount = 5_000_000m, Type = ReceiptPaymentType.Cash, Description = "دریافت بیرونی",
            });
            db.Payments.Add(new Payment
            {
                FiscalYearId = s.Fy.Id, PaymentNumber = 1, Date = day, TreasuryAccountId = s.Cash.Id,
                Amount = 2_000_000m, Type = ReceiptPaymentType.Cash, Description = "پرداخت بیرونی",
            });
            // Internal transfer pair — must be excluded from external inflow/outflow!
            db.Payments.Add(new Payment
            {
                FiscalYearId = s.Fy.Id, PaymentNumber = 2, Date = day, TreasuryAccountId = s.Cash.Id,
                Amount = 50_000_000m, Type = ReceiptPaymentType.BankTransfer, TransferGroupId = "TRG-1", Description = "انتقال به بانک",
            });
            db.Receipts.Add(new Receipt
            {
                FiscalYearId = s.Fy.Id, ReceiptNumber = 2, Date = day, TreasuryAccountId = s.Bank.Id,
                Amount = 50_000_000m, Type = ReceiptPaymentType.BankTransfer, TransferGroupId = "TRG-1", Description = "دریافت از صندوق",
            });
            db.SaveChanges();
        }

        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.PaymentReceiptAnalysis, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(5_000_000m, res.Stats.First(x => x.Key == "receipts_total").NumericValue);
        Assert.Equal(2_000_000m, res.Stats.First(x => x.Key == "payments_total").NumericValue);
        Assert.Equal(3_000_000m, res.Stats.First(x => x.Key == "net_flow").NumericValue);
        Assert.Equal(50_000_000m, res.Stats.First(x => x.Key == "internal_transfers").NumericValue);
    }

    [Fact]
    public void AccountingAndFinancialOverview_HandleReversedDocuments()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(10);
        using (var db = new NovinDbContext(_dbPath))
        {
            var cashAcc = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "1111");
            var revAcc = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "4100");
            var orig = new AccountingDocument
            {
                FiscalYearId = s.Fy.Id, DocumentNumber = 501, Date = day, Description = "سند اصلی", Status = DocumentStatus.Reversed,
                Lines =
                [
                    new AccountingDocumentLine { AccountId = cashAcc.Id, Debit = 1_000_000m, Credit = 0m },
                    new AccountingDocumentLine { AccountId = revAcc.Id, Debit = 0m, Credit = 1_000_000m },
                ],
            };
            db.Documents.Add(orig);
            db.SaveChanges();
            db.Documents.Add(new AccountingDocument
            {
                FiscalYearId = s.Fy.Id, DocumentNumber = 502, Date = day, Description = "سند معکوس", Status = DocumentStatus.Posted,
                ReversalOfDocumentId = orig.Id,
                Lines =
                [
                    new AccountingDocumentLine { AccountId = cashAcc.Id, Debit = 0m, Credit = 1_000_000m },
                    new AccountingDocumentLine { AccountId = revAcc.Id, Debit = 1_000_000m, Credit = 0m },
                ],
            });
            db.SaveChanges();
        }

        var svc = new AIReportingService(_dbPath);
        var accRes = svc.RunSingleAnalyzer(AnalyzerKey.AccountingAnalysis, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(1m, accRes.Stats.First(x => x.Key == "reversed_docs").NumericValue);
        Assert.Equal(1m, accRes.Stats.First(x => x.Key == "reversal_entries").NumericValue);
        Assert.Equal(0m, accRes.Stats.First(x => x.Key == "unbalanced_docs").NumericValue);

        var finRes = svc.RunSingleAnalyzer(AnalyzerKey.FinancialOverview, s.Fy.Id, AiDatePreset.FullFiscalYear);
        Assert.Equal(0m, finRes.Stats.First(x => x.Key == "sales_revenue").NumericValue);
    }

    [Fact]
    public void ChecksBankCashierExpenseInventory_AnalyzersDetectRealAlerts()
    {
        var s = SeedBase();
        var today = s.Fy.StartDate.AddDays(30);
        using (var db = new NovinDbContext(_dbPath))
        {
            // Overdue & bounced check
            db.Checks.Add(new Check
            {
                FiscalYearId = s.Fy.Id, Type = CheckType.Received, Status = CheckStatus.InHand,
                CheckNumber = "1001", Amount = 4_000_000m, IssueDate = today.AddDays(-20), DueDate = today.AddDays(-5), CustomerId = s.Cust.Id,
            });
            db.Checks.Add(new Check
            {
                FiscalYearId = s.Fy.Id, Type = CheckType.Received, Status = CheckStatus.Returned,
                CheckNumber = "1002", Amount = 2_000_000m, IssueDate = today.AddDays(-15), DueDate = today.AddDays(-2), CustomerId = s.Cust.Id,
            });
            // Future payable check in 15 days
            db.Checks.Add(new Check
            {
                FiscalYearId = s.Fy.Id, Type = CheckType.Payable, Status = CheckStatus.InHand,
                CheckNumber = "2001", Amount = 9_000_000m, IssueDate = today, DueDate = today.AddDays(15), SupplierId = s.Sup.Id,
            });
            // Negative stock on Prod1
            db.InventoryMovements.Add(new InventoryMovement
            {
                ProductId = s.Prod1.Id, Type = InventoryMovementType.Issue, Quantity = 3m, UnitPrice = 600_000m, Date = today, Description = "خروج بدون ورود",
            });
            // Stagnant stock on Prod2
            db.InventoryMovements.Add(new InventoryMovement
            {
                ProductId = s.Prod2.Id, Type = InventoryMovementType.Receipt, Quantity = 20m, UnitPrice = 1_000_000m, Date = s.Fy.StartDate.AddDays(1), Description = "ورود اول دوره",
            });
            // Cashier close shortage
            var profile = new CashierProfile { Code = "CSH-1", DisplayName = "صندوق‌دار اول", TreasuryAccountId = s.Cash.Id };
            db.CashierProfiles.Add(profile);
            db.SaveChanges();
            db.CashierCloseRecords.Add(new CashierCloseRecord
            {
                FiscalYearId = s.Fy.Id, CloseNumber = 1, CashierProfileId = profile.Id, TreasuryAccountId = s.Cash.Id,
                PeriodFrom = today, PeriodTo = today, CloseDate = today, ExpectedCash = 5_000_000m, CountedCash = 4_500_000m, DifferenceAmount = -500_000m,
            });
            // Unmatched bank recon entry
            db.BankReconciliationEntries.Add(new BankReconciliationEntry
            {
                TreasuryAccountId = s.Bank.Id, StatementDate = today, Amount = 750_000m, Direction = BankTransactionDirection.In, Status = BankReconciliationStatus.Unmatched,
            });
            // Expense & Income
            var expCat = new ExpenseCategory { Name = "اجاره", LedgerAccountId = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "5200").Id };
            var incCat = new IncomeCategory { Name = "سود بانکی", LedgerAccountId = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "4100").Id };
            db.ExpenseCategories.Add(expCat);
            db.IncomeCategories.Add(incCat);
            db.SaveChanges();
            db.Expenses.Add(new Expense { FiscalYearId = s.Fy.Id, ExpenseNumber = 1, Date = today, CategoryId = expCat.Id, TreasuryAccountId = s.Cash.Id, Amount = 3_000_000m, Description = "اجاره" });
            db.Incomes.Add(new Income { FiscalYearId = s.Fy.Id, IncomeNumber = 1, Date = today, CategoryId = incCat.Id, TreasuryAccountId = s.Cash.Id, Amount = 500_000m, Description = "درآمد متفرقه" });
            db.SaveChanges();
        }

        var svc = new AIReportingService(_dbPath);
        Assert.Equal(1m, svc.RunSingleAnalyzer(AnalyzerKey.ChequeAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Stats.First(x => x.Key == "overdue_count").NumericValue);
        Assert.Equal(1m, svc.RunSingleAnalyzer(AnalyzerKey.BankAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Stats.First(x => x.Key == "unmatched_recon").NumericValue);
        Assert.Equal(-500_000m, svc.RunSingleAnalyzer(AnalyzerKey.CashierAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Stats.First(x => x.Key == "diff_total").NumericValue);
        Assert.Equal(3_000_000m, svc.RunSingleAnalyzer(AnalyzerKey.ExpenseIncomeAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear).Stats.First(x => x.Key == "expenses_total").NumericValue);
        Assert.Equal(1m, svc.RunSingleAnalyzer(AnalyzerKey.InventoryAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear).Stats.First(x => x.Key == "negative_count").NumericValue);
        Assert.Equal(1m, svc.RunSingleAnalyzer(AnalyzerKey.SmartInventory, s.Fy.Id, AiDatePreset.CustomRange, today.AddDays(-10), today).Stats.First(x => x.Key == "stagnant_count").NumericValue);
        Assert.Equal(-9_000_000m, svc.RunSingleAnalyzer(AnalyzerKey.FinancialCalendar, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Stats.First(x => x.Key == "net_check_30").NumericValue);
        Assert.True(svc.RunSingleAnalyzer(AnalyzerKey.SmartFinancialAlerts, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Stats.First(x => x.Key == "alerts_count").NumericValue >= 4m);
        Assert.True(svc.RunSingleAnalyzer(AnalyzerKey.CustomerSupplierRisk, s.Fy.Id, AiDatePreset.FullFiscalYear).Stats.First(x => x.Key == "risky_parties_total").NumericValue >= 1m);
        Assert.Equal(AnalyzerStatus.Partial, svc.RunSingleAnalyzer(AnalyzerKey.CashflowIntelligence, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: today).Status);
    }

    [Fact]
    public void CustomerProfitability_ReturnsNotAvailable_WhenUnitCostMissing()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(5);
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Cash, (s.Prod1.Id, 2m, 1_000_000m, 0m));

        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.CustomerProfitability, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(AnalyzerStatus.NotAvailable, res.Status);
        Assert.False(string.IsNullOrWhiteSpace(res.UnavailableReason));
    }

    [Fact]
    public void CrossSell_And_ProformaConversion_And_SalesPerformance_WorkOnRealData()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(5);
        // 3 multi-line invoices containing Prod1 + Prod2 together
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Cash, (s.Prod1.Id, 1m, 2_000_000m, 1_000_000m), (s.Prod2.Id, 1m, 3_000_000m, 1_500_000m));
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day.AddDays(1), InvoiceType.Cash, (s.Prod1.Id, 2m, 2_000_000m, 1_000_000m), (s.Prod2.Id, 1m, 3_000_000m, 1_500_000m));
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day.AddDays(2), InvoiceType.Cash, (s.Prod1.Id, 1m, 2_000_000m, 1_000_000m), (s.Prod2.Id, 2m, 3_000_000m, 1_500_000m));

        using (var db = new NovinDbContext(_dbPath))
        {
            db.SalesProformas.Add(new SalesProforma
            {
                FiscalYearId = s.Fy.Id, ProformaNumber = 1, CustomerId = s.Cust.Id, IssueDate = day, ValidUntil = day.AddDays(10),
                Status = ProformaStatus.Converted, ConvertedAt = day.AddDays(3),
                Lines = [new SalesProformaLine { ProductId = s.Prod1.Id, Quantity = 1m, UnitPrice = 2_000_000m }],
            });
            db.SalesProformas.Add(new SalesProforma
            {
                FiscalYearId = s.Fy.Id, ProformaNumber = 2, CustomerId = s.Cust.Id, IssueDate = day, ValidUntil = day.AddDays(5),
                Status = ProformaStatus.Expired,
                Lines = [new SalesProformaLine { ProductId = s.Prod1.Id, Quantity = 1m, UnitPrice = 2_000_000m }],
            });
            db.SaveChanges();
        }

        var svc = new AIReportingService(_dbPath);
        var csRes = svc.RunSingleAnalyzer(AnalyzerKey.ProductCrossSell, s.Fy.Id, AiDatePreset.FullFiscalYear);
        Assert.Equal(AnalyzerStatus.Complete, csRes.Status);
        Assert.Equal(1m, csRes.Stats.First(x => x.Key == "cross_sell_pairs").NumericValue);

        var convRes = svc.RunSingleAnalyzer(AnalyzerKey.ProformaConversion, s.Fy.Id, AiDatePreset.FullFiscalYear);
        Assert.Equal(50m, convRes.Stats.First(x => x.Key == "sales_conv_rate").NumericValue);

        var perfRes = svc.RunSingleAnalyzer(AnalyzerKey.SalesPerformance, s.Fy.Id, AiDatePreset.CustomRange, day, day.AddDays(2));
        Assert.Equal(AnalyzerStatus.Partial, perfRes.Status);

        var arApRes = svc.RunSingleAnalyzer(AnalyzerKey.ReceivablesPayablesAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear);
        Assert.Equal(AnalyzerStatus.Partial, arApRes.Status);

        var partyRes = svc.RunSingleAnalyzer(AnalyzerKey.PartyAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear);
        Assert.True(partyRes.Stats.First(x => x.Key == "active_parties").NumericValue >= 0m);
    }

    [Fact]
    public void StrictFiscalYearIsolation_And_ImmutableVersionedHistory()
    {
        var s1404 = SeedBase("سال مالی ۱۴۰۴", 1404, makeDefault: true);
        var fy1405 = new FiscalYearService(_dbPath).Create(
            "سال مالی ۱۴۰۵",
            PersianCalendarHelper.StartOfJalaliYear(1405),
            PersianCalendarHelper.EndOfJalaliYear(1405),
            makeDefault: false,
            openingCashBalance: 0m);

        InsertConfirmedSale(s1404.Fy.Id, s1404.Cust.Id, s1404.Cash.Id, s1404.Fy.StartDate.AddDays(2), InvoiceType.Cash, (s1404.Prod1.Id, 1m, 7_000_000m, 4_000_000m));

        var svc = new AIReportingService(_dbPath);
        var r1 = svc.GenerateReport(new AiReportRequest(AiReportType.SalesAnalysis, s1404.Fy.Id, AiDatePreset.FullFiscalYear, SaveToHistory: true));
        var r2 = svc.GenerateReport(new AiReportRequest(AiReportType.SalesAnalysis, s1404.Fy.Id, AiDatePreset.FullFiscalYear, SaveToHistory: true));
        var rOther = svc.GenerateReport(new AiReportRequest(AiReportType.SalesAnalysis, fy1405.Id, AiDatePreset.FullFiscalYear, SaveToHistory: false));

        Assert.Equal(1, r1.Version);
        Assert.Equal(2, r2.Version);
        Assert.True(File.Exists(r1.SavedFilePath));
        Assert.True(File.Exists(r2.SavedFilePath));
        Assert.NotEqual(r1.SavedFilePath, r2.SavedFilePath);

        Assert.Equal(7_000_000m, r1.Snapshot.Facts.First(f => f.FactId == "sales.gross_total").NumericValue);
        Assert.Equal(0m, rOther.Snapshot.Facts.First(f => f.FactId == "sales.confirmed_count").NumericValue);
    }

    [Fact]
    public void JalaliDatePresets_ResolveCorrectIranianWeekMonthsAndCustomSwap()
    {
        var s = SeedBase("سال مالی ۱۴۰۵", 1405);
        // Farvardin 15, 1405
        var midFarvardin = PersianCalendarHelper.ToGregorian(1405, 1, 15);

        var (tStart, tEnd, _) = AIReportingService.ResolvePeriod(AiDatePreset.Today, s.Fy, referenceTodayLocal: midFarvardin);
        Assert.Equal(midFarvardin.Date, tStart.Date);
        Assert.Equal(midFarvardin.Date, tEnd.Date);

        var (yStart, yEnd, _) = AIReportingService.ResolvePeriod(AiDatePreset.Yesterday, s.Fy, referenceTodayLocal: midFarvardin);
        Assert.Equal(midFarvardin.AddDays(-1).Date, yStart.Date);
        Assert.Equal(midFarvardin.AddDays(-1).Date, yEnd.Date);

        var (wStart, wEnd, _) = AIReportingService.ResolvePeriod(AiDatePreset.CurrentWeek, s.Fy, referenceTodayLocal: midFarvardin);
        Assert.Equal(DayOfWeek.Saturday, wStart.DayOfWeek);
        Assert.Equal(DayOfWeek.Friday, wEnd.DayOfWeek);

        var (cmStart, cmEnd, _) = AIReportingService.ResolvePeriod(AiDatePreset.CurrentMonth, s.Fy, referenceTodayLocal: midFarvardin);
        Assert.Equal(PersianCalendarHelper.ToGregorian(1405, 1, 1).Date, cmStart.Date);
        Assert.Equal(PersianCalendarHelper.ToGregorian(1405, 1, 31).Date, cmEnd.Date);

        var (pmStart, _, _) = AIReportingService.ResolvePeriod(AiDatePreset.PreviousMonth, s.Fy, referenceTodayLocal: midFarvardin);
        Assert.Equal(PersianCalendarHelper.ToGregorian(1404, 12, 1).Date, pmStart.Date);

        // Swapped custom range auto-normalizes start <= end
        var d1 = PersianCalendarHelper.ToGregorian(1405, 2, 10);
        var d2 = PersianCalendarHelper.ToGregorian(1405, 2, 2);
        var (cs, ce, _) = AIReportingService.ResolvePeriod(AiDatePreset.CustomRange, s.Fy, customFrom: d1, customTo: d2);
        Assert.Equal(d2.Date, cs.Date);
        Assert.Equal(d1.Date, ce.Date);
    }

    [Fact]
    public void All8ReportTypes_GenerateSuccessfully_WithZeroDbWrites()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(5);
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Cash, (s.Prod1.Id, 2m, 1_500_000m, 900_000m));

        long Count(string tbl)
        {
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {tbl}";
            return Convert.ToInt64(cmd.ExecuteScalar());
        }

        var docsBefore = Count("Documents");
        var salesBefore = Count("SalesInvoices");
        var receiptsBefore = Count("Receipts");

        var svc = new AIReportingService(_dbPath);
        foreach (var entry in AiReportCatalog.Entries)
        {
            var report = svc.GenerateReport(
                new AiReportRequest(entry.Type, s.Fy.Id, AiDatePreset.FullFiscalYear, SaveToHistory: false),
                referenceTodayLocal: day);
            Assert.Equal("RuleBased-InProcess-Offline", report.ExecutionScope);
            Assert.Equal(AiAnalysisRules.EngineName, report.EngineName);
            Assert.NotEmpty(report.AnalyzerResults);
            Assert.False(string.IsNullOrWhiteSpace(report.ExecutiveSummary));
        }

        Assert.Equal(docsBefore, Count("Documents"));
        Assert.Equal(salesBefore, Count("SalesInvoices"));
        Assert.Equal(receiptsBefore, Count("Receipts"));
    }

    [Fact]
    public void CustomerProfitability_WithFullUnitCost_ComputesExactProfitAndDeductsReturns()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(6);
        var inv = InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Cash, (s.Prod1.Id, 5m, 2_000_000m, 1_200_000m));
        using (var db = new NovinDbContext(_dbPath))
        {
            db.SalesReturns.Add(new SalesReturn
            {
                FiscalYearId = s.Fy.Id, ReturnNumber = 1, CustomerId = s.Cust.Id, SalesInvoiceId = inv.Id,
                WarehouseId = s.WhId, Date = day, Status = ReturnStatus.Confirmed, Reason = "برگشت",
                Lines = [new SalesReturnLine { ProductId = s.Prod1.Id, Quantity = 1m, UnitPrice = 2_000_000m, UnitCost = 1_200_000m }],
            });
            db.SaveChanges();
        }

        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.CustomerProfitability, s.Fy.Id, AiDatePreset.CustomRange, day, day);
        Assert.Equal(AnalyzerStatus.Complete, res.Status);
        // 4 net units * (2,000,000 - 1,200,000) = 3,200,000
        Assert.Equal(3_200_000m, res.Stats.First(x => x.Key == "total_customer_profit").NumericValue);
    }

    [Fact]
    public void ReceivablesPayables_AvoidsDoubleCountingDirectReceipts_AndDeductsOnlyCreditReturns()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(7);
        var inv = InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, day, InvoiceType.Mixed, (s.Prod1.Id, 10m, 1_000_000m, 600_000m));
        using (var db = new NovinDbContext(_dbPath))
        {
            // Immediate cash settlement = 4,000,000 AND matching Receipt linked to SalesInvoiceId = 4,000,000
            // Math.Max(4M, 4M) must yield 4M settled (NOT 8M!)
            db.SalesInvoiceSettlements.Add(new SalesInvoiceSettlement
            {
                SalesInvoiceId = inv.Id, Method = SettlementMethod.Cash, Amount = 4_000_000m, TreasuryAccountId = s.Cash.Id,
            });
            db.Receipts.Add(new Receipt
            {
                FiscalYearId = s.Fy.Id, ReceiptNumber = 10, Date = day, TreasuryAccountId = s.Cash.Id,
                Amount = 4_000_000m, Type = ReceiptPaymentType.Cash, CustomerId = s.Cust.Id, SalesInvoiceId = inv.Id,
            });
            // SalesReturn of 2,000,000 refunded in CASH — must NOT reduce remaining AR!
            db.SalesReturns.Add(new SalesReturn
            {
                FiscalYearId = s.Fy.Id, ReturnNumber = 2, CustomerId = s.Cust.Id, SalesInvoiceId = inv.Id,
                WarehouseId = s.WhId, Date = day, Status = ReturnStatus.Confirmed, Reason = "استرداد نقدی",
                Lines = [new SalesReturnLine { ProductId = s.Prod1.Id, Quantity = 2m, UnitPrice = 1_000_000m, UnitCost = 600_000m }],
                Settlements = [new SalesReturnSettlement { Method = ReturnSettlementMethod.Cash, Amount = 2_000_000m, TreasuryAccountId = s.Cash.Id }],
            });
            db.SaveChanges();
        }

        // Remaining open amount should be 10,000,000 - 4,000,000 = 6,000,000
        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.ReceivablesPayablesAnalysis, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: day);
        Assert.Contains("۱ فاکتور", res.Details[0]);
        Assert.Contains("6,000,000", res.Details[0].Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4").Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9").Replace("٬", ","));
    }

    [Fact]
    public void SmartFinancialAlerts_Standalone_DetectsCreditLimitBreach()
    {
        var s = SeedBase();
        var day = s.Fy.StartDate.AddDays(3);
        using (var db = new NovinDbContext(_dbPath))
        {
            var arAcc = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "1210");
            var revAcc = db.Accounts.First(a => a.FiscalYearId == s.Fy.Id && a.Code == "4100");
            // Customer credit limit is 50,000,000 — post 80,000,000 AR debit
            db.Documents.Add(new AccountingDocument
            {
                FiscalYearId = s.Fy.Id, DocumentNumber = 700, Date = day, Description = "فروش نسیه", Status = DocumentStatus.Posted,
                Lines =
                [
                    new AccountingDocumentLine { AccountId = arAcc.Id, CustomerId = s.Cust.Id, Debit = 80_000_000m, Credit = 0m },
                    new AccountingDocumentLine { AccountId = revAcc.Id, Debit = 0m, Credit = 80_000_000m },
                ],
            });
            db.SaveChanges();
        }

        var res = new AIReportingService(_dbPath).RunSingleAnalyzer(AnalyzerKey.SmartFinancialAlerts, s.Fy.Id, AiDatePreset.FullFiscalYear, referenceTodayLocal: day);
        Assert.Contains(res.Alerts, a => a.Contains("سقف اعتبار"));
    }

    [Fact]
    public void LegacyHistoryFile_IsPreservedAndDoesNotCrashHistoryList()
    {
        var store = new AiReportHistoryStore(_dbPath);
        var histDir = Path.Combine(Path.GetDirectoryName(_dbPath)!, "AIReports", "History");
        var legacyFile = Path.Combine(histDir, "legacy_old_format.json");
        File.WriteAllText(legacyFile, "{ \"ReportId\": \"legacy\", \"LocalModelName\": \"old-gguf\", \"broken\": true");

        var list = store.ListReports();
        Assert.NotNull(list);
        Assert.True(File.Exists(legacyFile));
    }

    [Fact]
    public void ClosedFiscalYear_RemainsReadOnly_AndShowsZeroOnUnmatchedTodayPreset()
    {
        var s = SeedBase("سال مالی ۱۴۰۴", 1404, makeDefault: true);
        InsertConfirmedSale(s.Fy.Id, s.Cust.Id, s.Cash.Id, s.Fy.StartDate.AddDays(10), InvoiceType.Cash, (s.Prod1.Id, 3m, 1_000_000m, 500_000m));
        using (var db = new NovinDbContext(_dbPath))
        {
            var fy = db.FiscalYears.First(f => f.Id == s.Fy.Id);
            fy.IsClosed = true;
            db.SaveChanges();
        }

        var todayIn1405 = PersianCalendarHelper.ToGregorian(1405, 5, 1);
        var report = new AIReportingService(_dbPath).GenerateReport(
            new AiReportRequest(AiReportType.DailySmart, s.Fy.Id, AiDatePreset.Today, SaveToHistory: false),
            referenceTodayLocal: todayIn1405);

        Assert.True(report.Snapshot.FiscalYearIsClosed);
        Assert.Equal(0m, report.Snapshot.Facts.First(f => f.FactId == "sales.confirmed_count").NumericValue);
    }
}
