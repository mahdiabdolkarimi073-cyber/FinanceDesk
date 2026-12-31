using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Application;

/// <summary>
/// Read-only in-memory projection of all SQLite accounting records loaded without truncation caps
/// for a single fiscal year and Jalali date range.
/// </summary>
public sealed class AiAccountingDataset
{
    public required FiscalYear FiscalYear { get; init; }
    public FiscalYear? PreviousFiscalYear { get; init; }
    public required DateTime PeriodStart { get; init; }
    public required DateTime PeriodEnd { get; init; }
    public required string PeriodLabelJalali { get; init; }
    public required DateTime ReferenceToday { get; init; }
    public required DateTime GeneratedAtUtc { get; init; }
    public required AiReportType ReportType { get; init; }

    public HashSet<string> LoadedSources { get; } = new(StringComparer.Ordinal);

    // ── Core Accounting ──
    public List<Account> Accounts { get; set; } = new();
    public List<AccountingDocument> DocumentsInFy { get; set; } = new();
    public List<AccountingDocumentLine> DocumentLinesInFy { get; set; } = new();
    public List<AccountingDocumentLine> DocumentLinesInPeriod { get; set; } = new();
    public AccountingDocumentService.TrialBalanceRow[] TrialBalance { get; set; } = [];
    public List<ReportService.ProfitLossRow> ProfitAndLoss { get; set; } = new();
    public List<ReportService.BalanceSheetRow> BalanceSheetAssets { get; set; } = new();
    public List<ReportService.BalanceSheetRow> BalanceSheetLiabilities { get; set; } = new();
    public List<ReportService.BalanceSheetRow> BalanceSheetEquity { get; set; } = new();
    public decimal BalanceSheetNetProfit { get; set; }
    public List<ReportService.ProfitLossRow>? PreviousYearProfitAndLoss { get; set; }
    public decimal? PreviousYearNetProfit { get; set; }
    public decimal? PreviousYearSalesRevenue { get; set; }

    // ── Sales & Purchases ──
    public List<SalesInvoice> SalesInvoicesInFy { get; set; } = new();
    public List<SalesInvoice> SalesInvoicesInPeriod { get; set; } = new();
    public List<SalesReturn> SalesReturnsInFy { get; set; } = new();
    public List<SalesReturn> SalesReturnsInPeriod { get; set; } = new();
    public List<PurchaseInvoice> PurchaseInvoicesInFy { get; set; } = new();
    public List<PurchaseInvoice> PurchaseInvoicesInPeriod { get; set; } = new();
    public List<PurchaseReturn> PurchaseReturnsInFy { get; set; } = new();
    public List<PurchaseReturn> PurchaseReturnsInPeriod { get; set; } = new();
    public List<SalesProforma> SalesProformasInFy { get; set; } = new();
    public List<SalesProforma> SalesProformasInPeriod { get; set; } = new();
    public List<PurchaseProforma> PurchaseProformasInFy { get; set; } = new();
    public List<PurchaseProforma> PurchaseProformasInPeriod { get; set; } = new();

    // ── Treasury, Cashiers, Banks, Checks, POS ──
    public List<TreasuryAccount> TreasuryAccounts { get; set; } = new();
    public Dictionary<int, decimal> TreasuryBalances { get; set; } = new();
    public List<Receipt> ReceiptsInFy { get; set; } = new();
    public List<Receipt> ReceiptsInPeriod { get; set; } = new();
    public List<Payment> PaymentsInFy { get; set; } = new();
    public List<Payment> PaymentsInPeriod { get; set; } = new();
    public List<VoucherAllocation> VoucherAllocationsInFy { get; set; } = new();
    public List<AccountOffsetLine> AccountOffsetLinesInFy { get; set; } = new();
    public List<Check> ChecksInFy { get; set; } = new();
    public List<BankTransaction> BankTransactionsInFy { get; set; } = new();
    public List<BankTransaction> BankTransactionsInPeriod { get; set; } = new();
    public List<BankReconciliationEntry> BankReconciliationEntries { get; set; } = new();
    public List<CashierProfile> CashierProfiles { get; set; } = new();
    public List<CashierCloseRecord> CashierClosesInFy { get; set; } = new();
    public List<CashierCloseRecord> CashierClosesInPeriod { get; set; } = new();
    public List<PosTransaction> PosTransactionsInPeriod { get; set; } = new();
    public List<PosTransaction> PosTransactionsInFy { get; set; } = new();

    // ── Expenses & Incomes ──
    public List<Expense> ExpensesInFy { get; set; } = new();
    public List<Expense> ExpensesInPeriod { get; set; } = new();
    public List<Income> IncomesInFy { get; set; } = new();
    public List<Income> IncomesInPeriod { get; set; } = new();

    // ── Inventory ──
    public List<Product> Products { get; set; } = new();
    public List<Warehouse> Warehouses { get; set; } = new();
    public List<InventoryMovement> InventoryMovementsUpToEnd { get; set; } = new();
    public List<InventoryMovement> InventoryMovementsInPeriod { get; set; } = new();
    public List<ScrapInventoryEntry> ScrapEntriesInPeriod { get; set; } = new();
    public List<ScrapInventoryEntry> ScrapEntriesInFy { get; set; } = new();

    // ── Parties ──
    public List<Party> Parties { get; set; } = new();
    public List<Customer> Customers { get; set; } = new();
    public List<Supplier> Suppliers { get; set; } = new();
    public List<SaleType> SaleTypes { get; set; } = new();

    // ── Provenance Fact Store populated during analyzer execution ──
    public List<AiFactItem> CollectedFacts { get; } = new();
    private readonly HashSet<string> _factIds = new(StringComparer.OrdinalIgnoreCase);

    public string AddFact(
        string factId,
        string category,
        string label,
        decimal? numericValue,
        string formattedValue,
        string unit,
        string sourceService,
        bool hasData = true)
    {
        if (_factIds.Add(factId))
        {
            CollectedFacts.Add(new AiFactItem(factId, category, label, numericValue, formattedValue, unit, sourceService, hasData));
        }
        return factId;
    }

    public decimal SumTreasuryByType(TreasuryAccountType type)
    {
        decimal total = 0m;
        foreach (var acc in TreasuryAccounts.Where(a => a.Type == type && a.IsActive))
        {
            if (TreasuryBalances.TryGetValue(acc.Id, out var bal))
                total += bal;
        }
        return total;
    }

    public decimal GetGlBalance(string accountCode, AccountType? expectedNormal = null)
    {
        var accs = Accounts.Where(a => !a.IsGroup && a.Code == accountCode).ToList();
        if (accs.Count == 0) return 0m;
        decimal debit = 0m, credit = 0m;
        var ids = accs.Select(a => a.Id).ToHashSet();
        foreach (var a in accs)
        {
            debit += a.OpeningDebit;
            credit += a.OpeningCredit;
        }
        foreach (var l in DocumentLinesInFy)
        {
            if (ids.Contains(l.AccountId))
            {
                debit += l.Debit;
                credit += l.Credit;
            }
        }
        var type = expectedNormal ?? accs[0].Type;
        return type is AccountType.Asset or AccountType.Expense ? debit - credit : credit - debit;
    }

    public string ResolvePartyDisplayName(int? partyId, int? customerId, int? supplierId)
    {
        if (partyId.HasValue)
        {
            var p = Parties.FirstOrDefault(x => x.Id == partyId.Value);
            if (p is not null && !string.IsNullOrWhiteSpace(p.DisplayName))
                return p.DisplayName;
        }
        if (customerId.HasValue)
        {
            var c = Customers.FirstOrDefault(x => x.Id == customerId.Value);
            if (c is not null && !string.IsNullOrWhiteSpace(c.Name))
                return c.Name;
        }
        if (supplierId.HasValue)
        {
            var s = Suppliers.FirstOrDefault(x => x.Id == supplierId.Value);
            if (s is not null && !string.IsNullOrWhiteSpace(s.Name))
                return s.Name;
        }
        return "نامشخص";
    }
}
