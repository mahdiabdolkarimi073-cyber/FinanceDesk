using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Infrastructure;

public class NovinDbContext : DbContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<AccountingPeriod> AccountingPeriods => Set<AccountingPeriod>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountingDocument> Documents => Set<AccountingDocument>();
    public DbSet<AccountingDocumentLine> DocumentLines => Set<AccountingDocumentLine>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceLine> SalesInvoiceLines => Set<SalesInvoiceLine>();
    public DbSet<SalesInvoiceSettlement> SalesInvoiceSettlements => Set<SalesInvoiceSettlement>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<PurchaseInvoiceSettlement> PurchaseInvoiceSettlements => Set<PurchaseInvoiceSettlement>();
    public DbSet<SalesProforma> SalesProformas => Set<SalesProforma>();
    public DbSet<SalesProformaLine> SalesProformaLines => Set<SalesProformaLine>();
    public DbSet<PurchaseProforma> PurchaseProformas => Set<PurchaseProforma>();
    public DbSet<PurchaseProformaLine> PurchaseProformaLines => Set<PurchaseProformaLine>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<TreasuryAccount> TreasuryAccounts => Set<TreasuryAccount>();
    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();
    public DbSet<BankReconciliationEntry> BankReconciliationEntries => Set<BankReconciliationEntry>();
    public DbSet<PosTerminal> PosTerminals => Set<PosTerminal>();
    public DbSet<PosTransaction> PosTransactions => Set<PosTransaction>();
    public DbSet<PaymentOperationType> PaymentOperationTypes => Set<PaymentOperationType>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptVoucherLine> ReceiptVoucherLines => Set<ReceiptVoucherLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentVoucherLine> PaymentVoucherLines => Set<PaymentVoucherLine>();
    public DbSet<VoucherAllocation> VoucherAllocations => Set<VoucherAllocation>();
    public DbSet<Check> Checks => Set<Check>();
    public DbSet<CheckStatusHistory> CheckStatusHistories => Set<CheckStatusHistory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Income> Incomes => Set<Income>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<IncomeCategory> IncomeCategories => Set<IncomeCategory>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<SaleType> SaleTypes => Set<SaleType>();
    public DbSet<ProductSalePrice> ProductSalePrices => Set<ProductSalePrice>();
    public DbSet<DiscountRule> DiscountRules => Set<DiscountRule>();
    public DbSet<DiscountRuleTier> DiscountRuleTiers => Set<DiscountRuleTier>();
    public DbSet<DiscountRuleProduct> DiscountRuleProducts => Set<DiscountRuleProduct>();
    public DbSet<DiscountRuleSaleType> DiscountRuleSaleTypes => Set<DiscountRuleSaleType>();
    public DbSet<DiscountRuleCustomer> DiscountRuleCustomers => Set<DiscountRuleCustomer>();
    public DbSet<PartyGroup> PartyGroups => Set<PartyGroup>();
    public DbSet<Party> Parties => Set<Party>();
    public DbSet<PartyPhone> PartyPhones => Set<PartyPhone>();
    public DbSet<PartyBankAccount> PartyBankAccounts => Set<PartyBankAccount>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<ScrapInventoryEntry> ScrapInventoryEntries => Set<ScrapInventoryEntry>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnLine> SalesReturnLines => Set<SalesReturnLine>();
    public DbSet<SalesReturnSettlement> SalesReturnSettlements => Set<SalesReturnSettlement>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnLine> PurchaseReturnLines => Set<PurchaseReturnLine>();
    public DbSet<PurchaseReturnSettlement> PurchaseReturnSettlements => Set<PurchaseReturnSettlement>();
    public DbSet<ExpensePaymentLine> ExpensePaymentLines => Set<ExpensePaymentLine>();
    public DbSet<AccountOffset> AccountOffsets => Set<AccountOffset>();
    public DbSet<AccountOffsetLine> AccountOffsetLines => Set<AccountOffsetLine>();
    public DbSet<CashierProfile> CashierProfiles => Set<CashierProfile>();
    public DbSet<CashierCloseRecord> CashierCloseRecords => Set<CashierCloseRecord>();
    public DbSet<AssetGroup> AssetGroups => Set<AssetGroup>();
    public DbSet<FixedAsset> FixedAssets => Set<FixedAsset>();
    public DbSet<FixedAssetPaymentLine> FixedAssetPaymentLines => Set<FixedAssetPaymentLine>();
    public DbSet<FixedAssetDisposal> FixedAssetDisposals => Set<FixedAssetDisposal>();

    private readonly string _dbPath;

    public NovinDbContext() : this(GetDefaultDbPath()) { }

    public NovinDbContext(string dbPath) => _dbPath = dbPath;

    public static string GetDefaultDbPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(appData, "NovinAccounting", "Data");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "novin.db");
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
        => options.UseSqlite($"Data Source={_dbPath};Default Timeout=5;Pooling=True");

    public void ApplyPragmas()
    {
        Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
        Database.ExecuteSqlRaw("PRAGMA busy_timeout=5000;");
        Database.ExecuteSqlRaw("PRAGMA synchronous=NORMAL;");
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<FiscalYear>().HasIndex(f => f.IsDefault);
        mb.Entity<Account>().HasIndex(a => new { a.FiscalYearId, a.Code }).IsUnique();
        mb.Entity<Account>().HasIndex(a => a.Code);

        mb.Entity<AccountingDocument>().HasIndex(d => new { d.FiscalYearId, d.DocumentNumber }).IsUnique();
        mb.Entity<AccountingDocument>().HasMany(d => d.Lines).WithOne(l => l.Document).HasForeignKey(l => l.DocumentId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<AccountingDocumentLine>().HasOne(l => l.Customer).WithMany().HasForeignKey(l => l.CustomerId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<AccountingDocumentLine>().HasOne(l => l.Supplier).WithMany().HasForeignKey(l => l.SupplierId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<AccountingDocumentLine>().HasOne(l => l.Party).WithMany().HasForeignKey(l => l.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<AccountingDocumentLine>().HasIndex(l => l.CustomerId);
        mb.Entity<AccountingDocumentLine>().HasIndex(l => l.SupplierId);
        mb.Entity<AccountingDocumentLine>().HasIndex(l => l.PartyId);

        mb.Entity<Customer>().HasIndex(c => c.Code).IsUnique();
        mb.Entity<Customer>().HasOne(c => c.Party).WithMany().HasForeignKey(c => c.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Customer>().HasIndex(c => c.PartyId);
        mb.Entity<Supplier>().HasIndex(s => s.Code).IsUnique();
        mb.Entity<Supplier>().HasOne(s => s.Party).WithMany().HasForeignKey(s => s.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Supplier>().HasIndex(s => s.PartyId);
        mb.Entity<Product>().HasIndex(p => p.Code).IsUnique();
        mb.Entity<Product>().HasIndex(p => p.Barcode);

        mb.Entity<SalesInvoice>().HasIndex(s => s.InvoiceNumber).IsUnique();
        mb.Entity<SalesInvoice>().HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesInvoice>().HasIndex(s => s.WarehouseId);
        mb.Entity<SalesInvoice>().HasMany(s => s.Lines).WithOne(l => l.SalesInvoice).HasForeignKey(l => l.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<SalesInvoice>().HasMany(s => s.Settlements).WithOne(p => p.SalesInvoice).HasForeignKey(p => p.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<SalesInvoiceSettlement>().HasOne(p => p.TreasuryAccount).WithMany().HasForeignKey(p => p.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesInvoiceSettlement>().HasOne(p => p.Check).WithMany().HasForeignKey(p => p.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesInvoiceSettlement>().HasIndex(p => p.SalesInvoiceId);
        mb.Entity<Receipt>().HasOne(r => r.SalesInvoice).WithMany().HasForeignKey(r => r.SalesInvoiceId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<PurchaseInvoice>().HasIndex(p => p.InvoiceNumber).IsUnique();
        mb.Entity<PurchaseInvoice>().HasOne(p => p.Warehouse).WithMany().HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PurchaseInvoice>().HasIndex(p => p.WarehouseId);
        mb.Entity<PurchaseInvoice>().HasMany(p => p.Lines).WithOne(l => l.PurchaseInvoice).HasForeignKey(l => l.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PurchaseInvoice>().HasMany(p => p.Settlements).WithOne(s => s.PurchaseInvoice).HasForeignKey(s => s.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PurchaseInvoiceSettlement>().HasOne(s => s.TreasuryAccount).WithMany().HasForeignKey(s => s.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PurchaseInvoiceSettlement>().HasOne(s => s.Check).WithMany().HasForeignKey(s => s.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PurchaseInvoiceSettlement>().HasIndex(s => s.PurchaseInvoiceId);
        mb.Entity<Payment>().HasOne(p => p.PurchaseInvoice).WithMany().HasForeignKey(p => p.PurchaseInvoiceId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<SalesProforma>().HasIndex(p => p.ProformaNumber).IsUnique();
        mb.Entity<SalesProforma>().HasMany(p => p.Lines).WithOne(l => l.SalesProforma).HasForeignKey(l => l.SalesProformaId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<SalesProforma>().HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<SalesProforma>().HasOne(p => p.ConvertedSalesInvoice).WithMany().HasForeignKey(p => p.ConvertedSalesInvoiceId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesProformaLine>().HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<PurchaseProforma>().HasIndex(p => p.ProformaNumber).IsUnique();
        mb.Entity<PurchaseProforma>().HasMany(p => p.Lines).WithOne(l => l.PurchaseProforma).HasForeignKey(l => l.PurchaseProformaId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PurchaseProforma>().HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PurchaseProforma>().HasOne(p => p.ConvertedPurchaseInvoice).WithMany().HasForeignKey(p => p.ConvertedPurchaseInvoiceId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PurchaseProformaLine>().HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<Bank>().HasIndex(b => b.Code).IsUnique();
        mb.Entity<Bank>().HasIndex(b => b.Name).IsUnique();

        mb.Entity<TreasuryAccount>().HasIndex(t => t.Name).IsUnique();
        mb.Entity<TreasuryAccount>().HasOne(t => t.Bank).WithMany(b => b.Accounts).HasForeignKey(t => t.BankId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<TreasuryAccount>().HasIndex(t => t.BankId);
        mb.Entity<Receipt>().HasIndex(r => r.ReceiptNumber).IsUnique();
        mb.Entity<Payment>().HasIndex(p => p.PaymentNumber).IsUnique();

        mb.Entity<Check>().HasIndex(c => new { c.CheckNumber, c.BankName, c.Type }).IsUnique();
        mb.Entity<CheckStatusHistory>().HasOne(h => h.Check).WithMany(c => c.StatusHistory).HasForeignKey(h => h.CheckId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<CheckStatusHistory>().HasOne(h => h.TreasuryAccount).WithMany().HasForeignKey(h => h.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<CheckStatusHistory>().HasIndex(h => h.CheckId);
        mb.Entity<CheckStatusHistory>().HasIndex(h => h.TreasuryAccountId);

        mb.Entity<BankTransaction>().HasIndex(t => t.TransactionNumber).IsUnique();
        mb.Entity<BankTransaction>().HasIndex(t => t.TreasuryAccountId);
        mb.Entity<BankTransaction>().HasIndex(t => t.Date);
        mb.Entity<BankTransaction>().HasIndex(t => t.ReferenceNumber);
        mb.Entity<BankTransaction>().HasIndex(t => t.CheckId);
        mb.Entity<BankTransaction>().HasIndex(t => t.AccountingDocumentId);
        mb.Entity<BankTransaction>().HasOne(t => t.TreasuryAccount).WithMany().HasForeignKey(t => t.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<BankTransaction>().HasOne(t => t.CounterpartyTreasuryAccount).WithMany().HasForeignKey(t => t.CounterpartyTreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<BankTransaction>().HasOne(t => t.Party).WithMany().HasForeignKey(t => t.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<BankTransaction>().HasOne(t => t.Customer).WithMany().HasForeignKey(t => t.CustomerId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<BankTransaction>().HasOne(t => t.Supplier).WithMany().HasForeignKey(t => t.SupplierId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<BankTransaction>().HasOne(t => t.ExpenseCategory).WithMany().HasForeignKey(t => t.ExpenseCategoryId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<BankReconciliationEntry>().HasIndex(r => r.TreasuryAccountId);
        mb.Entity<BankReconciliationEntry>().HasIndex(r => r.StatementDate);
        mb.Entity<BankReconciliationEntry>().HasIndex(r => r.Status);
        mb.Entity<BankReconciliationEntry>().HasOne(r => r.TreasuryAccount).WithMany().HasForeignKey(r => r.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<BankReconciliationEntry>().HasOne(r => r.MatchedBankTransaction).WithMany().HasForeignKey(r => r.MatchedBankTransactionId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<PosTerminal>().HasIndex(p => p.Name).IsUnique();
        mb.Entity<PosTerminal>().HasIndex(p => p.TerminalId);
        mb.Entity<PosTerminal>().HasIndex(p => p.TreasuryAccountId);
        mb.Entity<PosTerminal>().HasOne(p => p.TreasuryAccount).WithMany().HasForeignKey(p => p.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<PosTransaction>().HasIndex(t => t.IdempotencyKey).IsUnique();
        mb.Entity<PosTransaction>().HasIndex(t => t.PosTerminalId);
        mb.Entity<PosTransaction>().HasIndex(t => t.TreasuryAccountId);
        mb.Entity<PosTransaction>().HasIndex(t => t.Status);
        mb.Entity<PosTransaction>().HasIndex(t => t.TraceNumber);
        mb.Entity<PosTransaction>().HasIndex(t => t.ReferenceNumber);
        mb.Entity<PosTransaction>().HasIndex(t => t.SalesInvoiceId);
        mb.Entity<PosTransaction>().HasIndex(t => t.CreatedAt);
        mb.Entity<PosTransaction>().HasOne(t => t.PosTerminal).WithMany().HasForeignKey(t => t.PosTerminalId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PosTransaction>().HasOne(t => t.TreasuryAccount).WithMany().HasForeignKey(t => t.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<Receipt>().HasIndex(r => r.PosTransactionId);
        mb.Entity<SalesInvoiceSettlement>().HasIndex(s => s.PosTransactionId);
        mb.Entity<BankTransaction>().HasIndex(b => b.PosTransactionId);

        mb.Entity<Expense>().HasIndex(e => e.ExpenseNumber).IsUnique();
        mb.Entity<Income>().HasIndex(i => i.IncomeNumber).IsUnique();

        mb.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();
        mb.Entity<AppSettings>().HasIndex(s => s.Key).IsUnique();

        mb.Entity<SalesInvoice>().HasOne(s => s.SaleType).WithMany().HasForeignKey(s => s.SaleTypeId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<SaleType>().HasIndex(t => t.SlotNumber).IsUnique();

        mb.Entity<ProductSalePrice>().HasIndex(p => new { p.ProductId, p.SaleTypeId }).IsUnique();
        mb.Entity<ProductSalePrice>().HasOne(p => p.Product).WithMany().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<ProductSalePrice>().HasOne(p => p.SaleType).WithMany().HasForeignKey(p => p.SaleTypeId).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<DiscountRule>().HasIndex(r => r.Code).IsUnique();
        mb.Entity<DiscountRule>().HasMany(r => r.Tiers).WithOne(t => t.DiscountRule).HasForeignKey(t => t.DiscountRuleId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<DiscountRule>().HasMany(r => r.Products).WithOne(p => p.DiscountRule).HasForeignKey(p => p.DiscountRuleId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<DiscountRule>().HasMany(r => r.SaleTypes).WithOne(s => s.DiscountRule).HasForeignKey(s => s.DiscountRuleId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<DiscountRule>().HasMany(r => r.Customers).WithOne(c => c.DiscountRule).HasForeignKey(c => c.DiscountRuleId).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<DiscountRuleProduct>().HasIndex(p => new { p.DiscountRuleId, p.ProductId }).IsUnique();
        mb.Entity<DiscountRuleProduct>().HasOne(p => p.Product).WithMany().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<DiscountRuleSaleType>().HasIndex(s => new { s.DiscountRuleId, s.SaleTypeId }).IsUnique();
        mb.Entity<DiscountRuleSaleType>().HasOne(s => s.SaleType).WithMany().HasForeignKey(s => s.SaleTypeId).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<DiscountRuleCustomer>().HasIndex(c => new { c.DiscountRuleId, c.CustomerId }).IsUnique();
        mb.Entity<DiscountRuleCustomer>().HasOne(c => c.Customer).WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);

        mb.Entity<SalesInvoice>().HasOne(s => s.SellerParty).WithMany().HasForeignKey(s => s.SellerPartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesInvoice>().HasIndex(s => s.SellerPartyId);

        mb.Entity<PartyGroup>().HasIndex(g => g.Code).IsUnique();
        mb.Entity<Party>().HasIndex(p => p.Code).IsUnique();
        mb.Entity<Party>().HasIndex(p => p.DisplayName);
        mb.Entity<Party>().HasIndex(p => p.PartyGroupId);
        mb.Entity<Party>().HasIndex(p => p.NationalId);
        mb.Entity<Party>().HasOne(p => p.PartyGroup).WithMany(g => g.Parties).HasForeignKey(p => p.PartyGroupId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<Party>().HasMany(p => p.Phones).WithOne(ph => ph.Party).HasForeignKey(ph => ph.PartyId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Party>().HasMany(p => p.BankAccounts).WithOne(b => b.Party).HasForeignKey(b => b.PartyId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PartyPhone>().HasIndex(ph => ph.Number);

        mb.Entity<PaymentOperationType>().HasIndex(t => t.Code).IsUnique();
        mb.Entity<PaymentOperationType>().HasIndex(t => t.Category);
        mb.Entity<PaymentOperationType>().HasOne(t => t.LedgerAccount).WithMany().HasForeignKey(t => t.LedgerAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PaymentOperationType>().HasOne(t => t.DetailParty).WithMany().HasForeignKey(t => t.DetailPartyId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<Receipt>().HasOne(r => r.Supplier).WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Receipt>().HasOne(r => r.OperationType).WithMany().HasForeignKey(r => r.OperationTypeId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<Receipt>().HasOne(r => r.Party).WithMany().HasForeignKey(r => r.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Receipt>().HasMany(r => r.Lines).WithOne(l => l.Receipt).HasForeignKey(l => l.ReceiptId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Receipt>().HasMany(r => r.Allocations).WithOne(a => a.Receipt).HasForeignKey(a => a.ReceiptId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Receipt>().HasIndex(r => r.SupplierId);
        mb.Entity<Receipt>().HasIndex(r => r.PurchaseReturnId);
        mb.Entity<Receipt>().HasIndex(r => r.OperationTypeId);
        mb.Entity<Receipt>().HasIndex(r => r.PartyId);
        mb.Entity<Receipt>().HasIndex(r => r.TransferGroupId);
        mb.Entity<Receipt>().HasIndex(r => r.IdempotencyKey);

        mb.Entity<Payment>().HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Payment>().HasOne(p => p.OperationType).WithMany().HasForeignKey(p => p.OperationTypeId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<Payment>().HasOne(p => p.Party).WithMany().HasForeignKey(p => p.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Payment>().HasMany(p => p.Lines).WithOne(l => l.Payment).HasForeignKey(l => l.PaymentId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Payment>().HasMany(p => p.Allocations).WithOne(a => a.Payment).HasForeignKey(a => a.PaymentId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Payment>().HasIndex(p => p.CustomerId);
        mb.Entity<Payment>().HasIndex(p => p.SalesReturnId);
        mb.Entity<Payment>().HasIndex(p => p.OperationTypeId);
        mb.Entity<Payment>().HasIndex(p => p.PartyId);
        mb.Entity<Payment>().HasIndex(p => p.TransferGroupId);
        mb.Entity<Payment>().HasIndex(p => p.IdempotencyKey);

        mb.Entity<ReceiptVoucherLine>().HasOne(l => l.TreasuryAccount).WithMany().HasForeignKey(l => l.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ReceiptVoucherLine>().HasOne(l => l.Check).WithMany().HasForeignKey(l => l.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ReceiptVoucherLine>().HasOne(l => l.PosTerminal).WithMany().HasForeignKey(l => l.PosTerminalId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ReceiptVoucherLine>().HasOne(l => l.PosTransaction).WithMany().HasForeignKey(l => l.PosTransactionId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ReceiptVoucherLine>().HasIndex(l => l.ReceiptId);
        mb.Entity<ReceiptVoucherLine>().HasIndex(l => l.PosTransactionId);
        mb.Entity<ReceiptVoucherLine>().HasIndex(l => l.CheckId);

        mb.Entity<PaymentVoucherLine>().HasOne(l => l.TreasuryAccount).WithMany().HasForeignKey(l => l.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PaymentVoucherLine>().HasOne(l => l.Check).WithMany().HasForeignKey(l => l.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PaymentVoucherLine>().HasIndex(l => l.PaymentId);
        mb.Entity<PaymentVoucherLine>().HasIndex(l => l.CheckId);

        mb.Entity<VoucherAllocation>().HasOne(a => a.SalesInvoice).WithMany().HasForeignKey(a => a.SalesInvoiceId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<VoucherAllocation>().HasOne(a => a.PurchaseInvoice).WithMany().HasForeignKey(a => a.PurchaseInvoiceId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<VoucherAllocation>().HasOne(a => a.SalesReturn).WithMany().HasForeignKey(a => a.SalesReturnId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<VoucherAllocation>().HasOne(a => a.PurchaseReturn).WithMany().HasForeignKey(a => a.PurchaseReturnId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.ReceiptId);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.PaymentId);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.SalesInvoiceId);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.PurchaseInvoiceId);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.SalesReturnId);
        mb.Entity<VoucherAllocation>().HasIndex(a => a.PurchaseReturnId);

        mb.Entity<Warehouse>().HasIndex(w => w.Code).IsUnique();
        mb.Entity<ScrapInventoryEntry>().HasOne(s => s.Warehouse).WithMany().HasForeignKey(s => s.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<ScrapInventoryEntry>().HasOne(s => s.Product).WithMany().HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<ScrapInventoryEntry>().HasIndex(s => new { s.ReferenceType, s.ReferenceId });
        mb.Entity<ScrapInventoryEntry>().HasIndex(s => s.ProductId);

        mb.Entity<SalesReturn>().HasIndex(r => r.ReturnNumber).IsUnique();
        mb.Entity<SalesReturn>().HasIndex(r => r.SalesInvoiceId);
        mb.Entity<SalesReturn>().HasIndex(r => r.CustomerId);
        mb.Entity<SalesReturn>().HasOne(r => r.Customer).WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<SalesReturn>().HasOne(r => r.SalesInvoice).WithMany().HasForeignKey(r => r.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<SalesReturn>().HasOne(r => r.Warehouse).WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<SalesReturn>().HasMany(r => r.Lines).WithOne(l => l.SalesReturn).HasForeignKey(l => l.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<SalesReturn>().HasMany(r => r.Settlements).WithOne(s => s.SalesReturn).HasForeignKey(s => s.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<SalesReturnLine>().HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<SalesReturnLine>().HasOne(l => l.Warehouse).WithMany().HasForeignKey(l => l.WarehouseId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesReturnSettlement>().HasOne(s => s.TreasuryAccount).WithMany().HasForeignKey(s => s.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<SalesReturnSettlement>().HasOne(s => s.Check).WithMany().HasForeignKey(s => s.CheckId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<PurchaseReturn>().HasIndex(r => r.ReturnNumber).IsUnique();
        mb.Entity<PurchaseReturn>().HasIndex(r => r.PurchaseInvoiceId);
        mb.Entity<PurchaseReturn>().HasIndex(r => r.SupplierId);
        mb.Entity<PurchaseReturn>().HasOne(r => r.Supplier).WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PurchaseReturn>().HasOne(r => r.PurchaseInvoice).WithMany().HasForeignKey(r => r.PurchaseInvoiceId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PurchaseReturn>().HasOne(r => r.Warehouse).WithMany().HasForeignKey(r => r.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PurchaseReturn>().HasMany(r => r.Lines).WithOne(l => l.PurchaseReturn).HasForeignKey(l => l.PurchaseReturnId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PurchaseReturn>().HasMany(r => r.Settlements).WithOne(s => s.PurchaseReturn).HasForeignKey(s => s.PurchaseReturnId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<PurchaseReturnLine>().HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<PurchaseReturnSettlement>().HasOne(s => s.TreasuryAccount).WithMany().HasForeignKey(s => s.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<PurchaseReturnSettlement>().HasOne(s => s.Check).WithMany().HasForeignKey(s => s.CheckId).OnDelete(DeleteBehavior.SetNull);

        // Dasht 9-Module configurations
        mb.Entity<Expense>().HasOne(e => e.Party).WithMany().HasForeignKey(e => e.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Expense>().HasMany(e => e.PaymentLines).WithOne(l => l.Expense).HasForeignKey(l => l.ExpenseId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Expense>().HasIndex(e => e.PartyId);
        mb.Entity<ExpensePaymentLine>().HasOne(l => l.TreasuryAccount).WithMany().HasForeignKey(l => l.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ExpensePaymentLine>().HasOne(l => l.Check).WithMany().HasForeignKey(l => l.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<ExpensePaymentLine>().HasIndex(l => l.ExpenseId);
        mb.Entity<ExpensePaymentLine>().HasIndex(l => l.CheckId);

        mb.Entity<Check>().HasOne(c => c.Party).WithMany().HasForeignKey(c => c.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<Check>().HasIndex(c => c.PartyId);
        mb.Entity<Check>().HasIndex(c => c.SayadId);
        mb.Entity<Check>().HasIndex(c => c.IsOpeningCheck);

        mb.Entity<VoucherAllocation>().HasIndex(a => a.AccountOffsetId);

        mb.Entity<AccountOffset>().HasIndex(o => o.OffsetNumber).IsUnique();
        mb.Entity<AccountOffset>().HasOne(o => o.FirstParty).WithMany().HasForeignKey(o => o.FirstPartyId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<AccountOffset>().HasOne(o => o.SecondParty).WithMany().HasForeignKey(o => o.SecondPartyId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<AccountOffset>().HasMany(o => o.Lines).WithOne(l => l.AccountOffset).HasForeignKey(l => l.AccountOffsetId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<AccountOffset>().HasIndex(o => o.FirstPartyId);
        mb.Entity<AccountOffset>().HasIndex(o => o.SecondPartyId);
        mb.Entity<AccountOffsetLine>().HasOne(l => l.Party).WithMany().HasForeignKey(l => l.PartyId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<AccountOffsetLine>().HasIndex(l => l.AccountOffsetId);
        mb.Entity<AccountOffsetLine>().HasIndex(l => new { l.TargetType, l.TargetId });

        mb.Entity<CashierProfile>().HasIndex(c => c.Code).IsUnique();
        mb.Entity<CashierProfile>().HasIndex(c => c.TreasuryAccountId).IsUnique();
        mb.Entity<CashierProfile>().HasOne(c => c.Party).WithMany().HasForeignKey(c => c.PartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<CashierProfile>().HasOne(c => c.TreasuryAccount).WithMany().HasForeignKey(c => c.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<CashierCloseRecord>().HasIndex(r => r.CloseNumber).IsUnique();
        mb.Entity<CashierCloseRecord>().HasIndex(r => new { r.CashierProfileId, r.PeriodFrom, r.PeriodTo });
        mb.Entity<CashierCloseRecord>().HasOne(r => r.CashierProfile).WithMany().HasForeignKey(r => r.CashierProfileId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<CashierCloseRecord>().HasOne(r => r.TreasuryAccount).WithMany().HasForeignKey(r => r.TreasuryAccountId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<CashierCloseRecord>().HasOne(r => r.CentralCashAccount).WithMany().HasForeignKey(r => r.CentralCashAccountId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<AssetGroup>().HasIndex(g => g.Code).IsUnique();
        mb.Entity<AssetGroup>().HasOne(g => g.LedgerAccount).WithMany().HasForeignKey(g => g.LedgerAccountId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<AssetGroup>().HasOne(g => g.AccumulatedDepreciationAccount).WithMany().HasForeignKey(g => g.AccumulatedDepreciationAccountId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<FixedAsset>().HasIndex(a => a.AssetNumber).IsUnique();
        mb.Entity<FixedAsset>().HasIndex(a => a.Code).IsUnique();
        mb.Entity<FixedAsset>().HasOne(a => a.AssetGroup).WithMany().HasForeignKey(a => a.AssetGroupId).OnDelete(DeleteBehavior.Restrict);
        mb.Entity<FixedAsset>().HasOne(a => a.VendorParty).WithMany().HasForeignKey(a => a.VendorPartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<FixedAsset>().HasMany(a => a.PaymentLines).WithOne(l => l.FixedAsset).HasForeignKey(l => l.FixedAssetId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<FixedAsset>().HasMany(a => a.Disposals).WithOne(d => d.FixedAsset).HasForeignKey(d => d.FixedAssetId).OnDelete(DeleteBehavior.Restrict);

        mb.Entity<FixedAssetPaymentLine>().HasOne(l => l.TreasuryAccount).WithMany().HasForeignKey(l => l.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<FixedAssetPaymentLine>().HasOne(l => l.Check).WithMany().HasForeignKey(l => l.CheckId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<FixedAssetPaymentLine>().HasIndex(l => l.FixedAssetId);

        mb.Entity<FixedAssetDisposal>().HasIndex(d => d.DisposalNumber).IsUnique();
        mb.Entity<FixedAssetDisposal>().HasIndex(d => d.FixedAssetId);
        mb.Entity<FixedAssetDisposal>().HasOne(d => d.BuyerParty).WithMany().HasForeignKey(d => d.BuyerPartyId).OnDelete(DeleteBehavior.SetNull);
        mb.Entity<FixedAssetDisposal>().HasOne(d => d.TreasuryAccount).WithMany().HasForeignKey(d => d.TreasuryAccountId).OnDelete(DeleteBehavior.SetNull);
    }

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
    }

    public static bool VerifyPassword(string password, string stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        var parts = stored.Split(':');
        if (parts.Length != 2) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[0]);
            var expected = Convert.FromBase64String(parts[1]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
