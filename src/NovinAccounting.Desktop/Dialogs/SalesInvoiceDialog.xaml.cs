using System.Collections.ObjectModel;
using System.Windows;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public class InvoiceLineVm
{
    public List<Product> Products { get; set; } = new();
    public Product? SelectedProduct { get; set; }
    public string Quantity { get; set; } = "";
    public string UnitPrice { get; set; } = "";
}

public partial class SalesInvoiceDialog : Window
{
    private readonly ObservableCollection<InvoiceLineVm> _lines = new();
    private readonly List<Product> _products;

    public DateTime InvoiceDate { get; private set; }
    public int CustomerId { get; private set; }
    public InvoiceType InvoiceType => TypeBox.SelectedIndex == 1 ? InvoiceType.Cash : InvoiceType.Credit;
    public int CashAccountId { get; private set; }
    public decimal Discount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Shipping { get; private set; }

    public SalesInvoiceDialog(List<Customer> customers, List<Product> products, List<TreasuryAccount> treasury)
    {
        InitializeComponent();
        _products = products;
        CustomerBox.ItemsSource = customers;
        CustomerBox.SelectedIndex = 0;
        TreasuryBox.ItemsSource = treasury;
        TreasuryBox.SelectedIndex = 0;
        LinesControl.ItemsSource = _lines;
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        JYearBox.Text = today.Year.ToString();
        JMonthBox.Text = today.Month.ToString();
        JDayBox.Text = today.Day.ToString();
        AddLine();
    }

    private void AddLine() => _lines.Add(new InvoiceLineVm { Products = _products });
    private void OnAddLine(object sender, RoutedEventArgs e) => AddLine();

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is InvoiceLineVm vm && _lines.Count > 1)
            _lines.Remove(vm);
    }

    public List<(int ProductId, decimal Qty, decimal UnitPrice)> GetItems()
    {
        var result = new List<(int, decimal, decimal)>();
        foreach (var line in _lines)
        {
            if (line.SelectedProduct is null)
                throw new InvalidOperationException("همه ردیف‌ها باید کالا داشته باشند.");
            if (!decimal.TryParse(line.Quantity, out var qty) || qty <= 0)
                throw new InvalidOperationException("تعداد معتبر نیست.");
            if (!decimal.TryParse(line.UnitPrice, out var price) || price < 0)
                throw new InvalidOperationException("قیمت واحد معتبر نیست.");
            result.Add((line.SelectedProduct.Id, qty, price));
        }
        return result;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (CustomerBox.SelectedItem is not Customer)
        {
            MessageBox.Show(this, "مشتری را انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!int.TryParse(JYearBox.Text, out var y) || !int.TryParse(JMonthBox.Text, out var m) || !int.TryParse(JDayBox.Text, out var d))
        {
            MessageBox.Show(this, "تاریخ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try { InvoiceDate = PersianCalendarHelper.ToGregorian(y, m, d); }
        catch
        {
            MessageBox.Show(this, "تاریخ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (TreasuryBox.SelectedItem is not TreasuryAccount)
        {
            MessageBox.Show(this, "صندوق/بانک را انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CustomerId = ((Customer)CustomerBox.SelectedItem).Id;
        CashAccountId = ((TreasuryAccount)TreasuryBox.SelectedItem).Id;
        decimal.TryParse(DiscountBox.Text, out var discount);
        decimal.TryParse(TaxBox.Text, out var tax);
        decimal.TryParse(ShippingBox.Text, out var shipping);
        Discount = discount;
        TaxRate = tax;
        Shipping = shipping;
        DialogResult = true;
    }
}
