using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public class AccountDialog : SimpleInputWindow
{
    public string AccountCode { get; private set; } = "";
    public string AccountName { get; private set; } = "";
    public AccountType AccountType { get; private set; } = AccountType.Asset;
    public bool IsGroup { get; private set; }

    public AccountDialog() : base("حساب جدید")
    {
        AddTextBox("کد حساب");
        AddTextBox("نام حساب");
        AddCombo("نوع حساب", new[] { "دارایی", "بدهی", "حقوق صاحبان سهام", "درآمد", "هزینه" });
        AddCombo("نوع رکورد", new[] { "گروه (سر)", "معین" });
    }

    protected override string? ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(Text(0))) return "کد حساب الزامی است.";
        if (string.IsNullOrWhiteSpace(Text(1))) return "نام حساب الزامی است.";
        if (ComboIndex(2) < 0) return "نوع حساب را انتخاب کنید.";
        if (ComboIndex(3) < 0) return "نوع رکورد را انتخاب کنید.";
        return null;
    }

    protected override void CacheValues()
    {
        AccountCode = Text(0).Trim();
        AccountName = Text(1).Trim();
        AccountType = (AccountType)(ComboIndex(2) + 1);
        IsGroup = ComboIndex(3) == 0;
    }
}

public class CustomerDialog : SimpleInputWindow
{
    public string Code { get; private set; } = "";
    public new string Name { get; private set; } = "";
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public decimal CreditLimit { get; private set; }

    public CustomerDialog() : base("مشتری جدید")
    {
        AddTextBox("کد مشتری");
        AddTextBox("نام مشتری");
        AddTextBox("تلفن");
        AddTextBox("آدرس");
        AddDecimal("سقف اعتبار (ریال)");
    }

    protected override string? ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(Text(0))) return "کد مشتری الزامی است.";
        if (string.IsNullOrWhiteSpace(Text(1))) return "نام مشتری الزامی است.";
        if (!TryGetNonNegativeDecimal(4, allowEmptyAsZero: true, out _)) return "سقف اعتبار نامعتبر است.";
        return null;
    }

    protected override void CacheValues()
    {
        Code = Text(0).Trim();
        Name = Text(1).Trim();
        Phone = string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
        Address = string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
        TryGetNonNegativeDecimal(4, allowEmptyAsZero: true, out var limit);
        CreditLimit = limit;
    }
}

public class SupplierDialog : SimpleInputWindow
{
    public string Code { get; private set; } = "";
    public new string Name { get; private set; } = "";
    public string? Phone { get; private set; }
    public string? Address { get; private set; }

    public SupplierDialog() : base("تامین‌کننده جدید")
    {
        AddTextBox("کد تامین‌کننده");
        AddTextBox("نام تامین‌کننده");
        AddTextBox("تلفن");
        AddTextBox("آدرس");
    }

    protected override string? ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(Text(0))) return "کد تامین‌کننده الزامی است.";
        if (string.IsNullOrWhiteSpace(Text(1))) return "نام تامین‌کننده الزامی است.";
        return null;
    }

    protected override void CacheValues()
    {
        Code = Text(0).Trim();
        Name = Text(1).Trim();
        Phone = string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
        Address = string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
    }
}

public class ProductDialog : SimpleInputWindow
{
    public string Code { get; private set; } = "";
    public new string Name { get; private set; } = "";
    public string? Barcode { get; private set; }
    public int? CategoryId { get; private set; }
    public string UnitName { get; private set; } = "عدد";
    public decimal SalesPrice { get; private set; }
    public decimal MinimumStock { get; private set; }

    private readonly List<ProductCategory> _categories;

    public ProductDialog(List<ProductCategory> categories) : base("کالای جدید")
    {
        _categories = categories;
        AddTextBox("کد کالا");
        AddTextBox("نام کالا");
        AddTextBox("بارکد");
        AddCombo("گروه کالا", categories.Select(c => c.Name).ToList());
        AddTextBox("واحد شمارش", "عدد");
        AddDecimal("قیمت فروش (ریال)");
        AddDecimal("حداقل موجودی");
    }

    protected override string? ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(Text(0))) return "کد کالا الزامی است.";
        if (string.IsNullOrWhiteSpace(Text(1))) return "نام کالا الزامی است.";
        if (string.IsNullOrWhiteSpace(Text(4))) return "واحد شمارش الزامی است.";
        if (!TryGetNonNegativeDecimal(5, allowEmptyAsZero: true, out _)) return "قیمت فروش نامعتبر است.";
        if (!TryGetNonNegativeDecimal(6, allowEmptyAsZero: true, out _)) return "حداقل موجودی نامعتبر است.";
        return null;
    }

    protected override void CacheValues()
    {
        Code = Text(0).Trim();
        Name = Text(1).Trim();
        Barcode = string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
        var catIndex = ComboIndex(3);
        CategoryId = catIndex >= 0 && catIndex < _categories.Count ? _categories[catIndex].Id : null;
        UnitName = Text(4).Trim();
        TryGetNonNegativeDecimal(5, allowEmptyAsZero: true, out var salesPrice);
        TryGetNonNegativeDecimal(6, allowEmptyAsZero: true, out var minStock);
        SalesPrice = salesPrice;
        MinimumStock = minStock;
    }
}

public class StockAdjustmentDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int ProductId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public bool IsReceipt { get; private set; }
    public string Description { get; private set; } = "";

    private readonly List<Product> _products;

    public StockAdjustmentDialog(List<Product> products) : base("اصلاح موجودی انبار")
    {
        _products = products;
        AddDate("تاریخ");
        AddCombo("کالا", products.Select(p => p.Name).ToList());
        AddDecimal("تعداد");
        AddDecimal("قیمت واحد (ریال)");
        AddCombo("نوع", new[] { "افزایش موجودی (رسید)", "کاهش موجودی (حواله)" });
        AddTextBox("شرح");
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _products.Count) return "کالا را انتخاب کنید.";
        if (!TryGetPositiveDecimal(2, out _)) return "تعداد باید عدد مثبت باشد.";
        if (!TryGetNonNegativeDecimal(3, allowEmptyAsZero: false, out _)) return "قیمت واحد نامعتبر است.";
        if (ComboIndex(4) < 0) return "نوع اصلاح را انتخاب کنید.";
        if (string.IsNullOrWhiteSpace(Text(5))) return "شرح اصلاح موجودی الزامی است.";
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        ProductId = _products[ComboIndex(1)].Id;
        TryGetPositiveDecimal(2, out var qty);
        TryGetNonNegativeDecimal(3, allowEmptyAsZero: false, out var unitCost);
        Quantity = qty;
        UnitCost = unitCost;
        IsReceipt = ComboIndex(4) == 0;
        Description = Text(5).Trim();
    }
}

public class ExpenseCategoryDialog : SimpleInputWindow
{
    public new string Name { get; private set; } = "";

    public ExpenseCategoryDialog() : base("گروه هزینه جدید") => AddTextBox("نام گروه هزینه");

    protected override string? ValidateInput() =>
        string.IsNullOrWhiteSpace(Text(0)) ? "نام گروه هزینه الزامی است." : null;

    protected override void CacheValues() => Name = Text(0).Trim();
}

public class IncomeCategoryDialog : SimpleInputWindow
{
    public new string Name { get; private set; } = "";

    public IncomeCategoryDialog() : base("گروه درآمد جدید") => AddTextBox("نام گروه درآمد");

    protected override string? ValidateInput() =>
        string.IsNullOrWhiteSpace(Text(0)) ? "نام گروه درآمد الزامی است." : null;

    protected override void CacheValues() => Name = Text(0).Trim();
}

public class ExpenseDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int CategoryId { get; private set; }
    public int AccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";

    private readonly List<ExpenseCategory> _categories;
    private readonly List<TreasuryAccount> _accounts;

    public ExpenseDialog(List<ExpenseCategory> categories, List<TreasuryAccount> accounts) : base("ثبت هزینه")
    {
        _categories = categories;
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("گروه هزینه", categories.Select(c => c.Name).ToList());
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _categories.Count) return "گروه هزینه را انتخاب کنید.";
        if (ComboIndex(2) < 0 || ComboIndex(2) >= _accounts.Count) return "صندوق/بانک را انتخاب کنید.";
        if (!TryGetPositiveDecimal(3, out _)) return "مبلغ هزینه باید عدد مثبت باشد.";
        if (string.IsNullOrWhiteSpace(Text(4))) return "شرح هزینه الزامی است.";
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        CategoryId = _categories[ComboIndex(1)].Id;
        AccountId = _accounts[ComboIndex(2)].Id;
        TryGetPositiveDecimal(3, out var amount);
        Amount = amount;
        Description = Text(4).Trim();
    }
}

public class IncomeDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int CategoryId { get; private set; }
    public int AccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";

    private readonly List<IncomeCategory> _categories;
    private readonly List<TreasuryAccount> _accounts;

    public IncomeDialog(List<IncomeCategory> categories, List<TreasuryAccount> accounts) : base("ثبت درآمد")
    {
        _categories = categories;
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("گروه درآمد", categories.Select(c => c.Name).ToList());
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _categories.Count) return "گروه درآمد را انتخاب کنید.";
        if (ComboIndex(2) < 0 || ComboIndex(2) >= _accounts.Count) return "صندوق/بانک را انتخاب کنید.";
        if (!TryGetPositiveDecimal(3, out _)) return "مبلغ درآمد باید عدد مثبت باشد.";
        if (string.IsNullOrWhiteSpace(Text(4))) return "شرح درآمد الزامی است.";
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        CategoryId = _categories[ComboIndex(1)].Id;
        AccountId = _accounts[ComboIndex(2)].Id;
        TryGetPositiveDecimal(3, out var amount);
        Amount = amount;
        Description = Text(4).Trim();
    }
}

public class ReceiptDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int AccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";
    public int? CustomerId { get; private set; }
    public int? SalesInvoiceId { get; private set; }
    public ReceiptPaymentType PaymentType { get; private set; } = ReceiptPaymentType.Cash;
    public PosTerminal? SelectedPosTerminal { get; private set; }

    private readonly List<TreasuryAccount> _accounts;
    private readonly List<Customer> _customers;
    private readonly List<SalesInvoice> _invoices;
    private readonly List<PosTerminal> _posTerminals;

    public ReceiptDialog(
        List<TreasuryAccount> accounts,
        List<Customer>? customers = null,
        List<SalesInvoice>? invoices = null,
        List<PosTerminal>? posTerminals = null) : base("دریافت جدید")
    {
        _accounts = accounts;
        _customers = customers ?? new();
        _invoices = invoices ?? new();
        _posTerminals = posTerminals?.Where(t => t.IsActive).OrderByDescending(t => t.IsDefault).ThenBy(t => t.Name).ToList() ?? new();

        AddDate("تاریخ");
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");

        var customerItems = new List<string> { "— بدون مشتری (سایر درآمدها) —" };
        customerItems.AddRange(_customers.Select(c => $"{c.Code} - {c.Name}"));
        AddCombo("مشتری (اختیاری)", customerItems);

        var invoiceItems = new List<string> { "— بدون لینک به فاکتور —" };
        invoiceItems.AddRange(_invoices.Select(i => $"فاکتور {i.InvoiceNumber} - {i.Customer.Name} - {PersianNumberHelper.FormatMoney(i.Total)}"));
        AddCombo("فاکتور فروش (اختیاری)", invoiceItems);

        var posItems = new List<string> { "— بدون کارتخوان (نقدی / حواله بانکی) —" };
        posItems.AddRange(_posTerminals.Select(t => $"POS: {t.Name} ({t.TerminalId}) — {t.TreasuryAccount?.Name}"));
        AddCombo("پرداخت با کارتخوان (اختیاری)", posItems);
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _accounts.Count) return "صندوق/بانک را انتخاب کنید.";
        if (!TryGetPositiveDecimal(2, out _)) return "مبلغ دریافت باید عدد مثبت باشد.";
        if (string.IsNullOrWhiteSpace(Text(3))) return "شرح دریافت الزامی است.";

        var customerIdx = ComboIndex(4);
        var invoiceIdx = ComboIndex(5);
        if (customerIdx > 0 && invoiceIdx > 0)
        {
            var selectedCustomer = _customers[customerIdx - 1];
            var selectedInvoice = _invoices[invoiceIdx - 1];
            if (selectedInvoice.CustomerId != selectedCustomer.Id)
                return "مشتری انتخاب‌شده با مشتری فاکتور مطابقت ندارد.";
        }
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        AccountId = _accounts[ComboIndex(1)].Id;
        TryGetPositiveDecimal(2, out var amount);
        Amount = amount;
        Description = Text(3).Trim();

        var customerIdx = ComboIndex(4);
        var invoiceIdx = ComboIndex(5);
        SalesInvoiceId = invoiceIdx > 0 ? _invoices[invoiceIdx - 1].Id : null;
        CustomerId = invoiceIdx > 0
            ? _invoices[invoiceIdx - 1].CustomerId
            : (customerIdx > 0 ? _customers[customerIdx - 1].Id : null);

        var posIdx = ComboIndex(6);
        if (posIdx > 0 && posIdx - 1 < _posTerminals.Count)
        {
            SelectedPosTerminal = _posTerminals[posIdx - 1];
            AccountId = SelectedPosTerminal.TreasuryAccountId;
            PaymentType = ReceiptPaymentType.Pos;
        }
        else
        {
            SelectedPosTerminal = null;
            var acc = _accounts[ComboIndex(1)];
            PaymentType = acc.Type == TreasuryAccountType.Bank ? ReceiptPaymentType.BankTransfer : ReceiptPaymentType.Cash;
        }
    }
}

public class PaymentDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int AccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";
    public int? SupplierId { get; private set; }
    public int? PurchaseInvoiceId { get; private set; }

    private readonly List<TreasuryAccount> _accounts;
    private readonly List<Supplier> _suppliers;
    private readonly List<PurchaseInvoice> _invoices;

    public PaymentDialog(
        List<TreasuryAccount> accounts,
        List<Supplier>? suppliers = null,
        List<PurchaseInvoice>? invoices = null) : base("پرداخت جدید")
    {
        _accounts = accounts;
        _suppliers = suppliers ?? new();
        _invoices = invoices ?? new();

        AddDate("تاریخ");
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");

        var supplierItems = new List<string> { "— بدون تامین‌کننده (هزینه عملیاتی) —" };
        supplierItems.AddRange(_suppliers.Select(s => $"{s.Code} - {s.Name}"));
        AddCombo("تامین‌کننده (اختیاری)", supplierItems);

        var invoiceItems = new List<string> { "— بدون لینک به فاکتور —" };
        invoiceItems.AddRange(_invoices.Select(i => $"فاکتور {i.InvoiceNumber} - {i.Supplier.Name} - {PersianNumberHelper.FormatMoney(i.Total)}"));
        AddCombo("فاکتور خرید (اختیاری)", invoiceItems);
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _accounts.Count) return "صندوق/بانک را انتخاب کنید.";
        if (!TryGetPositiveDecimal(2, out _)) return "مبلغ پرداخت باید عدد مثبت باشد.";
        if (string.IsNullOrWhiteSpace(Text(3))) return "شرح پرداخت الزامی است.";

        var supplierIdx = ComboIndex(4);
        var invoiceIdx = ComboIndex(5);
        if (supplierIdx > 0 && invoiceIdx > 0)
        {
            var selectedSupplier = _suppliers[supplierIdx - 1];
            var selectedInvoice = _invoices[invoiceIdx - 1];
            if (selectedInvoice.SupplierId != selectedSupplier.Id)
                return "تامین‌کننده انتخاب‌شده با تامین‌کننده فاکتور مطابقت ندارد.";
        }
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        AccountId = _accounts[ComboIndex(1)].Id;
        TryGetPositiveDecimal(2, out var amount);
        Amount = amount;
        Description = Text(3).Trim();

        var supplierIdx = ComboIndex(4);
        var invoiceIdx = ComboIndex(5);
        PurchaseInvoiceId = invoiceIdx > 0 ? _invoices[invoiceIdx - 1].Id : null;
        SupplierId = invoiceIdx > 0
            ? _invoices[invoiceIdx - 1].SupplierId
            : (supplierIdx > 0 ? _suppliers[supplierIdx - 1].Id : null);
    }
}

public class TransferDialog : SimpleInputWindow
{
    public DateTime Date { get; private set; }
    public int FromAccountId { get; private set; }
    public int ToAccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";

    private readonly List<TreasuryAccount> _accounts;

    public TransferDialog(List<TreasuryAccount> accounts) : base("انتقال وجه")
    {
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("از حساب", accounts.Select(a => a.Name).ToList());
        AddCombo("به حساب", accounts.Select(a => a.Name).ToList(), accounts.Count > 1 ? 1 : 0);
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out _)) return "تاریخ نامعتبر است.";
        var fromIdx = ComboIndex(1);
        var toIdx = ComboIndex(2);
        if (fromIdx < 0 || fromIdx >= _accounts.Count) return "حساب مبدا را انتخاب کنید.";
        if (toIdx < 0 || toIdx >= _accounts.Count) return "حساب مقصد را انتخاب کنید.";
        if (_accounts[fromIdx].Id == _accounts[toIdx].Id) return "حساب مبدا و مقصد نباید یکی باشند.";
        if (!TryGetPositiveDecimal(3, out _)) return "مبلغ انتقال باید عدد مثبت باشد.";
        if (string.IsNullOrWhiteSpace(Text(4))) return "شرح انتقال الزامی است.";
        return null;
    }

    protected override void CacheValues()
    {
        Date = GetJalaliDate(0);
        FromAccountId = _accounts[ComboIndex(1)].Id;
        ToAccountId = _accounts[ComboIndex(2)].Id;
        TryGetPositiveDecimal(3, out var amount);
        Amount = amount;
        Description = Text(4).Trim();
    }
}

public class ReceivedCheckDialog : SimpleInputWindow
{
    public DateTime IssueDate { get; private set; }
    public DateTime DueDate { get; private set; }
    public string CheckNumber { get; private set; } = "";
    public string? BankName { get; private set; }
    public decimal Amount { get; private set; }
    public int CustomerId { get; private set; }
    public string? Description { get; private set; }

    private readonly List<Customer> _customers;

    public ReceivedCheckDialog(List<Customer> customers) : base("چک دریافتی جدید")
    {
        _customers = customers;
        AddDate("تاریخ صدور");
        AddDate("تاریخ سررسید");
        AddTextBox("شماره چک");
        AddTextBox("نام بانک");
        AddDecimal("مبلغ (ریال)");
        AddCombo("مشتری", customers.Select(c => c.Name).ToList());
        AddTextBox("شرح");
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out var issueDate)) return "تاریخ صدور نامعتبر است.";
        if (!TryGetJalaliDate(1, out var dueDate)) return "تاریخ سررسید نامعتبر است.";
        if (dueDate < issueDate) return "تاریخ سررسید نمی‌تواند قبل از تاریخ صدور باشد.";
        if (string.IsNullOrWhiteSpace(Text(2))) return "شماره چک الزامی است.";
        if (!TryGetPositiveDecimal(4, out _)) return "مبلغ چک باید عدد مثبت باشد.";
        if (ComboIndex(5) < 0 || ComboIndex(5) >= _customers.Count) return "مشتری را انتخاب کنید.";
        return null;
    }

    protected override void CacheValues()
    {
        IssueDate = GetJalaliDate(0);
        DueDate = GetJalaliDate(1);
        CheckNumber = Text(2).Trim();
        BankName = string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
        TryGetPositiveDecimal(4, out var amount);
        Amount = amount;
        CustomerId = _customers[ComboIndex(5)].Id;
        Description = string.IsNullOrWhiteSpace(Text(6)) ? null : Text(6).Trim();
    }
}

public class PayableCheckDialog : SimpleInputWindow
{
    public DateTime IssueDate { get; private set; }
    public DateTime DueDate { get; private set; }
    public string CheckNumber { get; private set; } = "";
    public string? BankName { get; private set; }
    public decimal Amount { get; private set; }
    public int SupplierId { get; private set; }
    public string? Description { get; private set; }
    public int? TreasuryAccountId { get; private set; }

    private readonly List<Supplier> _suppliers;
    private readonly List<TreasuryAccount> _bankAccounts;

    public PayableCheckDialog(List<Supplier> suppliers, List<TreasuryAccount>? bankAccounts = null) : base("چک پرداختنی جدید")
    {
        _suppliers = suppliers;
        _bankAccounts = bankAccounts ?? new();
        AddDate("تاریخ صدور");
        AddDate("تاریخ سررسید");
        AddTextBox("شماره چک");
        AddTextBox("نام بانک");
        AddDecimal("مبلغ (ریال)");
        AddCombo("تامین‌کننده", suppliers.Select(s => s.Name).ToList());
        AddTextBox("شرح");

        if (_bankAccounts.Count > 0)
        {
            var items = new List<string> { "— بدون اتصال به حساب بانکی —" };
            items.AddRange(_bankAccounts.Select(a => string.IsNullOrWhiteSpace(a.AccountNumber) ? a.Name : $"{a.Name} ({a.AccountNumber})"));
            AddCombo("حساب بانکی (اختیاری)", items);
        }
    }

    protected override string? ValidateInput()
    {
        if (!TryGetJalaliDate(0, out var issueDate)) return "تاریخ صدور نامعتبر است.";
        if (!TryGetJalaliDate(1, out var dueDate)) return "تاریخ سررسید نامعتبر است.";
        if (dueDate < issueDate) return "تاریخ سررسید نمی‌تواند قبل از تاریخ صدور باشد.";
        if (string.IsNullOrWhiteSpace(Text(2))) return "شماره چک الزامی است.";
        if (!TryGetPositiveDecimal(4, out _)) return "مبلغ چک باید عدد مثبت باشد.";
        if (ComboIndex(5) < 0 || ComboIndex(5) >= _suppliers.Count) return "تامین‌کننده را انتخاب کنید.";
        return null;
    }

    protected override void CacheValues()
    {
        IssueDate = GetJalaliDate(0);
        DueDate = GetJalaliDate(1);
        CheckNumber = Text(2).Trim();
        BankName = string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
        TryGetPositiveDecimal(4, out var amount);
        Amount = amount;
        SupplierId = _suppliers[ComboIndex(5)].Id;
        Description = string.IsNullOrWhiteSpace(Text(6)) ? null : Text(6).Trim();
        if (_bankAccounts.Count > 0)
        {
            var bankIdx = ComboIndex(7);
            TreasuryAccountId = bankIdx > 0 && bankIdx <= _bankAccounts.Count ? _bankAccounts[bankIdx - 1].Id : null;
            if (TreasuryAccountId.HasValue && string.IsNullOrWhiteSpace(BankName))
                BankName = _bankAccounts[bankIdx - 1].BankName ?? _bankAccounts[bankIdx - 1].Name;
        }
    }
}

public class DepositCheckDialog : SimpleInputWindow
{
    public int CheckId { get; private set; }
    public int AccountId { get; private set; }

    private readonly List<TreasuryAccount> _accounts;
    private readonly List<Domain.Entities.Check> _checks;

    public DepositCheckDialog(List<Domain.Entities.Check> checks, List<TreasuryAccount> accounts, string title = "واریز چک به بانک") : base(title)
    {
        _checks = checks;
        _accounts = accounts;
        AddCombo("چک", checks.Select(c => $"#{c.CheckNumber} - {c.Amount:N0}").ToList());
        AddCombo("بانک مقصد", accounts.Select(a => a.Name).ToList());
    }

    protected override string? ValidateInput()
    {
        if (ComboIndex(0) < 0 || ComboIndex(0) >= _checks.Count) return "یک چک انتخاب کنید.";
        if (ComboIndex(1) < 0 || ComboIndex(1) >= _accounts.Count) return "بانک مقصد را انتخاب کنید.";
        return null;
    }

    protected override void CacheValues()
    {
        CheckId = _checks[ComboIndex(0)].Id;
        AccountId = _accounts[ComboIndex(1)].Id;
    }
}

public class PickCheckDialog : SimpleInputWindow
{
    public int CheckId { get; private set; }
    private readonly List<Domain.Entities.Check> _checks;

    public PickCheckDialog(List<Domain.Entities.Check> checks) : base("انتخاب چک")
    {
        _checks = checks;
        AddCombo("چک", checks.Select(c =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(c.DueDate);
            return $"#{c.CheckNumber} - {PersianNumberHelper.FormatMoney(c.Amount)} - {PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}")}";
        }).ToList());
    }

    protected override string? ValidateInput() =>
        ComboIndex(0) < 0 || ComboIndex(0) >= _checks.Count ? "یک چک انتخاب کنید." : null;

    protected override void CacheValues() => CheckId = _checks[ComboIndex(0)].Id;
}
