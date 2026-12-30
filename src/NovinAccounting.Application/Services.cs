using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public class DatabaseInitializationService
{
    public const string BaselineMigrationId = "20261227060815_InitialBaseline";
    private const string EfProductVersion = "8.0.11";

    private readonly string _dbPath;

    public DatabaseInitializationService() : this(NovinDbContext.GetDefaultDbPath()) { }

    public DatabaseInitializationService(string dbPath) => _dbPath = dbPath;

    public string DatabasePath => _dbPath;
    public string? LastBackupPath { get; private set; }

    public void Initialize()
    {
        var dir = Path.GetDirectoryName(_dbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var fileExisted = File.Exists(_dbPath) && new FileInfo(_dbPath).Length > 0;
        var hasLegacyTables = false;
        var hasMigrationHistory = false;

        if (fileExisted)
        {
            (hasLegacyTables, hasMigrationHistory) = InspectDatabaseState(_dbPath);
        }

        if (hasLegacyTables && !hasMigrationHistory)
        {
            LastBackupPath = CreateBackup();
            StampBaselineMigration(_dbPath);
        }

        using var db = new NovinDbContext(_dbPath);
        if (hasMigrationHistory && db.Database.GetPendingMigrations().Any())
        {
            LastBackupPath = CreateBackup();
        }

        db.Database.Migrate();
        try { db.ApplyPragmas(); } catch { /* Non-fatal on restricted filesystems */ }

        BackfillDocumentLineParties(db);

        foreach (var fyId in db.FiscalYears.Select(f => f.Id).ToList())
        {
            FiscalYearService.EnsureStandardAccounts(db, fyId);
            AssetGroupService.EnsureDefaultGroups(db, fyId);
        }

        PriceListService.EnsureDefaultSaleTypes(db);
        PartyService.EnsureExistingPartiesSynced(db);
        ReturnHelper.EnsureDefaultWarehouses(db);
        BankHelper.EnsureDefaultBanks(db);
        CashierService.EnsureCentralCashBoxDefault(db);

        if (!db.Companies.Any())
        {
            db.Companies.Add(new Company { Name = "شرکت من", IsConfigured = false });
            db.SaveChanges();
        }
    }

    public string CreateBackup(string? destinationPath = null)
    {
        var backupPath = destinationPath
            ?? $"{_dbPath}.backup-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.bak";

        var dir = Path.GetDirectoryName(backupPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var source = new SqliteConnection($"Data Source={_dbPath}");
        source.Open();
        using var destination = new SqliteConnection($"Data Source={backupPath}");
        destination.Open();
        source.BackupDatabase(destination);
        return backupPath;
    }

    public (string BackupPath, bool IntegrityOk, string IntegrityMessage) CreateVerifiedBackup(string? destinationPath = null)
    {
        var path = CreateBackup(destinationPath);
        var (ok, msg) = VerifyBackupIntegrity(path);
        if (!ok)
            throw new InvalidOperationException($"پشتیبان‌گیری انجام شد اما بررسی سلامت فایل با خطا مواجه شد: {msg}");
        LastBackupPath = path;
        return (path, ok, msg);
    }

    public static (bool IsValid, string Message) VerifyBackupIntegrity(string backupPath)
    {
        if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
            return (false, "فایل پشتیبان یافت نشد.");

        if (new FileInfo(backupPath).Length == 0)
            return (false, "فایل پشتیبان خالی است.");

        using var conn = new SqliteConnection($"Data Source={backupPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check;";
        var result = cmd.ExecuteScalar()?.ToString()?.Trim() ?? "";
        var ok = string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase);
        return (ok, ok ? "ok" : result);
    }

    public static void RestoreBackup(string backupPath, string targetDbPath)
    {
        var (ok, msg) = VerifyBackupIntegrity(backupPath);
        if (!ok)
            throw new InvalidOperationException($"بازیابی انجام نشد؛ فایل پشتیبان نامعتبر است: {msg}");

        var dir = Path.GetDirectoryName(targetDbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        SqliteConnection.ClearAllPools();
        using var source = new SqliteConnection($"Data Source={backupPath};Mode=ReadOnly");
        source.Open();
        using var destination = new SqliteConnection($"Data Source={targetDbPath}");
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static (bool HasLegacyTables, bool HasMigrationHistory) InspectDatabaseState(string dbPath)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table';";
        using var reader = cmd.ExecuteReader();
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            tables.Add(reader.GetString(0));
        return (tables.Contains("Companies"), tables.Contains("__EFMigrationsHistory"));
    }

    private static void StampBaselineMigration(string dbPath)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                "ProductVersion" TEXT NOT NULL
            );
            INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ($id, $ver);
            """;
        cmd.Parameters.AddWithValue("$id", BaselineMigrationId);
        cmd.Parameters.AddWithValue("$ver", EfProductVersion);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Idempotently populates CustomerId/SupplierId on legacy document lines using exact FK references
    /// from the source entities (never by fragile substring matching on Description).
    /// </summary>
    public static void BackfillDocumentLineParties(NovinDbContext db)
    {
        var docs = db.Documents
            .Include(d => d.Lines)
            .Where(d => d.Lines.Any(l => l.CustomerId == null && l.SupplierId == null))
            .ToList();
        if (docs.Count == 0) return;

        var salesCustomers = db.SalesInvoices.ToDictionary(s => s.Id, s => s.CustomerId);
        var purchaseSuppliers = db.PurchaseInvoices.ToDictionary(p => p.Id, p => p.SupplierId);
        var salesReturnCustomers = db.SalesReturns.ToDictionary(r => r.Id, r => r.CustomerId);
        var purchaseReturnSuppliers = db.PurchaseReturns.ToDictionary(r => r.Id, r => r.SupplierId);
        var receiptCustomers = db.Receipts.Where(r => r.CustomerId != null).ToDictionary(r => r.Id, r => r.CustomerId!.Value);
        var paymentSuppliers = db.Payments.Where(p => p.SupplierId != null).ToDictionary(p => p.Id, p => p.SupplierId!.Value);
        var checkParties = db.Checks.ToDictionary(c => c.Id, c => (c.CustomerId, c.SupplierId));
        var customerArAccounts = db.Customers.Select(c => c.ReceivableAccountId).ToHashSet();
        var supplierApAccounts = db.Suppliers.Select(s => s.PayableAccountId).ToHashSet();

        var changed = false;

        // Pass 1: non-reversal documents with explicit ReferenceType/ReferenceId.
        foreach (var doc in docs.Where(d => d.ReversalOfDocumentId == null && d.ReferenceId != null))
        {
            var refId = doc.ReferenceId!.Value;
            int? customerId = null;
            int? supplierId = null;

            switch (doc.ReferenceType)
            {
                case "SalesInvoice":
                    if (salesCustomers.TryGetValue(refId, out var sc)) customerId = sc;
                    break;
                case "SalesReturn":
                    if (salesReturnCustomers.TryGetValue(refId, out var src)) customerId = src;
                    break;
                case "Receipt":
                    if (receiptCustomers.TryGetValue(refId, out var rc)) customerId = rc;
                    break;
                case "PurchaseInvoice":
                    if (purchaseSuppliers.TryGetValue(refId, out var ps)) supplierId = ps;
                    break;
                case "PurchaseReturn":
                    if (purchaseReturnSuppliers.TryGetValue(refId, out var prs)) supplierId = prs;
                    break;
                case "Payment":
                    if (paymentSuppliers.TryGetValue(refId, out var psp)) supplierId = psp;
                    break;
                case "Check":
                    if (checkParties.TryGetValue(refId, out var cp))
                    {
                        customerId = cp.CustomerId;
                        supplierId = cp.SupplierId;
                    }
                    break;
            }

            if (customerId is null && supplierId is null) continue;

            foreach (var line in doc.Lines)
            {
                if (line.CustomerId is not null || line.SupplierId is not null) continue;
                if (customerId is not null && customerArAccounts.Contains(line.AccountId))
                {
                    line.CustomerId = customerId;
                    changed = true;
                }
                else if (supplierId is not null && supplierApAccounts.Contains(line.AccountId))
                {
                    line.SupplierId = supplierId;
                    changed = true;
                }
            }
        }

        if (changed)
            db.SaveChanges();

        // Pass 2: reversal documents inherit CustomerId/SupplierId from their original document lines.
        var reversalDocs = db.Documents
            .Include(d => d.Lines)
            .Where(d => d.ReversalOfDocumentId != null && d.Lines.Any(l => l.CustomerId == null && l.SupplierId == null))
            .ToList();
        if (reversalDocs.Count == 0) return;

        var origIds = reversalDocs.Select(d => d.ReversalOfDocumentId!.Value).Distinct().ToList();
        var originals = db.Documents
            .Include(d => d.Lines)
            .Where(d => origIds.Contains(d.Id))
            .ToDictionary(d => d.Id);

        var revChanged = false;
        foreach (var rev in reversalDocs)
        {
            if (!originals.TryGetValue(rev.ReversalOfDocumentId!.Value, out var orig)) continue;
            var origLines = orig.Lines.ToList();
            foreach (var line in rev.Lines)
            {
                if (line.CustomerId is not null || line.SupplierId is not null) continue;
                var match = origLines.FirstOrDefault(o =>
                    o.AccountId == line.AccountId &&
                    o.Debit == line.Credit &&
                    o.Credit == line.Debit &&
                    (o.CustomerId != null || o.SupplierId != null));
                if (match is not null)
                {
                    line.CustomerId = match.CustomerId;
                    line.SupplierId = match.SupplierId;
                    origLines.Remove(match);
                    revChanged = true;
                }
            }
        }

        if (revChanged)
            db.SaveChanges();
    }

    public bool HasAdminUser()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Users.Any(u => u.IsAdmin && u.IsActive);
    }

    public bool IsAdminUser(string? username)
    {
        using var db = new NovinDbContext(_dbPath);
        return CashierService.IsAdminUser(db, username);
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
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    public bool RequiresPasswordChange(string username)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Users.Any(u => u.Username == username && u.IsActive && u.MustChangePassword);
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
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            throw new InvalidOperationException("رمز عبور جدید باید حداقل ۶ کاراکتر باشد.");
        if (currentPassword == newPassword)
            throw new InvalidOperationException("رمز عبور جدید نباید با رمز فعلی یکسان باشد.");
        using var db = new NovinDbContext(_dbPath);
        var user = db.Users.FirstOrDefault(u => u.Username == username && u.IsActive)
            ?? throw new InvalidOperationException("کاربر یافت نشد.");
        if (!NovinDbContext.VerifyPassword(currentPassword, user.PasswordHash))
            throw new InvalidOperationException("رمز عبور فعلی نادرست است.");
        user.PasswordHash = NovinDbContext.HashPassword(newPassword);
        user.MustChangePassword = false;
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
        if (openingCashBalance < 0m)
            throw new InvalidOperationException("موجودی اول دوره صندوق نمی‌تواند منفی باشد.");

        new DatabaseInitializationService(_dbPath).Initialize();

        using var db = new NovinDbContext(_dbPath);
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
        SeedDefaultTreasury(db, fy, openingCashBalance);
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
            ("1210", "حساب‌های دریافتنی مشتریان", AccountType.Asset, false),
            ("1211", "اسناد دریافتنی", AccountType.Asset, false),
            ("1212", "چک‌های در جریان وصول", AccountType.Asset, false),
            ("1300", "موجودی کالا", AccountType.Asset, true),
            ("1310", "موجودی کالا", AccountType.Asset, false),
            ("1400", "دارایی‌های ثابت", AccountType.Asset, true),
            ("2000", "بدهی‌ها", AccountType.Liability, true),
            ("2100", "بدهی‌های جاری", AccountType.Liability, true),
            ("2110", "حساب‌های پرداختنی", AccountType.Liability, true),
            ("2111", "پرداختنی به تامین‌کنندگان", AccountType.Liability, false),
            ("2112", "پیش‌ پرداخت به تامین‌کنندگان", AccountType.Liability, false),
            ("2113", "چک‌های پرداختنی", AccountType.Liability, false),
            ("2114", "مالیات بر ارزش افزوده پرداختنی", AccountType.Liability, false),
            ("2200", "تسهیلات مالی", AccountType.Liability, true),
            ("3000", "حقوق صاحبان سهام", AccountType.Equity, true),
            ("3100", "سرمایه", AccountType.Equity, false),
            ("3200", "سود و زیان انباشته", AccountType.Equity, false),
            ("4000", "درآمدها", AccountType.Revenue, true),
            ("4100", "درآمد فروش", AccountType.Revenue, false),
            ("4200", "سایر درآمدها", AccountType.Revenue, false),
            ("4300", "برگشت از فروش", AccountType.Revenue, false),
            ("4400", "درآمد هزینه حمل", AccountType.Revenue, false),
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

    /// <summary>
    /// Idempotently renames legacy misnamed account 1210 and ensures standard accounts required
    /// for cheques, VAT payable, and freight income exist for the fiscal year.
    /// Does not modify any existing posted documents.
    /// </summary>
    public static void EnsureStandardAccounts(NovinDbContext db, int fiscalYearId)
    {
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId).ToList();
        var byCode = accounts.ToDictionary(a => a.Code);
        var changed = false;

        if (byCode.TryGetValue("1210", out var ar) && ar.Name == "پیش‌ دریافت از مشتریان")
        {
            ar.Name = "حساب‌های دریافتنی مشتریان";
            changed = true;
        }

        var required = new (string Code, string Name, AccountType Type, string ParentCode)[]
        {
            ("1211", "اسناد دریافتنی", AccountType.Asset, "1200"),
            ("1212", "چک‌های در جریان وصول", AccountType.Asset, "1200"),
            ("1213", "چک‌های برگشتی و واخواست‌شده", AccountType.Asset, "1200"),
            ("1410", "اثاثه و تجهیزات", AccountType.Asset, "1400"),
            ("1420", "ماشین‌آلات و وسایل نقلیه", AccountType.Asset, "1400"),
            ("1430", "ساختمان و تأسیسات", AccountType.Asset, "1400"),
            ("1490", "استهلاک انباشته دارایی‌های ثابت", AccountType.Asset, "1400"),
            ("2113", "چک‌های پرداختنی", AccountType.Liability, "2110"),
            ("2114", "مالیات بر ارزش افزوده پرداختنی", AccountType.Liability, "2100"),
            ("4210", "تخفیفات نقدی دریافتی", AccountType.Revenue, "4000"),
            ("4220", "اضافه صندوق", AccountType.Revenue, "4000"),
            ("4230", "سود حاصل از فروش دارایی ثابت", AccountType.Revenue, "4000"),
            ("4400", "درآمد هزینه حمل", AccountType.Revenue, "4000"),
            ("5210", "هزینه کارمزد بانکی", AccountType.Expense, "5200"),
            ("5220", "کسری صندوق", AccountType.Expense, "5200"),
            ("5230", "زیان حاصل از فروش یا اسقاط دارایی", AccountType.Expense, "5200"),
        };

        foreach (var (code, name, type, parentCode) in required)
        {
            if (byCode.ContainsKey(code)) continue;
            int? parentId = byCode.TryGetValue(parentCode, out var parent)
                ? parent.Id
                : (parentCode == "2110" && byCode.TryGetValue("2100", out var fallbackParent) ? fallbackParent.Id : null);
            var entity = new Account
            {
                ParentId = parentId,
                Code = code,
                Name = name,
                Type = type,
                IsGroup = false,
                FiscalYearId = fiscalYearId,
            };
            db.Accounts.Add(entity);
            byCode[code] = entity;
            changed = true;
        }

        if (changed)
            db.SaveChanges();
    }

    private static void SeedDefaultTreasury(NovinDbContext db, FiscalYear fy, decimal openingBalance)
    {
        var fiscalYearId = fy.Id;
        var cashAccount = db.Accounts.First(a => a.Code == "1111" && a.FiscalYearId == fiscalYearId);
        var bankAccount = db.Accounts.First(a => a.Code == "1112" && a.FiscalYearId == fiscalYearId);
        var capitalAccount = db.Accounts.First(a => a.Code == "3100" && a.FiscalYearId == fiscalYearId);

        // Single source of truth for opening balances: post a balanced OpeningBalance journal entry
        // against equity (3100 - سرمایه) instead of duplicating amounts on Account/TreasuryAccount columns.
        if (openingBalance > 0m)
        {
            var engine = new AccountingEngine();
            var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId)
                .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
            var openingDoc = engine.CreateDocument(
                docNumber,
                fy.StartDate,
                "سند افتتاحیه - موجودی اول دوره صندوق",
                fiscalYearId,
                new[]
                {
                    new AccountingEngine.JournalLine(cashAccount.Id, openingBalance, 0m, "موجودی اول دوره صندوق"),
                    new AccountingEngine.JournalLine(capitalAccount.Id, 0m, openingBalance, "سرمایه اول دوره"),
                },
                isAutomatic: true,
                referenceType: "OpeningBalance",
                referenceId: fy.Id);
            db.Documents.Add(openingDoc);
        }

        if (!db.TreasuryAccounts.Any(t => t.Name == "صندوق اصلی"))
        {
            db.TreasuryAccounts.Add(new TreasuryAccount
            {
                Name = "صندوق اصلی", Type = TreasuryAccountType.Cash, LedgerAccountId = cashAccount.Id,
                OpeningBalance = 0m, IsActive = true,
            });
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
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
        PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, lines);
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
        PostingGuards.EnsureFiscalYearOpen(db, original.FiscalYearId);
        if (original.ReversalOfDocumentId is not null)
            throw new InvalidOperationException("امکان برگشت دادن سند برگشتی وجود ندارد.");
        if (db.Documents.Any(d => d.ReversalOfDocumentId == original.Id))
            throw new InvalidOperationException("این سند قبلاً برگشت داده شده است.");
        var number = db.Documents.Where(d => d.FiscalYearId == original.FiscalYearId)
            .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var reversal = new AccountingEngine().CreateReversal(original, number, date);
        original.Status = DocumentStatus.Reversed;
        db.Documents.Add(reversal);
        db.SaveChanges();
        tx.Commit();
        return reversal;
    }

    public TrialBalanceRow[] GetTrialBalance(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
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
            .Where(l => l.Document!.FiscalYearId == fiscalYearId &&
                        (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .ToList();
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup).ToList();

        var cashAccountIds = db.TreasuryAccounts
            .Where(t => t.Type == TreasuryAccountType.Cash)
            .Select(t => t.LedgerAccountId)
            .Distinct()
            .ToHashSet();
        var bankAccountIds = db.TreasuryAccounts
            .Where(t => t.Type == TreasuryAccountType.Bank)
            .Select(t => t.LedgerAccountId)
            .Distinct()
            .ToHashSet();

        // Single source of truth: ledger opening columns + posted/reversed document lines.
        decimal LedgerDebitMinusCredit(Account a) =>
            (a.OpeningDebit - a.OpeningCredit) + lines.Where(l => l.AccountId == a.Id).Sum(l => l.Debit - l.Credit);

        var cash = accounts.Where(a => cashAccountIds.Contains(a.Id)).Sum(LedgerDebitMinusCredit);
        var bank = accounts.Where(a => bankAccountIds.Contains(a.Id)).Sum(LedgerDebitMinusCredit);

        var receivable = accounts.Where(a => a.Code == "1210").Sum(LedgerDebitMinusCredit);
        var payable = accounts.Where(a => a.Code == "2111").Sum(a => -LedgerDebitMinusCredit(a));
        var sales = accounts.Where(a => a.Code == "4100").Sum(a => -LedgerDebitMinusCredit(a));
        var purchases = accounts.Where(a => a.Code == "5100").Sum(LedgerDebitMinusCredit);
        var expenses = accounts.Where(a => a.Type == AccountType.Expense && a.Code != "5100").Sum(LedgerDebitMinusCredit);
        var revenue = accounts.Where(a => a.Type == AccountType.Revenue).Sum(a => -LedgerDebitMinusCredit(a));

        var fyEnd = db.FiscalYears.Where(f => f.Id == fiscalYearId).Select(f => (DateTime?)f.EndDate).FirstOrDefault();
        var products = db.Products.ToList();
        var movements = fyEnd.HasValue
            ? db.InventoryMovements.Where(m => m.Date <= fyEnd.Value).ToList()
            : db.InventoryMovements.ToList();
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
            ReceivableAccountId = arAccount.Id, IsActive = true,
        };
        db.Customers.Add(customer);
        db.SaveChanges();
        PartyService.EnsureExistingPartiesSynced(db);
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
            PayableAccountId = apAccount.Id, IsActive = true,
        };
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        PartyService.EnsureExistingPartiesSynced(db);
        return supplier;
    }

    public decimal GetCustomerBalance(int customerId)
    {
        using var db = new NovinDbContext(_dbPath);
        var customer = db.Customers.First(c => c.Id == customerId);
        return db.DocumentLines
            .Where(l => l.CustomerId == customerId
                        && l.AccountId == customer.ReceivableAccountId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Debit, l.Credit })
            .ToList()
            .Sum(l => l.Debit - l.Credit);
    }

    public Dictionary<int, decimal> GetCustomerBalances() => GetCustomerBalances(null);

    public Dictionary<int, decimal> GetCustomerBalances(int? fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var customers = db.Customers.Select(c => new { c.Id, c.ReceivableAccountId }).ToList();
        var accountByCustomer = customers.ToDictionary(c => c.Id, c => c.ReceivableAccountId);
        var arAccountIds = fiscalYearId.HasValue
            ? db.Accounts.Where(a => a.FiscalYearId == fiscalYearId.Value && a.Code == "1210").Select(a => a.Id).ToHashSet()
            : new HashSet<int>();

        var query = db.DocumentLines
            .Where(l => l.CustomerId != null
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed));
        if (fiscalYearId.HasValue)
            query = query.Where(l => l.Document.FiscalYearId == fiscalYearId.Value);

        var lines = query
            .Select(l => new { CustomerId = l.CustomerId!.Value, l.AccountId, l.Debit, l.Credit })
            .ToList();

        var result = customers.ToDictionary(c => c.Id, _ => 0m);
        foreach (var l in lines)
        {
            var matchesAccount = fiscalYearId.HasValue
                ? arAccountIds.Contains(l.AccountId) || (accountByCustomer.TryGetValue(l.CustomerId, out var cAr) && l.AccountId == cAr)
                : accountByCustomer.TryGetValue(l.CustomerId, out var arId) && l.AccountId == arId;
            if (matchesAccount)
                result[l.CustomerId] += l.Debit - l.Credit;
        }
        return result;
    }

    public decimal GetSupplierBalance(int supplierId)
    {
        using var db = new NovinDbContext(_dbPath);
        var supplier = db.Suppliers.First(s => s.Id == supplierId);
        return db.DocumentLines
            .Where(l => l.SupplierId == supplierId
                        && l.AccountId == supplier.PayableAccountId
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Debit, l.Credit })
            .ToList()
            .Sum(l => l.Credit - l.Debit);
    }

    public Dictionary<int, decimal> GetSupplierBalances() => GetSupplierBalances(null);

    public Dictionary<int, decimal> GetSupplierBalances(int? fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var suppliers = db.Suppliers.Select(s => new { s.Id, s.PayableAccountId }).ToList();
        var accountBySupplier = suppliers.ToDictionary(s => s.Id, s => s.PayableAccountId);
        var apAccountIds = fiscalYearId.HasValue
            ? db.Accounts.Where(a => a.FiscalYearId == fiscalYearId.Value && a.Code == "2111").Select(a => a.Id).ToHashSet()
            : new HashSet<int>();

        var query = db.DocumentLines
            .Where(l => l.SupplierId != null
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed));
        if (fiscalYearId.HasValue)
            query = query.Where(l => l.Document.FiscalYearId == fiscalYearId.Value);

        var lines = query
            .Select(l => new { SupplierId = l.SupplierId!.Value, l.AccountId, l.Debit, l.Credit })
            .ToList();

        var result = suppliers.ToDictionary(s => s.Id, _ => 0m);
        foreach (var l in lines)
        {
            var matchesAccount = fiscalYearId.HasValue
                ? apAccountIds.Contains(l.AccountId) || (accountBySupplier.TryGetValue(l.SupplierId, out var sAp) && l.AccountId == sAp)
                : accountBySupplier.TryGetValue(l.SupplierId, out var apId) && l.AccountId == apId;
            if (matchesAccount)
                result[l.SupplierId] += l.Credit - l.Debit;
        }
        return result;
    }
}

internal static class PostingGuards
{
    public static FiscalYear EnsureFiscalYearOpen(NovinDbContext db, int fiscalYearId)
    {
        var fy = db.FiscalYears.FirstOrDefault(f => f.Id == fiscalYearId)
            ?? throw new InvalidOperationException("سال مالی یافت نشد.");
        if (fy.IsClosed)
            throw new InvalidOperationException($"سال مالی «{fy.Title}» بسته شده است و امکان ثبت یا ویرایش سند در آن وجود ندارد.");
        return fy;
    }

    public static void EnsureDocumentDateInFiscalYear(FiscalYear fy, DateTime docDate)
    {
        if (docDate.Date < fy.StartDate.Date || docDate.Date > fy.EndDate.Date)
        {
            var (sy, sm, sd) = PersianCalendarHelper.ToJalali(fy.StartDate);
            var (ey, em, ed) = PersianCalendarHelper.ToJalali(fy.EndDate);
            throw new InvalidOperationException(
                $"تاریخ سند باید در بازه سال مالی «{fy.Title}» ({sy:0000}/{sm:00}/{sd:00} تا {ey:0000}/{em:00}/{ed:00}) باشد.");
        }
    }

    public static void EnsurePostingAccountsValid(
        NovinDbContext db, int fiscalYearId, IReadOnlyList<AccountingEngine.JournalLine> lines)
    {
        var ids = lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = db.Accounts.Where(a => ids.Contains(a.Id)).ToDictionary(a => a.Id);

        foreach (var id in ids)
        {
            if (!accounts.TryGetValue(id, out var account))
                throw new InvalidOperationException("یکی از حساب‌های انتخاب‌شده یافت نشد.");
            if (account.FiscalYearId != fiscalYearId)
                throw new InvalidOperationException($"حساب «{account.Code} - {account.Name}» متعلق به این سال مالی نیست.");
            if (account.IsGroup)
                throw new InvalidOperationException($"امکان ثبت سند روی حساب گروه «{account.Code} - {account.Name}» وجود ندارد.");
        }
    }

    public static int NextDocNumber(NovinDbContext db, int fiscalYearId) =>
        db.Documents.Where(d => d.FiscalYearId == fiscalYearId)
            .Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
}
