using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public class SalesService
{
    private readonly string _dbPath;
    public SalesService(string dbPath) => _dbPath = dbPath;

    public List<SalesInvoice> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.SalesInvoices.Include(s => s.Customer).Include(s => s.Lines).ThenInclude(l => l.Product)
            .Where(s => s.FiscalYearId == fiscalYearId)
            .OrderByDescending(s => s.Date).ThenByDescending(s => s.InvoiceNumber).ToList();
    }

    public SalesInvoice Create(int fiscalYearId, DateTime date, int customerId, InvoiceType type, int cashAccountId,
        IReadOnlyList<(int ProductId, decimal Qty, decimal UnitPrice)> items, decimal discount, decimal taxRate, decimal shipping)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var stockMap = db.InventoryMovements.ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));
        decimal StockOf(int pid) => stockMap.TryGetValue(pid, out var s) ? s : 0m;

        var customer = db.Customers.First(c => c.Id == customerId);
        var cash = db.TreasuryAccounts.First(t => t.Id == cashAccountId);
        var salesAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4100");
        var arAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");
        var taxAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5400");
        var cogsAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5100");
        var shippingAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");

        var invoiceNumber = db.SalesInvoices.Max(s => (int?)s.InvoiceNumber) + 1 ?? 1;

        var invoice = new SalesInvoice
        {
            InvoiceNumber = invoiceNumber, Date = date, CustomerId = customerId, Type = type,
            Status = InvoiceStatus.Confirmed, CashAccountId = cashAccountId, FiscalYearId = fiscalYearId,
            Discount = discount, TaxRate = taxRate, ShippingCost = shipping,
        };

        var subTotal = 0m;
        foreach (var (productId, qty, unitPrice) in items)
        {
            if (qty <= 0m) throw new InvalidOperationException("تعداد باید بیشتر از صفر باشد.");
            if (unitPrice < 0m) throw new InvalidOperationException("قیمت واحد نمی‌تواند منفی باشد.");
            var product = db.Products.First(p => p.Id == productId);
            if (product.TrackInventory && StockOf(product.Id) < qty)
                throw new InvalidOperationException($"موجودی کافی برای '{product.Name}' نیست.");
            invoice.Lines.Add(new SalesInvoiceLine { ProductId = productId, Quantity = qty, UnitPrice = unitPrice });
            subTotal += qty * unitPrice;
        }

        var taxAmount = AccountingEngine.Round(subTotal * taxRate / 100m);
        invoice.TaxAmount = taxAmount;
        db.SalesInvoices.Add(invoice);
        db.SaveChanges();

        var total = invoice.Total;
        if (discount < 0m) throw new InvalidOperationException("تخفیف نمی‌تواند منفی باشد.");
        if (total < 0m) throw new InvalidOperationException("مبلغ کل فاکتور نمی‌تواند منفی باشد.");
        var netSales = subTotal - discount;
        var journal = new List<AccountingEngine.JournalLine>();
        var debitAccountId = type == InvoiceType.Cash ? cash.LedgerAccountId : arAccount.Id;
        var saleLabel = type == InvoiceType.Cash ? "فروش نقدی" : "فروش نسیه";
        if (total > 0m)
            journal.Add(new(debitAccountId, total, 0m, $"{saleLabel} به {customer.Name} - فاکتور {invoiceNumber}"));
        if (netSales > 0m)
            journal.Add(new(salesAccount.Id, 0m, netSales, $"{saleLabel} به {customer.Name} - فاکتور {invoiceNumber}"));
        else if (netSales < 0m)
            journal.Add(new(salesAccount.Id, Math.Abs(netSales), 0m, $"تخفیف {saleLabel} به {customer.Name} - فاکتور {invoiceNumber}"));
        if (taxAmount > 0m)
            journal.Add(new(taxAccount.Id, 0m, taxAmount, $"مالیات بر ارزش افزوده فاکتور {invoiceNumber}"));
        if (shipping > 0m)
            journal.Add(new(shippingAccount.Id, 0m, shipping, $"هزینه ارسال فاکتور {invoiceNumber}"));

        var cogs = 0m;
        foreach (var line in invoice.Lines)
        {
            var product = db.Products.First(p => p.Id == line.ProductId);
            if (product.TrackInventory)
            {
                var cost = InventoryService.GetIssueCost(product, line.Quantity);
                cogs += cost;
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id, Type = InventoryMovementType.Issue, Quantity = line.Quantity,
                    UnitPrice = product.AverageCost, Date = date,
                    Description = $"فروش - فاکتور {invoiceNumber}", ReferenceType = "SalesInvoice", ReferenceId = invoice.Id,
                });
            }
        }
        if (cogs > 0m)
        {
            var inventoryAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1310");
            journal.Add(new(cogsAccount.Id, cogs, 0m, $"بهای تمام‌شده کالای فروش رفته - فاکتور {invoiceNumber}"));
            journal.Add(new(inventoryAccount.Id, 0m, cogs, $"کاهش موجودی کالا - فاکتور {invoiceNumber}"));
        }

        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند فروش - فاکتور {invoiceNumber}", fiscalYearId, journal, isAutomatic: true, "SalesInvoice", invoice.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return invoice;
    }

    public void Cancel(int invoiceId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var invoice = db.SalesInvoices.Include(s => s.Lines).First(s => s.Id == invoiceId);
        if (invoice.Status != InvoiceStatus.Confirmed)
            throw new InvalidOperationException("این فاکتور قبلاً لغو شده است.");
        if (db.Receipts.Any(r => r.SalesInvoiceId == invoiceId))
            throw new InvalidOperationException("برای فاکتورهایی که پرداخت دارند امکان لغو نیست.");

        var doc = db.Documents.Include(d => d.Lines)
            .FirstOrDefault(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == invoice.Id);
        if (doc is not null && !db.Documents.Any(d => d.ReversalOfDocumentId == doc.Id))
        {
            var engine = new AccountingEngine();
            var number = db.Documents.Where(d => d.FiscalYearId == invoice.FiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
            var reversal = engine.CreateReversal(doc, number, DateTime.Today);
            db.Documents.Add(reversal);
        }

        foreach (var line in invoice.Lines)
        {
            var product = db.Products.First(p => p.Id == line.ProductId);
            if (product.TrackInventory)
            {
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id, Type = InventoryMovementType.Receipt, Quantity = line.Quantity,
                    UnitPrice = product.AverageCost, Date = DateTime.Today,
                    Description = $"لغو فروش - فاکتور {invoice.InvoiceNumber}", ReferenceType = "SalesInvoiceCancel", ReferenceId = invoice.Id,
                });
            }
        }

        invoice.Status = InvoiceStatus.Cancelled;
        db.SaveChanges();
        tx.Commit();
    }

    public void AddPayment(int invoiceId, DateTime date, int treasuryAccountId, decimal amount, ReceiptPaymentType type, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ دریافت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var invoice = db.SalesInvoices.Include(s => s.Customer).First(s => s.Id == invoiceId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var arAccount = db.Accounts.First(a => a.FiscalYearId == invoice.FiscalYearId && a.Code == "1210");

        var number = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var receipt = new Receipt
        {
            ReceiptNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, CustomerId = invoice.CustomerId, SalesInvoiceId = invoiceId,
            FiscalYearId = invoice.FiscalYearId,
        };
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, $"دریافت از {invoice.Customer.Name} - فاکتور {invoice.InvoiceNumber}"),
            new(arAccount.Id, 0m, amount, $"دریافت از {invoice.Customer.Name} - فاکتور {invoice.InvoiceNumber}"),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == invoice.FiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند دریافت - فاکتور {invoice.InvoiceNumber}", invoice.FiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
    }
}

public class PurchaseService
{
    private readonly string _dbPath;
    public PurchaseService(string dbPath) => _dbPath = dbPath;

    public List<PurchaseInvoice> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PurchaseInvoices.Include(p => p.Supplier).Include(p => p.Lines).ThenInclude(l => l.Product)
            .Where(p => p.FiscalYearId == fiscalYearId)
            .OrderByDescending(p => p.Date).ThenByDescending(p => p.InvoiceNumber).ToList();
    }

    public PurchaseInvoice Create(int fiscalYearId, DateTime date, int supplierId, InvoiceType type, int cashAccountId,
        IReadOnlyList<(int ProductId, decimal Qty, decimal UnitPrice)> items, decimal shipping)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var stockMap = db.InventoryMovements.ToList()
            .GroupBy(m => m.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity));

        var supplier = db.Suppliers.First(s => s.Id == supplierId);
        var cash = db.TreasuryAccounts.First(t => t.Id == cashAccountId);
        var inventoryAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1310");
        var apAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");
        var shippingAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");

        var invoiceNumber = db.PurchaseInvoices.Max(p => (int?)p.InvoiceNumber) + 1 ?? 1;

        var invoice = new PurchaseInvoice
        {
            InvoiceNumber = invoiceNumber, Date = date, SupplierId = supplierId, Type = type,
            Status = InvoiceStatus.Confirmed, CashAccountId = cashAccountId, FiscalYearId = fiscalYearId,
            ShippingCost = shipping,
        };

        var subTotal = 0m;
        foreach (var (productId, qty, unitPrice) in items)
        {
            if (qty <= 0m) throw new InvalidOperationException("تعداد باید بیشتر از صفر باشد.");
            if (unitPrice < 0m) throw new InvalidOperationException("قیمت واحد نمی‌تواند منفی باشد.");
            invoice.Lines.Add(new PurchaseInvoiceLine { ProductId = productId, Quantity = qty, UnitPrice = unitPrice });
            subTotal += qty * unitPrice;
        }
        db.PurchaseInvoices.Add(invoice);
        db.SaveChanges();

        var total = invoice.Total;
        var journal = new List<AccountingEngine.JournalLine>();
        journal.Add(new(inventoryAccount.Id, subTotal, 0m, $"خرید کالا از {supplier.Name} - فاکتور {invoiceNumber}"));
        if (shipping > 0m) journal.Add(new(shippingAccount.Id, shipping, 0m, $"هزینه حمل خرید - فاکتور {invoiceNumber}"));
        if (type == InvoiceType.Cash)
        {
            journal.Add(new(cash.LedgerAccountId, 0m, total, $"خرید نقدی از {supplier.Name} - فاکتور {invoiceNumber}"));
        }
        else
        {
            journal.Add(new(apAccount.Id, 0m, total, $"خرید نسیه از {supplier.Name} - فاکتور {invoiceNumber}"));
        }

        foreach (var line in invoice.Lines)
        {
            var product = db.Products.First(p => p.Id == line.ProductId);
            if (product.TrackInventory)
            {
                stockMap.TryGetValue(product.Id, out var currentStock);
                InventoryService.ApplyReceipt(product, line.Quantity, line.UnitPrice, currentStock);
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id, Type = InventoryMovementType.Receipt, Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice, Date = date,
                    Description = $"خرید - فاکتور {invoiceNumber}", ReferenceType = "PurchaseInvoice", ReferenceId = invoice.Id,
                });
            }
            product.LastPurchasePrice = line.UnitPrice;
        }

        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند خرید - فاکتور {invoiceNumber}", fiscalYearId, journal, isAutomatic: true, "PurchaseInvoice", invoice.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        tx.Commit();
        return invoice;
    }

    public void AddPayment(int invoiceId, DateTime date, int treasuryAccountId, decimal amount, ReceiptPaymentType type, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ پرداخت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var invoice = db.PurchaseInvoices.Include(p => p.Supplier).First(p => p.Id == invoiceId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var apAccount = db.Accounts.First(a => a.FiscalYearId == invoice.FiscalYearId && a.Code == "2111");

        var number = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var payment = new Payment
        {
            PaymentNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, SupplierId = invoice.SupplierId, PurchaseInvoiceId = invoiceId,
            FiscalYearId = invoice.FiscalYearId,
        };
        db.Payments.Add(payment);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(apAccount.Id, amount, 0m, $"پرداخت به {invoice.Supplier.Name} - فاکتور {invoice.InvoiceNumber}"),
            new(treasury.LedgerAccountId, 0m, amount, $"پرداخت به {invoice.Supplier.Name} - فاکتور {invoice.InvoiceNumber}"),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == invoice.FiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند پرداخت - فاکتور {invoice.InvoiceNumber}", invoice.FiscalYearId, journal, isAutomatic: true, "Payment", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
    }
}

public class TreasuryService
{
    private readonly string _dbPath;
    public TreasuryService(string dbPath) => _dbPath = dbPath;

    public List<TreasuryAccount> GetAccounts()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();
    }

    public List<(TreasuryAccount Account, decimal Balance)> GetAccountsWithBalances(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var accounts = db.TreasuryAccounts.Include(t => t.LedgerAccount).ToList();
        var lines = db.DocumentLines
            .Where(l => l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted)
            .ToList();
        return accounts.Select(t =>
        {
            var net = lines.Where(l => l.AccountId == t.LedgerAccountId).Sum(l => l.Debit - l.Credit);
            return (t, t.OpeningBalance + net);
        }).ToList();
    }

    public List<Receipt> GetReceipts(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Receipts.Include(r => r.TreasuryAccount).Include(r => r.Customer)
            .Where(r => r.FiscalYearId == fiscalYearId).OrderByDescending(r => r.Date).ToList();
    }

    public List<Payment> GetPayments(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Payments.Include(p => p.TreasuryAccount).Include(p => p.Supplier)
            .Where(p => p.FiscalYearId == fiscalYearId).OrderByDescending(p => p.Date).ToList();
    }

    public Receipt CreateGeneralReceipt(int fiscalYearId, DateTime date, int treasuryAccountId, decimal amount,
        ReceiptPaymentType type, string description, int? customerId)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ دریافت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var otherAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4200");

        var number = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;
        var receipt = new Receipt
        {
            ReceiptNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, CustomerId = customerId, FiscalYearId = fiscalYearId,
        };
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, description),
            new(otherAccount.Id, 0m, amount, description),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند دریافت عمومی {number}", fiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return receipt;
    }

    public Payment CreateGeneralPayment(int fiscalYearId, DateTime date, int treasuryAccountId, decimal amount,
        ReceiptPaymentType type, string description, int? supplierId)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ پرداخت باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);
        var otherAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");

        var number = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var payment = new Payment
        {
            PaymentNumber = number, Date = date, TreasuryAccountId = treasuryAccountId, Amount = amount,
            Type = type, Description = description, SupplierId = supplierId, FiscalYearId = fiscalYearId,
        };
        db.Payments.Add(payment);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(otherAccount.Id, amount, 0m, description),
            new(treasury.LedgerAccountId, 0m, amount, description),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند پرداخت عمومی {number}", fiscalYearId, journal, isAutomatic: true, "Payment", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return payment;
    }

    public void Transfer(int fiscalYearId, DateTime date, int fromAccountId, int toAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ انتقال باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var from = db.TreasuryAccounts.First(t => t.Id == fromAccountId);
        var to = db.TreasuryAccounts.First(t => t.Id == toAccountId);
        if (from.LedgerAccountId == to.LedgerAccountId)
            throw new InvalidOperationException("حساب مبدا و مقصد باید متفاوت باشند.");

        var paymentNumber = db.Payments.Max(p => (int?)p.PaymentNumber) + 1 ?? 1;
        var receiptNumber = db.Receipts.Max(r => (int?)r.ReceiptNumber) + 1 ?? 1;

        var payment = new Payment
        {
            PaymentNumber = paymentNumber, Date = date, TreasuryAccountId = fromAccountId, Amount = amount,
            Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال وجه به {to.Name}: {description}",
            FiscalYearId = fiscalYearId,
        };
        var receipt = new Receipt
        {
            ReceiptNumber = receiptNumber, Date = date, TreasuryAccountId = toAccountId, Amount = amount,
            Type = ReceiptPaymentType.BankTransfer, Description = $"انتقال وجه از {from.Name}: {description}",
            FiscalYearId = fiscalYearId,
        };
        db.Payments.Add(payment);
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(to.LedgerAccountId, amount, 0m, description),
            new(from.LedgerAccountId, 0m, amount, description),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"انتقال وجه: {description}", fiscalYearId, journal, isAutomatic: true, "Transfer", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
    }
}

public class InventoryItemService
{
    private readonly string _dbPath;
    public InventoryItemService(string dbPath) => _dbPath = dbPath;

    public List<Product> GetProducts()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Products.Include(p => p.Category).Include(p => p.InventoryAccount).OrderBy(p => p.Code).ToList();
    }

    public List<(Product Product, decimal Stock)> GetProductsWithStock()
    {
        using var db = new NovinDbContext(_dbPath);
        var products = db.Products.Include(p => p.Category).Include(p => p.InventoryAccount).OrderBy(p => p.Code).ToList();
        var movements = db.InventoryMovements.ToList();
        return products.Select(p =>
        {
            var stock = movements.Where(m => m.ProductId == p.Id)
                .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
            return (p, stock);
        }).ToList();
    }

    public List<ProductCategory> GetCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.ProductCategories.OrderBy(c => c.Name).ToList();
    }

    public Product AddProduct(int fiscalYearId, string code, string name, string? barcode, int? categoryId, string unitName, decimal salesPrice, decimal minimumStock)
    {
        using var db = new NovinDbContext(_dbPath);
        if (db.Products.Any(p => p.Code == code))
            throw new InvalidOperationException("کد کالا تکراری است.");
        var invAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1310");
        var product = new Product
        {
            Code = code, Name = name, Barcode = barcode, CategoryId = categoryId, UnitName = unitName,
            SalesPrice = salesPrice, MinimumStock = minimumStock, InventoryAccountId = invAccount.Id, TrackInventory = true,
        };
        db.Products.Add(product);
        db.SaveChanges();
        return product;
    }

    public void StockAdjustment(int fiscalYearId, DateTime date, int productId, decimal quantity, decimal unitCost, bool isReceipt, string description)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var product = db.Products.First(p => p.Id == productId);
        var inventoryAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1310");
        var adjustmentAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");

        var currentStock = db.InventoryMovements.Where(m => m.ProductId == productId).ToList()
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);

        var movement = new InventoryMovement
        {
            ProductId = productId, Type = isReceipt ? InventoryMovementType.Receipt : InventoryMovementType.Issue,
            Quantity = quantity, UnitPrice = unitCost, Date = date, Description = description,
            ReferenceType = "Adjustment",
        };
        db.InventoryMovements.Add(movement);
        db.SaveChanges();

        var value = AccountingEngine.Round(quantity * unitCost);
        var journal = new List<AccountingEngine.JournalLine>();
        if (isReceipt)
        {
            InventoryService.ApplyReceipt(product, quantity, unitCost, currentStock);
            journal.Add(new(inventoryAccount.Id, value, 0m, description));
            journal.Add(new(adjustmentAccount.Id, 0m, value, description));
        }
        else
        {
            if (currentStock < quantity)
                throw new InvalidOperationException($"موجودی کافی برای '{product.Name}' جهت حواله نیست.");
            var cost = InventoryService.GetIssueCost(product, quantity);
            journal.Add(new(adjustmentAccount.Id, cost, 0m, description));
            journal.Add(new(inventoryAccount.Id, 0m, cost, description));
        }

        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"اصلاح موجودی: {description}", fiscalYearId, journal, isAutomatic: true, "Adjustment", movement.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
    }

    public List<InventoryMovement> GetMovements(int productId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.InventoryMovements.Where(m => m.ProductId == productId).OrderByDescending(m => m.Date).ToList();
    }

    public List<(Product Product, decimal Stock, decimal Value)> GetLowStock()
    {
        using var db = new NovinDbContext(_dbPath);
        var products = db.Products.ToList();
        var movements = db.InventoryMovements.ToList();
        decimal StockOf(int pid) => movements.Where(m => m.ProductId == pid)
            .Sum(m => m.Type == InventoryMovementType.Receipt ? m.Quantity : -m.Quantity);
        return products
            .Where(p => p.TrackInventory && StockOf(p.Id) <= p.MinimumStock)
            .Select(p => (p, StockOf(p.Id), StockOf(p.Id) * p.AverageCost)).ToList();
    }
}

public class ExpenseIncomeService
{
    private readonly string _dbPath;
    public ExpenseIncomeService(string dbPath) => _dbPath = dbPath;

    public List<ExpenseCategory> GetExpenseCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.ExpenseCategories.Include(c => c.LedgerAccount).OrderBy(c => c.Name).ToList();
    }

    public List<IncomeCategory> GetIncomeCategories()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.IncomeCategories.Include(c => c.LedgerAccount).OrderBy(c => c.Name).ToList();
    }

    public List<Expense> GetExpenses(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Expenses.Include(e => e.Category).Include(e => e.TreasuryAccount)
            .Where(e => e.FiscalYearId == fiscalYearId)
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.ExpenseNumber).ToList();
    }

    public List<Income> GetIncomes(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Incomes.Include(i => i.Category).Include(i => i.TreasuryAccount)
            .Where(i => i.FiscalYearId == fiscalYearId)
            .OrderByDescending(i => i.Date).ThenByDescending(i => i.IncomeNumber).ToList();
    }

    public ExpenseCategory AddExpenseCategory(int fiscalYearId, string name)
    {
        using var db = new NovinDbContext(_dbPath);
        var expenseAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "5200");
        var cat = new ExpenseCategory { Name = name, LedgerAccountId = expenseAccount.Id };
        db.ExpenseCategories.Add(cat);
        db.SaveChanges();
        return cat;
    }

    public IncomeCategory AddIncomeCategory(int fiscalYearId, string name)
    {
        using var db = new NovinDbContext(_dbPath);
        var incomeAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "4200");
        var cat = new IncomeCategory { Name = name, LedgerAccountId = incomeAccount.Id };
        db.IncomeCategories.Add(cat);
        db.SaveChanges();
        return cat;
    }

    public Expense CreateExpense(int fiscalYearId, DateTime date, int categoryId, int treasuryAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ هزینه باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var category = db.ExpenseCategories.Include(c => c.LedgerAccount).First(c => c.Id == categoryId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);

        var number = db.Expenses.Max(e => (int?)e.ExpenseNumber) + 1 ?? 1;
        var expense = new Expense
        {
            ExpenseNumber = number, Date = date, CategoryId = categoryId, TreasuryAccountId = treasuryAccountId,
            Amount = amount, Description = description, FiscalYearId = fiscalYearId,
        };
        db.Expenses.Add(expense);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(category.LedgerAccountId, amount, 0m, description),
            new(treasury.LedgerAccountId, 0m, amount, description),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند هزینه {number}", fiscalYearId, journal, isAutomatic: true, "Expense", expense.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return expense;
    }

    public Income CreateIncome(int fiscalYearId, DateTime date, int categoryId, int treasuryAccountId, decimal amount, string description)
    {
        if (amount <= 0m) throw new InvalidOperationException("مبلغ درآمد باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var engine = new AccountingEngine();
        var category = db.IncomeCategories.Include(c => c.LedgerAccount).First(c => c.Id == categoryId);
        var treasury = db.TreasuryAccounts.First(t => t.Id == treasuryAccountId);

        var number = db.Incomes.Max(i => (int?)i.IncomeNumber) + 1 ?? 1;
        var income = new Income
        {
            IncomeNumber = number, Date = date, CategoryId = categoryId, TreasuryAccountId = treasuryAccountId,
            Amount = amount, Description = description, FiscalYearId = fiscalYearId,
        };
        db.Incomes.Add(income);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(treasury.LedgerAccountId, amount, 0m, description),
            new(category.LedgerAccountId, 0m, amount, description),
        };
        var docNumber = db.Documents.Where(d => d.FiscalYearId == fiscalYearId).Max(d => (int?)d.DocumentNumber) + 1 ?? 1;
        var doc = engine.CreateDocument(docNumber, date, $"سند درآمد {number}", fiscalYearId, journal, isAutomatic: true, "Income", income.Id);
        db.Documents.Add(doc);
        db.SaveChanges();
        tx.Commit();
        return income;
    }
}

public class CheckService
{
    private readonly string _dbPath;
    public CheckService(string dbPath) => _dbPath = dbPath;

    public List<Check> GetAll(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Checks.Include(c => c.Customer).Include(c => c.Supplier).Include(c => c.TreasuryAccount)
            .Where(c => c.FiscalYearId == fiscalYearId).OrderBy(c => c.DueDate).ToList();
    }

    public Check CreateReceived(int fiscalYearId, DateTime issueDate, DateTime dueDate, string checkNumber,
        string? bankName, decimal amount, int customerId, string? description)
    {
        if (string.IsNullOrWhiteSpace(checkNumber)) throw new InvalidOperationException("شماره چک الزامی است.");
        if (amount <= 0m) throw new InvalidOperationException("مبلغ چک باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        var customer = db.Customers.First(c => c.Id == customerId);
        var check = new Check
        {
            Type = CheckType.Received, Status = CheckStatus.InHand, CheckNumber = checkNumber, BankName = bankName,
            Amount = amount, IssueDate = issueDate, DueDate = dueDate, CustomerId = customerId, Description = description,
            FiscalYearId = fiscalYearId,
        };
        db.Checks.Add(check);
        db.SaveChanges();
        return check;
    }

    public Check CreatePayable(int fiscalYearId, DateTime issueDate, DateTime dueDate, string checkNumber,
        string? bankName, decimal amount, int supplierId, string? description)
    {
        if (string.IsNullOrWhiteSpace(checkNumber)) throw new InvalidOperationException("شماره چک الزامی است.");
        if (amount <= 0m) throw new InvalidOperationException("مبلغ چک باید بیشتر از صفر باشد.");
        using var db = new NovinDbContext(_dbPath);
        var supplier = db.Suppliers.First(s => s.Id == supplierId);
        var check = new Check
        {
            Type = CheckType.Payable, Status = CheckStatus.InHand, CheckNumber = checkNumber, BankName = bankName,
            Amount = amount, IssueDate = issueDate, DueDate = dueDate, SupplierId = supplierId, Description = description,
            FiscalYearId = fiscalYearId,
        };
        db.Checks.Add(check);
        db.SaveChanges();
        return check;
    }

    public void Deposit(int checkId, int treasuryAccountId)
    {
        using var db = new NovinDbContext(_dbPath);
        var check = db.Checks.First(c => c.Id == checkId);
        if (check.Type != CheckType.Received || check.Status != CheckStatus.InHand)
            throw new InvalidOperationException("این چک قابل واریز به بانک نیست.");
        check.Status = CheckStatus.Deposited;
        check.TreasuryAccountId = treasuryAccountId;
        db.SaveChanges();
    }

    public void MarkCleared(int checkId)
    {
        using var db = new NovinDbContext(_dbPath);
        var check = db.Checks.First(c => c.Id == checkId);
        if (check.Status != CheckStatus.Deposited && check.Status != CheckStatus.InHand)
            throw new InvalidOperationException("این چک قابل وصول نیست.");
        check.Status = CheckStatus.Cleared;
        db.SaveChanges();
    }

    public void MarkReturned(int checkId)
    {
        using var db = new NovinDbContext(_dbPath);
        var check = db.Checks.First(c => c.Id == checkId);
        if (check.Type != CheckType.Received)
            throw new InvalidOperationException("چک پرداختنی برگشت نمی‌خورد.");
        check.Status = CheckStatus.Returned;
        db.SaveChanges();
    }

    public List<Check> GetDueSoon(int fiscalYearId, int daysAhead = 7)
    {
        using var db = new NovinDbContext(_dbPath);
        var cutoff = DateTime.Today.AddDays(daysAhead);
        return db.Checks.Where(c => c.FiscalYearId == fiscalYearId && c.DueDate <= cutoff && c.Status == CheckStatus.InHand).ToList();
    }
}

public class ReportService
{
    private readonly string _dbPath;
    public ReportService(string dbPath) => _dbPath = dbPath;

    public record LedgerRow(DateTime Date, int DocNumber, string Description, decimal Debit, decimal Credit, decimal Balance);

    public List<LedgerRow> GetGeneralLedger(int fiscalYearId, int accountId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var account = db.Accounts.First(a => a.Id == accountId);
        var lines = db.DocumentLines.Include(l => l.Document)
            .Where(l => l.AccountId == accountId && l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted)
            .OrderBy(l => l.Document!.Date).ThenBy(l => l.Document!.DocumentNumber).ToList();

        if (from.HasValue) lines = lines.Where(l => l.Document!.Date >= from.Value).ToList();
        if (to.HasValue) lines = lines.Where(l => l.Document!.Date <= to.Value).ToList();

        var rows = new List<LedgerRow>();
        var isDebitNature = AccountingEngine.IsDebitNature(account);
        decimal balance = isDebitNature
            ? account.OpeningDebit - account.OpeningCredit
            : account.OpeningCredit - account.OpeningDebit;
        foreach (var line in lines)
        {
            balance += isDebitNature ? line.Debit - line.Credit : line.Credit - line.Debit;
            rows.Add(new LedgerRow(line.Document!.Date, line.Document.DocumentNumber, line.Description, line.Debit, line.Credit, balance));
        }
        return rows;
    }

    public record ProfitLossRow(string Label, decimal Amount);

    public List<ProfitLossRow> GetProfitAndLoss(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted).ToList();

        decimal SumBy(AccountType type, string? codeStart = null)
        {
            decimal total = 0m;
            foreach (var g in lines.Where(l => l.Account!.Type == type).GroupBy(l => l.Account!.Code))
            {
                if (codeStart != null && !g.Key.StartsWith(codeStart)) continue;
                var d = g.Sum(x => x.Debit);
                var c = g.Sum(x => x.Credit);
                total += type == AccountType.Revenue ? c - d : d - c;
            }
            return total;
        }

        var revenue = SumBy(AccountType.Revenue);
        var cogs = SumBy(AccountType.Expense, "5100");
        var operating = SumBy(AccountType.Expense, "52");
        var financial = SumBy(AccountType.Expense, "53");
        var grossProfit = revenue - cogs;
        var netProfit = grossProfit - operating - financial;

        return new List<ProfitLossRow>
        {
            new("درآمد فروش", revenue),
            new("بهای تمام‌شده کالای فروش رفته", -cogs),
            new("سود ناخالص", grossProfit),
            new("هزینه‌های عملیاتی", -operating),
            new("سود عملیاتی", grossProfit - operating),
            new("هزینه‌های مالی", -financial),
            new("سود خالص", netProfit),
        };
    }

    public record BalanceSheetRow(string Code, string Name, decimal Amount);

    public (List<BalanceSheetRow> Assets, List<BalanceSheetRow> Liabilities, List<BalanceSheetRow> Equity, decimal NetProfit) GetBalanceSheet(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        var lines = db.DocumentLines.Include(l => l.Account)
            .Where(l => l.Document!.FiscalYearId == fiscalYearId && l.Document!.Status == DocumentStatus.Posted).ToList();
        var accounts = db.Accounts.Where(a => a.FiscalYearId == fiscalYearId && !a.IsGroup).ToList();

        var assets = new List<BalanceSheetRow>();
        var liabilities = new List<BalanceSheetRow>();
        var equity = new List<BalanceSheetRow>();

        foreach (var account in accounts)
        {
            decimal debit = account.OpeningDebit, credit = account.OpeningCredit;
            foreach (var l in lines.Where(l => l.AccountId == account.Id))
            {
                debit += l.Debit;
                credit += l.Credit;
            }
            var net = debit - credit;
            if (net == 0m && account.OpeningDebit == 0m && account.OpeningCredit == 0m) continue;

            var row = new BalanceSheetRow(account.Code, account.Name, Math.Abs(net));
            switch (account.Type)
            {
                case AccountType.Asset when net > 0: assets.Add(row); break;
                case AccountType.Liability when net < 0: liabilities.Add(row); break;
                case AccountType.Equity when net < 0: equity.Add(row); break;
            }
        }

        var revenueTotal = lines.Where(l => l.Account!.Type == AccountType.Revenue).Sum(l => l.Credit - l.Debit);
        var expenseTotal = lines.Where(l => l.Account!.Type == AccountType.Expense).Sum(l => l.Debit - l.Credit);
        var netProfit = revenueTotal - expenseTotal;

        return (assets, liabilities, equity, netProfit);
    }
}
