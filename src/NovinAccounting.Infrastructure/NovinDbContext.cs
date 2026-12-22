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
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<TreasuryAccount> TreasuryAccounts => Set<TreasuryAccount>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Check> Checks => Set<Check>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Income> Incomes => Set<Income>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<IncomeCategory> IncomeCategories => Set<IncomeCategory>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();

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

        mb.Entity<Customer>().HasIndex(c => c.Code).IsUnique();
        mb.Entity<Supplier>().HasIndex(s => s.Code).IsUnique();
        mb.Entity<Product>().HasIndex(p => p.Code).IsUnique();
        mb.Entity<Product>().HasIndex(p => p.Barcode);

        mb.Entity<SalesInvoice>().HasIndex(s => s.InvoiceNumber).IsUnique();
        mb.Entity<SalesInvoice>().HasMany(s => s.Lines).WithOne(l => l.SalesInvoice).HasForeignKey(l => l.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Receipt>().HasOne(r => r.SalesInvoice).WithMany().HasForeignKey(r => r.SalesInvoiceId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<PurchaseInvoice>().HasIndex(p => p.InvoiceNumber).IsUnique();
        mb.Entity<PurchaseInvoice>().HasMany(p => p.Lines).WithOne(l => l.PurchaseInvoice).HasForeignKey(l => l.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
        mb.Entity<Payment>().HasOne(p => p.PurchaseInvoice).WithMany().HasForeignKey(p => p.PurchaseInvoiceId).OnDelete(DeleteBehavior.SetNull);

        mb.Entity<TreasuryAccount>().HasIndex(t => t.Name).IsUnique();
        mb.Entity<Receipt>().HasIndex(r => r.ReceiptNumber).IsUnique();
        mb.Entity<Payment>().HasIndex(p => p.PaymentNumber).IsUnique();

        mb.Entity<Check>().HasIndex(c => new { c.CheckNumber, c.BankName, c.Type }).IsUnique();

        mb.Entity<Expense>().HasIndex(e => e.ExpenseNumber).IsUnique();
        mb.Entity<Income>().HasIndex(i => i.IncomeNumber).IsUnique();

        mb.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();
        mb.Entity<AppSettings>().HasIndex(s => s.Key).IsUnique();
    }

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
    }

    public static bool VerifyPassword(string password, string stored)
    {
        var parts = stored.Split(':');
        if (parts.Length != 2) return false;
        var salt = Convert.FromBase64String(parts[0]);
        var expected = Convert.FromBase64String(parts[1]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
