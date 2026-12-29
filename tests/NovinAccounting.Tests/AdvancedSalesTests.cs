using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class AdvancedSalesTests : IDisposable
{
    private readonly string _dbPath;

    public AdvancedSalesTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-adv-sales-{Guid.NewGuid():N}.db");
        new DatabaseInitializationService(_dbPath).Initialize();
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { }
            }
        }
    }

    private (int FyId, Customer Customer, Supplier Supplier, Product P1, Product P2, TreasuryAccount Cash, TreasuryAccount Bank) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 1_000_000m);

        using var db = new NovinDbContext(_dbPath);
        var cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
        var bankLedger = db.Accounts.First(a => a.FiscalYearId == fy.Id && a.Code == "1112");
        var bank = new TreasuryAccount
        {
            Name = "بانک ملت",
            Type = TreasuryAccountType.Bank,
            BankName = "ملت",
            AccountNumber = "123456",
            OpeningBalance = 0m,
            IsActive = true,
            LedgerAccountId = bankLedger.Id,
        };
        db.TreasuryAccounts.Add(bank);
        db.SaveChanges();

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "C1", "مشتری آزمایشی", "09120000000", "تهران", creditLimit: 500_000m);
        var supplier = cs.AddSupplier(fy.Id, "S1", "تامین‌کننده آزمایشی", "02100000000", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var p1 = invSvc.AddProduct(fy.Id, "P1", "کالای یک", "100001", null, "عدد", salesPrice: 100_000m, minimumStock: 2m);
        var p2 = invSvc.AddProduct(fy.Id, "P2", "کالای دو", "100002", null, "عدد", salesPrice: 200_000m, minimumStock: 1m);

        // Purchase stock: P1 cost = 60,000 (qty 10), P2 cost = 120,000 (qty 5)
        new PurchaseService(_dbPath).Create(
            fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)>
            {
                (p1.Id, 10m, 60_000m),
                (p2.Id, 5m, 120_000m),
            },
            shipping: 0m);

        return (fy.Id, customer, supplier, p1, p2, cash, bank);
    }

    [Fact]
    public void CreateAdvanced_LineAndInvoiceDiscounts_CalculatesTaxShippingCostAndProfitCorrectly()
    {
        var (fyId, customer, _, p1, p2, cash, _) = SeedBasic();
        var salesSvc = new SalesService(_dbPath);

        // P1: 2 * 100,000 = 200,000; 10% discount => 20,000 => net 180,000; cost = 120,000
        // P2: 1 * 200,000 = 200,000; 30,000 fixed discount => net 170,000; cost = 120,000
        // SubAfterLines = 350,000
        // Invoice discount = 50,000 => netSales = 300,000
        // Tax 10% = 30,000; Shipping = 20,000 => Total = 350,000
        // Profit = netSales (300,000) - totalCost (240,000) = 60,000
        var inv = salesSvc.CreateAdvanced(
            fyId, DateTime.Today, customer.Id, cash.Id,
            new List<SalesInvoiceItemInput>
            {
                new(p1.Id, 2m, 100_000m, DiscountPercent: 10m),
                new(p2.Id, 1m, 200_000m, DiscountAmount: 30_000m),
            },
            invoiceDiscountPercent: 0m,
            invoiceDiscountAmount: 50_000m,
            taxRate: 10m,
            shipping: 20_000m,
            settlements: new List<SalesSettlementInput>
            {
                new(SettlementMethod.Cash, 350_000m, cash.Id),
            });

        var summary = salesSvc.GetSummaryById(inv.Id)!;
        Assert.Equal(400_000m, summary.Invoice.GrossSubTotal);
        Assert.Equal(50_000m, summary.Invoice.LineDiscountsTotal);
        Assert.Equal(50_000m, summary.Invoice.Discount);
        Assert.Equal(100_000m, summary.Invoice.TotalDiscount);
        Assert.Equal(30_000m, summary.Invoice.TaxAmount);
        Assert.Equal(20_000m, summary.Invoice.ShippingCost);
        Assert.Equal(350_000m, summary.Invoice.Total);
        Assert.Equal(240_000m, summary.TotalCost);
        Assert.Equal(60_000m, summary.EstimatedProfit);
        Assert.Equal(350_000m, summary.PaidAmount);
        Assert.Equal(0m, summary.RemainingAmount);
        Assert.Equal(InvoiceType.Cash, summary.Invoice.Type);

        // Ensure historical cost snapshot does not change after a new purchase at higher price.
        using (var db = new NovinDbContext(_dbPath))
        {
            var sup = db.Suppliers.First();
            new PurchaseService(_dbPath).Create(
                fyId, DateTime.Today, sup.Id, InvoiceType.Credit, cash.Id,
                new List<(int, decimal, decimal)> { (p1.Id, 5m, 90_000m) }, 0m);
        }
        var summaryAfter = salesSvc.GetSummaryById(inv.Id)!;
        Assert.Equal(240_000m, summaryAfter.TotalCost);
        Assert.Equal(60_000m, summaryAfter.EstimatedProfit);
    }

    [Fact]
    public void CreateAdvanced_RejectsExcessiveLineOrInvoiceDiscounts()
    {
        var (fyId, customer, _, p1, _, cash, _) = SeedBasic();
        var salesSvc = new SalesService(_dbPath);

        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, DateTime.Today, customer.Id, cash.Id,
                new List<SalesInvoiceItemInput> { new(p1.Id, 1m, 100_000m, DiscountAmount: 120_000m) },
                0m, 0m, 0m, 0m));

        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, DateTime.Today, customer.Id, cash.Id,
                new List<SalesInvoiceItemInput> { new(p1.Id, 1m, 100_000m, DiscountPercent: 105m) },
                0m, 0m, 0m, 0m));

        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, DateTime.Today, customer.Id, cash.Id,
                new List<SalesInvoiceItemInput> { new(p1.Id, 1m, 100_000m, DiscountAmount: 40_000m) },
                0m, 70_000m, 0m, 0m));
    }

    [Fact]
    public void CreateAdvanced_MixedSettlement_PostsSingleBalancedDocumentAndUpdatesAllModules()
    {
        var (fyId, customer, _, p1, p2, cash, bank) = SeedBasic();
        var treasurySvc = new TreasuryService(_dbPath);
        var cashBefore = treasurySvc.GetAccountsWithBalances(fyId).First(x => x.Account.Id == cash.Id).Balance;
        var bankBefore = treasurySvc.GetAccountsWithBalances(fyId).First(x => x.Account.Id == bank.Id).Balance;

        // Total = 2*100,000 + 1*200,000 = 400,000
        // Settlements: Cash 100,000 + POS 120,000 + Check 80,000 + Credit 100,000 = 400,000
        var salesSvc = new SalesService(_dbPath);
        var inv = salesSvc.CreateAdvanced(
            fyId, DateTime.Today, customer.Id, cash.Id,
            new List<SalesInvoiceItemInput>
            {
                new(p1.Id, 2m, 100_000m),
                new(p2.Id, 1m, 200_000m),
            },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput>
            {
                new(SettlementMethod.Cash, 100_000m, cash.Id),
                new(SettlementMethod.Pos, 120_000m, bank.Id, ReferenceNumber: "POS-9988"),
                new(SettlementMethod.Check, 80_000m, CheckNumber: "CH-771", BankName: "ملی", CheckDueDate: DateTime.Today.AddDays(30)),
                new(SettlementMethod.Credit, 100_000m),
            });

        Assert.Equal(InvoiceType.Mixed, inv.Type);

        // Treasury balances increase by exact cash & POS amounts (no double posting)
        var balances = treasurySvc.GetAccountsWithBalances(fyId).ToDictionary(x => x.Account.Id, x => x.Balance);
        Assert.Equal(cashBefore + 100_000m, balances[cash.Id]);
        Assert.Equal(bankBefore + 120_000m, balances[bank.Id]);

        // Customer balance increases ONLY by Credit portion (100,000)
        var custBalance = new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id);
        Assert.Equal(100_000m, custBalance);

        // Check exists InHand for 80,000
        var check = new CheckService(_dbPath).GetAll(fyId).Single(c => c.CheckNumber == "CH-771");
        Assert.Equal(80_000m, check.Amount);
        Assert.Equal(CheckStatus.InHand, check.Status);

        // Only ONE AccountingDocument exists for this SalesInvoice (and zero standalone Receipt documents)
        using (var db = new NovinDbContext(_dbPath))
        {
            var salesDocs = db.Documents.Include(d => d.Lines)
                .Where(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == inv.Id).ToList();
            Assert.Single(salesDocs);
            Assert.True(salesDocs[0].IsBalanced);
            Assert.Empty(db.Documents.Where(d => d.ReferenceType == "Receipt"));
            Assert.Equal(2, db.Receipts.Count(r => r.SalesInvoiceId == inv.Id));
            Assert.True(db.Receipts.Any(r => r.SalesInvoiceId == inv.Id && r.Type == ReceiptPaymentType.Pos && r.Amount == 120_000m));
        }

        // Clearing the check transfers 80,000 from Notes Receivable to Bank without changing customer debt
        var checkSvc = new CheckService(_dbPath);
        checkSvc.Deposit(check.Id, bank.Id);
        checkSvc.MarkCleared(check.Id, bank.Id);
        var bankAfterClear = treasurySvc.GetAccountsWithBalances(fyId).First(x => x.Account.Id == bank.Id).Balance;
        Assert.Equal(bankBefore + 200_000m, bankAfterClear);
        Assert.Equal(100_000m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));

        // Cancelling invoice after check was cleared must be blocked
        Assert.Throws<InvalidOperationException>(() => salesSvc.Cancel(inv.Id));
    }

    [Fact]
    public void CreateAdvanced_RejectsMismatchedSettlementSumAndLeavesDbUntouched()
    {
        var (fyId, customer, _, p1, _, cash, _) = SeedBasic();
        var salesSvc = new SalesService(_dbPath);

        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, DateTime.Today, customer.Id, cash.Id,
                new List<SalesInvoiceItemInput> { new(p1.Id, 2m, 100_000m) },
                0m, 0m, 0m, 0m,
                new List<SalesSettlementInput>
                {
                    new(SettlementMethod.Cash, 150_000m, cash.Id),
                }));

        Assert.Empty(salesSvc.GetAll(fyId));
    }

    [Fact]
    public void Cancel_MixedSettlementInvoiceWithInHandCheck_ReversesEverythingCleanly()
    {
        var (fyId, customer, _, p1, _, cash, bank) = SeedBasic();
        var treasurySvc = new TreasuryService(_dbPath);
        var invItemSvc = new InventoryItemService(_dbPath);
        var cashBefore = treasurySvc.GetAccountsWithBalances(fyId).First(x => x.Account.Id == cash.Id).Balance;
        var bankBefore = treasurySvc.GetAccountsWithBalances(fyId).First(x => x.Account.Id == bank.Id).Balance;
        var stockBefore = invItemSvc.GetProductsWithStock().First(x => x.Product.Id == p1.Id).Stock;

        var salesSvc = new SalesService(_dbPath);
        var inv = salesSvc.CreateAdvanced(
            fyId, DateTime.Today, customer.Id, cash.Id,
            new List<SalesInvoiceItemInput> { new(p1.Id, 3m, 100_000m) },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput>
            {
                new(SettlementMethod.Cash, 100_000m, cash.Id),
                new(SettlementMethod.Pos, 50_000m, bank.Id),
                new(SettlementMethod.Check, 100_000m, CheckNumber: "CH-CAN1", BankName: "تجارت", CheckDueDate: DateTime.Today.AddDays(15)),
                new(SettlementMethod.Credit, 50_000m),
            });

        salesSvc.Cancel(inv.Id);

        var balances = treasurySvc.GetAccountsWithBalances(fyId).ToDictionary(x => x.Account.Id, x => x.Balance);
        Assert.Equal(cashBefore, balances[cash.Id]);
        Assert.Equal(bankBefore, balances[bank.Id]);
        Assert.Equal(0m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));
        Assert.Equal(stockBefore, invItemSvc.GetProductsWithStock().First(x => x.Product.Id == p1.Id).Stock);

        var check = new CheckService(_dbPath).GetAll(fyId).Single(c => c.CheckNumber == "CH-CAN1");
        Assert.Equal(CheckStatus.Cancelled, check.Status);

        var summary = salesSvc.GetSummaryById(inv.Id)!;
        Assert.Equal(InvoiceStatus.Cancelled, summary.Invoice.Status);
        Assert.Equal(0m, summary.RemainingAmount);
    }

    [Fact]
    public void AddPayment_AfterMixedInvoice_ReducesCustomerBalanceAndBlocksCancel()
    {
        var (fyId, customer, _, p1, _, cash, bank) = SeedBasic();
        var salesSvc = new SalesService(_dbPath);

        var inv = salesSvc.CreateAdvanced(
            fyId, DateTime.Today, customer.Id, cash.Id,
            new List<SalesInvoiceItemInput> { new(p1.Id, 2m, 100_000m) },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput>
            {
                new(SettlementMethod.Pos, 80_000m, bank.Id),
                new(SettlementMethod.Credit, 120_000m),
            });

        Assert.Equal(120_000m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));

        salesSvc.AddPayment(inv.Id, DateTime.Today, cash.Id, 70_000m, ReceiptPaymentType.Cash, "پرداخت قسط دوم");

        Assert.Equal(50_000m, new CustomerSupplierService(_dbPath).GetCustomerBalance(customer.Id));
        var summary = salesSvc.GetSummaryById(inv.Id)!;
        Assert.Equal(150_000m, summary.PaidAmount);
        Assert.Equal(50_000m, summary.RemainingAmount);

        Assert.Throws<InvalidOperationException>(() => salesSvc.Cancel(inv.Id));
    }
}
