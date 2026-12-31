using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

/// <summary>
/// Strictly read-only, targeted EF Core data reader for the Rule-Based Financial Engine.
/// Rules enforced here:
/// - Every query uses AsNoTracking(). ZERO Add/Update/Remove/SaveChanges/ExecuteSql calls.
/// - ZERO fixed 100/500 row truncation caps — all totals come from complete datasets.
/// - Always eager-loads Lines on invoices, returns, and proformas so computed Totals are exact.
/// - Materializes before decimal Sum() on SQLite EF Core to prevent provider translation crashes.
/// - Strict FiscalYearId isolation across every fiscal-year-scoped entity.
/// - Reuses trusted existing services: AccountingDocumentService, ReportService, TreasuryBalanceHelper.
/// </summary>
public sealed class AccountingDataReader
{
    private readonly string _dbPath;

    public AccountingDataReader(string dbPath)
    {
        _dbPath = dbPath;
    }

    public AiAccountingDataset LoadDataset(
        AiReportRequest request,
        IReadOnlyCollection<AnalyzerKey> analyzersToRun,
        DateTime? referenceTodayLocal = null)
    {
        using var db = new NovinDbContext(_dbPath);
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;

        var fy = db.FiscalYears.AsNoTracking().FirstOrDefault(x => x.Id == request.FiscalYearId)
            ?? throw new InvalidOperationException("سال مالی انتخاب‌شده یافت نشد.");

        var prevFy = db.FiscalYears.AsNoTracking()
            .Where(x => x.Id != fy.Id && x.EndDate < fy.StartDate)
            .OrderByDescending(x => x.EndDate)
            .FirstOrDefault();

        var (periodStart, periodEnd, periodLabel) = AiAnalysisRules.ResolvePeriod(
            request.DatePreset, fy, request.CustomFrom, request.CustomTo, referenceTodayLocal);

        var refToday = (referenceTodayLocal ?? DateTime.Now).Date;

        var ds = new AiAccountingDataset
        {
            FiscalYear = fy,
            PreviousFiscalYear = prevFy,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            PeriodLabelJalali = periodLabel,
            ReferenceToday = refToday,
            GeneratedAtUtc = DateTime.UtcNow,
            ReportType = request.ReportType,
        };

        var needGl = analyzersToRun.Any(a => a is
            AnalyzerKey.FinancialOverview or
            AnalyzerKey.AccountingAnalysis or
            AnalyzerKey.ReceivablesPayablesAnalysis or
            AnalyzerKey.PartyAnalysis or
            AnalyzerKey.ExpenseIncomeAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.CustomerSupplierRisk);

        var needSales = analyzersToRun.Any(a => a is
            AnalyzerKey.SalesAnalysis or
            AnalyzerKey.ReceivablesPayablesAnalysis or
            AnalyzerKey.PartyAnalysis or
            AnalyzerKey.ProformaAndReturnsAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.CustomerSupplierRisk or
            AnalyzerKey.ProductCrossSell or
            AnalyzerKey.SalesPerformance or
            AnalyzerKey.CustomerProfitability or
            AnalyzerKey.FinancialOverview);

        var needPurchases = analyzersToRun.Any(a => a is
            AnalyzerKey.PurchaseAnalysis or
            AnalyzerKey.ReceivablesPayablesAnalysis or
            AnalyzerKey.PartyAnalysis or
            AnalyzerKey.ProformaAndReturnsAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.CustomerSupplierRisk or
            AnalyzerKey.FinancialOverview);

        var needProformas = analyzersToRun.Any(a => a is
            AnalyzerKey.ProformaAndReturnsAnalysis or
            AnalyzerKey.ProformaConversion or
            AnalyzerKey.FinancialCalendar);

        var needTreasury = analyzersToRun.Any(a => a is
            AnalyzerKey.PaymentReceiptAnalysis or
            AnalyzerKey.BankAnalysis or
            AnalyzerKey.CashierAnalysis or
            AnalyzerKey.CashflowIntelligence or
            AnalyzerKey.ReceivablesPayablesAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.ExpenseIncomeAnalysis or
            AnalyzerKey.FinancialOverview);

        var needChecks = analyzersToRun.Any(a => a is
            AnalyzerKey.ChequeAnalysis or
            AnalyzerKey.PartyAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.CustomerSupplierRisk or
            AnalyzerKey.FinancialCalendar or
            AnalyzerKey.CashflowIntelligence);

        var needExpensesIncomes = analyzersToRun.Any(a => a is
            AnalyzerKey.ExpenseIncomeAnalysis or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.FinancialOverview);

        var needInventory = analyzersToRun.Any(a => a is
            AnalyzerKey.InventoryAnalysis or
            AnalyzerKey.SmartInventory or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.SalesAnalysis or
            AnalyzerKey.PurchaseAnalysis or
            AnalyzerKey.ProductCrossSell or
            AnalyzerKey.CustomerProfitability);

        var needParties = analyzersToRun.Any(a => a is
            AnalyzerKey.PartyAnalysis or
            AnalyzerKey.ReceivablesPayablesAnalysis or
            AnalyzerKey.CustomerSupplierRisk or
            AnalyzerKey.CustomerProfitability or
            AnalyzerKey.SmartFinancialAlerts or
            AnalyzerKey.SalesAnalysis or
            AnalyzerKey.PurchaseAnalysis or
            AnalyzerKey.SalesPerformance or
            AnalyzerKey.ChequeAnalysis);

        // ── Core Accounting (GL / Trial Balance / BS / P&L) ──
        if (needGl)
        {
            ds.Accounts = db.Accounts.AsNoTracking()
                .Where(a => a.FiscalYearId == fy.Id)
                .OrderBy(a => a.Code)
                .ToList();
            ds.LoadedSources.Add("Accounts");

            ds.DocumentsInFy = db.Documents.AsNoTracking()
                .Include(d => d.Lines)
                .Where(d => d.FiscalYearId == fy.Id)
                .OrderBy(d => d.Date)
                .ThenBy(d => d.DocumentNumber)
                .ToList();
            ds.LoadedSources.Add("Documents");

            ds.DocumentLinesInFy = db.DocumentLines.AsNoTracking()
                .Include(l => l.Document)
                .Include(l => l.Account)
                .Where(l => l.Document.FiscalYearId == fy.Id &&
                            (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
                .ToList();
            ds.DocumentLinesInPeriod = ds.DocumentLinesInFy
                .Where(l => l.Document.Date >= periodStart && l.Document.Date <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("DocumentLines");

            if (analyzersToRun.Contains(AnalyzerKey.FinancialOverview) || analyzersToRun.Contains(AnalyzerKey.AccountingAnalysis))
            {
                var docSvc = new AccountingDocumentService(_dbPath);
                ds.TrialBalance = docSvc.GetTrialBalance(fy.Id);
                ds.LoadedSources.Add("AccountingDocumentService.GetTrialBalance");
            }

            if (analyzersToRun.Contains(AnalyzerKey.FinancialOverview))
            {
                var reportSvc = new ReportService(_dbPath);
                ds.ProfitAndLoss = reportSvc.GetProfitAndLoss(fy.Id);
                var bs = reportSvc.GetBalanceSheet(fy.Id);
                ds.BalanceSheetAssets = bs.Assets;
                ds.BalanceSheetLiabilities = bs.Liabilities;
                ds.BalanceSheetEquity = bs.Equity;
                ds.BalanceSheetNetProfit = bs.NetProfit;
                ds.LoadedSources.Add("ReportService.GetBalanceSheet");
                ds.LoadedSources.Add("ReportService.GetProfitAndLoss");

                if (prevFy is not null)
                {
                    var prevPl = reportSvc.GetProfitAndLoss(prevFy.Id);
                    ds.PreviousYearProfitAndLoss = prevPl;
                    ds.PreviousYearSalesRevenue = prevPl.FirstOrDefault(r => r.Label == "درآمد فروش")?.Amount;
                    ds.PreviousYearNetProfit = prevPl.FirstOrDefault(r => r.Label == "سود خالص")?.Amount;
                    ds.LoadedSources.Add("FiscalYears(PreviousYear)");
                }
            }
        }

        // ── Parties / Customers / Suppliers ──
        if (needParties)
        {
            ds.Parties = db.Parties.AsNoTracking()
                .Include(p => p.Phones)
                .ToList();
            ds.Customers = db.Customers.AsNoTracking().ToList();
            ds.Suppliers = db.Suppliers.AsNoTracking().ToList();
            ds.LoadedSources.Add("Parties");
            ds.LoadedSources.Add("Customers");
            ds.LoadedSources.Add("Suppliers");
        }

        // ── Products & SaleTypes ──
        if (needInventory)
        {
            ds.Products = db.Products.AsNoTracking()
                .Include(p => p.Category)
                .ToList();
            ds.LoadedSources.Add("Products");

            if (analyzersToRun.Contains(AnalyzerKey.InventoryAnalysis) || analyzersToRun.Contains(AnalyzerKey.SmartInventory) || analyzersToRun.Contains(AnalyzerKey.SmartFinancialAlerts))
            {
                ds.Warehouses = db.Warehouses.AsNoTracking().ToList();
                ds.InventoryMovementsUpToEnd = db.InventoryMovements.AsNoTracking()
                    .Where(m => m.Date <= periodEnd)
                    .OrderBy(m => m.Date)
                    .ToList();
                ds.InventoryMovementsInPeriod = ds.InventoryMovementsUpToEnd
                    .Where(m => m.Date >= periodStart)
                    .ToList();
                ds.ScrapEntriesInFy = db.ScrapInventoryEntries.AsNoTracking()
                    .Where(s => !s.IsReversed && s.Date >= fy.StartDate.Date && s.Date <= AiAnalysisRules.EndOfDay(fy.EndDate.Date))
                    .ToList();
                ds.ScrapEntriesInPeriod = ds.ScrapEntriesInFy
                    .Where(s => s.Date >= periodStart && s.Date <= periodEnd)
                    .ToList();
                ds.LoadedSources.Add("InventoryMovements");
                ds.LoadedSources.Add("Warehouses");
                ds.LoadedSources.Add("ScrapInventoryEntries");
            }
        }

        if (analyzersToRun.Contains(AnalyzerKey.SalesPerformance))
        {
            ds.SaleTypes = db.SaleTypes.AsNoTracking().ToList();
            ds.LoadedSources.Add("SaleTypes");
        }

        // ── Sales & Sales Returns (ALWAYS include Lines!) ──
        if (needSales)
        {
            ds.SalesInvoicesInFy = db.SalesInvoices.AsNoTracking()
                .Include(i => i.Lines)
                    .ThenInclude(l => l.Product)
                .Include(i => i.Settlements)
                .Include(i => i.Customer)
                .Include(i => i.SellerParty)
                .Include(i => i.SaleType)
                .Where(i => i.FiscalYearId == fy.Id)
                .OrderBy(i => i.Date)
                .ToList();
            ds.SalesInvoicesInPeriod = ds.SalesInvoicesInFy
                .Where(i => i.Date >= periodStart && i.Date <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("SalesInvoices");
            ds.LoadedSources.Add("SalesInvoiceLines");

            ds.SalesReturnsInFy = db.SalesReturns.AsNoTracking()
                .Include(r => r.Lines)
                    .ThenInclude(l => l.Product)
                .Include(r => r.Settlements)
                .Include(r => r.Customer)
                .Where(r => r.FiscalYearId == fy.Id)
                .OrderBy(r => r.Date)
                .ToList();
            ds.SalesReturnsInPeriod = ds.SalesReturnsInFy
                .Where(r => r.Date >= periodStart && r.Date <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("SalesReturns");
        }

        // ── Purchases & Purchase Returns (ALWAYS include Lines!) ──
        if (needPurchases)
        {
            ds.PurchaseInvoicesInFy = db.PurchaseInvoices.AsNoTracking()
                .Include(i => i.Lines)
                    .ThenInclude(l => l.Product)
                .Include(i => i.Settlements)
                .Include(i => i.Supplier)
                .Where(i => i.FiscalYearId == fy.Id)
                .OrderBy(i => i.Date)
                .ToList();
            ds.PurchaseInvoicesInPeriod = ds.PurchaseInvoicesInFy
                .Where(i => i.Date >= periodStart && i.Date <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("PurchaseInvoices");
            ds.LoadedSources.Add("PurchaseInvoiceLines");

            ds.PurchaseReturnsInFy = db.PurchaseReturns.AsNoTracking()
                .Include(r => r.Lines)
                    .ThenInclude(l => l.Product)
                .Include(r => r.Settlements)
                .Include(r => r.Supplier)
                .Where(r => r.FiscalYearId == fy.Id)
                .OrderBy(r => r.Date)
                .ToList();
            ds.PurchaseReturnsInPeriod = ds.PurchaseReturnsInFy
                .Where(r => r.Date >= periodStart && r.Date <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("PurchaseReturns");
        }

        // ── Proformas (ALWAYS include Lines!) ──
        if (needProformas)
        {
            ds.SalesProformasInFy = db.SalesProformas.AsNoTracking()
                .Include(p => p.Lines)
                .Include(p => p.Customer)
                .Where(p => p.FiscalYearId == fy.Id)
                .OrderBy(p => p.IssueDate)
                .ToList();
            ds.SalesProformasInPeriod = ds.SalesProformasInFy
                .Where(p => p.IssueDate >= periodStart && p.IssueDate <= periodEnd)
                .ToList();

            ds.PurchaseProformasInFy = db.PurchaseProformas.AsNoTracking()
                .Include(p => p.Lines)
                .Include(p => p.Supplier)
                .Where(p => p.FiscalYearId == fy.Id)
                .OrderBy(p => p.IssueDate)
                .ToList();
            ds.PurchaseProformasInPeriod = ds.PurchaseProformasInFy
                .Where(p => p.IssueDate >= periodStart && p.IssueDate <= periodEnd)
                .ToList();
            ds.LoadedSources.Add("SalesProformas");
            ds.LoadedSources.Add("PurchaseProformas");
        }

        // ── Treasury, Receipts, Payments, Banks, Reconciliation, Cashiers, POS ──
        if (needTreasury || analyzersToRun.Contains(AnalyzerKey.ReceivablesPayablesAnalysis))
        {
            ds.TreasuryAccounts = db.TreasuryAccounts.AsNoTracking()
                .Include(t => t.Bank)
                .OrderBy(t => t.Type)
                .ThenBy(t => t.Name)
                .ToList();
            ds.LoadedSources.Add("TreasuryAccounts");

            if (needTreasury)
            {
                foreach (var acc in ds.TreasuryAccounts)
                {
                    ds.TreasuryBalances[acc.Id] = TreasuryBalanceHelper.GetAccountBalance(db, fy.Id, acc.Id);
                }

                ds.ReceiptsInFy = db.Receipts.AsNoTracking()
                    .Where(r => r.FiscalYearId == fy.Id)
                    .OrderBy(r => r.Date)
                    .ToList();
                ds.ReceiptsInPeriod = ds.ReceiptsInFy
                    .Where(r => r.Date >= periodStart && r.Date <= periodEnd)
                    .ToList();

                ds.PaymentsInFy = db.Payments.AsNoTracking()
                    .Where(p => p.FiscalYearId == fy.Id)
                    .OrderBy(p => p.Date)
                    .ToList();
                ds.PaymentsInPeriod = ds.PaymentsInFy
                    .Where(p => p.Date >= periodStart && p.Date <= periodEnd)
                    .ToList();
                ds.LoadedSources.Add("Receipts");
                ds.LoadedSources.Add("Payments");
            }

            ds.VoucherAllocationsInFy = db.VoucherAllocations.AsNoTracking()
                .Include(a => a.Receipt)
                .Include(a => a.Payment)
                .Where(a => a.AccountOffsetId == null &&
                            ((a.Receipt != null && a.Receipt.FiscalYearId == fy.Id && !a.Receipt.IsCancelled) ||
                             (a.Payment != null && a.Payment.FiscalYearId == fy.Id && !a.Payment.IsCancelled)))
                .ToList();
            ds.AccountOffsetLinesInFy = db.AccountOffsetLines.AsNoTracking()
                .Include(l => l.AccountOffset)
                .Where(l => l.AccountOffset.FiscalYearId == fy.Id && !l.AccountOffset.IsCancelled)
                .ToList();
            ds.LoadedSources.Add("VoucherAllocations");
            ds.LoadedSources.Add("AccountOffsetLines");

            if (analyzersToRun.Contains(AnalyzerKey.BankAnalysis) || analyzersToRun.Contains(AnalyzerKey.SmartFinancialAlerts))
            {
                ds.BankTransactionsInFy = db.BankTransactions.AsNoTracking()
                    .Where(t => t.FiscalYearId == fy.Id)
                    .OrderBy(t => t.Date)
                    .ToList();
                ds.BankTransactionsInPeriod = ds.BankTransactionsInFy
                    .Where(t => t.Date >= periodStart && t.Date <= periodEnd)
                    .ToList();

                ds.BankReconciliationEntries = db.BankReconciliationEntries.AsNoTracking()
                    .Where(e => e.StatementDate >= fy.StartDate.Date && e.StatementDate <= AiAnalysisRules.EndOfDay(fy.EndDate.Date))
                    .ToList();

                ds.PosTransactionsInFy = db.PosTransactions.AsNoTracking()
                    .Where(t => t.FiscalYearId == fy.Id)
                    .ToList();
                ds.PosTransactionsInPeriod = ds.PosTransactionsInFy
                    .Where(t => t.CreatedAt >= periodStart && t.CreatedAt <= periodEnd)
                    .ToList();

                ds.LoadedSources.Add("BankTransactions");
                ds.LoadedSources.Add("BankReconciliationEntries");
                ds.LoadedSources.Add("PosTransactions");
            }

            if (analyzersToRun.Contains(AnalyzerKey.CashierAnalysis) || analyzersToRun.Contains(AnalyzerKey.SmartFinancialAlerts))
            {
                ds.CashierProfiles = db.CashierProfiles.AsNoTracking().ToList();
                ds.CashierClosesInFy = db.CashierCloseRecords.AsNoTracking()
                    .Include(c => c.CashierProfile)
                    .Where(c => c.FiscalYearId == fy.Id)
                    .OrderBy(c => c.CloseDate)
                    .ToList();
                ds.CashierClosesInPeriod = ds.CashierClosesInFy
                    .Where(c => c.CloseDate >= periodStart && c.CloseDate <= periodEnd)
                    .ToList();
                ds.LoadedSources.Add("CashierProfiles");
                ds.LoadedSources.Add("CashierCloseRecords");
            }
        }

        // ── Checks ──
        if (needChecks)
        {
            ds.ChecksInFy = db.Checks.AsNoTracking()
                .Include(c => c.Customer)
                .Include(c => c.Supplier)
                .Include(c => c.Party)
                .Where(c => c.FiscalYearId == fy.Id)
                .OrderBy(c => c.DueDate)
                .ToList();
            ds.LoadedSources.Add("Checks");
        }

        // ── Expenses & Incomes ──
        if (needExpensesIncomes)
        {
            ds.ExpensesInFy = db.Expenses.AsNoTracking()
                .Include(e => e.Category)
                .Where(e => e.FiscalYearId == fy.Id)
                .OrderBy(e => e.Date)
                .ToList();
            ds.ExpensesInPeriod = ds.ExpensesInFy
                .Where(e => e.Date >= periodStart && e.Date <= periodEnd)
                .ToList();

            // Income entity does not have IsCancelled in current schema.
            ds.IncomesInFy = db.Incomes.AsNoTracking()
                .Include(i => i.Category)
                .Where(i => i.FiscalYearId == fy.Id)
                .OrderBy(i => i.Date)
                .ToList();
            ds.IncomesInPeriod = ds.IncomesInFy
                .Where(i => i.Date >= periodStart && i.Date <= periodEnd)
                .ToList();

            ds.LoadedSources.Add("Expenses");
            ds.LoadedSources.Add("Incomes");
        }

        return ds;
    }
}
