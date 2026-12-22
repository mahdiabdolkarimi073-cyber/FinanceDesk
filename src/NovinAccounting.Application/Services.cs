using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public class DatabaseInitializationService
{
    private readonly string _dbPath;

    public DatabaseInitializationService() : this(NovinDbContext.GetDefaultDbPath()) { }

    public DatabaseInitializationService(string dbPath) => _dbPath = dbPath;

    public string DatabasePath => _dbPath;

    public void Initialize()
    {
        using var db = new NovinDbContext(_dbPath);
        db.Database.EnsureCreated();
        try { db.ApplyPragmas(); } catch { /* Non-fatal on restricted filesystems */ }
        if (!db.Companies.Any())
        {
            db.Companies.Add(new Company { Name = "شرکت من", IsConfigured = false });
            db.SaveChanges();
        }
    }

    public bool HasAdminUser()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Users.Any(u => u.IsAdmin && u.IsActive);
    }

    public void CreateDefaultAdmin(string username, string password)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Users.Any(u => u.IsAdmin && u.IsActive)) return;
        db.Users.Add(new AppUser
        {
            Username = username,
            PasswordHash = NovinDbContext.HashPassword(password),
            IsAdmin = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    public bool VerifyLogin(string username, string password)
    {
        using var db = new NovinDbContext(_dbPath);
        var user = db.Users.FirstOrDefault(u => u.Username == username && u.IsActive);
        if (user is null) return false;
        if (!NovinDbContext.VerifyPassword(password, user.PasswordHash)) return false;
        user.LastLoginAt = DateTime.UtcNow;
        db.SaveChanges();
        return true;
    }

    public void ChangePassword(string username, string currentPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4)
            throw new InvalidOperationException("رمز عبور جدید باید حداقل ۴ کاراکتر باشد.");
        using var db = new NovinDbContext(_dbPath);
        var user = db.Users.FirstOrDefault(u => u.Username == username && u.IsActive)
            ?? throw new InvalidOperationException("کاربر یافت نشد.");
        if (!NovinDbContext.VerifyPassword(currentPassword, user.PasswordHash))
            throw new InvalidOperationException("رمز عبور فعلی نادرست است.");
        user.PasswordHash = NovinDbContext.HashPassword(newPassword);
        db.SaveChanges();
    }
}

public class CompanyService
{
    private readonly string _dbPath;
    public CompanyService(string dbPath) => _dbPath = dbPath;

    public Company GetCompany()
    {
        using var db = new NovinDbContext(_dbPath);
        var company = db.Companies.OrderBy(c => c.Id).FirstOrDefault();
        if (company is null)
        {
            company = new Company { Name = "شرکت من", IsConfigured = false };
            db.Companies.Add(company);
            db.SaveChanges();
        }
        return company;
    }

    public void SaveCompany(string name, string? economicCode, string? nationalId, string? address, string? phone, decimal capital)
    {
        using var db = new NovinDbContext(_dbPath);
        var company = db.Companies.OrderBy(c => c.Id).FirstOrDefault();
        if (company is null)
        {
            company = new Company();
            db.Companies.Add(company);
        }
        company.Name = name;
        company.EconomicCode = economicCode;
        company.NationalId = nationalId;
        company.Address = address;
        company.Phone = phone;
        company.Capital = capital;
        company.IsConfigured = true;
        db.SaveChanges();
    }
}

public class FiscalYearService
{
    private readonly string _dbPath;
    public FiscalYearService(string dbPath) => _dbPath = dbPath;

    public List<FiscalYear> GetAll()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.FiscalYears.OrderByDescending(f => f.StartDate).ToList();
    }

    public FiscalYear? GetDefault()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.FiscalYears.FirstOrDefault(f => f.IsDefault);
    }

    public FiscalYear Create(string title, DateTime startDate, DateTime endDate, bool makeDefault, decimal openingCashBalance)
    {
        using var db = new NovinDbContext(_dbPath);
        db.Database.EnsureCreated();
        try { db.ApplyPragmas(); } catch { }
        if (!db.Companies.Any())
            db.Companies.Add(new Company { Name = "شرکت من", IsConfigured = false });
        db.SaveChanges();
        using var tx = db.Database.BeginTransaction();
        if (makeDefault)
        {
            foreach (var f in db.FiscalYears.Where(f => f.IsDefault).ToList())
                f.IsDefault = false;
            db.SaveChanges();
        }

        var fy = new FiscalYear { Title = title, StartDate = startDate, EndDate = endDate, IsDefault = makeDefault };
        db.FiscalYears.Add(fy);
        db.SaveChanges();

        db.AccountingPeriods.Add(new AccountingPeriod
        {
            FiscalYearId = fy.Id, Title = "دوره کامل", StartDate = startDate, EndDate = endDate,
        });
        db.SaveChanges();

        SeedChartOfAccounts(db, fy.Id);
        SeedDefaultTreasury(db, fy.Id, openingCashBalance);
        tx.Commit();
        return fy;
    }

    private static void SeedChartOfAccounts(NovinDbContext db, int fiscalYearId)
    {
        var groups = new (string Code, string Name, AccountType Type, bool IsGroup)[]
        {
            ("1000", "دارایی‌ها", AccountType.Asset, true),
            ("1100", "دارایی‌های جاری", AccountType.Asset, true),
            ("1110", "موجودی نقد و بانک", AccountType.Asset, true),
            ("1111", "صندوق", AccountType.Asset, false),
            ("1112", "بانک", AccountType.Asset, false),
            ("1200", "حساب‌های دریافتنی", AccountType.Asset, true),
            ("1210", "پیش‌ دریافت از مشتریان", AccountType.Asset, false),
            ("1300", "موجودی کالا", AccountType.Asset, true),
            ("1310", "موجودی کالا", AccountType.Asset, false),
            ("1400", "دارایی‌های ثابت", AccountType.Asset, true),
            ("2000", "بدهی‌ها", AccountType.Liability, true),
            ("2100", "بدهی‌های جاری", AccountType.Liability, true),
            ("2110", "حساب‌های پرداختنی", AccountType.Liability, true),
            ("2111", "پرداختنی به تامین‌کنندگان", AccountType.Liability, false),
            ("2112", "پیش‌ پرداخت به تامین‌کنندگان", AccountType.Liability, false),
            ("2113", "چک‌های پرداختنی", AccountType.Liability, false),
            ("2200", "تسهیلات مالی", AccountType.Liability, true),
            ("3000", "حقوق صاحبان سهام", AccountType.Equity, true),
            ("3100", "سرمایه", AccountType.Equity, false),
            ("3200", "سود و زیان انباشته", AccountType.Equity, false),
            ("4000", "درآمدها", AccountType.Revenue, true),
            ("4100", "درآمد فروش", AccountType.Revenue, false),
            ("4200", "سایر درآمدها", AccountType.Revenue, false),
            ("4300", "برگشت از فروش", AccountType.Revenue, false),
            ("5000", "هزینه‌ها", AccountType.Expense, true),
            ("5100", "بهای تمام‌شده کالای فروش رفته", AccountType.Expense, false),
            ("5200", "هزینه‌های عملیاتی", AccountType.Expense, false),
            ("5300", "هزینه‌های مالی", AccountType.Expense, false),
            ("5400", "مالیات بر ارزش افزوده", AccountType.Expense, false),
        };

        var parents = new Dictionary<string, int>();
        foreach (var (code, name, type, isGroup) in groups)
        {
            int? parentId = null;
            if (code.Length == 4)
            {
                if (!code.EndsWith("000") && code.EndsWith("00") && parents.TryGetValue(code[0] + "000", out var rootId))
                    parentId = rootId;
                else if (!code.EndsWith("00") && code.EndsWith("0") && parents.TryGetValue(code[..2] + "00", out var p2Id))
                    parentId = p2Id;
                else if (!code.EndsWith("0") && parents.TryGetValue(code[..3] + "0", out var p3Id))
                    parentId = p3Id;
                else if (!code.EndsWith("0") && parents.TryGetValue(code[..2] + "00", out var p2Fallback))
                    parentId = p2Fallback;
            }
            var entity = new Account
            {
                ParentId = parentId, Code = code, Name = name, Type = type, IsGroup = isGroup, FiscalYearId = fiscalYearId,
            };
            db.Accounts.Add(entity);
            db.SaveChanges();
            parents[code] = entity.Id;
        }
    }

    private static void SeedDefaultTreasury(NovinDbContext db, int fiscalYearId, decimal openingBalance)
    {
        var cashAccount = db.Accounts.First(a => a.Code == "1111" && a.FiscalYearId == fiscalYearId);
        var bankAccount = db.Accounts.First(a => a.Code == "1112" && a.FiscalYearId == fiscalYearId);
        var capitalAccount = db.Accounts.First(a => a.Code == "3100" && a.FiscalYearId == fiscalYearId);

        if (openingBalance > 0m)
        {
            cashAccount.OpeningDebit += openingBalance;
            capitalAccount.OpeningCredit += openingBalance;
        }

        var existingCash = db.TreasuryAccounts.FirstOrDefault(t => t.Name == "صندوق اصلی");
        if (existingCash is null)
        {
            db.TreasuryAccounts.Add(new TreasuryAccount
            {
                Name = "صندوق اصلی", Type = TreasuryAccountType.Cash, LedgerAccountId = cashAccount.Id,
                OpeningBalance = openingBalance, IsActive = true,
            });
        }
        else if (openingBalance > 0m && existingCash.OpeningBalance == 0m)
        {
            existingCash.OpeningBalance = openingBalance;
        }

        if (!db.TreasuryAccounts.Any(t => t.Name == "حساب بانکی اصلی"))
        {
            db.TreasuryAccounts.Add(new TreasuryAccount
            {
                Name = "حساب بانکی اصلی", Type = TreasuryAccountType.Bank, LedgerAccountId = bankAccount.Id,
                OpeningBalance = 0m, IsActive = true,
            });
        }
        db.SaveChanges();
    }
}

public class AccountService
{
    private readonly string _dbPath;
    public AccountService(string dbPath) => _dbPath = dbPath;

    public List<Account> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Accounts.Where(a => a.FiscalYearId == fiscalYearId).OrderBy(a => a.Code).ToList();
    }

    public Account Add(Account account)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Accounts.Any(a => a.FiscalYearId == account.FiscalYearId && a.Code == account.Code))
            throw new InvalidOperationException("کد حساب تکراری است.");
        db.Accounts.Add(account);
        db.SaveChanges();
        return account;
    }
}

public class AccountingDocumentService
{
    private readonly string _dbPath;
    public AccountingDocumentService(string dbPath) => _dbPath = dbPath;

    public List<AccountingDocument> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Documents
            .Include(d => d.Lines).ThenInclude(l => l.Account)
            .Where(d => d.FiscalYearId == fiscalYearId)
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.DocumentNumber)
            .ToList();
    }

    public AccountingDocument? GetById(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .FirstOrDefault(d => d.Id == id);
    }

    public int NextDocumentNumber(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Documents.Where(d => d.FiscalYearId == fiscalYearId)
            .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
    }

    public AccountingDocument CreateManual(
        int fiscalYearId, DateTime date, string description, IReadOnlyList<AccountingEngine.JournalLine> lines)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var number = db.Documents.Where(d => d.FiscalYearId == fiscalYearId)
            .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(number, date, description, fiscalYearId, lines);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return doc;
    }

    public AccountingDocument Reverse(int documentId, DateTime date)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var original = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == documentId)
            ?? throw new InvalidOperationException("سند یافت نشد.");
        if (original.ReversalOfDocumentId is not null)
            throw new InvalidOperationException("امکان برگشت دادن سند برگشتی وجود ندارد.");
        if (db.Documents.Any(d => d.ReversalOfDocumentId == original.Id))
            throw new InvalidOperationException("این سند قبلاً برگشت داده شده است.");
        var number = db.Documents.Where(d => d.FiscalYearId == original.FiscalYearId)
            .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var reversal = new AccountingEngine().CreateReversal(original, number, date);
        db.Documents.Add(reversal);
        db.SaveChanges();
        tx.Commit();
        return reversal;
    }

    public TrialBalanceRow[] GetTrialBalance(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted)
            .ToList();
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup).ToList();

        var rows = new List<TrialBalanceRow>();
        foreach (var account in accounts)
        {
            var debits = lines.Where(l => l.AccountId == account.Id).Sum(l => l.Debit) + account.OpeningDebit;
            var credits = lines.Where(l => l.AccountId == account.Id).Sum(l => l.Credit) + account.OpeningCredit;
            if (debits == 0m && credits == 0m) continue;
            rows.Add(new TrialBalanceRow
            {
                AccountCode = account.Code,
                AccountName = account.Name,
                TotalDebit = debits,
                TotalCredit = credits,
                BalanceDebit = debits > credits ? debits - credits : 0m,
                BalanceCredit = credits > debits ? credits - debits : 0m,
            });
        }
        return rows.ToArray();
    }

    public sealed class TrialBalanceRow
    {
        public string AccountCode { get; set; } = "";
        public string AccountName { get; set; } = "";
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal BalanceDebit { get; set; }
        public decimal BalanceCredit { get; set; }
    }
}

public class DashboardService
{
    private readonly string _dbPath;
    public DashboardService(string dbPath) => _dbPath = dbPath;

    public DashboardData Get(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted).ToList();

        decimal TotalFor(string codePrefix, bool debitNature)
        {
            decimal result = 0m;
            foreach (var g in lines.GroupBy(l => l.Account!.Code))
            {
                if (!g.Key.StartsWith(codePrefix)) continue;
                var d = g.Sum(x => x.Debit);
                var c = g.Sum(x => x.Credit);
                result += debitNature ? d - c : c - d;
            }
            return result;
        }

        var cash = db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Cash).ToList()
            .Sum(t => t.OpeningBalance + lines.Where(l => l.AccountId == t.LedgerAccountId).Sum(l => l.Debit - l.Credit));
        var bank = db.TreasuryAccounts.Where(t => t.Type == TreasuryAccountType.Bank).ToList()
            .Sum(t => t.OpeningBalance + lines.Where(l => l.AccountId == t.LedgerAccountId).Sum(l => l.Debit - l.Credit));

        var receivable = lines.Where(l => l.Account!.Code == "1210").Sum(l => l.Debit - l.Credit);
        var payable = lines.Where(l => l.Account!.Code == "2111").Sum(l => l.Credit - l.Debit);
        var sales = lines.Where(l => l.Account!.Code == "4100").Sum(l => l.Credit - l.Debit);
        var purchases = lines.Where(l => l.Account!.Code == "5100").Sum(l => l.Debit - l.Credit);
        var expenses = lines.Where(l => l.Account!.Type == AccountType.Expense && l.Account!.Code != "5100").Sum(l => l.Debit - l.Credit);
        var revenue = sales + lines.Where(l => l.Account!.Type == AccountType.Revenue && l.Account!.Code != "4100").Sum(l => l.Credit - l.Debit);

        var products = db.Products.ToList();
        var movements = db.InventoryMovements.ToList();
        var stockByProduct = movements
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));
        var inventoryValue = products.Sum(p => (stockByProduct.TryGetValue(p.Id, out var qty) ? qty : 0m) * p.AverageCost);

        var recentDocs = db.Documents
            .Include(d => d.Lines)
            .Where(d => d.FiscalYearId == fiscalYearId)
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.DocumentNumber)
            .Take(10)
            .ToList()
            .Select(d => new RecentDocument(d.DocumentNumber, d.Date, d.Description, d.TotalDebit))
            .ToList();

        return new DashboardData
        {
            CashBalance = cash,
            BankBalance = bank,
            AccountsReceivable = receivable,
            AccountsPayable = payable,
            TotalSales = sales,
            TotalPurchases = purchases,
            OperatingExpenses = expenses,
            NetProfit = revenue - purchases - expenses,
            InventoryValue = inventoryValue,
            OutstandingChecks = db.Checks.Count(c => c.FiscalYearId == fiscalYearId && (c.Status == CheckStatus.InHand || c.Status == CheckStatus.Deposited)),
            RecentDocuments = recentDocs,
        };
    }

    public sealed record RecentDocument(int Number, DateTime Date, string Description, decimal Amount);

    public sealed class DashboardData
    {
        public decimal CashBalance { get; set; }
        public decimal BankBalance { get; set; }
        public decimal AccountsReceivable { get; set; }
        public decimal AccountsPayable { get; set; }
        public decimal TotalSales { get; set; }
        public decimal TotalPurchases { get; set; }
        public decimal OperatingExpenses { get; set; }
        public decimal NetProfit { get; set; }
        public decimal InventoryValue { get; set; }
        public int OutstandingChecks { get; set; }
        public List<RecentDocument> RecentDocuments { get; set; } = new();
    }
}

public class CustomerSupplierService
{
    private readonly string _dbPath;
    public CustomerSupplierService(string dbPath) => _dbPath = dbPath;

    public List<Customer> GetCustomers()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Customers.Include(c => c.ReceivableAccount).OrderBy(c => c.Name).ToList();
    }

    public List<Supplier> GetSuppliers()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Suppliers.Include(s => s.PayableAccount).OrderBy(s => s.Name).ToList();
    }

    public Customer AddCustomer(int fiscalYearId, string code, string name, string? phone, string? address, decimal creditLimit)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Customers.Any(c => c.Code == code))
            throw new InvalidOperationException("کد مشتری تکراری است.");
        var arAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");
        var customer = new Customer
        {
            Code = code, Name = name, Phone = phone, Address = address, CreditLimit = creditLimit,
            ReceivableAccountId = arAccount.Id,
        };
        db.Customers.Add(customer);
        db.SaveChanges();
        return customer;
    }

    public Supplier AddSupplier(int fiscalYearId, string code, string name, string? phone, string? address)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Suppliers.Any(s => s.Code == code))
            throw new InvalidOperationException("کد تامین‌کننده تکراری است.");
        var apAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");
        var supplier = new Supplier
        {
            Code = code, Name = name, Phone = phone, Address = address,
            PayableAccountId = apAccount.Id,
        };
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        return supplier;
    }

    public decimal GetCustomerBalance(int customerId)
    {
        using var db = new NovinDbContext(_dbPath);
        var customer = db.Customers.Include(c => c.ReceivableAccount).First(c => c.Id == customerId);
        var lines = db.DocumentLines.Include(l => l.Document)
            .Where(l => l.AccountId == customer.ReceivableAccountId && l.Document.Status == DocumentStatus.Posted && l.Description.Contains(customer.Name))
            .ToList();
        return lines.Sum(l => l.Debit - l.Credit);
    }

    public decimal GetSupplierBalance(int supplierId)
    {
        using var db = new NovinDbContext(_dbPath);
        var supplier = db.Suppliers.Include(s => s.PayableAccount).First(s => s.Id == supplierId);
        var lines = db.DocumentLines.Include(l => l.Document)
            .Where(l => l.AccountId == supplier.PayableAccountId && l.Document.Status == DocumentStatus.Posted && l.Description.Contains(supplier.Name))
            .ToList();
        return lines.Sum(l => l.Credit - l.Debit);
    }
}
