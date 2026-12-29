using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class SalesAndPurchaseReturnTests : IDisposable
{
    private readonly string _dbPath;

    public SalesAndPurchaseReturnTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-returns-{Guid.NewGuid():N}.db");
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

    private (int FyId, TreasuryAccount Cash, TreasuryAccount Bank, Customer Customer, Supplier Supplier, Product Product, int MainWhId, int ScrapWhId) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 50_000_000m);

        TreasuryAccount cash;
        TreasuryAccount bank;
        using (var db = new NovinDbContext(_dbPath))
        {
            cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
            bank = db.TreasuryAccounts.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank) ?? cash;
        }

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "CUST-1", "مشتری تست برگشت", "09120000001", "تهران", 0m);
        var supplier = cs.AddSupplier(fy.Id, "SUP-1", "تأمین‌کننده تست برگشت", "02144444444", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(fy.Id, "PRD-RET-1", "کالای تست برگشت", "770001", null, "عدد", salesPrice: 1_000_000m, minimumStock: 1m);

        // Purchase 20 units @ 600,000
        new PurchaseService(_dbPath).Create(
            fy.Id, new DateTime(2026, 4, 1), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 20m, 600_000m) }, 0m);

        var warehouses = new WarehouseService(_dbPath).GetWarehouses();
        var mainWh = warehouses.First(w => !w.IsScrapWarehouse);
        var scrapWh = warehouses.First(w => w.IsScrapWarehouse);

        return (fy.Id, cash, bank, customer, supplier, product, mainWh.Id, scrapWh.Id);
    }

    private decimal GetStock(int productId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.InventoryMovements
            .Where(m => m.ProductId == productId)
            .ToList()
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
    }

    [Fact]
    public void SalesReturn_Healthy_ReversesAtOriginalUnitCost_BalancesLedger_AndGuardsOverReturn()
    {
        var (fyId, cash, _, customer, _, product, mainWhId, _) = SeedBasic();
        var salesSvc = new SalesService(_dbPath);
        var retSvc = new SalesReturnService(_dbPath);

        var inv = salesSvc.Create(
            fyId, new DateTime(2026, 4, 2), customer.Id, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 5m, 1_000_000m) },
            discount: 0m, taxRate: 10m, shipping: 0m);

        Assert.Equal(15m, GetStock(product.Id));
        var ctx = retSvc.GetInvoiceReturnContext(inv.Id);
        var srcLine = ctx.Lines.Single();
        Assert.Equal(600_000m, srcLine.UnitCost);
        Assert.Equal(5m, srcLine.RemainingReturnableQuantity);

        // Partial healthy return of 2 units (2,000,000 + 200,000 VAT = 2,200,000)
        var ret = retSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, inv.Id, mainWhId,
            "تغییر سفارش مشتری", null,
            new[] { new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 2m, 1_000_000m, Condition: ReturnItemCondition.Healthy) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 10m, shippingRefund: 0m,
            settlements: new[] { new ReturnSettlementInput(ReturnSettlementMethod.Credit, 2_200_000m) },
            confirmImmediately: true);

        Assert.Equal(ReturnStatus.Confirmed, ret.Status);
        Assert.Equal(17m, GetStock(product.Id));
        Assert.Equal(2_200_000m, ret.Total);

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == ret.Id);
            Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));
            Assert.Equal(2_000_000m, doc.Lines.Where(l => l.Account.Code == "4300").Sum(l => l.Debit));
            Assert.Equal(200_000m, doc.Lines.Where(l => l.Account.Code == "2114").Sum(l => l.Debit));
            Assert.Equal(2_200_000m, doc.Lines.Where(l => l.Account.Code == "1210").Sum(l => l.Credit));
            Assert.Equal(1_200_000m, doc.Lines.Where(l => l.Account.Code == "1310").Sum(l => l.Debit));
            Assert.Equal(1_200_000m, doc.Lines.Where(l => l.Account.Code == "5100").Sum(l => l.Credit));
        }

        // Duplicate confirm blocked
        Assert.Throws<InvalidOperationException>(() => retSvc.Confirm(ret.Id));

        // Over-return (4 remaining needed vs only 3 left) blocked
        Assert.Throws<InvalidOperationException>(() => retSvc.Create(
            fyId, new DateTime(2026, 4, 4), customer.Id, inv.Id, mainWhId,
            "بیش‌برگشتی", null,
            new[] { new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 4m, 1_000_000m) },
            0m, 0m, 10m, 0m, null, confirmImmediately: true));

        // Cancelling original SalesInvoice must be blocked while non-cancelled return exists
        Assert.Throws<InvalidOperationException>(() => salesSvc.Cancel(inv.Id));
    }

    [Fact]
    public void SalesReturn_DefectiveAndScrap_DoNotIncreaseSellableStock_RouteToScrapWarehouse()
    {
        var (fyId, cash, _, customer, _, product, mainWhId, scrapWhId) = SeedBasic();
        var inv = new SalesService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 2), customer.Id, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 4m, 1_000_000m) },
            0m, 0m, 0m);

        var stockBefore = GetStock(product.Id);
        var retSvc = new SalesReturnService(_dbPath);
        var srcLine = retSvc.GetInvoiceReturnContext(inv.Id).Lines.Single();

        var ret = retSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, inv.Id, mainWhId,
            "آسیب فیزیکی", null,
            new[]
            {
                new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 1m, 1_000_000m, Condition: ReturnItemCondition.Defective),
                new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 1m, 1_000_000m, Condition: ReturnItemCondition.Scrap),
            },
            0m, 0m, 0m, 0m, null, confirmImmediately: true);

        // Sellable stock MUST remain unchanged!
        Assert.Equal(stockBefore, GetStock(product.Id));

        using var db = new NovinDbContext(_dbPath);
        var scrapEntries = db.ScrapInventoryEntries
            .Where(s => s.ReferenceType == ReturnHelper.SalesReturnRefType && s.ReferenceId == ret.Id)
            .ToList();
        Assert.Equal(2, scrapEntries.Count);
        Assert.All(scrapEntries, s => Assert.Equal(scrapWhId, s.WarehouseId));

        var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
            .Single(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == ret.Id);
        Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));
        Assert.Equal(0m, doc.Lines.Where(l => l.Account.Code == "1310").Sum(l => l.Debit));
        Assert.Equal(1_200_000m, doc.Lines.Where(l => l.Account.Code == "5200").Sum(l => l.Debit));
        Assert.Equal(1_200_000m, doc.Lines.Where(l => l.Account.Code == "5100").Sum(l => l.Credit));
    }

    [Fact]
    public void SalesReturn_MixedSettlement_And_CancelReversal_PreserveHistoryAndReverseStock()
    {
        var (fyId, cash, bank, customer, _, product, mainWhId, _) = SeedBasic();
        var inv = new SalesService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 2), customer.Id, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 4m, 1_000_000m) },
            0m, 0m, 0m);

        var retSvc = new SalesReturnService(_dbPath);
        var srcLine = retSvc.GetInvoiceReturnContext(inv.Id).Lines.Single();

        // Mixed settlement for 4,000,000: 1M Credit + 1M Cash + 500K Pos + 500K BankTransfer + 1M Check
        var ret = retSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, inv.Id, mainWhId,
            "تسویه ترکیبی برگشت", null,
            new[]
            {
                new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 3m, 1_000_000m, Condition: ReturnItemCondition.Healthy),
                new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 1m, 1_000_000m, Condition: ReturnItemCondition.Defective),
            },
            0m, 0m, 0m, 0m,
            new[]
            {
                new ReturnSettlementInput(ReturnSettlementMethod.Credit, 1_000_000m),
                new ReturnSettlementInput(ReturnSettlementMethod.Cash, 1_000_000m, TreasuryAccountId: cash.Id),
                new ReturnSettlementInput(ReturnSettlementMethod.Pos, 500_000m, TreasuryAccountId: bank.Id, ReferenceNumber: "POS-101"),
                new ReturnSettlementInput(ReturnSettlementMethod.BankTransfer, 500_000m, TreasuryAccountId: bank.Id, ReferenceNumber: "TR-202"),
                new ReturnSettlementInput(ReturnSettlementMethod.Check, 1_000_000m, CheckNumber: "CHK-SR-1", BankName: "ملی", CheckDueDate: new DateTime(2026, 5, 10)),
            },
            confirmImmediately: true);

        Assert.Equal(19m, GetStock(product.Id)); // 20 - 4 + 3 healthy

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.Equal(1, db.Documents.Count(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == ret.Id));
            Assert.Equal(3, db.Payments.Count(p => p.SalesReturnId == ret.Id && !p.IsCancelled));
            Assert.Equal(1, db.Checks.Count(c => c.CheckNumber == "CHK-SR-1" && c.Type == CheckType.Payable && c.Status == CheckStatus.InHand));
        }

        // Cancel via reversal (never delete!)
        retSvc.Cancel(ret.Id, "ثبت اشتباه");

        Assert.Equal(16m, GetStock(product.Id)); // 3 healthy issued back
        using (var db = new NovinDbContext(_dbPath))
        {
            var origDoc = db.Documents.Single(d => d.ReferenceType == ReturnHelper.SalesReturnRefType && d.ReferenceId == ret.Id);
            Assert.Equal(DocumentStatus.Reversed, origDoc.Status);
            Assert.True(db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id));
            Assert.All(db.Payments.Where(p => p.SalesReturnId == ret.Id), p => Assert.True(p.IsCancelled));
            Assert.Equal(CheckStatus.Cancelled, db.Checks.Single(c => c.CheckNumber == "CHK-SR-1").Status);
            Assert.All(db.ScrapInventoryEntries.Where(s => s.ReferenceType == ReturnHelper.SalesReturnRefType && s.ReferenceId == ret.Id), s => Assert.True(s.IsReversed));
        }

        // Now original SalesInvoice can be cancelled cleanly
        new SalesService(_dbPath).Cancel(inv.Id);
    }

    [Fact]
    public void PurchaseReturn_And_Cancel_UpdateInventory_BalanceLedger_AndIntegratePartyHistory()
    {
        var (fyId, cash, _, _, supplier, product, mainWhId, _) = SeedBasic();
        var purSvc = new PurchaseService(_dbPath);
        var prSvc = new PurchaseReturnService(_dbPath);

        var inv = purSvc.Create(
            fyId, new DateTime(2026, 4, 2), supplier.Id, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 5m, 800_000m) }, 0m);

        Assert.Equal(25m, GetStock(product.Id));
        var ctx = prSvc.GetInvoiceReturnContext(inv.Id);
        var srcLine = ctx.Lines.Single();

        // Return 3 units: 2 credit + 1 cash refund (2,400,000)
        var ret = prSvc.Create(
            fyId, new DateTime(2026, 4, 3), supplier.Id, inv.Id, mainWhId,
            "مغایرت مشخصات", null,
            new[] { new PurchaseReturnLineInput(srcLine.PurchaseInvoiceLineId, product.Id, 3m, 800_000m) },
            0m, 0m, 0m, 0m,
            new[]
            {
                new ReturnSettlementInput(ReturnSettlementMethod.Credit, 1_600_000m),
                new ReturnSettlementInput(ReturnSettlementMethod.Cash, 800_000m, TreasuryAccountId: cash.Id),
            },
            confirmImmediately: true);

        Assert.Equal(22m, GetStock(product.Id));

        using (var db = new NovinDbContext(_dbPath))
        {
            var doc = db.Documents.Include(d => d.Lines).ThenInclude(l => l.Account)
                .Single(d => d.ReferenceType == ReturnHelper.PurchaseReturnRefType && d.ReferenceId == ret.Id);
            Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));
            Assert.Equal(2_400_000m, doc.Lines.Where(l => l.Account.Code == "1310").Sum(l => l.Credit));
            Assert.Equal(1_600_000m, doc.Lines.Where(l => l.Account.Code == "2111").Sum(l => l.Debit));
            Assert.Equal(1, db.Receipts.Count(r => r.PurchaseReturnId == ret.Id && !r.IsCancelled));
        }

        // Verify PartyService integration
        if (supplier.PartyId.HasValue)
        {
            var partySvc = new PartyService(_dbPath);
            var history = partySvc.GetPartyHistory(supplier.PartyId.Value);
            Assert.Single(history.PurchaseReturns);
            Assert.Contains(history.Turnover, t => t.TransactionKind.Contains("برگشت از خرید"));
            Assert.Throws<InvalidOperationException>(() => partySvc.DeleteParty(supplier.PartyId.Value));
        }

        // Over-return blocked
        Assert.Throws<InvalidOperationException>(() => prSvc.Create(
            fyId, new DateTime(2026, 4, 4), supplier.Id, inv.Id, mainWhId,
            "بیش‌برگشتی خرید", null,
            new[] { new PurchaseReturnLineInput(srcLine.PurchaseInvoiceLineId, product.Id, 3m, 800_000m) },
            0m, 0m, 0m, 0m, null, confirmImmediately: true));

        // Cancel restores stock, reverses doc, and preserves receipt as cancelled
        prSvc.Cancel(ret.Id, "انصراف از مرجوعی");
        Assert.Equal(25m, GetStock(product.Id));
        using (var db = new NovinDbContext(_dbPath))
        {
            var origDoc = db.Documents.Single(d => d.ReferenceType == ReturnHelper.PurchaseReturnRefType && d.ReferenceId == ret.Id);
            Assert.Equal(DocumentStatus.Reversed, origDoc.Status);
            Assert.True(db.Documents.Any(d => d.ReversalOfDocumentId == origDoc.Id));
            Assert.All(db.Receipts.Where(r => r.PurchaseReturnId == ret.Id), r => Assert.True(r.IsCancelled));
        }
    }

    [Fact]
    public void SalesReturn_DraftSuspendResumeEditConfirmLifecycle_WorksAndBlocksEditAfterConfirm()
    {
        var (fyId, cash, _, customer, _, product, mainWhId, _) = SeedBasic();
        var inv = new SalesService(_dbPath).Create(
            fyId, new DateTime(2026, 4, 2), customer.Id, InvoiceType.Credit, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 5m, 1_000_000m) }, 0m, 0m, 0m);

        var retSvc = new SalesReturnService(_dbPath);
        var srcLine = retSvc.GetInvoiceReturnContext(inv.Id).Lines.Single();

        var draft = retSvc.Create(
            fyId, new DateTime(2026, 4, 3), customer.Id, inv.Id, mainWhId,
            "پیش‌نویس", null,
            new[] { new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m, null, confirmImmediately: false);

        Assert.Equal(ReturnStatus.Draft, draft.Status);
        Assert.Equal(15m, GetStock(product.Id));

        retSvc.Suspend(draft.Id);
        Assert.Equal(ReturnStatus.Suspended, retSvc.GetById(draft.Id)!.Status);

        retSvc.ResumeToDraft(draft.Id);
        Assert.Equal(ReturnStatus.Draft, retSvc.GetById(draft.Id)!.Status);

        retSvc.UpdateDraft(
            draft.Id, new DateTime(2026, 4, 3), mainWhId, "ویرایش پیش‌نویس", "توضیح جدید",
            new[] { new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 2m, 1_000_000m) },
            0m, 0m, 0m, 0m, null);

        retSvc.Confirm(draft.Id);
        Assert.Equal(17m, GetStock(product.Id));

        Assert.Throws<InvalidOperationException>(() => retSvc.UpdateDraft(
            draft.Id, new DateTime(2026, 4, 3), mainWhId, "تغییر غیرمجاز", null,
            new[] { new SalesReturnLineInput(srcLine.SalesInvoiceLineId, product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m, null));
    }
}
