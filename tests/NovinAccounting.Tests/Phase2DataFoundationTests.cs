using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class Phase2DataFoundationTests : IDisposable
{
    private readonly string _dbPath;
    private readonly List<string> _extraFiles = new();

    public Phase2DataFoundationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-p2-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in _extraFiles.Concat(new[] { _dbPath }))
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                try { if (File.Exists(f + suffix)) File.Delete(f + suffix); } catch { }
            }
        }
    }

    [Fact]
    public void LegacyEnsureCreatedDatabase_UpgradesSafelyWithBackupAndBackfillsParties()
    {
        // 1. Create a database with the exact InitialBaseline schema (equivalent to legacy EnsureCreated).
        int fyId, arId, apId, cashId, salesId, invId;
        int custAliId, custAlirezaId, supRezaId, supRezaeiId;
        int revOrigDocId, revDocId;

        using (var db = new NovinDbContext(_dbPath))
        {
            var migrator = db.GetService<IMigrator>();
            migrator.Migrate(DatabaseInitializationService.BaselineMigrationId);

            var company = new Company { Name = "شرکت قدیمی", IsConfigured = true, Capital = 5_000_000m };
            db.Companies.Add(company);
            var fy = new FiscalYear
            {
                Title = "1403",
                StartDate = PersianCalendarHelper.StartOfJalaliYear(1403),
                EndDate = PersianCalendarHelper.EndOfJalaliYear(1403),
                IsDefault = true,
            };
            db.FiscalYears.Add(fy);
            db.SaveChanges();
            fyId = fy.Id;

            var cashAcc = new Account { Code = "1111", Name = "صندوق", Type = AccountType.Asset, FiscalYearId = fyId };
            var arAcc = new Account { Code = "1210", Name = "پیش‌ دریافت از مشتریان", Type = AccountType.Asset, FiscalYearId = fyId };
            var invAcc = new Account { Code = "1310", Name = "موجودی کالا", Type = AccountType.Asset, FiscalYearId = fyId };
            var apAcc = new Account { Code = "2111", Name = "پرداختنی به تامین‌کنندگان", Type = AccountType.Liability, FiscalYearId = fyId };
            var salesAcc = new Account { Code = "4100", Name = "درآمد فروش", Type = AccountType.Revenue, FiscalYearId = fyId };
            db.Accounts.AddRange(cashAcc, arAcc, invAcc, apAcc, salesAcc);
            db.SaveChanges();

            cashId = cashAcc.Id;
            arId = arAcc.Id;
            invId = invAcc.Id;
            apId = apAcc.Id;
            salesId = salesAcc.Id;

            var treasury = new TreasuryAccount { Name = "صندوق اصلی", Type = TreasuryAccountType.Cash, LedgerAccountId = cashId, IsActive = true };
            db.TreasuryAccounts.Add(treasury);
            db.SaveChanges();

            // Overlapping names to prove substring matching would fail
            var custAli = new Customer { Code = "C1", Name = "علی", ReceivableAccountId = arId };
            var custAlireza = new Customer { Code = "C2", Name = "علیرضا", ReceivableAccountId = arId };
            var supReza = new Supplier { Code = "S1", Name = "رضا", PayableAccountId = apId };
            var supRezaei = new Supplier { Code = "S2", Name = "رضایی", PayableAccountId = apId };
            db.Customers.AddRange(custAli, custAlireza);
            db.Suppliers.AddRange(supReza, supRezaei);
            db.SaveChanges();

            custAliId = custAli.Id;
            custAlirezaId = custAlireza.Id;
            supRezaId = supReza.Id;
            supRezaeiId = supRezaei.Id;

            int InsertLegacySalesInvoice(int invNum, int custId, InvoiceType invType, InvoiceStatus invStatus)
            {
                db.Database.ExecuteSqlRaw(
                    @"INSERT INTO SalesInvoices (InvoiceNumber, Date, CustomerId, Type, Status, CashAccountId, FiscalYearId, Discount, TaxRate, TaxAmount, ShippingCost)
                      VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 0, 0, 0, 0);",
                    invNum, DateTime.Today, custId, (int)invType, (int)invStatus, treasury.Id, fyId);
                return db.Database.SqlQueryRaw<int>("SELECT MAX(Id) AS Value FROM SalesInvoices").AsEnumerable().First();
            }

            var invAliId = InsertLegacySalesInvoice(1, custAliId, InvoiceType.Credit, InvoiceStatus.Confirmed);
            var invAlirezaId = InsertLegacySalesInvoice(2, custAlirezaId, InvoiceType.Credit, InvoiceStatus.Confirmed);
            var invAliCancelledId = InsertLegacySalesInvoice(3, custAliId, InvoiceType.Credit, InvoiceStatus.Cancelled);

            int InsertLegacyPurchaseInvoice(int invNum, int supId, InvoiceType invType, InvoiceStatus invStatus)
            {
                db.Database.ExecuteSqlRaw(
                    @"INSERT INTO PurchaseInvoices (InvoiceNumber, Date, SupplierId, Type, Status, CashAccountId, FiscalYearId, ShippingCost)
                      VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 0);",
                    invNum, DateTime.Today, supId, (int)invType, (int)invStatus, treasury.Id, fyId);
                return db.Database.SqlQueryRaw<int>("SELECT MAX(Id) AS Value FROM PurchaseInvoices").AsEnumerable().First();
            }

            var purRezaId = InsertLegacyPurchaseInvoice(1, supRezaId, InvoiceType.Credit, InvoiceStatus.Confirmed);
            var purRezaeiId = InsertLegacyPurchaseInvoice(2, supRezaeiId, InvoiceType.Credit, InvoiceStatus.Confirmed);

            var receiptAlireza = new Receipt
            {
                ReceiptNumber = 1, Date = DateTime.Today, TreasuryAccountId = treasury.Id, Amount = 100_000m,
                Type = ReceiptPaymentType.Cash, Description = "دریافت از علیرضا", CustomerId = custAlirezaId,
                SalesInvoiceId = invAlirezaId, FiscalYearId = fyId,
            };
            var paymentRezaei = new Payment
            {
                PaymentNumber = 1, Date = DateTime.Today, TreasuryAccountId = treasury.Id, Amount = 200_000m,
                Type = ReceiptPaymentType.Cash, Description = "پرداخت به رضایی", SupplierId = supRezaeiId,
                PurchaseInvoiceId = purRezaeiId, FiscalYearId = fyId,
            };
            db.Receipts.Add(receiptAlireza);
            db.Payments.Add(paymentRezaei);
            db.SaveChanges();

            // Insert legacy documents using raw SQL (because the legacy schema has NO CustomerId/SupplierId columns yet!)
            void InsertDoc(int num, string desc, string refType, int? refId, int? revOf, params (int AccId, decimal Dr, decimal Cr, string LineDesc)[] lines)
            {
                var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open) conn.Open();
                int docId;
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = """
                        INSERT INTO Documents (DocumentNumber, Date, Description, Status, IsAutomatic, FiscalYearId, ReferenceType, ReferenceId, ReversalOfDocumentId)
                        VALUES ($num, $date, $desc, $status, 1, $fy, $refType, $refId, $revOf);
                        SELECT last_insert_rowid();
                        """;
                    cmd.Parameters.Add(new SqliteParameter("$num", num));
                    cmd.Parameters.Add(new SqliteParameter("$date", DateTime.Today.ToString("yyyy-MM-dd HH:mm:ss")));
                    cmd.Parameters.Add(new SqliteParameter("$desc", desc));
                    cmd.Parameters.Add(new SqliteParameter("$status", (int)DocumentStatus.Posted));
                    cmd.Parameters.Add(new SqliteParameter("$fy", fyId));
                    cmd.Parameters.Add(new SqliteParameter("$refType", refType));
                    cmd.Parameters.Add(new SqliteParameter("$refId", (object?)refId ?? DBNull.Value));
                    cmd.Parameters.Add(new SqliteParameter("$revOf", (object?)revOf ?? DBNull.Value));
                    docId = Convert.ToInt32(cmd.ExecuteScalar());
                }
                foreach (var (accId, dr, cr, lineDesc) in lines)
                {
                    using var lcmd = conn.CreateCommand();
                    lcmd.CommandText = """
                        INSERT INTO DocumentLines (DocumentId, AccountId, Debit, Credit, Description)
                        VALUES ($docId, $accId, $dr, $cr, $desc);
                        """;
                    lcmd.Parameters.Add(new SqliteParameter("$docId", docId));
                    lcmd.Parameters.Add(new SqliteParameter("$accId", accId));
                    lcmd.Parameters.Add(new SqliteParameter("$dr", dr.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    lcmd.Parameters.Add(new SqliteParameter("$cr", cr.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    lcmd.Parameters.Add(new SqliteParameter("$desc", lineDesc));
                    lcmd.ExecuteNonQuery();
                }
            }

            InsertDoc(1, "فروش نسیه علی", "SalesInvoice", invAliId, null,
                (arId, 300_000m, 0m, "فروش نسیه به علی"),
                (salesId, 0m, 300_000m, "فروش"));

            InsertDoc(2, "فروش نسیه علیرضا", "SalesInvoice", invAlirezaId, null,
                (arId, 500_000m, 0m, "فروش نسیه به علیرضا"),
                (salesId, 0m, 500_000m, "فروش"));

            InsertDoc(3, "دریافت از علیرضا", "Receipt", receiptAlireza.Id, null,
                (cashId, 100_000m, 0m, "دریافت"),
                (arId, 0m, 100_000m, "دریافت از علیرضا"));

            InsertDoc(4, "فروش نسیه علی (برگشتی)", "SalesInvoice", invAliCancelledId, null,
                (arId, 70_000m, 0m, "فروش علی"),
                (salesId, 0m, 70_000m, "فروش"));
            revOrigDocId = db.Database.SqlQueryRaw<int>("SELECT MAX(Id) AS Value FROM Documents").AsEnumerable().First();

            InsertDoc(5, "برگشت فروش علی", "SalesInvoice", invAliCancelledId, revOrigDocId,
                (arId, 0m, 70_000m, "برگشت فروش"),
                (salesId, 70_000m, 0m, "برگشت فروش"));
            revDocId = db.Database.SqlQueryRaw<int>("SELECT MAX(Id) AS Value FROM Documents").AsEnumerable().First();

            InsertDoc(6, "خرید نسیه رضا", "PurchaseInvoice", purRezaId, null,
                (invId, 400_000m, 0m, "خرید"),
                (apId, 0m, 400_000m, "خرید نسیه از رضا"));

            InsertDoc(7, "خرید نسیه رضایی", "PurchaseInvoice", purRezaeiId, null,
                (invId, 900_000m, 0m, "خرید"),
                (apId, 0m, 900_000m, "خرید نسیه از رضایی"));

            InsertDoc(8, "پرداخت به رضایی", "Payment", paymentRezaei.Id, null,
                (apId, 200_000m, 0m, "پرداخت به رضایی"),
                (cashId, 0m, 200_000m, "پرداخت"));
        }

        // 2. Drop __EFMigrationsHistory so the DB looks exactly like one created by legacy Database.EnsureCreated().
        SqliteConnection.ClearAllPools();
        using (var conn = new SqliteConnection($"Data Source={_dbPath}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"DROP TABLE IF EXISTS ""__EFMigrationsHistory"";";
            cmd.ExecuteNonQuery();
        }

        // 3. Upgrade via DatabaseInitializationService.Initialize()
        var init = new DatabaseInitializationService(_dbPath);
        init.Initialize();

        Assert.NotNull(init.LastBackupPath);
        _extraFiles.Add(init.LastBackupPath!);
        Assert.True(File.Exists(init.LastBackupPath));
        Assert.True(new FileInfo(init.LastBackupPath!).Length > 0);

        // 4. Verify migrations history and preserved data + backfilled party IDs (including reversal doc)
        using (var db = new NovinDbContext(_dbPath))
        {
            var applied = db.Database.GetAppliedMigrations().ToList();
            Assert.Contains(DatabaseInitializationService.BaselineMigrationId, applied);
            Assert.Contains(applied, m => m.EndsWith("AddDocumentLinePartyIds"));

            Assert.Equal("شرکت قدیمی", db.Companies.Single().Name);
            Assert.Equal(8, db.Documents.Count());

            var revLine = db.DocumentLines.First(l => l.DocumentId == revDocId && l.AccountId == arId);
            Assert.Equal(custAliId, revLine.CustomerId);
        }

        // 5. Verify overlapping names are isolated accurately by explicit party ID!
        var csSvc = new CustomerSupplierService(_dbPath);
        Assert.Equal(300_000m, csSvc.GetCustomerBalance(custAliId));       // 300k + 70k - 70k = 300k (NOT contaminated by علیرضا!)
        Assert.Equal(400_000m, csSvc.GetCustomerBalance(custAlirezaId));   // 500k - 100k = 400k
        Assert.Equal(400_000m, csSvc.GetSupplierBalance(supRezaId));       // 400k (NOT contaminated by رضایی!)
        Assert.Equal(700_000m, csSvc.GetSupplierBalance(supRezaeiId));     // 900k - 200k = 700k

        // 6. Calling Initialize() again must be idempotent and not create unnecessary backup.
        var initAgain = new DatabaseInitializationService(_dbPath);
        initAgain.Initialize();
        Assert.Null(initAgain.LastBackupPath);
    }

    [Fact]
    public void OpeningBalance_UsesSingleLedgerSourceAcrossAllServices()
    {
        const decimal openingCash = 2_500_000m;
        var fy = new FiscalYearService(_dbPath).Create(
            "سال 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403),
            makeDefault: true,
            openingCashBalance: openingCash);

        using (var db = new NovinDbContext(_dbPath))
        {
            var cashAcc = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1111");
            var capAcc = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "3100");
            Assert.Equal(0m, cashAcc.OpeningDebit);
            Assert.Equal(0m, cashAcc.OpeningCredit);
            Assert.Equal(0m, capAcc.OpeningDebit);
            Assert.Equal(0m, capAcc.OpeningCredit);

            var cashTreasury = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
            Assert.Equal(0m, cashTreasury.OpeningBalance);

            var openingDoc = db.Documents.Include(d => d.Lines)
                .Single(d => d.FiscalYearId == fy.Id && d.ReferenceType == "OpeningBalance");
            Assert.True(openingDoc.IsBalanced);
            Assert.Equal(openingCash, openingDoc.TotalDebit);
            Assert.Equal(openingCash, openingDoc.TotalCredit);
        }

        // Verify all read services agree on 2,500,000m
        var dashboard = new DashboardService(_dbPath).Get(fy.Id);
        Assert.Equal(openingCash, dashboard.CashBalance);

        var treasuryBalances = new TreasuryService(_dbPath).GetAccountsWithBalances(fy.Id);
        Assert.Equal(openingCash, treasuryBalances.First(t => t.Account.Type == TreasuryAccountType.Cash).Balance);

        var trial = new AccountingDocumentService(_dbPath).GetTrialBalance(fy.Id);
        Assert.Equal(openingCash, trial.First(r => r.AccountCode == "1111").BalanceDebit);
        Assert.Equal(openingCash, trial.First(r => r.AccountCode == "3100").BalanceCredit);
        Assert.Equal(trial.Sum(r => r.BalanceDebit), trial.Sum(r => r.BalanceCredit));

        var (assets, liabilities, equity, netProfit) = new ReportService(_dbPath).GetBalanceSheet(fy.Id);
        Assert.Equal(openingCash, assets.Sum(a => a.Amount));
        Assert.Equal(0m, liabilities.Sum(l => l.Amount));
        Assert.Equal(openingCash, equity.Sum(e => e.Amount));
        Assert.Equal(0m, netProfit);

        var cashAccId = new AccountService(_dbPath).GetAll(fy.Id).First(a => a.Code == "1111").Id;
        var ledger = new ReportService(_dbPath).GetGeneralLedger(fy.Id, cashAccId, null, null);
        Assert.Equal(openingCash, ledger.Last().Balance);
    }

    [Fact]
    public void PartyBalances_IsolateOverlappingNamesViaExplicitIds()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال 1403",
            PersianCalendarHelper.StartOfJalaliYear(1403),
            PersianCalendarHelper.EndOfJalaliYear(1403),
            makeDefault: true,
            openingCashBalance: 10_000_000m);

        var csSvc = new CustomerSupplierService(_dbPath);
        var custAli = csSvc.AddCustomer(fy.Id, "C1", "علی", null, null, 0m);
        var custAlireza = csSvc.AddCustomer(fy.Id, "C2", "علیرضا", null, null, 0m);
        var supReza = csSvc.AddSupplier(fy.Id, "S1", "رضا", null, null);
        var supRezaei = csSvc.AddSupplier(fy.Id, "S2", "رضایی", null, null);

        var product = new InventoryItemService(_dbPath).AddProduct(fy.Id, "P1", "کالا", null, null, "عدد", 50_000m, 0m);
        var cash = new TreasuryService(_dbPath).GetAccounts().First(t => t.Type == TreasuryAccountType.Cash);

        var purSvc = new PurchaseService(_dbPath);
        var p1 = purSvc.Create(fy.Id, DateTime.Today, supReza.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 5m, 10_000m) }, 0m);
        var p2 = purSvc.Create(fy.Id, DateTime.Today, supRezaei.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 10m, 10_000m) }, 0m);
        purSvc.AddPayment(p2.Id, DateTime.Today, cash.Id, 40_000m, ReceiptPaymentType.Cash, "پرداخت به رضایی");

        var salesSvc = new SalesService(_dbPath);
        var s1 = salesSvc.Create(fy.Id, DateTime.Today, custAli.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 2m, 50_000m) }, 0m, 0m, 0m);
        var s2 = salesSvc.Create(fy.Id, DateTime.Today, custAlireza.Id, InvoiceType.Credit, cash.Id,
            new[] { (product.Id, 3m, 50_000m) }, 0m, 0m, 0m);
        salesSvc.AddPayment(s2.Id, DateTime.Today, cash.Id, 60_000m, ReceiptPaymentType.Cash, "دریافت از علیرضا");

        Assert.Equal(100_000m, csSvc.GetCustomerBalance(custAli.Id));
        Assert.Equal(90_000m, csSvc.GetCustomerBalance(custAlireza.Id));
        Assert.Equal(50_000m, csSvc.GetSupplierBalance(supReza.Id));
        Assert.Equal(60_000m, csSvc.GetSupplierBalance(supRezaei.Id));
    }
}
