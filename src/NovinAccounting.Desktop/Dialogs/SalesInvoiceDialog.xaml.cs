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

// Kept intact because PurchaseInvoiceDialog still uses this VM.
public class InvoiceLineVm
{
    public List<Product> Products { get; set; } = new();
    public Product? SelectedProduct { get; set; }
    public string Quantity { get; set; } = "";
    public string UnitPrice { get; set; } = "";
}

public sealed class ProductPickerItem
{
    public required Product Product { get; init; }
    public decimal Stock { get; init; }
    public string DisplayLabel =>
        $"{Product.Code} | {Product.Name}" +
        (string.IsNullOrWhiteSpace(Product.Barcode) ? "" : $" [{Product.Barcode}]") +
        $" — موجودی: {PersianNumberHelper.FormatMoney(Stock)}";
}

public sealed class SalesCheckEntryVm
{
    public decimal Amount { get; init; }
    public string CheckNumber { get; init; } = "";
    public string? BankName { get; init; }
    public DateTime DueDate { get; init; }
    public string DueDateJalali
    {
        get
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(DueDate);
            return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
        }
    }
    public string DisplayLabel =>
        $"چک {CheckNumber} | بانک: {BankName ?? "-"} | سررسید: {DueDateJalali} | مبلغ: {PersianNumberHelper.FormatMoneyRial(Amount)}";
}

public sealed class SaleTypeOption
{
    public int? Id { get; init; }
    public string Label { get; init; } = "";
}

public sealed class SellerOption
{
    public int? Id { get; init; }
    public string Label { get; init; } = "";
}

public sealed class WarehouseOption
{
    public int? Id { get; init; }
    public string Label { get; init; } = "";
}

public sealed class SalesInvoiceLineVm : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private int _rowNumber;
    private string _quantityText = "1";
    private string _unitPriceText = "0";
    private string _discountPercentText = "0";
    private string _discountAmountText = "0";
    private bool _syncingDiscount;
    private bool _applyingAutoDiscount;
    private decimal _otherLinesQtyForSameProduct;

    public int? AppliedDiscountRuleId { get; private set; }
    public string? AppliedDiscountTitle { get; private set; }
    public string AppliedDiscountBadge { get; private set; } = "";
    public Visibility DiscountBadgeVisibility => string.IsNullOrEmpty(AppliedDiscountBadge) ? Visibility.Collapsed : Visibility.Visible;
    public bool ManualDiscountOverride { get; private set; }

    public Product Product { get; }
    public decimal Stock { get; }
    public int RowNumber { get => _rowNumber; set { _rowNumber = value; OnPropertyChanged(); } }
    public string ProductCode => Product.Code;
    public string ProductName => Product.Name;
    public string StockDisplay => Product.TrackInventory ? PersianNumberHelper.FormatMoney(Stock) : "نامحدود";
    public string BuyPriceDisplay => PersianNumberHelper.FormatMoney(Product.AverageCost);

    public decimal Quantity => InputValidation.TryParsePositiveDecimal(_quantityText, out var q) ? q : 0m;
    public decimal UnitPrice => InputValidation.TryParseNonNegativeDecimal(_unitPriceText, allowEmptyAsZero: true, out var p) ? p : -1m;
    public decimal DiscountPercent => InputValidation.TryParseNonNegativeDecimal(_discountPercentText, allowEmptyAsZero: true, out var dp) ? dp : -1m;
    public decimal DiscountAmount => InputValidation.TryParseNonNegativeDecimal(_discountAmountText, allowEmptyAsZero: true, out var da) ? da : -1m;

    public decimal GrossTotal => Quantity > 0m && UnitPrice >= 0m ? Quantity * UnitPrice : 0m;
    public decimal EffectiveDiscount => DiscountAmount >= 0m ? Math.Min(DiscountAmount, GrossTotal) : 0m;
    public decimal LineTotal => Math.Max(0m, GrossTotal - EffectiveDiscount);
    public decimal LineCost => Quantity > 0m ? Quantity * Product.AverageCost : 0m;
    public decimal EstimatedProfit => LineTotal - LineCost;

    public string LineTotalDisplay => PersianNumberHelper.FormatMoney(LineTotal);
    public string ProfitDisplay => PersianNumberHelper.FormatMoney(EstimatedProfit);

    public Brush StockBrush
    {
        get
        {
            if (!Product.TrackInventory) return new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            var totalRequested = Quantity + _otherLinesQtyForSameProduct;
            if (totalRequested > Stock || Stock <= 0m) return new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            if (Stock <= Product.MinimumStock && Product.MinimumStock > 0m) return new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            return new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
        }
    }

    public Brush ProfitBrush => EstimatedProfit >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            if (_quantityText == value) return;
            _quantityText = value;
            if (DiscountPercent > 0m && DiscountPercent <= 100m)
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
            if (DiscountPercent > 0m && DiscountPercent <= 100m)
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
            if (!_syncingDiscount && !_applyingAutoDiscount)
            {
                ManualDiscountOverride = true;
                ClearDiscountMetadata();
                SyncDiscountAmountFromPercent();
            }
            NotifyComputed();
            if (!_applyingAutoDiscount) _onChanged();
        }
    }

    public string DiscountAmountText
    {
        get => _discountAmountText;
        set
        {
            if (_discountAmountText == value) return;
            _discountAmountText = value;
            if (!_syncingDiscount && !_applyingAutoDiscount)
            {
                ManualDiscountOverride = true;
                ClearDiscountMetadata();
                _syncingDiscount = true;
                _discountPercentText = "0";
                OnPropertyChanged(nameof(DiscountPercentText));
                _syncingDiscount = false;
            }
            NotifyComputed();
            if (!_applyingAutoDiscount) _onChanged();
        }
    }

    public SalesInvoiceLineVm(Product product, decimal stock, decimal initialQty, decimal initialUnitPrice, Action onChanged)
    {
        Product = product;
        Stock = stock;
        _onChanged = onChanged;
        _quantityText = initialQty.ToString("0.####");
        _unitPriceText = initialUnitPrice.ToString("0");
    }

    public void SetUnitPriceSilent(decimal price)
    {
        _unitPriceText = Math.Max(0m, AccountingEngine.Round(price)).ToString("0");
        OnPropertyChanged(nameof(UnitPriceText));
        NotifyComputed();
    }

    public void ApplyResolvedDiscount(ResolvedDiscount? resolved)
    {
        if (ManualDiscountOverride) return;
        _applyingAutoDiscount = true;
        _syncingDiscount = true;
        if (resolved is null)
        {
            _discountPercentText = "0";
            _discountAmountText = "0";
            ClearDiscountMetadata();
        }
        else
        {
            _discountPercentText = resolved.DiscountPercent > 0m ? resolved.DiscountPercent.ToString("0.##") : "0";
            _discountAmountText = resolved.DiscountAmount.ToString("0");
            AppliedDiscountRuleId = resolved.RuleId;
            AppliedDiscountTitle = resolved.Title;
            AppliedDiscountBadge = resolved.BadgeText;
        }
        _syncingDiscount = false;
        _applyingAutoDiscount = false;
        OnPropertyChanged(nameof(DiscountPercentText));
        OnPropertyChanged(nameof(DiscountAmountText));
        OnPropertyChanged(nameof(AppliedDiscountBadge));
        OnPropertyChanged(nameof(DiscountBadgeVisibility));
        NotifyComputed();
    }

    public void SetPresetDiscount(decimal pct, decimal amt, int? ruleId, string? ruleTitle)
    {
        _applyingAutoDiscount = true;
        _syncingDiscount = true;
        _discountPercentText = pct > 0m ? pct.ToString("0.##") : "0";
        _discountAmountText = amt.ToString("0");
        AppliedDiscountRuleId = ruleId;
        AppliedDiscountTitle = ruleTitle;
        AppliedDiscountBadge = string.IsNullOrWhiteSpace(ruleTitle) ? "" : ruleTitle;
        ManualDiscountOverride = ruleId is null && (pct > 0m || amt > 0m);
        _syncingDiscount = false;
        _applyingAutoDiscount = false;
        OnPropertyChanged(nameof(DiscountPercentText));
        OnPropertyChanged(nameof(DiscountAmountText));
        OnPropertyChanged(nameof(AppliedDiscountBadge));
        OnPropertyChanged(nameof(DiscountBadgeVisibility));
        NotifyComputed();
    }

    public void ResetManualDiscountOverride()
    {
        ManualDiscountOverride = false;
    }

    private void ClearDiscountMetadata()
    {
        AppliedDiscountRuleId = null;
        AppliedDiscountTitle = null;
        AppliedDiscountBadge = "";
        OnPropertyChanged(nameof(AppliedDiscountBadge));
        OnPropertyChanged(nameof(DiscountBadgeVisibility));
    }

    public void UpdateOtherLinesQuantity(decimal otherQty)
    {
        if (_otherLinesQtyForSameProduct == otherQty) return;
        _otherLinesQtyForSameProduct = otherQty;
        OnPropertyChanged(nameof(StockBrush));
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
        if (InputValidation.TryParseNonNegativeDecimal(_discountPercentText, allowEmptyAsZero: true, out var pct)
            && pct <= 100m && GrossTotal >= 0m)
        {
            var amt = AccountingEngine.Round(GrossTotal * pct / 100m);
            _discountAmountText = amt.ToString("0");
            OnPropertyChanged(nameof(DiscountAmountText));
        }
        _syncingDiscount = false;
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(QuantityText));
        OnPropertyChanged(nameof(LineTotalDisplay));
        OnPropertyChanged(nameof(ProfitDisplay));
        OnPropertyChanged(nameof(ProfitBrush));
        OnPropertyChanged(nameof(StockBrush));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class SalesInvoiceDialog : Window
{
    private readonly List<Customer> _allCustomers;
    private readonly Dictionary<int, decimal> _customerBalances;
    private readonly List<ProductPickerItem> _allProducts;
    private readonly List<TreasuryAccount> _treasury;
    private readonly List<SaleTypeOption> _saleTypeOptions;
    private readonly List<SellerOption> _sellerOptions;
    private readonly List<WarehouseOption> _warehouseOptions;
    private readonly Func<int, decimal, CreditLimitCheckResult>? _creditLimitChecker;
    private readonly Dictionary<int, Dictionary<int, decimal>> _saleTypePrices;
    private readonly List<DiscountRule> _discountRules;
    private readonly List<PosTerminal> _posTerminals;
    private readonly string? _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly SalesInvoice? _existingDraft;
    private readonly ObservableCollection<SalesInvoiceLineVm> _lines = new();
    private readonly ObservableCollection<SalesCheckEntryVm> _checks = new();

    private bool _isLoaded;
    private bool _syncingInvDiscount;
    private bool _recalculating;
    private bool _autoFollowMode = true;
    private decimal _currentPayable;
    private PosTransaction? _verifiedPosTransaction;

    public PosTransaction? VerifiedPosTransaction => _verifiedPosTransaction;
    public DateTime InvoiceDate { get; private set; }
    public int CustomerId { get; private set; }
    public int? SelectedSaleTypeId { get; private set; }
    public int? SelectedSellerPartyId { get; private set; }
    public int? SelectedWarehouseId { get; private set; }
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
    public List<SalesInvoiceItemInput> Items { get; private set; } = new();
    public List<SalesSettlementInput> Settlements { get; private set; } = new();

    public SalesInvoiceDialog(
        List<Customer> customers,
        List<Product> products,
        List<TreasuryAccount> treasury,
        Dictionary<int, decimal>? stockMap = null,
        Dictionary<int, decimal>? customerBalances = null,
        List<SaleType>? saleTypes = null,
        Dictionary<int, Dictionary<int, decimal>>? saleTypePrices = null,
        List<DiscountRule>? discountRules = null,
        List<Party>? sellers = null,
        Func<int, decimal, CreditLimitCheckResult>? creditLimitChecker = null,
        List<PosTerminal>? posTerminals = null,
        string? dbPath = null,
        int fiscalYearId = 0,
        string username = "system",
        List<Warehouse>? warehouses = null,
        SalesInvoice? existingDraft = null)
    {
        InitializeComponent();

        _allCustomers = customers;
        _customerBalances = customerBalances ?? new Dictionary<int, decimal>();
        _treasury = treasury;
        _creditLimitChecker = creditLimitChecker;
        _saleTypePrices = saleTypePrices ?? new Dictionary<int, Dictionary<int, decimal>>();
        _discountRules = discountRules ?? new List<DiscountRule>();
        _posTerminals = posTerminals?.Where(t => t.IsActive).OrderByDescending(t => t.IsDefault).ThenBy(t => t.Name).ToList() ?? new List<PosTerminal>();
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _existingDraft = existingDraft;

        _saleTypeOptions = new List<SaleTypeOption> { new() { Id = null, Label = "قیمت اصلی فروش" } };
        if (saleTypes is not null)
        {
            foreach (var st in saleTypes.Where(t => t.IsActive).OrderBy(t => t.SlotNumber))
            {
                _saleTypeOptions.Add(new SaleTypeOption
                {
                    Id = st.Id,
                    Label = $"{PersianNumberHelper.ToPersianDigits(st.SlotNumber.ToString())}. {st.Name}",
                });
            }
        }

        _sellerOptions = new List<SellerOption> { new() { Id = null, Label = "بدون فروشنده" } };
        if (sellers is not null)
        {
            foreach (var seller in sellers.Where(s => s.IsSeller && s.IsActive).OrderBy(s => s.DisplayName))
            {
                _sellerOptions.Add(new SellerOption
                {
                    Id = seller.Id,
                    Label = $"{seller.Code} — {seller.DisplayName}",
                });
            }
        }

        _warehouseOptions = new List<WarehouseOption> { new() { Id = null, Label = "انبار پیش‌فرض" } };
        if (warehouses is not null)
        {
            foreach (var w in warehouses
                         .Where(w => w.IsActive)
                         .OrderByDescending(w => !w.IsScrapWarehouse && w.Code == "WH-01")
                         .ThenBy(w => w.IsScrapWarehouse)
                         .ThenBy(w => w.Code)
                         .ThenBy(w => w.Name))
            {
                _warehouseOptions.Add(new WarehouseOption { Id = w.Id, Label = w.Name });
            }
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

        SellerBox.ItemsSource = _sellerOptions;
        SellerBox.SelectedIndex = 0;

        SaleTypeBox.ItemsSource = _saleTypeOptions;
        SaleTypeBox.SelectedIndex = 0;

        CustomerBox.ItemsSource = _allCustomers;
        CustomerBox.SelectedIndex = _allCustomers.Count > 0 ? 0 : -1;
        ProductBox.ItemsSource = _allProducts;
        ProductBox.SelectedIndex = _allProducts.Count > 0 ? 0 : -1;

        var defaultCash = _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Cash) ?? _treasury.FirstOrDefault();
        var defaultBank = _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank && t.IsDefaultReceipt)
                          ?? _treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank)
                          ?? _treasury.FirstOrDefault();
        CashTreasuryBox.ItemsSource = _treasury;
        CashTreasuryBox.SelectedItem = defaultCash;
        BankTreasuryBox.ItemsSource = _treasury;
        BankTreasuryBox.SelectedItem = defaultBank;
        PosTreasuryBox.ItemsSource = _treasury;
        PosTreasuryBox.SelectedItem = defaultBank;

        if (_posTerminals.Count > 0)
        {
            PosTerminalRow.Visibility = Visibility.Visible;
            PosTerminalBox.ItemsSource = _posTerminals;
            var defaultPos = _posTerminals.FirstOrDefault(t => t.IsDefault) ?? _posTerminals[0];
            PosTerminalBox.SelectedItem = defaultPos;
            SyncBankForSelectedPos(defaultPos);
        }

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
            Title = $"ویرایش فاکتور فروش شماره {_existingDraft.InvoiceNumber} ({SalesInvoiceSummary.InvoiceStatusLabel(_existingDraft.Status)}) | NovinBin";
            HeaderTitleText.Text = $"ویرایش فاکتور فروش #{PersianNumberHelper.ToPersianDigits(_existingDraft.InvoiceNumber.ToString())} ({SalesInvoiceSummary.InvoiceStatusLabel(_existingDraft.Status)})";
            PrefillFromDraft(_existingDraft);
        }

        _isLoaded = true;
        UpdateCustomerInfo();
        UpdateSelectedProductInfo();
        RecalculateAll();
        Loaded += (_, _) => BarcodeSearchBox.Focus();
    }

    private void PrefillFromDraft(SalesInvoice draft)
    {
        var j = PersianCalendarHelper.ToJalali(draft.Date);
        JYearBox.Text = j.Year.ToString();
        JMonthBox.Text = j.Month.ToString();
        JDayBox.Text = j.Day.ToString();

        var cust = _allCustomers.FirstOrDefault(c => c.Id == draft.CustomerId);
        if (cust is not null) CustomerBox.SelectedItem = cust;

        var wh = _warehouseOptions.FirstOrDefault(w => w.Id == draft.WarehouseId);
        if (wh is not null) WarehouseBox.SelectedItem = wh;

        var seller = _sellerOptions.FirstOrDefault(s => s.Id == draft.SellerPartyId);
        if (seller is not null) SellerBox.SelectedItem = seller;

        var st = _saleTypeOptions.FirstOrDefault(s => s.Id == draft.SaleTypeId);
        if (st is not null) SaleTypeBox.SelectedItem = st;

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
            var vm = new SalesInvoiceLineVm(product, picker?.Stock ?? 0m, l.Quantity, l.UnitPrice, RecalculateAll);
            if (l.DiscountPercent > 0m || l.DiscountAmount > 0m || l.AppliedDiscountRuleId.HasValue)
                vm.SetPresetDiscount(l.DiscountPercent, l.DiscountAmount, l.AppliedDiscountRuleId, l.AppliedDiscountTitle);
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
            var pos = draft.Settlements.FirstOrDefault(s => s.Method == SettlementMethod.Pos);
            if (pos is not null)
            {
                PosAmountBox.Text = pos.Amount.ToString("0");
                var acc = _treasury.FirstOrDefault(t => t.Id == pos.TreasuryAccountId);
                if (acc is not null) PosTreasuryBox.SelectedItem = acc;
                PosRefBox.Text = pos.ReferenceNumber ?? "";
                if (pos.PosTerminalId.HasValue)
                {
                    var term = _posTerminals.FirstOrDefault(t => t.Id == pos.PosTerminalId.Value);
                    if (term is not null) PosTerminalBox.SelectedItem = term;
                }
            }
            var credit = draft.Settlements.FirstOrDefault(s => s.Method == SettlementMethod.Credit);
            if (credit is not null)
                CreditAmountBox.Text = credit.Amount.ToString("0");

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

    private int? CurrentSaleTypeId => (SaleTypeBox.SelectedItem as SaleTypeOption)?.Id;

    private void OnPosTerminalSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PosTerminalBox.SelectedItem is PosTerminal term)
            SyncBankForSelectedPos(term);
    }

    private void SyncBankForSelectedPos(PosTerminal term)
    {
        var linkedBank = _treasury.FirstOrDefault(t => t.Id == term.TreasuryAccountId);
        if (linkedBank is not null)
        {
            PosTreasuryBox.SelectedItem = linkedBank;
            PosTreasuryBox.IsEnabled = false;
        }
        PosStatusHintText.Text = term.IsDefault ? "پیش‌فرض" : PosHelper.PspLabel(term.PspType);
    }

    private decimal ResolveUnitPrice(Product product, int? saleTypeId)
    {
        if (saleTypeId.HasValue
            && _saleTypePrices.TryGetValue(saleTypeId.Value, out var map)
            && map.TryGetValue(product.Id, out var price))
        {
            return price;
        }
        return product.SalesPrice;
    }

    private DateTime CurrentInvoiceDateOrToday() =>
        InputValidation.TryParseJalaliDate(JYearBox.Text, JMonthBox.Text, JDayBox.Text, out var dt)
            ? dt
            : DateTime.Today;

    private void OnSaleTypeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoaded) return;
        var stId = CurrentSaleTypeId;
        foreach (var line in _lines)
        {
            line.SetUnitPriceSilent(ResolveUnitPrice(line.Product, stId));
            line.ResetManualDiscountOverride();
        }
        UpdateSelectedProductInfo();
        RecalculateAll();
    }

    private void OnInvoiceDateTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        if (InputValidation.TryParseJalaliDate(JYearBox.Text, JMonthBox.Text, JDayBox.Text, out _))
            RecalculateAll();
    }

    public List<(int ProductId, decimal Qty, decimal UnitPrice)> GetItems() =>
        Items.Select(i => (i.ProductId, i.Quantity, i.UnitPrice)).ToList();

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

        var previous = CustomerBox.SelectedItem as Customer;
        CustomerBox.ItemsSource = filtered;
        if (previous is not null && filtered.Contains(previous))
            CustomerBox.SelectedItem = previous;
        else
            CustomerBox.SelectedIndex = filtered.Count > 0 ? 0 : -1;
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
        if (!_isLoaded) return;
        UpdateCustomerInfo();
        RecalculateAll();
    }

    private void UpdateCustomerInfo()
    {
        if (CustomerBox.SelectedItem is not Customer c)
        {
            CustomerInfoText.Text = "مشتری انتخاب نشده است.";
            return;
        }
        var balance = _customerBalances.TryGetValue(c.Id, out var b) ? b : 0m;
        var creditPart = c.CreditLimit > 0m ? $" | سقف اعتبار: {PersianNumberHelper.FormatMoney(c.CreditLimit)}" : "";
        var phonePart = string.IsNullOrWhiteSpace(c.Phone) ? "" : $" | تلفن: {c.Phone}";
        CustomerInfoText.Text = $"کد: {c.Code}{phonePart} | مانده فعلی: {PersianNumberHelper.FormatMoneyRial(balance)}{creditPart}";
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
            SelectedProductStockText.Text = "موجودی: —";
            SelectedProductBuyText.Text = "خرید: —";
            SelectedProductSellText.Text = "فروش: —";
            SelectedProductProfitText.Text = "سود واحد: —";
            return;
        }

        var p = item.Product;
        var unitPrice = ResolveUnitPrice(p, CurrentSaleTypeId);
        var unitProfit = unitPrice - p.AverageCost;
        SelectedProductStockText.Text = p.TrackInventory
            ? $"موجودی: {PersianNumberHelper.FormatMoney(item.Stock)} {p.UnitName}"
            : "موجودی: نامحدود";
        SelectedProductStockText.Foreground = !p.TrackInventory
            ? new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B))
            : item.Stock <= 0m
                ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C))
                : item.Stock <= p.MinimumStock && p.MinimumStock > 0m
                    ? new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09))
                    : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));

        SelectedProductBuyText.Text = $"خرید: {PersianNumberHelper.FormatMoney(p.AverageCost)}";
        SelectedProductSellText.Text = $"فروش: {PersianNumberHelper.FormatMoney(unitPrice)}";
        SelectedProductProfitText.Text = $"سود واحد: {PersianNumberHelper.FormatMoney(unitProfit)}";
        SelectedProductProfitText.Foreground = unitProfit >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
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
            var initialPrice = ResolveUnitPrice(item.Product, CurrentSaleTypeId);
            var vm = new SalesInvoiceLineVm(item.Product, item.Stock, qty, initialPrice, RecalculateAll);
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
        if ((sender as FrameworkElement)?.DataContext is SalesInvoiceLineVm vm)
            vm.AddQuantity(1m);
    }

    private void OnDecrementLineQty(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SalesInvoiceLineVm vm)
            vm.AddQuantity(-1m);
    }

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SalesInvoiceLineVm vm)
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
        if (InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, allowEmptyAsZero: true, out var pct) && pct <= 100m)
        {
            InvDiscountAmtBox.Text = AccountingEngine.Round(subAfterLines * pct / 100m).ToString("0");
        }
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
            // Auto-resolve best eligible active discount rule per line (no stacking, preserves manual edits).
            if (_discountRules.Count > 0 && _lines.Count > 0)
            {
                var customerId = (CustomerBox.SelectedItem as Customer)?.Id;
                var saleTypeId = CurrentSaleTypeId;
                var invDate = CurrentInvoiceDateOrToday();
                var grossSubtotal = _lines.Sum(l => l.GrossTotal);
                foreach (var line in _lines)
                {
                    if (line.ManualDiscountOverride) continue;
                    var best = DiscountService.ResolveBestDiscountFromCache(
                        _discountRules, line.Product.Id, customerId, saleTypeId,
                        invDate, line.Quantity, Math.Max(0m, line.UnitPrice), grossSubtotal);
                    line.ApplyResolvedDiscount(best);
                }
            }

            // Refresh duplicate-product stock hints.
            var qtyByProduct = _lines.GroupBy(l => l.Product.Id).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            foreach (var line in _lines)
            {
                var otherQty = qtyByProduct.TryGetValue(line.Product.Id, out var totalQty) ? totalQty - line.Quantity : 0m;
                line.UpdateOtherLinesQuantity(otherQty);
            }

            var grossSub = _lines.Sum(l => l.GrossTotal);
            var lineDiscSum = _lines.Sum(l => l.EffectiveDiscount);
            var subAfterLines = _lines.Sum(l => l.LineTotal);
            var totalCost = _lines.Sum(l => l.LineCost);

            // Keep invoice discount amount synced if user typed a percentage before adding more items.
            if (!_syncingInvDiscount && InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, allowEmptyAsZero: true, out var pct) && pct > 0m && pct <= 100m)
            {
                _syncingInvDiscount = true;
                InvDiscountAmtBox.Text = AccountingEngine.Round(subAfterLines * pct / 100m).ToString("0");
                _syncingInvDiscount = false;
            }

            var invDiscAmt = InputValidation.TryParseNonNegativeDecimal(InvDiscountAmtBox.Text, allowEmptyAsZero: true, out var d) ? AccountingEngine.Round(d) : 0m;
            var taxRate = InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, allowEmptyAsZero: true, out var tr) && InputValidation.IsValidTaxRate(tr) ? tr : 0m;
            var dutiesRate = InputValidation.TryParseNonNegativeDecimal(DutiesBox.Text, allowEmptyAsZero: true, out var dr) && dr <= 100m ? dr : 0m;
            var shipping = InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, allowEmptyAsZero: true, out var sh) ? AccountingEngine.Round(sh) : 0m;
            var otherCharges = InputValidation.TryParseNonNegativeDecimal(OtherChargesBox.Text, allowEmptyAsZero: true, out var oc) ? AccountingEngine.Round(oc) : 0m;

            var clampedInvDisc = Math.Min(invDiscAmt, subAfterLines);
            var netSales = subAfterLines - clampedInvDisc;
            var taxAmount = AccountingEngine.Round(netSales * taxRate / 100m);
            var dutiesAmount = AccountingEngine.Round(netSales * dutiesRate / 100m);
            var total = netSales + taxAmount + dutiesAmount + shipping + otherCharges;
            var profit = netSales - totalCost;
            var marginPct = netSales > 0m ? Math.Round(profit * 100m / netSales, 1) : 0m;

            _currentPayable = total;

            SumGrossText.Text = PersianNumberHelper.FormatMoneyRial(grossSub);
            SumLineDiscText.Text = PersianNumberHelper.FormatMoney(lineDiscSum);
            SumInvDiscText.Text = PersianNumberHelper.FormatMoneyRial(invDiscAmt);
            SumTaxText.Text = PersianNumberHelper.FormatMoney(taxAmount);
            SumDutiesText.Text = PersianNumberHelper.FormatMoneyRial(dutiesAmount);
            SumShippingText.Text = PersianNumberHelper.FormatMoney(shipping);
            SumOtherChargesText.Text = PersianNumberHelper.FormatMoneyRial(otherCharges);
            SumCostText.Text = PersianNumberHelper.FormatMoneyRial(totalCost);
            SumProfitText.Text = netSales > 0m
                ? $"{PersianNumberHelper.FormatMoneyRial(profit)} ({PersianNumberHelper.ToPersianDigits(marginPct.ToString("0.#"))}٪)"
                : PersianNumberHelper.FormatMoneyRial(profit);
            SumProfitText.Foreground = profit >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            SumPayableText.Text = PersianNumberHelper.FormatMoneyRial(total);

            if (_autoFollowMode)
            {
                _autoFollowMode = false;
                CashAmountBox.Text = total.ToString("0");
                BankAmountBox.Text = "0";
                PosAmountBox.Text = "0";
                CreditAmountBox.Text = "0";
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
    private decimal ParsePos() => InputValidation.TryParseNonNegativeDecimal(PosAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal ParseCredit() => InputValidation.TryParseNonNegativeDecimal(CreditAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal SumChecks() => _checks.Sum(c => c.Amount);

    private void UpdateSettlementDisplay()
    {
        var cash = ParseCash();
        var bank = ParseBank();
        var pos = ParsePos();
        var check = SumChecks();
        var credit = ParseCredit();
        var sum = cash + bank + pos + check + credit;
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

        if (CustomerBox.SelectedItem is Customer c)
        {
            var prev = _customerBalances.TryGetValue(c.Id, out var b) ? b : 0m;
            var next = prev + credit;
            NewCustomerBalanceText.Text = $"مانده جدید مشتری: {PersianNumberHelper.FormatMoneyRial(next)}";
            NewCustomerBalanceText.Foreground = c.CreditLimit > 0m && next > c.CreditLimit ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
        }
        else
        {
            NewCustomerBalanceText.Text = "مانده جدید مشتری: —";
        }
    }

    private void OnPresetAllCash(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = _currentPayable.ToString("0");
        BankAmountBox.Text = "0";
        PosAmountBox.Text = "0";
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnPresetAllBank(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = _currentPayable.ToString("0");
        PosAmountBox.Text = "0";
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnPresetAllPos(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = "0";
        PosAmountBox.Text = _currentPayable.ToString("0");
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnPresetAllCredit(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = "0";
        PosAmountBox.Text = "0";
        CreditAmountBox.Text = _currentPayable.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnClearSettlements(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        _checks.Clear();
        CashAmountBox.Text = "0";
        BankAmountBox.Text = "0";
        PosAmountBox.Text = "0";
        CreditAmountBox.Text = "0";
        UpdateSettlementDisplay();
    }

    private void OnFillCashRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rem = Math.Max(0m, _currentPayable - (ParseBank() + ParsePos() + SumChecks() + ParseCredit()));
        CashAmountBox.Text = rem.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnFillBankRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rem = Math.Max(0m, _currentPayable - (ParseCash() + ParsePos() + SumChecks() + ParseCredit()));
        BankAmountBox.Text = rem.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnFillPosRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rem = Math.Max(0m, _currentPayable - (ParseCash() + ParseBank() + SumChecks() + ParseCredit()));
        PosAmountBox.Text = rem.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnFillCreditRemaining(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rem = Math.Max(0m, _currentPayable - (ParseCash() + ParseBank() + ParsePos() + SumChecks()));
        CreditAmountBox.Text = rem.ToString("0");
        UpdateSettlementDisplay();
    }

    private void OnAddCheckSettlement(object sender, RoutedEventArgs e)
    {
        _autoFollowMode = false;
        var rawAmt = CheckAmountBox.Text.Trim();
        decimal amt;
        if (string.IsNullOrEmpty(rawAmt))
        {
            amt = Math.Max(0m, _currentPayable - (ParseCash() + ParseBank() + ParsePos() + SumChecks() + ParseCredit()));
            if (amt <= 0m)
            {
                ShowValidation("مبلغ چک را وارد کنید.");
                return;
            }
        }
        else if (!InputValidation.TryParsePositiveDecimal(rawAmt, out amt))
        {
            ShowValidation("مبلغ چک باید عدد مثبت باشد.");
            return;
        }
        amt = AccountingEngine.Round(amt);

        var checkNum = CheckNumberBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(checkNum))
        {
            ShowValidation("شماره چک را وارد کنید.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(CheckJYearBox.Text, CheckJMonthBox.Text, CheckJDayBox.Text, out var dueDate))
        {
            ShowValidation("تاریخ سررسید چک نامعتبر است.");
            return;
        }
        var bankName = string.IsNullOrWhiteSpace(CheckBankBox.Text) ? null : CheckBankBox.Text.Trim();
        if (_checks.Any(c => string.Equals(c.CheckNumber, checkNum, StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(c.BankName ?? "", bankName ?? "", StringComparison.OrdinalIgnoreCase)))
        {
            ShowValidation("چک با این شماره و بانک قبلاً به لیست اضافه شده است.");
            return;
        }

        _checks.Add(new SalesCheckEntryVm
        {
            Amount = amt,
            CheckNumber = checkNum,
            BankName = bankName,
            DueDate = dueDate,
        });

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

        if (CustomerBox.SelectedItem is not Customer customer)
        {
            ShowValidation("مشتری را انتخاب کنید.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(JYearBox.Text, JMonthBox.Text, JDayBox.Text, out var invoiceDate))
        {
            ShowValidation("تاریخ فاکتور نامعتبر است.");
            return;
        }
        if (_lines.Count == 0)
        {
            ShowValidation("حداقل یک کالا به فاکتور اضافه کنید.");
            return;
        }

        var itemInputs = new List<SalesInvoiceItemInput>();
        var requestedByProduct = new Dictionary<int, (Product Product, decimal Qty)>();
        decimal subAfterLines = 0m;

        foreach (var line in _lines)
        {
            if (!InputValidation.TryParsePositiveDecimal(line.QuantityText, out var qty))
            {
                ShowValidation($"تعداد ردیف {line.RowNumber} ({line.ProductName}) باید عدد مثبت باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.UnitPriceText, allowEmptyAsZero: false, out var price))
            {
                ShowValidation($"قیمت واحد ردیف {line.RowNumber} ({line.ProductName}) نامعتبر است.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.DiscountPercentText, allowEmptyAsZero: true, out var discPct) || discPct > 100m)
            {
                ShowValidation($"درصد تخفیف ردیف {line.RowNumber} باید بین ۰ تا ۱۰۰ باشد.");
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(line.DiscountAmountText, allowEmptyAsZero: true, out var discAmt))
            {
                ShowValidation($"مبلغ تخفیف ردیف {line.RowNumber} نامعتبر است.");
                return;
            }

            var lineGross = qty * price;
            if (discPct > 0m && discAmt == 0m)
                discAmt = AccountingEngine.Round(lineGross * discPct / 100m);
            else
                discAmt = AccountingEngine.Round(discAmt);

            if (discAmt > lineGross)
            {
                ShowValidation($"تخفیف ردیف {line.RowNumber} ({line.ProductName}) نمی‌تواند بیشتر از مبلغ ناخالص ردیف باشد.");
                return;
            }

            subAfterLines += lineGross - discAmt;
            if (requestedByProduct.TryGetValue(line.Product.Id, out var prev))
                requestedByProduct[line.Product.Id] = (line.Product, prev.Qty + qty);
            else
                requestedByProduct[line.Product.Id] = (line.Product, qty);

            itemInputs.Add(new SalesInvoiceItemInput(
                line.Product.Id, qty, price, discPct, discAmt,
                line.AppliedDiscountRuleId, line.AppliedDiscountTitle));
        }

        if (confirmImmediately)
        {
            foreach (var (_, entry) in requestedByProduct)
            {
                if (entry.Product.TrackInventory)
                {
                    var stock = _allProducts.First(p => p.Product.Id == entry.Product.Id).Stock;
                    if (entry.Qty > stock)
                    {
                        ShowValidation($"موجودی کافی برای «{entry.Product.Name}» وجود ندارد (موجودی: {PersianNumberHelper.FormatMoney(stock)}).");
                        return;
                    }
                }
            }
        }

        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountPctBox.Text, allowEmptyAsZero: true, out var invDiscPct) || invDiscPct > 100m)
        {
            ShowValidation("درصد تخفیف کل فاکتور باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(InvDiscountAmtBox.Text, allowEmptyAsZero: true, out var invDiscAmt))
        {
            ShowValidation("مبلغ تخفیف کل فاکتور نامعتبر است.");
            return;
        }
        invDiscAmt = invDiscPct > 0m && invDiscAmt == 0m
            ? AccountingEngine.Round(subAfterLines * invDiscPct / 100m)
            : AccountingEngine.Round(invDiscAmt);
        if (invDiscAmt > subAfterLines)
        {
            ShowValidation("مبلغ تخفیف کل فاکتور نمی‌تواند بیشتر از جمع خالص اقلام باشد.");
            return;
        }

        if (!InputValidation.TryParseNonNegativeDecimal(TaxBox.Text, allowEmptyAsZero: true, out var taxRate) || !InputValidation.IsValidTaxRate(taxRate))
        {
            ShowValidation("درصد مالیات باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(DutiesBox.Text, allowEmptyAsZero: true, out var dutiesRate) || dutiesRate > 100m)
        {
            ShowValidation("درصد عوارض باید بین ۰ تا ۱۰۰ باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(ShippingBox.Text, allowEmptyAsZero: true, out var shipping))
        {
            ShowValidation("هزینه حمل نامعتبر است.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(OtherChargesBox.Text, allowEmptyAsZero: true, out var otherCharges))
        {
            ShowValidation("مبلغ سایر هزینه‌ها نامعتبر است.");
            return;
        }
        shipping = AccountingEngine.Round(shipping);
        otherCharges = AccountingEngine.Round(otherCharges);

        var netSales = subAfterLines - invDiscAmt;
        var taxAmount = AccountingEngine.Round(netSales * taxRate / 100m);
        var dutiesAmount = AccountingEngine.Round(netSales * dutiesRate / 100m);
        var total = netSales + taxAmount + dutiesAmount + shipping + otherCharges;

        if (!InputValidation.TryParseNonNegativeDecimal(CashAmountBox.Text, true, out var cashAmt)
            || !InputValidation.TryParseNonNegativeDecimal(BankAmountBox.Text, true, out var bankAmt)
            || !InputValidation.TryParseNonNegativeDecimal(PosAmountBox.Text, true, out var posAmt)
            || !InputValidation.TryParseNonNegativeDecimal(CreditAmountBox.Text, true, out var creditAmt))
        {
            ShowValidation("مبالغ پرداختی نامعتبر هستند.");
            return;
        }
        cashAmt = AccountingEngine.Round(cashAmt);
        bankAmt = AccountingEngine.Round(bankAmt);
        posAmt = AccountingEngine.Round(posAmt);
        creditAmt = AccountingEngine.Round(creditAmt);

        var settlements = new List<SalesSettlementInput>();
        if (cashAmt > 0m)
        {
            if (CashTreasuryBox.SelectedItem is not TreasuryAccount cashAcc)
            {
                ShowValidation("حساب صندوق/بانک برای پرداخت نقدی را انتخاب کنید.");
                return;
            }
            settlements.Add(new SalesSettlementInput(SettlementMethod.Cash, cashAmt, cashAcc.Id));
        }
        if (bankAmt > 0m)
        {
            if (BankTreasuryBox.SelectedItem is not TreasuryAccount bankAcc)
            {
                ShowValidation("حساب بانکی برای حواله بانکی را انتخاب کنید.");
                return;
            }
            var bankRef = string.IsNullOrWhiteSpace(BankRefBox.Text) ? null : BankRefBox.Text.Trim();
            settlements.Add(new SalesSettlementInput(SettlementMethod.BankTransfer, bankAmt, bankAcc.Id, ReferenceNumber: bankRef));
        }
        if (posAmt > 0m)
        {
            if (PosTreasuryBox.SelectedItem is not TreasuryAccount posAcc)
            {
                ShowValidation("حساب بانکی متصل به کارتخوان را انتخاب کنید.");
                return;
            }
            var selectedTerminal = PosTerminalBox.SelectedItem as PosTerminal;
            int? posTermId = selectedTerminal?.Id;
            int? posTxnId = _verifiedPosTransaction?.Id;
            var refNum = string.IsNullOrWhiteSpace(PosRefBox.Text) ? null : PosRefBox.Text.Trim();

            if (confirmImmediately && selectedTerminal is not null && _verifiedPosTransaction is null && !string.IsNullOrWhiteSpace(_dbPath) && _fiscalYearId > 0)
            {
                var posDlg = new PosPaymentProgressDialog(_dbPath, _fiscalYearId, selectedTerminal, posAmt, _username, "جدید")
                {
                    Owner = this,
                };
                if (posDlg.ShowDialog() != true || posDlg.SucceededTransaction is null)
                {
                    ShowValidation("پرداخت از طریق دستگاه کارتخوان تکمیل نشد. فاکتور ثبت نگردید.");
                    return;
                }

                _verifiedPosTransaction = posDlg.SucceededTransaction;
                posTxnId = _verifiedPosTransaction.Id;
                posTermId = _verifiedPosTransaction.PosTerminalId;
                refNum = _verifiedPosTransaction.ReferenceNumber ?? _verifiedPosTransaction.TraceNumber ?? refNum;
                if (!string.IsNullOrWhiteSpace(refNum))
                    PosRefBox.Text = refNum;
                PosAmountBox.IsReadOnly = true;
                PosTerminalBox.IsEnabled = false;
            }

            settlements.Add(new SalesSettlementInput(
                SettlementMethod.Pos,
                posAmt,
                posAcc.Id,
                ReferenceNumber: refNum,
                PosTerminalId: posTermId,
                PosTransactionId: posTxnId));
        }
        foreach (var ch in _checks)
        {
            settlements.Add(new SalesSettlementInput(
                SettlementMethod.Check,
                ch.Amount,
                CheckNumber: ch.CheckNumber,
                BankName: ch.BankName,
                CheckDueDate: ch.DueDate));
        }
        if (creditAmt > 0m)
        {
            settlements.Add(new SalesSettlementInput(SettlementMethod.Credit, creditAmt));
        }

        var settlementSum = settlements.Sum(s => s.Amount);
        if (confirmImmediately)
        {
            if (total > 0m && settlementSum != total)
            {
                ShowValidation($"جمع مبالغ تسویه ({PersianNumberHelper.FormatMoneyRial(settlementSum)}) باید دقیقاً برابر با مبلغ قابل پرداخت ({PersianNumberHelper.FormatMoneyRial(total)}) باشد.");
                return;
            }
            if (total == 0m && settlementSum > 0m)
            {
                ShowValidation("برای فاکتور صفر ریالی نباید پرداخت ثبت شود.");
                return;
            }

            if (_checks.Count > 0 && !customer.AllowCheckReceipt)
            {
                ShowValidation($"دریافت چک از مشتری «{customer.Name}» مجاز نیست.");
                return;
            }

            if (creditAmt > 0m && _creditLimitChecker is not null)
            {
                var checkRes = _creditLimitChecker(customer.Id, creditAmt);
                if (checkRes.IsExceeded)
                {
                    if (checkRes.Behavior == CreditLimitBehavior.Block)
                    {
                        ShowValidation(checkRes.Message);
                        return;
                    }
                    var confirm = MessageBox.Show(
                        this,
                        checkRes.Message + "\n\nآیا با ثبت فاکتور نسیه موافقید؟",
                        "هشدار سقف اعتبار",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes)
                        return;
                }
            }
        }
        else if (settlements.Count > 0 && settlementSum != total)
        {
            // Keep draft/suspended consistent with service validation: either omit unsettled rows or match total.
            settlements.Clear();
        }

        var defaultCashId = (CashTreasuryBox.SelectedItem as TreasuryAccount)?.Id
                            ?? _treasury.First().Id;

        InvoiceDate = invoiceDate;
        CustomerId = customer.Id;
        SelectedSaleTypeId = CurrentSaleTypeId;
        SelectedSellerPartyId = (SellerBox.SelectedItem as SellerOption)?.Id;
        SelectedWarehouseId = (WarehouseBox.SelectedItem as WarehouseOption)?.Id;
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
