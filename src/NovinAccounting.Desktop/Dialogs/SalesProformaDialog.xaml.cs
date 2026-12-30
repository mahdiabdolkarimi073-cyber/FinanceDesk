using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class ProformaLineVm : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private int _rowNumber;
    private string _quantityText = "1";
    private string _unitPriceText = "0";
    private string _discountPercentText = "0";
    private string _discountAmountText = "0";
    private string _description = "";
    private bool _syncingDiscount;

    public int ProductId { get; }
    public string ProductCode { get; }
    public string ProductName { get; }
    public string UnitName { get; }
    public int RowNumber { get => _rowNumber; set { _rowNumber = value; OnPropertyChanged(); } }

    public decimal Quantity => InputValidation.TryParsePositiveDecimal(_quantityText, out var q) ? q : 0m;
    public decimal UnitPrice => InputValidation.TryParseNonNegativeDecimal(_unitPriceText, allowEmptyAsZero: true, out var p) ? p : -1m;
    public decimal GrossTotal => Quantity > 0m && UnitPrice >= 0m ? Quantity * UnitPrice : 0m;
    public decimal DiscountAmount => InputValidation.TryParseNonNegativeDecimal(_discountAmountText, allowEmptyAsZero: true, out var da) ? da : 0m;
    public decimal EffectiveDiscount => Math.Min(DiscountAmount, GrossTotal);
    public decimal LineTotal => Math.Max(0m, GrossTotal - EffectiveDiscount);
    public string LineTotalDisplay => PersianNumberHelper.FormatMoney(LineTotal);

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            if (_quantityText == value) return;
            _quantityText = value;
            if (InputValidation.TryParseNonNegativeDecimal(_discountPercentText, true, out var pct) && pct > 0m && pct <= 100m)
                SyncDiscountAmountFromPercent();
            NotifyComputed();
            _onChanged();
        }
    }

    public string UnitPriceText
    {
        get => _unitPriceText;
        set
        {
            if (_unitPriceText == value) return;
            _unitPriceText = value;
            if (InputValidation.TryParseNonNegativeDecimal(_discountPercentText, true, out var pct) && pct > 0m && pct <= 100m)
                SyncDiscountAmountFromPercent();
            NotifyComputed();
            _onChanged();
        }
    }

    public string DiscountPercentText
    {
        get => _discountPercentText;
        set
        {
            if (_discountPercentText == value) return;
            _discountPercentText = value;
            if (!_syncingDiscount) SyncDiscountAmountFromPercent();
            NotifyComputed();
            _onChanged();
        }
    }

    public string DiscountAmountText
    {
        get => _discountAmountText;
        set
        {
            if (_discountAmountText == value) return;
            _discountAmountText = value;
            if (!_syncingDiscount)
            {
                _syncingDiscount = true;
                _discountPercentText = "0";
                OnPropertyChanged(nameof(DiscountPercentText));
                _syncingDiscount = false;
            }
            NotifyComputed();
            _onChanged();
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (_description == value) return;
            _description = value;
            OnPropertyChanged();
        }
    }

    public ProformaLineVm(
        int productId,
        string productCode,
        string productName,
        string unitName,
        decimal quantity,
        decimal unitPrice,
        decimal discountPercent,
        decimal discountAmount,
        string? description,
        Action onChanged)
    {
        ProductId = productId;
        ProductCode = productCode;
        ProductName = productName;
        UnitName = unitName;
        _quantityText = quantity.ToString("0.####");
        _unitPriceText = unitPrice.ToString("0");
        _discountPercentText = discountPercent.ToString("0.##");
        _discountAmountText = discountAmount.ToString("0");
        _description = description ?? "";
        _onChanged = onChanged;
    }

    public void AddQuantity(decimal delta)
    {
        var next = Math.Max(0m, Quantity + delta);
        if (next <= 0m) next = 1m;
        QuantityText = next.ToString("0.####");
    }

    private void SyncDiscountAmountFromPercent()
    {
        _syncingDiscount = true;
        if (InputValidation.TryParseNonNegativeDecimal(_discountPercentText, true, out var pct) && pct <= 100m && GrossTotal >= 0m)
        {
            _discountAmountText = AccountingEngine.Round(GrossTotal * pct / 100m).ToString("0");
            OnPropertyChanged(nameof(DiscountAmountText));
        }
        _syncingDiscount = false;
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(QuantityText));
        OnPropertyChanged(nameof(LineTotalDisplay));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class SalesProformaDialog : Window
{
    private readonly List<Customer> _allCustomers;
    private readonly Dictionary<int, decimal> _customerBalances;
    private readonly List<ProductPickerItem> _allProducts;
    private readonly ObservableCollection<ProformaLineVm> _lines = new();
    private readonly SalesProforma? _existing;
    private readonly Company _company;
    private readonly bool _readOnly;

    private bool _isLoaded;
    private bool _syncingInvDiscount;

    public DateTime IssueDate { get; private set; }
    public DateTime ValidUntil { get; private set; }
    public int CustomerId { get; private set; }
    public ProformaStatus SelectedStatus { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal Discount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Shipping { get; private set; }
    public string? Notes { get; private set; }
    public List<ProformaItemInput> Items { get; private set; } = new();

    public SalesProformaDialog(
        List<Customer> customers,
        List<Product> products,
        Dictionary<int, decimal> stockMap,
        Dictionary<int, decimal> customerBalances,
        Company company,
        SalesProforma? existing = null)
    {
        InitializeComponent();
        _allCustomers = customers;
        _customerBalances = customerBalances;
        _company = company;
        _existing = existing;
        _allProducts = products
            .Select(p => new ProductPickerItem
            {
                Product = p,
                Stock = stockMap.TryGetValue(p.Id, out var s) ? s : 0m,
            })
            .ToList();

        CustomerBox.ItemsSource = _allCustomers;
        ProductBox.ItemsSource = _allProducts;
        ProductBox.SelectedIndex = _allProducts.Count > 0 ? 0 : -1;
        LinesGrid.ItemsSource = _lines;

        if (existing is not null)
        {
            var effStatus = ProformaHelper.EffectiveStatus(existing.Status, existing.ValidUntil);
            _readOnly = existing.Status is ProformaStatus.Converted or ProformaStatus.Cancelled;

            DialogTitleText.Text = _readOnly
                ? $"مشاهده پیش‌فاکتور فروش شماره {PersianNumberHelper.ToPersianDigits(existing.ProformaNumber.ToString())}"
                : $"ویرایش پیش‌فاکتور فروش شماره {PersianNumberHelper.ToPersianDigits(existing.ProformaNumber.ToString())}";
            Title = $"{DialogTitleText.Text} | NovinBin";
            StatusBadge.Visibility = Visibility.Visible;
            StatusBadgeText.Text = ProformaHelper.StatusLabel(effStatus);
            StatusBadge.Background = effStatus switch
            {
                ProformaStatus.Converted => new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
                ProformaStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
                ProformaStatus.Expired => new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
                _ => (Brush)FindResource("BrandBlueBrush"),
            };
            PrintButton.Visibility = Visibility.Visible;

            SetDateBoxes(existing.IssueDate, IssueYearBox, IssueMonthBox, IssueDayBox);
            SetDateBoxes(existing.ValidUntil, ValidYearBox, ValidMonthBox, ValidDayBox);
            StatusBox.SelectedIndex = existing.Status == ProformaStatus.Draft ? 0 : 1;
            CustomerBox.SelectedItem = _allCustomers.FirstOrDefault(c => c.Id == existing.CustomerId);
            InvDiscountPctBox.Text = existing.DiscountPercent.ToString("0.##");
            InvDiscountAmtBox.Text = existing.Discount.ToString("0");
            TaxBox.Text = existing.TaxRate.ToString("0.##");
            ShippingBox.Text = existing.ShippingCost.ToString("0");
            NotesBox.Text = existing.Notes ?? "";

            foreach (var l in existing.Lines)
            {
                _lines.Add(new ProformaLineVm(
                    l.ProductId, l.ProductCodeSnapshot, l.ProductNameSnapshot, l.UnitNameSnapshot,
                    l.Quantity, l.UnitPrice, l.DiscountPercent, l.DiscountAmount, l.Description, RecalculateTotals));
            }
            RenumberLines();

            if (_readOnly)
            {
                MainBody.IsEnabled = false;
                IssueYearBox.IsEnabled = IssueMonthBox.IsEnabled = IssueDayBox.IsEnabled = false;
                ValidYearBox.IsEnabled = ValidMonthBox.IsEnabled = ValidDayBox.IsEnabled = false;
                StatusBox.IsEnabled = false;
                SaveButton.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            SetDateBoxes(DateTime.Today, IssueYearBox, IssueMonthBox, IssueDayBox);
            SetDateBoxes(DateTime.Today.AddDays(7), ValidYearBox, ValidMonthBox, ValidDayBox);
            CustomerBox.SelectedIndex = _allCustomers.Count > 0 ? 0 : -1;
            Loaded += (_, _) => BarcodeSearchBox.Focus();
        }

        _isLoaded = true;
        UpdateCustomerInfo();
        UpdateSelectedProductInfo();
        RecalculateTotals();
    }

    private static void SetDateBoxes(DateTime dt, TextBox yBox, TextBox mBox, TextBox dBox)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        yBox.Text = y.ToString();
        mBox.Text = m.ToString();
        dBox.Text = d.ToString();
    }

    private void OnCustomerSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        var q = InputValidation.NormalizeDigits(CustomerSearchBox.Text).Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allCustomers
            : _allCustomers.Where(c =>
                c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || InputValidation.NormalizeDigits(c.Code).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(c.Phone) && InputValidation.NormalizeDigits(c.Phone).Contains(q, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        var prev = CustomerBox.SelectedItem as Customer;
        CustomerBox.ItemsSource = filtered;
        CustomerBox.SelectedItem = prev is not null && filtered.Contains(prev) ? prev : filtered.FirstOrDefault();
        UpdateCustomerInfo();
    }

    private void OnCustomerSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CustomerBox.Items.Count > 0)
        {
            if (CustomerBox.SelectedIndex < 0) CustomerBox.SelectedIndex = 0;
            BarcodeSearchBox.Focus();
            e.Handled = true;
        }
    }

    private void OnCustomerSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoaded) UpdateCustomerInfo();
    }

    private void UpdateCustomerInfo()
    {
        if (CustomerBox.SelectedItem is not Customer c)
        {
            CustomerInfoText.Text = "مشتری انتخاب نشده است.";
            return;
        }
        var bal = _customerBalances.TryGetValue(c.Id, out var b) ? b : 0m;
        var phone = string.IsNullOrWhiteSpace(c.Phone) ? "" : $" | تلفن: {c.Phone}";
        CustomerInfoText.Text = $"کد: {c.Code}{phone} | مانده فعلی حساب: {PersianNumberHelper.FormatMoneyRial(bal)}";
    }

    private void OnProductSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        var q = InputValidation.NormalizeDigits(BarcodeSearchBox.Text).Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allProducts
            : _allProducts.Where(item =>
                item.Product.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || InputValidation.NormalizeDigits(item.Product.Code).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(item.Product.Barcode) &&
                    InputValidation.NormalizeDigits(item.Product.Barcode).Contains(q, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        var prev = ProductBox.SelectedItem as ProductPickerItem;
        ProductBox.ItemsSource = filtered;
        ProductBox.SelectedItem = prev is not null && filtered.Contains(prev) ? prev : filtered.FirstOrDefault();
        ProductStatusText.Text = string.IsNullOrEmpty(q) ? "" : $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString())} کالا یافت شد";
        UpdateSelectedProductInfo();
    }

    private void OnBarcodeSearchPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        var q = InputValidation.NormalizeDigits(BarcodeSearchBox.Text).Trim();
        ProductPickerItem? match = null;
        if (!string.IsNullOrEmpty(q))
        {
            match = _allProducts.FirstOrDefault(p =>
                        !string.IsNullOrEmpty(p.Product.Barcode) &&
                        string.Equals(InputValidation.NormalizeDigits(p.Product.Barcode).Trim(), q, StringComparison.OrdinalIgnoreCase))
                    ?? _allProducts.FirstOrDefault(p =>
                        string.Equals(InputValidation.NormalizeDigits(p.Product.Code).Trim(), q, StringComparison.OrdinalIgnoreCase));
            if (match is null && ProductBox.Items.Count == 1)
                match = ProductBox.Items[0] as ProductPickerItem;
        }
        match ??= ProductBox.SelectedItem as ProductPickerItem;
        if (match is null) { ShowValidation("کالایی با این نام، کد یا بارکد یافت نشد."); return; }

        AddOrIncrementProduct(match);
        BarcodeSearchBox.Clear();
        QuickQtyBox.Text = "1";
        BarcodeSearchBox.Focus();
    }

    private void OnProductSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoaded) UpdateSelectedProductInfo();
    }

    private void UpdateSelectedProductInfo()
    {
        if (ProductBox.SelectedItem is not ProductPickerItem item)
        {
            SelectedProductInfoText.Text = "موجودی: — | قیمت فروش: —";
            return;
        }
        var p = item.Product;
        var stockStr = p.TrackInventory ? $"{PersianNumberHelper.FormatMoney(item.Stock)} {p.UnitName}" : "نامحدود";
        SelectedProductInfoText.Text = $"موجودی فعلی: {stockStr}  |  قیمت فروش: {PersianNumberHelper.FormatMoneyRial(p.SalesPrice)}  |  واحد: {p.UnitName}";
    }

    private void OnQuickAddProduct(object sender, RoutedEventArgs e)
    {
        if (ProductBox.SelectedItem is not ProductPickerItem item)
        {
            ShowValidation("ابتدا یک کالا انتخاب کنید.");
            return;
        }
        AddOrIncrementProduct(item);
        QuickQtyBox.Text = "1";
        BarcodeSearchBox.Focus();
    }

    private void AddOrIncrementProduct(ProductPickerItem item)
    {
        if (!InputValidation.TryParsePositiveDecimal(QuickQtyBox.Text, out var qty))
            qty = 1m;
        var existing = _lines.FirstOrDefault(l => l.ProductId == item.Product.Id);
        if (existing is not null)
        {
            existing.AddQuantity(qty);
            ProductStatusText.Text = $"تعداد «{item.Product.Name}» افزایش یافت";
        }
        else
        {
            _lines.Add(new ProformaLineVm(
                item.Product.Id, item.Product.Code, item.Product.Name, item.Product.UnitName,
                qty, item.Product.SalesPrice, 0m, 0m, null, RecalculateTotals));
            RenumberLines();
            ProductStatusText.Text = $"«{item.Product.Name}» اضافه شد";
        }
        HideValidation();
        RecalculateTotals();
    }

    private void OnIncrementLineQty(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProformaLineVm vm) vm.AddQuantity(1m);
    }

    private void OnDecrementLineQty(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProformaLineVm vm) vm.AddQuantity(-1m);
    }

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProformaLineVm vm)
        {
            _lines.Remove(vm);
            RenumberLines();
            RecalculateTotals();
        }
    }

    private void RenumberLines()
    {
        for (var i = 0; i < _lines.Count; i++) _lines[i].RowNumber = i + 1;
        LineCountText.Text = $"{PersianNumberHelper.ToPersianDigits(_lines.Count.ToString())} ردیف";
    }

    private void OnInvDiscountPctChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded || _syncingInvDiscount) return;
        _syncingInvDiscount = true;
        var sub = _lines.Sum(l => l.LineTotal);
        if (InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, true, out var pct) && pct <= 100m)
            InvDiscountAmtBox.Text = AccountingEngine.Round(sub * pct / 100m).ToString("0");
        _syncingInvDiscount = false;
        RecalculateTotals();
    }

    private void OnInvDiscountAmtChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded || _syncingInvDiscount) return;
        _syncingInvDiscount = true;
        InvDiscountPctBox.Text = "0";
        _syncingInvDiscount = false;
        RecalculateTotals();
    }

    private void OnTotalsInputChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoaded) RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        if (!_isLoaded) return;
        var grossSub = _lines.Sum(l => l.GrossTotal);
        var lineDiscSum = _lines.Sum(l => l.EffectiveDiscount);
        var subAfterLines = _lines.Sum(l => l.LineTotal);

        if (!_syncingInvDiscount && InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, true, out var pct) && pct > 0m && pct <= 100m)
        {
            _syncingInvDiscount = true;
            InvDiscountAmtBox.Text = AccountingEngine.Round(subAfterLines * pct / 100m).ToString("0");
            _syncingInvDiscount = false;
        }

        var invDiscAmt = InputValidation.TryParseNonNegativeDecimal(InvDiscountAmtBox.Text, true, out var d) ? AccountingEngine.Round(d) : 0m;
        var taxRate = InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, true, out var tr) && tr <= 100m ? tr : 0m;
        var shipping = InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, true, out var sh) ? AccountingEngine.Round(sh) : 0m;

        var net = subAfterLines - Math.Min(invDiscAmt, subAfterLines);
        var taxAmt = AccountingEngine.Round(net * taxRate / 100m);
        var total = net + taxAmt + shipping;

        SumGrossText.Text = PersianNumberHelper.FormatMoneyRial(grossSub);
        SumDiscountsText.Text = $"{PersianNumberHelper.FormatMoney(lineDiscSum)} / {PersianNumberHelper.FormatMoneyRial(invDiscAmt)}";
        SumTaxText.Text = PersianNumberHelper.FormatMoneyRial(taxAmt);
        SumShippingText.Text = PersianNumberHelper.FormatMoneyRial(shipping);
        SumPayableText.Text = PersianNumberHelper.FormatMoneyRial(total);
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        if (_existing is null) return;
        ProformaPrintHelper.ShowPrintPreview(this, ProformaPrintHelper.FromSalesProforma(_existing, _company));
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_readOnly) return;
        HideValidation();

        if (CustomerBox.SelectedItem is not Customer customer)
        {
            ShowValidation("مشتری را انتخاب کنید.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(IssueYearBox.Text, IssueMonthBox.Text, IssueDayBox.Text, out var issueDate))
        {
            ShowValidation("تاریخ صدور نامعتبر است.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(ValidYearBox.Text, ValidMonthBox.Text, ValidDayBox.Text, out var validUntil))
        {
            ShowValidation("تاریخ اعتبار نامعتبر است.");
            return;
        }
        if (validUntil.Date < issueDate.Date)
        {
            ShowValidation("تاریخ اعتبار نمی‌تواند قبل از تاریخ صدور باشد.");
            return;
        }
        if (_lines.Count == 0)
        {
            ShowValidation("حداقل یک کالا به پیش‌فاکتور اضافه کنید.");
            return;
        }

        var items = new List<ProformaItemInput>();
        var subAfterLines = 0m;
        foreach (var l in _lines)
        {
            if (!InputValidation.TryParsePositiveDecimal(l.QuantityText, out var qty))
            {
                ShowValidation($"تعداد ردیف {l.RowNumber} ({l.ProductName}) باید مثبت باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(l.UnitPriceText, false, out var price))
            {
                ShowValidation($"قیمت واحد ردیف {l.RowNumber} ({l.ProductName}) نامعتبر است.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(l.DiscountPercentText, true, out var discPct) || discPct > 100m)
            {
                ShowValidation($"درصد تخفیف ردیف {l.RowNumber} باید بین ۰ تا ۱۰۰ باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(l.DiscountAmountText, true, out var discAmt))
            {
                ShowValidation($"مبلغ تخفیف ردیف {l.RowNumber} نامعتبر است.");
                return;
            }
            var gross = qty * price;
            discAmt = discPct > 0m && discAmt == 0m ? AccountingEngine.Round(gross * discPct / 100m) : AccountingEngine.Round(discAmt);
            if (discAmt > gross)
            {
                ShowValidation($"تخفیف ردیف {l.RowNumber} ({l.ProductName}) نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");
                return;
            }
            subAfterLines += gross - discAmt;
            items.Add(new ProformaItemInput(l.ProductId, qty, price, discPct, discAmt, l.Description));
        }

        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, true, out var invDiscPct) || invDiscPct > 100m)
        {
            ShowValidation("درصد تخفیف کل پیش‌فاکتور باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountAmtBox.Text, true, out var invDiscAmt))
        {
            ShowValidation("مبلغ تخفیف کل پیش‌فاکتور نامعتبر است.");
            return;
        }
        invDiscAmt = invDiscPct > 0m && invDiscAmt == 0m
            ? AccountingEngine.Round(subAfterLines * invDiscPct / 100m)
            : AccountingEngine.Round(invDiscAmt);
        if (invDiscAmt > subAfterLines)
        {
            ShowValidation("مبلغ تخفیف کل پیش‌فاکتور نمی‌تواند بیشتر از جمع خالص اقلام باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, true, out var taxRate) || !InputValidation.IsValidTaxRate(taxRate))
        {
            ShowValidation("درصد مالیات باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, true, out var shipping))
        {
            ShowValidation("هزینه حمل نامعتبر است.");
            return;
        }

        IssueDate = issueDate;
        ValidUntil = validUntil;
        CustomerId = customer.Id;
        SelectedStatus = StatusBox.SelectedIndex == 0 ? ProformaStatus.Draft : ProformaStatus.Registered;
        DiscountPercent = invDiscPct;
        Discount = invDiscAmt;
        TaxRate = taxRate;
        Shipping = AccountingEngine.Round(shipping);
        Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        Items = items;
        DialogResult = true;
    }

    private void ShowValidation(string msg)
    {
        ValidationText.Text = msg;
        ValidationBanner.Visibility = Visibility.Visible;
    }

    private void HideValidation()
    {
        ValidationBanner.Visibility = Visibility.Collapsed;
        ValidationText.Text = "";
    }
}
