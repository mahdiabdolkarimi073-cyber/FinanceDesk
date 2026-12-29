using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class ProformaTests : IDisposable
{
    private readonly string _dbPath;

    public ProformaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-proforma-{Guid.NewGuid():N}.db");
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
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 2_000_000m);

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
        var customer = cs.AddCustomer(fy.Id, "C1", "مشتری تست", "09120000001", "تهران", creditLimit: 0m);
        var supplier = cs.AddSupplier(fy.Id, "S1", "تأمین‌کننده تست", "02100000001", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var p1 = invSvc.AddProduct(fy.Id, "P1", "مانیتور 24 اینچ", "111001", null, "عدد", salesPrice: 150_000m, minimumStock: 1m);
        var p2 = invSvc.AddProduct(fy.Id, "P2", "کیبورد مکانیکی", "111002", null, "عدد", salesPrice: 80_000m, minimumStock: 1m);

        // Purchase initial stock: P1=10@100,000, P2=10@50,000
        new PurchaseService(_dbPath).Create(
            fy.Id, DateTime.Today, supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (p1.Id, 10m, 100_000m), (p2.Id, 10m, 50_000m) },
            shipping: 0m);

        return (fy.Id, customer, supplier, p1, p2, cash, bank);
    }

    [Fact]
    public void SalesProforma_CreateUpdateCancel_HasZeroAccountingInventoryOrBalanceImpact()
    {
        var (fyId, customer, _, p1, p2, _, _) = SeedBasic();
        var spSvc = new SalesProformaService(_dbPath);

        int docCountBefore, movCountBefore, recCountBefore, chkCountBefore;
        decimal custBalBefore;
        using (var db = new NovinDbContext(_dbPath))
        {
            docCountBefore = db.Documents.Count();
            movCountBefore = db.InventoryMovements.Count();
            recCountBefore = db.Receipts.Count();
            chkCountBefore = db.Checks.Count();
        }
        custBalBefore = new CustomerSupplierService(_dbPath).GetCustomerBalances().GetValueOrDefault(customer.Id);

        var sp = spSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(10), customer.Id,
            new List<ProformaItemInput>
            {
                new(p1.Id, 2m, 150_000m, DiscountPercent: 10m, Description: "گارانتی 24 ماهه"),
                new(p2.Id, 3m, 80_000m, DiscountAmount: 10_000m),
            },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 20_000m, taxRate: 9m, shipping: 15_000m,
            notes: "معتبر به مدت ۱۰ روز", status: ProformaStatus.Registered);

        Assert.Equal(1, sp.ProformaNumber);
        // Gross: 300,000 + 240,000 = 540,000; Line disc: 30,000 + 10,000 = 40,000; Sub: 500,000
        // Inv disc: 20,000 => Net: 480,000; Tax 9%: 43,200; Ship: 15,000 => Total: 538,200
        Assert.Equal(540_000m, sp.GrossSubTotal);
        Assert.Equal(40_000m, sp.LineDiscountsTotal);
        Assert.Equal(20_000m, sp.Discount);
        Assert.Equal(43_200m, sp.TaxAmount);
        Assert.Equal(538_200m, sp.Total);

        spSvc.Update(
            sp.Id, DateTime.Today, DateTime.Today.AddDays(14), customer.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 160_000m, Description: "ویرایش‌شده") },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 0m, shipping: 0m,
            notes: "تمدید اعتبار", status: ProformaStatus.Registered);

        spSvc.Cancel(sp.Id);
        var loaded = spSvc.GetById(sp.Id)!;
        Assert.Equal(ProformaStatus.Cancelled, loaded.Status);

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.Equal(docCountBefore, db.Documents.Count());
            Assert.Equal(movCountBefore, db.InventoryMovements.Count());
            Assert.Equal(recCountBefore, db.Receipts.Count());
            Assert.Equal(chkCountBefore, db.Checks.Count());
        }
        var custBalAfter = new CustomerSupplierService(_dbPath).GetCustomerBalances().GetValueOrDefault(customer.Id);
        Assert.Equal(custBalBefore, custBalAfter);

        // Cancelled proforma cannot be edited or converted
        Assert.Throws<InvalidOperationException>(() => spSvc.Update(
            sp.Id, DateTime.Today, DateTime.Today.AddDays(5), customer.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 100_000m) }, 0m, 0m, 0m, 0m, null, ProformaStatus.Registered));
        Assert.Throws<InvalidOperationException>(() => spSvc.ConvertToSalesInvoice(
            sp.Id, DateTime.Today, 1));
    }

    [Fact]
    public void SalesProforma_SnapshotsPreserveHistoricalProductDataAfterProductEdit()
    {
        var (fyId, customer, _, p1, _, _, _) = SeedBasic();
        var spSvc = new SalesProformaService(_dbPath);

        var sp = spSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(5), customer.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 150_000m, Description: "توضیح اولیه") },
            0m, 0m, 0m, 0m, null, ProformaStatus.Registered);

        // Mutate product master record
        using (var db = new NovinDbContext(_dbPath))
        {
            var prod = db.Products.First(p => p.Id == p1.Id);
            prod.Code = "P1-NEW";
            prod.Name = "مانیتور جدید 27 اینچ";
            prod.UnitName = "دستگاه";
            prod.SalesPrice = 999_000m;
            db.SaveChanges();
        }

        var loaded = spSvc.GetById(sp.Id)!;
        var line = Assert.Single(loaded.Lines);
        Assert.Equal("P1", line.ProductCodeSnapshot);
        Assert.Equal("مانیتور 24 اینچ", line.ProductNameSnapshot);
        Assert.Equal("عدد", line.UnitNameSnapshot);
        Assert.Equal(150_000m, line.UnitPrice);
    }

    [Fact]
    public void Proforma_ValidatesDatesAndBlocksDraftOrExpiredConversion()
    {
        var (fyId, customer, supplier, p1, _, cash, _) = SeedBasic();
        var spSvc = new SalesProformaService(_dbPath);
        var ppSvc = new PurchaseProformaService(_dbPath);

        // ValidUntil < IssueDate rejected
        Assert.Throws<InvalidOperationException>(() => spSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(-1), customer.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 150_000m) }, 0m, 0m, 0m, 0m, null));

        // Draft cannot convert
        var draft = spSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(5), customer.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 150_000m) }, 0m, 0m, 0m, 0m, null, ProformaStatus.Draft);
        Assert.Throws<InvalidOperationException>(() => spSvc.ConvertToSalesInvoice(draft.Id, DateTime.Today, cash.Id));

        // Expired cannot convert until extended
        var expired = ppSvc.Create(
            fyId, DateTime.Today.AddDays(-10), DateTime.Today.AddDays(-2), supplier.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 100_000m) }, 0m, 0m, 0m, 0m, null, ProformaStatus.Registered);
        Assert.Equal(ProformaStatus.Expired, ProformaHelper.EffectiveStatus(expired.Status, expired.ValidUntil));
        Assert.Throws<InvalidOperationException>(() => ppSvc.ConvertToPurchaseInvoice(expired.Id, DateTime.Today, InvoiceType.Credit, cash.Id));

        // Extend validity => conversion succeeds
        ppSvc.Update(
            expired.Id, DateTime.Today.AddDays(-10), DateTime.Today.AddDays(5), supplier.Id,
            new List<ProformaItemInput> { new(p1.Id, 1m, 100_000m) }, 0m, 0m, 0m, 0m, "تمدید شد", ProformaStatus.Registered);
        var inv = ppSvc.ConvertToPurchaseInvoice(expired.Id, DateTime.Today, InvoiceType.Credit, cash.Id);
        Assert.True(inv.Id > 0);
    }

    [Fact]
    public void SalesProforma_ConvertToSalesInvoice_MixedSettlement_CreatesBalancedDocDeductsStockOnceAndBlocksDoubleConvert()
    {
        var (fyId, customer, _, p1, p2, cash, bank) = SeedBasic();
        var spSvc = new SalesProformaService(_dbPath);

        // Gross: 2*150,000 (300,000) - 30,000 = 270,000; + 1*80,000 = 350,000
        // Inv disc: 50,000 => Net: 300,000; Tax 10%: 30,000; Ship: 20,000 => Total: 350,000
        var sp = spSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(7), customer.Id,
            new List<ProformaItemInput>
            {
                new(p1.Id, 2m, 150_000m, DiscountPercent: 10m),
                new(p2.Id, 1m, 80_000m),
            },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 50_000m, taxRate: 10m, shipping: 20_000m,
            notes: "تبدیل تستی", status: ProformaStatus.Registered);

        Assert.Equal(350_000m, sp.Total);

        var settlements = new List<SalesSettlementInput>
        {
            new(SettlementMethod.Cash, 100_000m, cash.Id),
            new(SettlementMethod.Pos, 100_000m, bank.Id, ReferenceNumber: "987654"),
            new(SettlementMethod.Check, 80_000m, CheckNumber: "CH-555", BankName: "ملت", CheckDueDate: DateTime.Today.AddDays(30)),
            new(SettlementMethod.Credit, 70_000m),
        };

        var inv = spSvc.ConvertToSalesInvoice(sp.Id, DateTime.Today, cash.Id, settlements);
        Assert.Equal(350_000m, inv.Total);
        Assert.Equal(InvoiceType.Mixed, inv.Type);

        var reloaded = spSvc.GetById(sp.Id)!;
        Assert.Equal(ProformaStatus.Converted, reloaded.Status);
        Assert.Equal(inv.Id, reloaded.ConvertedSalesInvoiceId);
        Assert.NotNull(reloaded.ConvertedAt);

        using (var db = new NovinDbContext(_dbPath))
        {
            var docs = db.Documents.Include(d => d.Lines)
                .Where(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == inv.Id).ToList();
            Assert.Single(docs);
            Assert.Equal(docs[0].TotalDebit, docs[0].TotalCredit);

            var stockP1 = db.InventoryMovements.Where(m => m.ProductId == p1.Id).AsEnumerable()
                .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
            Assert.Equal(8m, stockP1);
        }

        // Double conversion blocked
        Assert.Throws<InvalidOperationException>(() => spSvc.ConvertToSalesInvoice(sp.Id, DateTime.Today, cash.Id, settlements));
    }

    [Fact]
    public void PurchaseProforma_WithNewProduct_AddsZeroStockUntilConverted_AndPostsDiscountsTaxFreightCorrectly()
    {
        var (fyId, _, supplier, _, _, cash, _) = SeedBasic();
        var invItemSvc = new InventoryItemService(_dbPath);
        var ppSvc = new PurchaseProformaService(_dbPath);

        // Independent numbering check: create a sales proforma first; purchase proforma should still start at 1
        var spSvc = new SalesProformaService(_dbPath);
        var cust = new CustomerSupplierService(_dbPath).GetCustomers().First();
        var existingProd = invItemSvc.GetProducts().First();
        var sp = spSvc.Create(fyId, DateTime.Today, DateTime.Today.AddDays(5), cust.Id,
            new List<ProformaItemInput> { new(existingProd.Id, 1m, 100_000m) }, 0m, 0m, 0m, 0m, null);
        Assert.Equal(1, sp.ProformaNumber);

        // Define a new product from inside Purchase Proforma workflow (no inventory movement)
        var newProd = invItemSvc.AddProduct(fyId, "NEW-1", "پرینتر لیزری", "999001", null, "دستگاه", salesPrice: 400_000m, minimumStock: 0m);
        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.False(db.InventoryMovements.Any(m => m.ProductId == newProd.Id));
        }

        int docCountBefore;
        using (var db = new NovinDbContext(_dbPath)) docCountBefore = db.Documents.Count();

        // 4 * 250,000 = 1,000,000; line disc 10% = 100,000 => sub 900,000
        // inv disc = 100,000 => net = 800,000; tax 10% = 80,000; freight = 40,000 => total = 920,000
        // Inventory cost capitalized = net + freight = 800,000 + 40,000 = 840,000 => unit avg cost = 210,000
        var pp = ppSvc.Create(
            fyId, DateTime.Today, DateTime.Today.AddDays(10), supplier.Id,
            new List<ProformaItemInput> { new(newProd.Id, 4m, 250_000m, DiscountPercent: 10m, Description: "آکبند") },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 100_000m, taxRate: 10m, shipping: 40_000m,
            notes: "خرید آزمایشی", status: ProformaStatus.Registered);

        Assert.Equal(1, pp.ProformaNumber); // Independent numbering!
        Assert.Equal(920_000m, pp.Total);

        // Still zero accounting and zero stock before conversion
        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.Equal(docCountBefore, db.Documents.Count());
            Assert.False(db.InventoryMovements.Any(m => m.ProductId == newProd.Id));
        }

        // Convert to definitive Credit PurchaseInvoice
        var inv = ppSvc.ConvertToPurchaseInvoice(pp.Id, DateTime.Today, InvoiceType.Credit, cash.Id);
        Assert.Equal(920_000m, inv.Total);
        Assert.Equal(80_000m, inv.TaxAmount);
        Assert.Equal(40_000m, inv.ShippingCost);

        using (var db = new NovinDbContext(_dbPath))
        {
            var reloadedPp = db.PurchaseProformas.First(p => p.Id == pp.Id);
            Assert.Equal(ProformaStatus.Converted, reloadedPp.Status);
            Assert.Equal(inv.Id, reloadedPp.ConvertedPurchaseInvoiceId);

            var prod = db.Products.First(p => p.Id == newProd.Id);
            Assert.Equal(210_000m, prod.AverageCost);

            var stock = db.InventoryMovements.Where(m => m.ProductId == newProd.Id).AsEnumerable()
                .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
            Assert.Equal(4m, stock);

            var doc = db.Documents.Include(d => d.Lines)
                .Single(d => d.ReferenceType == "PurchaseInvoice" && d.ReferenceId == inv.Id);
            Assert.Equal(doc.TotalDebit, doc.TotalCredit);
            Assert.Equal(920_000m, doc.TotalDebit);

            // VAT debit posted to 5400
            var taxAcc = db.Accounts.First(a => a.FiscalYearId == fyId && a.Code == "5400");
            Assert.Contains(doc.Lines, l => l.AccountId == taxAcc.Id && l.Debit == 80_000m);
        }

        // Double conversion blocked
        Assert.Throws<InvalidOperationException>(() => ppSvc.ConvertToPurchaseInvoice(pp.Id, DateTime.Today, InvoiceType.Credit, cash.Id));
    }
}
