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

public sealed class PurchaseInvoiceLineVm : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private int _rowNumber;
    private string _quantityText = "1";
    private string _unitPriceText = "0";
    private string _discountPercentText = "0";
    private string _discountAmountText = "0";
    private bool _syncingDiscount;

    public Product Product { get; }
    public decimal Stock { get; }
    public int RowNumber { get => _rowNumber; set { _rowNumber = value; OnPropertyChanged(); } }
    public string ProductCode => Product.Code;
    public string ProductName => Product.Name;
    public string UnitName => Product.UnitName;
    public string StockDisplay => Product.TrackInventory ? PersianNumberHelper.FormatMoney(Stock) : "نامحدود";

    public decimal Quantity => InputValidation.TryParsePositiveDecimal(_quantityText, out var q) ? q : 0m;
    public decimal UnitPrice => InputValidation.TryParseNonNegativeDecimal(_unitPriceText, true, out var p) ? p : -1m;
    public decimal DiscountPercent => InputValidation.TryParseNonNegativeDecimal(_discountPercentText, true, out var dp) ? dp : -1m;
    public decimal DiscountAmount => InputValidation.TryParseNonNegativeDecimal(_discountAmountText, true, out var da) ? da : -1m;

    public decimal GrossTotal => Quantity > 0m && UnitPrice >= 0m ? Quantity * UnitPrice : 0m;
    public decimal EffectiveDiscount => DiscountAmount >= 0m ? Math.Min(DiscountAmount, GrossTotal) : 0m;
    public decimal LineTotal => Math.Max(0m, GrossTotal - EffectiveDiscount);
    public string LineTotalDisplay => PersianNumberHelper.FormatMoney(LineTotal);

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            if (_quantityText == value) return;
            _quantityText = value;
            if (DiscountPercent > 0m && DiscountPercent <= 100m) SyncDiscountAmountFromPercent();
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineTotalDisplay));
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
            if (DiscountPercent > 0m && DiscountPercent <= 100m) SyncDiscountAmountFromPercent();
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineTotalDisplay));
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
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineTotalDisplay));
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
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineTotalDisplay));
            _onChanged();
        }
    }

    public PurchaseInvoiceLineVm(Product product, decimal stock, decimal initialQty, decimal initialUnitPrice, Action onChanged)
    {
        Product = product;
        Stock = stock;
        _onChanged = onChanged;
        _quantityText = initialQty.ToString("0.####");
        _unitPriceText = initialUnitPrice.ToString("0");
    }

    public void SetPresetDiscount(decimal pct, decimal amt)
    {
        _syncingDiscount = true;
        _discountPercentText = pct > 0m ? pct.ToString("0.##") : "0";
        _discountAmountText = amt.ToString("0");
        _syncingDiscount = false;
        OnPropertyChanged(nameof(DiscountPercentText));
        OnPropertyChanged(nameof(DiscountAmountText));
        OnPropertyChanged(nameof(LineTotalDisplay));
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

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class PurchaseInvoiceDialog : Window
{
    private readonly List<Supplier> _allSuppliers;
    private readonly Dictionary<int, decimal> _supplierBalances;
    private readonly List<ProductPickerItem> _allProducts;
    private readonly List<TreasuryAccount> _treasury;
    private readonly List<WarehouseOption> _warehouseOptions;
    private readonly PurchaseInvoice? _existingDraft;
    private readonly ObservableCollection<PurchaseInvoiceLineVm> _lines = new();
    private readonly ObservableCollection<SalesCheckEntryVm> _checks = new();

    private bool _isLoaded;
    private bool _syncingInvDiscount;
    private bool _recalculating;
    private bool _autoFollowMode = true;
    private decimal _currentPayable;

    public DateTime InvoiceDate { get; private set; }
    public int SupplierId { get; private set; }
    public InvoiceType InvoiceType { get; private set; } = InvoiceType.Credit;
    public int? SelectedWarehouseId { get; private set; }
    public string? SupplierInvoiceNumber { get; private set; }
    public DateTime? SupplierInvoiceDate { get; private set; }
    public int CashAccountId { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal Discount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal DutiesRate { get; private set; }
    public decimal Shipping { get; private set; }
    public decimal OtherCharges { get; private set; }
    public string? Notes { get; private set; }
    public bool SaveAsDraft { get; private set; }
    public bool SaveAsSuspended { get; private set; }
    public List<PurchaseInvoiceItemInput> Items { get; private set; } = new();
    public List<PurchaseSettlementInput> Settlements { get; private set; } = new();

    public PurchaseInvoiceDialog(
        List<Supplier> suppliers,
        List<Product> products,
        List<TreasuryAccount> treasury,
        Dictionary<int, decimal>? stockMap = null,
        Dictionary<int, decimal>? supplierBalances = null,
        List<Warehouse>? warehouses = null,
        PurchaseInvoice? existingDraft = null)
    {
        InitializeComponent();

        _allSuppliers = suppliers;
        _supplierBalances = supplierBalances ?? new Dictionary<int, decimal>();
        _treasury = treasury;
        _existingDraft = existingDraft;

        _warehouseOptions = new List<WarehouseOption> { new() { Id = null, Label = "انبار پیش‌فرض" } };
        if (warehouses is not null)
        {
            foreach (var w in warehouses
                         .Where(w => w.IsActive)
                         .OrderByDescending(w => !w.IsScrapWarehouse && w.Code == "WH-01")
                         .ThenBy(w => w.IsScrapWarehouse)
                         .ThenBy(w => w.Code)
                         .ThenBy(w => w.Name))
                _warehouseOptions.Add(new WarehouseOption { Id = w.Id, Label = w.Name });
        }

        _allProducts = products
            .Select(p => new ProductPickerItem
            {
                Product = p,
                Stock = stockMap is not null && stockMap.TryGetValue(p.Id, out var s) ? s : 0m,
            })
            .ToList();

        WarehouseBox.ItemsSource = _warehouseOptions;
        WarehouseBox.SelectedIndex = _warehouseOptions.Count > 1 ? 1 : 0;

        SupplierBox.ItemsSource = _allSuppliers;
        SupplierBox.SelectedIndex = _allSuppliers.Count > 0 ? 0 : -1;
        ProductBox.ItemsSource = _allProducts;
        ProductBox.SelectedIndex = _allProducts.Count > 0 ? 0 : -1;

        var defaultCash = _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Cash) ?? _treasury.FirstOrDefault();
        var defaultBank = _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank && t.IsDefaultPayment)
                          ?? _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank)
                          ?? _treasury.FirstOrDefault();
        CashTreasuryBox.ItemsSource = _treasury;
        CashTreasuryBox.SelectedItem = defaultCash;
        BankTreasuryBox.ItemsSource = _treasury;
        BankTreasuryBox.SelectedItem = defaultBank;

        LinesGrid.ItemsSource = _lines;
        ChecksList.ItemsSource = _checks;

        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        JYearBox.Text = today.Year.ToString();
        JMonthBox.Text = today.Month.ToString();
        JDayBox.Text = today.Day.ToString();
        CheckJYearBox.Text = today.Year.ToString();
        CheckJMonthBox.Text = today.Month.ToString();
        CheckJDayBox.Text = today.Day.ToString();

        if (_existingDraft is not null)
        {
            Title = $"ویرایش فاکتور خرید شماره {_existingDraft.InvoiceNumber} ({SalesInvoiceSummary.InvoiceStatusLabel(_existingDraft.Status)}) | NovinBin";
            HeaderTitleText.Text = $"ویرایش فاکتور خرید #{PersianNumberHelper.ToPersianDigits(_existingDraft.InvoiceNumber.ToString())} ({SalesInvoiceSummary.InvoiceStatusLabel(_existingDraft.Status)})";
            PrefillFromDraft(_existingDraft);
        }

        _isLoaded = true;
        UpdateSupplierInfo();
        UpdateSelectedProductInfo();
        RecalculateAll();
        Loaded += (_, _) => BarcodeSearchBox.Focus();
    }

    private void PrefillFromDraft(PurchaseInvoice draft)
    {
        var j = PersianCalendarHelper.ToJalali(draft.Date);
        JYearBox.Text = j.Year.ToString();
        JMonthBox.Text = j.Month.ToString();
        JDayBox.Text = j.Day.ToString();

        SupplierInvNumBox.Text = draft.SupplierInvoiceNumber ?? "";
        if (draft.SupplierInvoiceDate.HasValue)
        {
            var sj = PersianCalendarHelper.ToJalali(draft.SupplierInvoiceDate.Value);
            SupJYearBox.Text = sj.Year.ToString();
            SupJMonthBox.Text = sj.Month.ToString();
            SupJDayBox.Text = sj.Day.ToString();
        }

        var sup = _allSuppliers.FirstOrDefault(s => s.Id == draft.SupplierId);
        if (sup is not null) SupplierBox.SelectedItem = sup;

        var wh = _warehouseOptions.FirstOrDefault(w => w.Id == draft.WarehouseId);
        if (wh is not null) WarehouseBox.SelectedItem = wh;

        InvDiscountPctBox.Text = draft.DiscountPercent.ToString("0.##");
        InvDiscountAmtBox.Text = draft.Discount.ToString("0");
        TaxBox.Text = draft.TaxRate.ToString("0.##");
        DutiesBox.Text = draft.DutiesRate.ToString("0.##");
        ShippingBox.Text = draft.ShippingCost.ToString("0");
        OtherChargesBox.Text = draft.OtherCharges.ToString("0");
        NotesBox.Text = draft.Notes ?? "";

        foreach (var l in draft.Lines)
        {
            var picker = _allProducts.FirstOrDefault(p => p.Product.Id == l.ProductId);
            var product = picker?.Product ?? l.Product;
            if (product is null) continue;
            var vm = new PurchaseInvoiceLineVm(product, picker?.Stock ?? 0m, l.Quantity, l.UnitPrice, RecalculateAll);
            if (l.DiscountPercent > 0m || l.DiscountAmount > 0m)
                vm.SetPresetDiscount(l.DiscountPercent, l.DiscountAmount);
            _lines.Add(vm);
        }
        RenumberLines();

        if (draft.Settlements.Count > 0)
        {
            _autoFollowMode = false;
            var cash = draft.Settlements.FirstOrDefault(s => s.Method == SettlementMethod.Cash);
            if (cash is not null)
            {
                CashAmountBox.Text = cash.Amount.ToString("0");
                var acc = _treasury.FirstOrDefault(t => t.Id == cash.TreasuryAccountId);
                if (acc is not null) CashTreasuryBox.SelectedItem = acc;
            }
            var bank = draft.Settlements.FirstOrDefault(s => s.Method == SettlementMethod.BankTransfer);
            if (bank is not null)
            {
                BankAmountBox.Text = bank.Amount.ToString("0");
                var acc = _treasury.FirstOrDefault(t => t.Id == bank.TreasuryAccountId);
                if (acc is not null) BankTreasuryBox.SelectedItem = acc;
                BankRefBox.Text = bank.ReferenceNumber ?? "";
            }
            var credit = draft.Settlements.FirstOrDefault(s => s.Method == SettlementMethod.Credit);
            if (credit is not null) CreditAmountBox.Text = credit.Amount.ToString("0");

            foreach (var ch in draft.Settlements.Where(s => s.Method == SettlementMethod.Check))
            {
                _checks.Add(new SalesCheckEntryVm
                {
                    Amount = ch.Amount,
                    CheckNumber = ch.CheckNumber ?? "",
                    BankName = ch.BankName,
                    DueDate = ch.CheckDueDate ?? DateTime.Today,
                });
            }
        }
    }

    public List<(int ProductId, decimal Qty, decimal UnitPrice)> GetItems() =>
        Items.Select(i => (i.ProductId, i.Quantity, i.UnitPrice)).ToList();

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

        var previous = SupplierBox.SelectedItem as Supplier;
        SupplierBox.ItemsSource = filtered;
        if (previous is not null && filtered.Contains(previous))
            SupplierBox.SelectedItem = previous;
        else
            SupplierBox.SelectedIndex = filtered.Count > 0 ? 0 : -1;
        UpdateSupplierInfo();
    }

    private void OnSupplierSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SupplierBox.Items.Count > 0)
        {
            if (SupplierBox.SelectedIndex < 0) SupplierBox.SelectedIndex = 0;
            BarcodeSearchBox.Focus();
            e.Handled = true;
        }
    }

    private void OnSupplierSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoaded) return;
        UpdateSupplierInfo();
        UpdateSettlementDisplay();
    }

    private void UpdateSupplierInfo()
    {
        if (SupplierBox.SelectedItem is not Supplier s)
        {
            SupplierInfoText.Text = "تأمین‌کننده انتخاب نشده است.";
            return;
        }
        var bal = _supplierBalances.TryGetValue(s.Id, out var b) ? b : 0m;
        var phonePart = string.IsNullOrWhiteSpace(s.Phone) ? "" : $" | تلفن: {s.Phone}";
        SupplierInfoText.Text = $"کد: {s.Code}{phonePart} | مانده فعلی (بستانکاری): {PersianNumberHelper.FormatMoneyRial(bal)}";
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

        var previous = ProductBox.SelectedItem as ProductPickerItem;
        ProductBox.ItemsSource = filtered;
        if (previous is not null && filtered.Contains(previous))
            ProductBox.SelectedItem = previous;
        else
            ProductBox.SelectedIndex = filtered.Count > 0 ? 0 : -1;

        ProductStatusText.Text = string.IsNullOrEmpty(q)
            ? ""
            : $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString())} کالا یافت شد";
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
        if (match is null)
        {
            ShowValidation("کالایی با این نام، کد یا بارکد یافت نشد.");
            return;
        }
        AddOrIncrementProduct(match);
        BarcodeSearchBox.Clear();
        QuickQtyBox.Text = "1";
        BarcodeSearchBox.Focus();
    }

    private void OnProductSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoaded) return;
        UpdateSelectedProductInfo();
    }

    private void UpdateSelectedProductInfo()
    {
        if (ProductBox.SelectedItem is not ProductPickerItem item)
        {
            SelectedProductStockText.Text = "موجودی فعلی: —";
            SelectedProductLastBuyText.Text = "آخرین خرید: —";
            SelectedProductAvgCostText.Text = "میانگین بهای تمام‌شده: —";
            SelectedProductUnitText.Text = "واحد: —";
            return;
        }
        var p = item.Product;
        SelectedProductStockText.Text = p.TrackInventory
            ? $"موجودی فعلی: {PersianNumberHelper.FormatMoney(item.Stock)} {p.UnitName}"
            : "موجودی: نامحدود";
        SelectedProductLastBuyText.Text = $"آخرین خرید: {PersianNumberHelper.FormatMoney(p.LastPurchasePrice)}";
        SelectedProductAvgCostText.Text = $"میانگین بهای تمام‌شده: {PersianNumberHelper.FormatMoney(p.AverageCost)}";
        SelectedProductUnitText.Text = $"واحد: {p.UnitName}";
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

        var existing = _lines.FirstOrDefault(l => l.Product.Id == item.Product.Id);
        if (existing is not null)
        {
            existing.AddQuantity(qty);
            ProductStatusText.Text = $"تعداد «{item.Product.Name}» افزایش یافت";
        }
        else
        {
            var initialBuy = item.Product.LastPurchasePrice > 0m ? item.Product.LastPurchasePrice : item.Product.AverageCost;
            var vm = new PurchaseInvoiceLineVm(item.Product, item.Stock, qty, initialBuy, RecalculateAll);
            _lines.Add(vm);
            RenumberLines();
            ProductStatusText.Text = $"«{item.Product.Name}» اضافه شد";
        }
        ProductStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
        HideValidation();
        RecalculateAll();
    }

    private void OnIncrementLineQty(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PurchaseInvoiceLineVm vm)
            vm.AddQuantity(1m);
    }

    private void OnDecrementLineQty(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PurchaseInvoiceLineVm vm)
            vm.AddQuantity(-1m);
    }

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PurchaseInvoiceLineVm vm)
        {
            _lines.Remove(vm);
            RenumberLines();
            RecalculateAll();
        }
    }

    private void RenumberLines()
    {
        for (var i = 0; i < _lines.Count; i++)
            _lines[i].RowNumber = i + 1;
        LineCountText.Text = $"{PersianNumberHelper.ToPersianDigits(_lines.Count.ToString())} ردیف";
    }

    private void OnInvDiscountPctChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded || _syncingInvDiscount) return;
        _syncingInvDiscount = true;
        var subAfterLines = _lines.Sum(l => l.LineTotal);
        if (InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, true, out var pct) && pct <= 100m)
            InvDiscountAmtBox.Text = AccountingEngine.Round(subAfterLines * pct / 100m).ToString("0");
        _syncingInvDiscount = false;
        RecalculateAll();
    }

    private void OnInvDiscountAmtChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded || _syncingInvDiscount) return;
        _syncingInvDiscount = true;
        InvDiscountPctBox.Text = "0";
        _syncingInvDiscount = false;
        RecalculateAll();
    }

    private void OnTotalsInputChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        RecalculateAll();
    }

    private void RecalculateAll()
    {
        if (!_isLoaded || _recalculating) return;
        _recalculating = true;
        try
        {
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
            var taxRate = InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, true, out var tr) && InputValidation.IsValidTaxRate(tr) ? tr : 0m;
            var dutiesRate = InputValidation.TryParseNonNegativeDecimal(DutiesBox.Text, true, out var dr) && dr <= 100m ? dr : 0m;
            var shipping = InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, true, out var sh) ? AccountingEngine.Round(sh) : 0m;
            var otherCharges = InputValidation.TryParseNonNegativeDecimal(OtherChargesBox.Text, true, out var oc) ? AccountingEngine.Round(oc) : 0m;

            var clampedInvDisc = Math.Min(invDiscAmt, subAfterLines);
            var netPurchase = subAfterLines - clampedInvDisc;
            var taxAmount = AccountingEngine.Round(netPurchase * taxRate / 100m);
            var dutiesAmount = AccountingEngine.Round(netPurchase * dutiesRate / 100m);
            var total = netPurchase + taxAmount + dutiesAmount + shipping + otherCharges;

            _currentPayable = total;

            SumGrossText.Text = PersianNumberHelper.FormatMoneyRial(grossSub);
            SumLineDiscText.Text = PersianNumberHelper.FormatMoney(lineDiscSum);
            SumInvDiscText.Text = PersianNumberHelper.FormatMoneyRial(invDiscAmt);
            SumTaxText.Text = PersianNumberHelper.FormatMoney(taxAmount);
            SumDutiesText.Text = PersianNumberHelper.FormatMoneyRial(dutiesAmount);
            SumLandedChargesText.Text = PersianNumberHelper.FormatMoneyRial(shipping + otherCharges);
            SumPayableText.Text = PersianNumberHelper.FormatMoneyRial(total);

            if (_autoFollowMode)
            {
                _autoFollowMode = false;
                CashAmountBox.Text = "0";
                BankAmountBox.Text = "0";
                CreditAmountBox.Text = total.ToString("0");
                _autoFollowMode = true;
            }
            UpdateSettlementDisplay();
        }
        finally
        {
            _recalculating = false;
        }
    }

    private void OnSettlementChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        if (sender is TextBox tb && tb.IsFocused)
            _autoFollowMode = false;
        UpdateSettlementDisplay();
    }

    private decimal ParseCash() => InputValidation.TryParseNonNegativeDecimal(CashAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal ParseBank() => InputValidation.TryParseNonNegativeDecimal(BankAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal ParseCredit() => InputValidation.TryParseNonNegativeDecimal(CreditAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal SumChecks() => _checks.Sum(c => c.Amount);

    private void UpdateSettlementDisplay()
    {
        var sum = ParseCash() + ParseBank() + SumChecks() + ParseCredit();
        var diff = _currentPayable - sum;

        SettlementPaidText.Text = $"جمع تسویه‌ها: {PersianNumberHelper.FormatMoneyRial(sum)}";
        SettlementDiffText.Text = $"اختلاف: {PersianNumberHelper.FormatMoneyRial(diff)}";

        if (diff == 0m)
        {
            SettlementStatusBorder.Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));
            SettlementStatusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
            SettlementStateText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            SettlementDiffText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            SettlementStateText.Text = "تراز کامل";
        }
        else if (diff > 0m)
        {
            SettlementStatusBorder.Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7));
            SettlementStatusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            SettlementStateText.Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            SettlementDiffText.Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            SettlementStateText.Text = "کسر تسویه";
        }
        else
        {
            SettlementStatusBorder.Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2));
            SettlementStatusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            SettlementStateText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            SettlementDiffText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            SettlementStateText.Text = "اضافه‌پرداخت";
        }

        if (SupplierBox.SelectedItem is Supplier s)
        {
            var prev = _supplierBalances.TryGetValue(s.Id, out var b) ? b : 0m;
            var next = prev + ParseCredit();
            NewSupplierBalanceText.Text = $"مانده جدید تأمین‌کننده: {PersianNumberHelper.FormatMoneyRial(next)}";
        }
        else
        {
            NewSupplierBalanceText.Text = "مانده جدید تأمین‌کننده: —";
        }
    }

    private void OnPresetAllCash(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = _currentPayable.ToString("0");
        BankAmountBox.Text = "0";
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnPresetAllBank(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = _currentPayable.ToString("0");
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnPresetAllCredit(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = "0";
        CreditAmountBox.Text = _currentPayable.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnClearSettlements(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = "0";
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnFillCashRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        CashAmountBox.Text = Math.Max(0m, _currentPayable - (ParseBank() + SumChecks() + ParseCredit())).ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnFillBankRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        BankAmountBox.Text = Math.Max(0m, _currentPayable - (ParseCash() + SumChecks() + ParseCredit())).ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnFillCreditRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        CreditAmountBox.Text = Math.Max(0m, _currentPayable - (ParseCash() + ParseBank() + SumChecks())).ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnAddCheckSettlement(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rawAmt = CheckAmountBox.Text.Trim();
        decimal amt;
        if (string.IsNullOrEmpty(rawAmt))
        {
            amt = Math.Max(0m, _currentPayable - (ParseCash() + ParseBank() + SumChecks() + ParseCredit()));
            if (amt <= 0m) { ShowValidation("مبلغ چک را وارد کنید."); return; }
        }
        else if (!InputValidation.TryParsePositiveDecimal(rawAmt, out amt))
        {
            ShowValidation("مبلغ چک باید عدد مثبت باشد.");
            return;
        }
        amt = AccountingEngine.Round(amt);

        var checkNum = CheckNumberBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(checkNum)) { ShowValidation("شماره چک پرداختنی را وارد کنید."); return; }
        if (!InputValidation.TryParseJalaliDate(CheckJYearBox.Text, CheckJMonthBox.Text, CheckJDayBox.Text, out var dueDate))
        {
            ShowValidation("تاریخ سررسید چک نامعتبر است.");
            return;
        }
        var bankName = string.IsNullOrWhiteSpace(CheckBankBox.Text) ? null : CheckBankBox.Text.Trim();
        if (_checks.Any(c => string.Equals(c.CheckNumber, checkNum, StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(c.BankName ?? "", bankName ?? "", StringComparison.OrdinalIgnoreCase)))
        {
            ShowValidation("چک با این شماره و بانک قبلاً اضافه شده است.");
            return;
        }

        _checks.Add(new SalesCheckEntryVm { Amount = amt, CheckNumber = checkNum, BankName = bankName, DueDate = dueDate });
        CheckAmountBox.Clear();
        CheckNumberBox.Clear();
        CheckBankBox.Clear();
        HideValidation();
        UpdateSettlementDisplay();
    }

    private void OnRemoveCheckSettlement(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SalesCheckEntryVm vm)
        {
            _checks.Remove(vm);
            UpdateSettlementDisplay();
        }
    }

    private void OnSave(object sender, RoutedEventArgs e) => CommitSave(saveAsDraft: false, saveAsSuspended: false);
    private void OnSaveDraft(object sender, RoutedEventArgs e) => CommitSave(saveAsDraft: true, saveAsSuspended: false);
    private void OnSaveSuspended(object sender, RoutedEventArgs e) => CommitSave(saveAsDraft: false, saveAsSuspended: true);

    private void CommitSave(bool saveAsDraft, bool saveAsSuspended)
    {
        HideValidation();
        var confirmImmediately = !saveAsDraft && !saveAsSuspended;

        if (SupplierBox.SelectedItem is not Supplier supplier)
        {
            ShowValidation("تأمین‌کننده را انتخاب کنید.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(JYearBox.Text, JMonthBox.Text, JDayBox.Text, out var invoiceDate))
        {
            ShowValidation("تاریخ ثبت فاکتور نامعتبر است.");
            return;
        }

        DateTime? supDate = null;
        if (!string.IsNullOrWhiteSpace(SupJYearBox.Text) || !string.IsNullOrWhiteSpace(SupJMonthBox.Text) || !string.IsNullOrWhiteSpace(SupJDayBox.Text))
        {
            if (!InputValidation.TryParseJalaliDate(SupJYearBox.Text, SupJMonthBox.Text, SupJDayBox.Text, out var sd))
            {
                ShowValidation("تاریخ فاکتور تأمین‌کننده نامعتبر است.");
                return;
            }
            supDate = sd;
        }

        if (_lines.Count == 0)
        {
            ShowValidation("حداقل یک کالا به فاکتور خرید اضافه کنید.");
            return;
        }

        var itemInputs = new List<PurchaseInvoiceItemInput>();
        decimal subAfterLines = 0m;
        foreach (var line in _lines)
        {
            if (!InputValidation.TryParsePositiveDecimal(line.QuantityText, out var qty))
            {
                ShowValidation($"تعداد ردیف {line.RowNumber} ({line.ProductName}) باید عدد مثبت باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.UnitPriceText, false, out var price))
            {
                ShowValidation($"قیمت خرید ردیف {line.RowNumber} ({line.ProductName}) نامعتبر است.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.DiscountPercentText, true, out var discPct) || discPct > 100m)
            {
                ShowValidation($"درصد تخفیف ردیف {line.RowNumber} باید بین ۰ تا ۱۰۰ باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.DiscountAmountText, true, out var discAmt))
            {
                ShowValidation($"مبلغ تخفیف ردیف {line.RowNumber} نامعتبر است.");
                return;
            }
            var gross = qty * price;
            discAmt = discPct > 0m && discAmt == 0m ? AccountingEngine.Round(gross * discPct / 100m) : AccountingEngine.Round(discAmt);
            if (discAmt > gross)
            {
                ShowValidation($"تخفیف ردیف {line.RowNumber} ({line.ProductName}) نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");
                return;
            }
            subAfterLines += gross - discAmt;
            itemInputs.Add(new PurchaseInvoiceItemInput(line.Product.Id, qty, price, discPct, discAmt));
        }

        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, true, out var invDiscPct) || invDiscPct > 100m)
        {
            ShowValidation("درصد تخفیف کل فاکتور باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountAmtBox.Text, true, out var invDiscAmt))
        {
            ShowValidation("مبلغ تخفیف کل فاکتور نامعتبر است.");
            return;
        }
        invDiscAmt = invDiscPct > 0m && invDiscAmt == 0m ? AccountingEngine.Round(subAfterLines * invDiscPct / 100m) : AccountingEngine.Round(invDiscAmt);
        if (invDiscAmt > subAfterLines)
        {
            ShowValidation("مبلغ تخفیف کل نمی‌تواند بیشتر از جمع خالص اقلام باشد.");
            return;
        }

        if (!InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, true, out var taxRate) || !InputValidation.IsValidTaxRate(taxRate))
        {
            ShowValidation("درصد مالیات باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(DutiesBox.Text, true, out var dutiesRate) || dutiesRate > 100m)
        {
            ShowValidation("درصد عوارض باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, true, out var shipping))
        {
            ShowValidation("هزینه حمل نامعتبر است.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(OtherChargesBox.Text, true, out var otherCharges))
        {
            ShowValidation("مبلغ سایر هزینه‌ها نامعتبر است.");
            return;
        }
        shipping = AccountingEngine.Round(shipping);
        otherCharges = AccountingEngine.Round(otherCharges);

        var netPurchase = subAfterLines - invDiscAmt;
        var total = netPurchase + AccountingEngine.Round(netPurchase * taxRate / 100m) + AccountingEngine.Round(netPurchase * dutiesRate / 100m) + shipping + otherCharges;

        if (!InputValidation.TryParseNonNegativeDecimal(CashAmountBox.Text, true, out var cashAmt)
            || !InputValidation.TryParseNonNegativeDecimal(BankAmountBox.Text, true, out var bankAmt)
            || !InputValidation.TryParseNonNegativeDecimal(CreditAmountBox.Text, true, out var creditAmt))
        {
            ShowValidation("مبالغ پرداختی نامعتبر هستند.");
            return;
        }
        cashAmt = AccountingEngine.Round(cashAmt);
        bankAmt = AccountingEngine.Round(bankAmt);
        creditAmt = AccountingEngine.Round(creditAmt);

        var settlements = new List<PurchaseSettlementInput>();
        if (cashAmt > 0m)
        {
            if (CashTreasuryBox.SelectedItem is not TreasuryAccount cashAcc)
            {
                ShowValidation("حساب صندوق/بانک برای پرداخت نقدی را انتخاب کنید.");
                return;
            }
            settlements.Add(new PurchaseSettlementInput(SettlementMethod.Cash, cashAmt, cashAcc.Id));
        }
        if (bankAmt > 0m)
        {
            if (BankTreasuryBox.SelectedItem is not TreasuryAccount bankAcc)
            {
                ShowValidation("حساب بانکی برای حواله بانکی را انتخاب کنید.");
                return;
            }
            var refNum = string.IsNullOrWhiteSpace(BankRefBox.Text) ? null : BankRefBox.Text.Trim();
            settlements.Add(new PurchaseSettlementInput(SettlementMethod.BankTransfer, bankAmt, bankAcc.Id, ReferenceNumber: refNum));
        }
        foreach (var ch in _checks)
        {
            settlements.Add(new PurchaseSettlementInput(SettlementMethod.Check, ch.Amount, CheckNumber: ch.CheckNumber, BankName: ch.BankName, CheckDueDate: ch.DueDate));
        }
        if (creditAmt > 0m)
            settlements.Add(new PurchaseSettlementInput(SettlementMethod.Credit, creditAmt));

        var sum = settlements.Sum(s => s.Amount);
        if (confirmImmediately)
        {
            if (total > 0m && sum != total)
            {
                ShowValidation($"جمع مبالغ تسویه ({PersianNumberHelper.FormatMoneyRial(sum)}) باید دقیقاً برابر با مبلغ قابل پرداخت ({PersianNumberHelper.FormatMoneyRial(total)}) باشد.");
                return;
            }
            if (total == 0m && sum > 0m)
            {
                ShowValidation("برای فاکتور صفر ریالی نباید پرداخت ثبت شود.");
                return;
            }
        }
        else if (settlements.Count > 0 && sum != total)
        {
            settlements.Clear();
        }

        var distinctMethods = settlements.Select(s => s.Method).Distinct().ToList();
        var computedType = distinctMethods.Count == 1 && distinctMethods[0] == SettlementMethod.Credit
            ? InvoiceType.Credit
            : distinctMethods.Count > 0 && distinctMethods.All(m => m is SettlementMethod.Cash or SettlementMethod.BankTransfer)
                ? InvoiceType.Cash
                : InvoiceType.Mixed;

        var defaultCashId = (CashTreasuryBox.SelectedItem as TreasuryAccount)?.Id
                            ?? (BankTreasuryBox.SelectedItem as TreasuryAccount)?.Id
                            ?? _treasury.First().Id;

        InvoiceDate = invoiceDate;
        SupplierId = supplier.Id;
        InvoiceType = computedType;
        SelectedWarehouseId = (WarehouseBox.SelectedItem as WarehouseOption)?.Id;
        SupplierInvoiceNumber = string.IsNullOrWhiteSpace(SupplierInvNumBox.Text) ? null : SupplierInvNumBox.Text.Trim();
        SupplierInvoiceDate = supDate;
        CashAccountId = defaultCashId;
        DiscountPercent = invDiscPct;
        Discount = invDiscAmt;
        TaxRate = taxRate;
        DutiesRate = dutiesRate;
        Shipping = shipping;
        OtherCharges = otherCharges;
        Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        SaveAsDraft = saveAsDraft;
        SaveAsSuspended = saveAsSuspended;
        Items = itemInputs;
        Settlements = settlements;
        DialogResult = true;
    }

    private void ShowValidation(string message)
    {
        ValidationText.Text = message;
        ValidationBanner.Visibility = Visibility.Visible;
    }

    private void HideValidation()
    {
        ValidationBanner.Visibility = Visibility.Collapsed;
        ValidationText.Text = "";
    }
}
