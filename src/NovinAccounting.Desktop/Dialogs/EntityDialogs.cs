using System.Windows;
using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Desktop.Dialogs;

public class AccountDialog : SimpleInputWindow
{
    public string AccountCode => Text(0).Trim();
    public string AccountName => Text(1).Trim();
    public AccountType AccountType => (AccountType)(ComboIndex(2) + 1);
    public bool IsGroup => ComboIndex(3) == 0;

    public AccountDialog() : base("حساب جدید")
    {
        AddTextBox("کد حساب");
        AddTextBox("نام حساب");
        AddCombo("نوع حساب", new[] { "دارایی", "بدهی", "حقوق صاحبان سهام", "درآمد", "هزینه" });
        AddCombo("نوع رکورد", new[] { "گروه (سر)", "معین" });
    }
}

public class CustomerDialog : SimpleInputWindow
{
    public string Code => Text(0).Trim();
    public new string Name => Text(1).Trim();
    public string? Phone => string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
    public string? Address => string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
    public decimal CreditLimit => Decimal(4);

    public CustomerDialog() : base("مشتری جدید")
    {
        AddTextBox("کد مشتری");
        AddTextBox("نام مشتری");
        AddTextBox("تلفن");
        AddTextBox("آدرس");
        AddDecimal("سقف اعتبار (ریال)");
    }
}

public class SupplierDialog : SimpleInputWindow
{
    public string Code => Text(0).Trim();
    public new string Name => Text(1).Trim();
    public string? Phone => string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
    public string? Address => string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();

    public SupplierDialog() : base("تامین‌کننده جدید")
    {
        AddTextBox("کد تامین‌کننده");
        AddTextBox("نام تامین‌کننده");
        AddTextBox("تلفن");
        AddTextBox("آدرس");
    }
}

public class ProductDialog : SimpleInputWindow
{
    public string Code => Text(0).Trim();
    public new string Name => Text(1).Trim();
    public string? Barcode => string.IsNullOrWhiteSpace(Text(2)) ? null : Text(2).Trim();
    public int? CategoryId => ComboIndex(3) < 0 ? null : _categories[ComboIndex(3)].Id;
    public string UnitName => Text(4);
    public decimal SalesPrice => Decimal(5);
    public decimal MinimumStock => Decimal(6);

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
}

public class StockAdjustmentDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int ProductId => _products[ComboIndex(1)].Id;
    public decimal Quantity => Decimal(2);
    public decimal UnitCost => Decimal(3);
    public bool IsReceipt => ComboIndex(4) == 0;
    public string Description => Text(5).Trim();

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
}

public class ExpenseCategoryDialog : SimpleInputWindow
{
    public new string Name => Text(0).Trim();
    public ExpenseCategoryDialog() : base("گروه هزینه جدید") => AddTextBox("نام گروه هزینه");
}

public class IncomeCategoryDialog : SimpleInputWindow
{
    public new string Name => Text(0).Trim();
    public IncomeCategoryDialog() : base("گروه درآمد جدید") => AddTextBox("نام گروه درآمد");
}

public class ExpenseDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int CategoryId => _categories[ComboIndex(1)].Id;
    public int AccountId => _accounts[ComboIndex(2)].Id;
    public decimal Amount => Decimal(3);
    public string Description => Text(4).Trim();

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
}

public class IncomeDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int CategoryId => _categories[ComboIndex(1)].Id;
    public int AccountId => _accounts[ComboIndex(2)].Id;
    public decimal Amount => Decimal(3);
    public string Description => Text(4).Trim();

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
}

public class ReceiptDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int AccountId => _accounts[ComboIndex(1)].Id;
    public decimal Amount => Decimal(2);
    public string Description => Text(3).Trim();

    private readonly List<TreasuryAccount> _accounts;

    public ReceiptDialog(List<TreasuryAccount> accounts) : base("دریافت جدید")
    {
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }
}

public class PaymentDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int AccountId => _accounts[ComboIndex(1)].Id;
    public decimal Amount => Decimal(2);
    public string Description => Text(3).Trim();

    private readonly List<TreasuryAccount> _accounts;

    public PaymentDialog(List<TreasuryAccount> accounts) : base("پرداخت جدید")
    {
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("صندوق / بانک", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }
}

public class TransferDialog : SimpleInputWindow
{
    public DateTime Date => GetJalaliDate(0);
    public int FromAccountId => _accounts[ComboIndex(1)].Id;
    public int ToAccountId => _accounts[ComboIndex(2)].Id;
    public decimal Amount => Decimal(3);
    public string Description => Text(4).Trim();

    private readonly List<TreasuryAccount> _accounts;

    public TransferDialog(List<TreasuryAccount> accounts) : base("انتقال وجه")
    {
        _accounts = accounts;
        AddDate("تاریخ");
        AddCombo("از حساب", accounts.Select(a => a.Name).ToList());
        AddCombo("به حساب", accounts.Select(a => a.Name).ToList());
        AddDecimal("مبلغ (ریال)");
        AddTextBox("شرح");
    }
}

public class ReceivedCheckDialog : SimpleInputWindow
{
    public DateTime IssueDate => GetJalaliDate(0);
    public DateTime DueDate => GetJalaliDate(1);
    public string CheckNumber => Text(2).Trim();
    public string? BankName => string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
    public decimal Amount => Decimal(4);
    public int CustomerId => _customers[ComboIndex(5)].Id;
    public string? Description => string.IsNullOrWhiteSpace(Text(6)) ? null : Text(6).Trim();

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
}

public class PayableCheckDialog : SimpleInputWindow
{
    public DateTime IssueDate => GetJalaliDate(0);
    public DateTime DueDate => GetJalaliDate(1);
    public string CheckNumber => Text(2).Trim();
    public string? BankName => string.IsNullOrWhiteSpace(Text(3)) ? null : Text(3).Trim();
    public decimal Amount => Decimal(4);
    public int SupplierId => _suppliers[ComboIndex(5)].Id;
    public string? Description => string.IsNullOrWhiteSpace(Text(6)) ? null : Text(6).Trim();

    private readonly List<Supplier> _suppliers;

    public PayableCheckDialog(List<Supplier> suppliers) : base("چک پرداختنی جدید")
    {
        _suppliers = suppliers;
        AddDate("تاریخ صدور");
        AddDate("تاریخ سررسید");
        AddTextBox("شماره چک");
        AddTextBox("نام بانک");
        AddDecimal("مبلغ (ریال)");
        AddCombo("تامین‌کننده", suppliers.Select(s => s.Name).ToList());
        AddTextBox("شرح");
    }
}

public class DepositCheckDialog : SimpleInputWindow
{
    public int CheckId { get; private set; }
    public int AccountId => _accounts[ComboIndex(1)].Id;

    private readonly List<TreasuryAccount> _accounts;
    private readonly List<Domain.Entities.Check> _checks;

    public DepositCheckDialog(List<Domain.Entities.Check> checks, List<TreasuryAccount> accounts) : base("واریز چک به بانک")
    {
        _checks = checks;
        _accounts = accounts;
        AddCombo("چک", checks.Select(c => $"#{c.CheckNumber} - {c.Amount:N0}").ToList());
        AddCombo("بانک مقصد", accounts.Select(a => a.Name).ToList());
    }

    public new bool? ShowDialog()
    {
        var result = base.ShowDialog();
        if (result == true && _checks.Count > 0 && ComboIndex(0) >= 0)
            CheckId = _checks[ComboIndex(0)].Id;
        return result;
    }
}

public class PickCheckDialog : SimpleInputWindow
{
    public int CheckId { get; private set; }
    private readonly List<Domain.Entities.Check> _checks;

    public PickCheckDialog(List<Domain.Entities.Check> checks) : base("انتخاب چک")
    {
        _checks = checks;
        AddCombo("چک", checks.Select(c => $"#{c.CheckNumber} - {c.Amount:N0} - {c.DueDate:yyyy/MM/dd}").ToList());
    }

    public new bool? ShowDialog()
    {
        var result = base.ShowDialog();
        if (result == true && _checks.Count > 0 && ComboIndex(0) >= 0)
            CheckId = _checks[ComboIndex(0)].Id;
        return result;
    }
}
