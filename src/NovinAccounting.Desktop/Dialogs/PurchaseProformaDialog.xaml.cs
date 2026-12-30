using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed record NewProductRequest(
    string Code,
    string Name,
    string? Barcode,
    int? CategoryId,
    string UnitName,
    decimal SalesPrice,
    decimal MinimumStock);

public partial class PurchaseProformaDialog : Window
{
    private readonly List<Supplier> _allSuppliers;
    private readonly List<ProductPickerItem> _allProducts;
    private readonly List<ProductCategory> _categories;
    private readonly Func<NewProductRequest, Product> _createProduct;
    private readonly ObservableCollection<ProformaLineVm> _lines = new();
    private readonly PurchaseProforma? _existing;
    private readonly Company _company;
    private readonly bool _readOnly;

    private bool _isLoaded;
    private bool _syncingInvDiscount;

    public DateTime IssueDate { get; private set; }
    public DateTime ValidUntil { get; private set; }
    public int SupplierId { get; private set; }
    public ProformaStatus SelectedStatus { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal Discount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Shipping { get; private set; }
    public string? Notes { get; private set; }
    public List<ProformaItemInput> Items { get; private set; } = new();

    public PurchaseProformaDialog(
        List<Supplier> suppliers,
        List<Product> products,
        Dictionary<int, decimal> stockMap,
        List<ProductCategory> categories,
        Func<NewProductRequest, Product> createProduct,
        Company company,
        PurchaseProforma? existing = null)
    {
        InitializeComponent();
        _allSuppliers = suppliers;
        _categories = categories;
        _createProduct = createProduct;
        _company = company;
        _existing = existing;
        _allProducts = products
            .Select(p => new ProductPickerItem
            {
                Product = p,
                Stock = stockMap.TryGetValue(p.Id, out var s) ? s : 0m,
            })
            .ToList();

        SupplierBox.ItemsSource = _allSuppliers;
        ProductBox.ItemsSource = _allProducts;
        ProductBox.SelectedIndex = _allProducts.Count > 0 ? 0 : -1;
        LinesGrid.ItemsSource = _lines;

        if (existing is not null)
        {
            var effStatus = ProformaHelper.EffectiveStatus(existing.Status, existing.ValidUntil);
            _readOnly = existing.Status is ProformaStatus.Converted or ProformaStatus.Cancelled;

            DialogTitleText.Text = _readOnly
                ? $"مشاهده پیش‌فاکتور خرید شماره {PersianNumberHelper.ToPersianDigits(existing.ProformaNumber.ToString())}"
                : $"ویرایش پیش‌فاکتور خرید شماره {PersianNumberHelper.ToPersianDigits(existing.ProformaNumber.ToString())}";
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
            SupplierBox.SelectedItem = _allSuppliers.FirstOrDefault(s => s.Id == existing.SupplierId);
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
            SupplierBox.SelectedIndex = _allSuppliers.Count > 0 ? 0 : -1;
            Loaded += (_, _) => ProductSearchBox.Focus();
        }

        _isLoaded = true;
        UpdateSupplierInfo();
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

    private void OnSupplierSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        var q = InputValidation.NormalizeDigits(SupplierSearchBox.Text).Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allSuppliers
            : _allSuppliers.Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || InputValidation.NormalizeDigits(s.Code).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(s.Phone) && InputValidation.NormalizeDigits(s.Phone).Contains(q, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        var prev = SupplierBox.SelectedItem as Supplier;
        SupplierBox.ItemsSource = filtered;
        SupplierBox.SelectedItem = prev is not null && filtered.Contains(prev) ? prev : filtered.FirstOrDefault();
        UpdateSupplierInfo();
    }

    private void OnSupplierSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SupplierBox.Items.Count > 0)
        {
            if (SupplierBox.SelectedIndex < 0) SupplierBox.SelectedIndex = 0;
            ProductSearchBox.Focus();
            e.Handled = true;
        }
    }

    private void OnSupplierSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoaded) UpdateSupplierInfo();
    }

    private void UpdateSupplierInfo()
    {
        if (SupplierBox.SelectedItem is not Supplier s)
        {
            SupplierInfoText.Text = "تأمین‌کننده انتخاب نشده است.";
            return;
        }
        var phone = string.IsNullOrWhiteSpace(s.Phone) ? "" : $" | تلفن: {s.Phone}";
        SupplierInfoText.Text = $"کد: {s.Code}{phone}";
    }

    private void OnProductSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        var q = InputValidation.NormalizeDigits(ProductSearchBox.Text).Trim();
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

    private void OnProductSearchPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        var q = InputValidation.NormalizeDigits(ProductSearchBox.Text).Trim();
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
        ProductSearchBox.Clear();
        QuickQtyBox.Text = "1";
        ProductSearchBox.Focus();
    }

    private void OnProductSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoaded) UpdateSelectedProductInfo();
    }

    private void UpdateSelectedProductInfo()
    {
        if (ProductBox.SelectedItem is not ProductPickerItem item)
        {
            SelectedProductInfoText.Text = "موجودی: — | بهای میانگین خرید: —";
            return;
        }
        var p = item.Product;
        var stockStr = p.TrackInventory ? $"{PersianNumberHelper.FormatMoney(item.Stock)} {p.UnitName}" : "نامحدود";
        SelectedProductInfoText.Text = $"موجودی فعلی: {stockStr}  |  بهای میانگین خرید: {PersianNumberHelper.FormatMoneyRial(p.AverageCost)}  |  واحد: {p.UnitName}";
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
        ProductSearchBox.Focus();
    }

    private void OnCreateNewProduct(object sender, RoutedEventArgs e)
    {
        var dlg = new ProductDialog(_categories) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var req = new NewProductRequest(dlg.Code, dlg.Name, dlg.Barcode, dlg.CategoryId, dlg.UnitName, dlg.SalesPrice, dlg.MinimumStock);
            var created = _createProduct(req);
            var pickerItem = new ProductPickerItem { Product = created, Stock = 0m };
            _allProducts.Insert(0, pickerItem);
            ProductSearchBox.Clear();
            ProductBox.ItemsSource = null;
            ProductBox.ItemsSource = _allProducts;
            ProductBox.SelectedItem = pickerItem;
            AddOrIncrementProduct(pickerItem);
            ProductStatusText.Text = $"کالای جدید «{created.Name}» تعریف و اضافه شد (موجودی: ۰)";
            HideValidation();
        }
        catch (Exception ex)
        {
            ShowValidation(ex.Message);
        }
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
                qty, item.Product.AverageCost, 0m, 0m, null, RecalculateTotals));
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
        ProformaPrintHelper.ShowPrintPreview(this, ProformaPrintHelper.FromPurchaseProforma(_existing, _company));
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_readOnly) return;
        HideValidation();

        if (SupplierBox.SelectedItem is not Supplier supplier)
        {
            ShowValidation("تأمین‌کننده را انتخاب کنید.");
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
                ShowValidation($"قیمت خرید ردیف {l.RowNumber} ({l.ProductName}) نامعتبر است.");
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
        SupplierId = supplier.Id;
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
