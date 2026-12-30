using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class AssetGroupManageDialog : Window
{
    private readonly int _fiscalYearId;
    private readonly AssetGroupService _svc;
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
    private readonly TextBox _codeBox = new() { Width = 100 };
    private readonly TextBox _nameBox = new() { MinWidth = 180 };
    private readonly ComboBox _ledgerBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly CheckBox _activeBox = new() { Content = "فعال", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private int? _editingId;

    public bool HasChanges { get; private set; }

    public AssetGroupManageDialog(string dbPath, int fiscalYearId)
    {
        _fiscalYearId = fiscalYearId;
        _svc = new AssetGroupService(dbPath);

        Title = "مدیریت گروه‌های دارایی ثابت | NovinBin";
        Width = 760;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        foreach (var a in new AccountService(dbPath).GetAll(fiscalYearId).Where(a => !a.IsGroup && (a.Type == AccountType.Asset || a.Code.StartsWith("14"))).OrderBy(a => a.Code))
            _ledgerBox.Items.Add(new VoucherComboOption<Account> { Value = a, Label = $"{a.Code} — {a.Name}" });
        var defAcc = _ledgerBox.Items.OfType<VoucherComboOption<Account>>().FirstOrDefault(o => o.Value.Code == "1410");
        if (defAcc is not null) _ledgerBox.SelectedItem = defAcc;
        else if (_ledgerBox.Items.Count > 0) _ledgerBox.SelectedIndex = 0;

        _grid.Columns.Add(BankUiUtil.Col("کد", "Code", 90));
        _grid.Columns.Add(BankUiUtil.Col("عنوان گروه", "Name", 180, true));
        _grid.Columns.Add(BankUiUtil.Col("حساب معین", "LedgerLabel", 200));
        _grid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusLabel", 80));
        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedItem is GroupVm vm)
            {
                _editingId = vm.Entity.Id;
                _codeBox.Text = vm.Entity.Code;
                _nameBox.Text = vm.Entity.Name;
                _activeBox.IsChecked = vm.Entity.IsActive;
                foreach (var it in _ledgerBox.Items)
                    if (it is VoucherComboOption<Account> o && o.Value.Id == vm.Entity.LedgerAccountId) _ledgerBox.SelectedItem = it;
            }
        };

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var wp = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        wp.Children.Add(new TextBlock { Text = "کد:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _codeBox.Margin = new Thickness(0, 0, 10, 6);
        wp.Children.Add(_codeBox);
        wp.Children.Add(new TextBlock { Text = "عنوان:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _nameBox.Margin = new Thickness(0, 0, 10, 6);
        wp.Children.Add(_nameBox);
        wp.Children.Add(new TextBlock { Text = "حساب معین:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        _ledgerBox.Margin = new Thickness(0, 0, 10, 6);
        wp.Children.Add(_ledgerBox);
        _activeBox.Margin = new Thickness(0, 0, 10, 6);
        wp.Children.Add(_activeBox);

        var saveBtn = new Button { Content = "ذخیره گروه", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 6), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White };
        saveBtn.Click += OnSave;
        wp.Children.Add(saveBtn);
        var delBtn = new Button { Content = "حذف انتخاب‌شده", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 0, 6) };
        delBtn.Click += OnDelete;
        wp.Children.Add(delBtn);
        Grid.SetRow(wp, 0);
        root.Children.Add(wp);

        Grid.SetRow(_grid, 1);
        root.Children.Add(_grid);

        var closeBtn = new Button { Content = "بستن", Width = 95, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(10, 5, 10, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        Grid.SetRow(closeBtn, 2);
        root.Children.Add(closeBtn);
        Content = root;
        Reload();
    }

    private void Reload()
    {
        _grid.ItemsSource = _svc.GetAll(true)
            .Select(g => new GroupVm(g, $"{g.LedgerAccount?.Code} — {g.LedgerAccount?.Name}", g.IsActive ? "فعال" : "غیرفعال"))
            .ToList();
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_ledgerBox.SelectedItem is not VoucherComboOption<Account> acc) throw new InvalidOperationException("حساب معین را انتخاب کنید.");
            _svc.Upsert(_fiscalYearId, _editingId, _codeBox.Text, _nameBox.Text, acc.Value.Id, null, null, _activeBox.IsChecked == true);
            HasChanges = true;
            _editingId = null;
            _codeBox.Text = "";
            _nameBox.Text = "";
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not GroupVm vm) return;
        try { _svc.Delete(vm.Entity.Id); HasChanges = true; _editingId = null; Reload(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private sealed record GroupVm(AssetGroup Entity, string LedgerLabel, string StatusLabel)
    {
        public string Code => Entity.Code;
        public string Name => Entity.Name;
    }
}

public sealed class FixedAssetDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly FixedAsset? _editing;
    private readonly FixedAssetService _svc;

    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _codeBox = new() { Width = 120 };
    private readonly TextBox _nameBox = new() { MinWidth = 220 };
    private readonly ComboBox _groupBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly ComboBox _vendorBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBox _qtyBox = new() { Width = 90, Text = "1", TextAlignment = TextAlignment.Center };
    private readonly TextBox _unitCostBox = new() { Width = 160, TextAlignment = TextAlignment.Center };
    private readonly TextBox _deprBox = new() { Width = 150, Text = "0", TextAlignment = TextAlignment.Center };
    private readonly ComboBox _settlementBox = new() { Width = 150 };
    private readonly ComboBox _treasuryBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBox _paidAmtBox = new() { Width = 160, Text = "0", TextAlignment = TextAlignment.Center };
    private readonly TextBox _specsBox = new() { MinHeight = 36, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _notesBox = new() { MinHeight = 34, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _summaryText = new() { FontWeight = FontWeights.Bold };

    public FixedAsset? SavedAsset { get; private set; }

    public FixedAssetDialog(string dbPath, int fiscalYearId, string username, FixedAsset? editing = null)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _editing = editing;
        _svc = new FixedAssetService(dbPath);

        Title = editing is null ? "ثبت ورود دارایی ثابت جدید | NovinBin" : $"ویرایش دارایی «{editing.Name}» | NovinBin";
        Width = 720;
        Height = 590;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        _dateBox.Text = BankUiUtil.ToJalaliInput(editing?.AcquisitionDate ?? DateTime.Today);
        BankUiUtil.AttachMoneyFormatter(_unitCostBox);
        BankUiUtil.AttachMoneyFormatter(_deprBox);
        BankUiUtil.AttachMoneyFormatter(_paidAmtBox);
        _qtyBox.TextChanged += (_, _) => UpdateSummary();
        _unitCostBox.TextChanged += (_, _) => UpdateSummary();

        foreach (var g in new AssetGroupService(dbPath).GetAll(includeInactive: false))
            _groupBox.Items.Add(new VoucherComboOption<AssetGroup> { Value = g, Label = $"{g.Code} — {g.Name}" });
        if (_groupBox.Items.Count > 0) _groupBox.SelectedIndex = 0;

        _vendorBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— اختیاری (برای خرید نقدی) —" });
        foreach (var p in new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName))
            _vendorBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _vendorBox.SelectedIndex = 0;

        _settlementBox.Items.Add(new VoucherComboOption<AssetSettlementKind> { Value = AssetSettlementKind.Cash, Label = "نقدی / بانکی" });
        _settlementBox.Items.Add(new VoucherComboOption<AssetSettlementKind> { Value = AssetSettlementKind.Credit, Label = "نسیه" });
        _settlementBox.Items.Add(new VoucherComboOption<AssetSettlementKind> { Value = AssetSettlementKind.Mixed, Label = "ترکیبی" });
        _settlementBox.SelectedIndex = 0;

        foreach (var a in new TreasuryService(dbPath).GetAccounts().Where(t => t.IsActive).OrderBy(t => t.Type).ThenBy(t => t.Name))
            _treasuryBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")}: {a.Name}" });
        if (_treasuryBox.Items.Count > 0) _treasuryBox.SelectedIndex = 0;

        if (editing is not null)
        {
            var d = _svc.GetDetails(editing.Id);
            _codeBox.Text = d.Asset.Code;
            _nameBox.Text = d.Asset.Name;
            _qtyBox.Text = d.Asset.Quantity.ToString("0.##");
            _unitCostBox.Text = d.Asset.UnitCost.ToString("0");
            _deprBox.Text = d.Asset.AccumulatedDepreciation.ToString("0");
            _specsBox.Text = d.Asset.Specifications ?? "";
            _notesBox.Text = d.Asset.Notes ?? "";
            foreach (var it in _groupBox.Items)
                if (it is VoucherComboOption<AssetGroup> o && o.Value.Id == d.Asset.AssetGroupId) _groupBox.SelectedItem = it;
            foreach (var it in _vendorBox.Items)
                if (it is VoucherComboOption<Party?> o && o.Value?.Id == d.Asset.VendorPartyId) _vendorBox.SelectedItem = it;
            foreach (var it in _settlementBox.Items)
                if (it is VoucherComboOption<AssetSettlementKind> o && o.Value == d.Asset.SettlementType) _settlementBox.SelectedItem = it;
            if (d.PaymentLines.Count > 0)
            {
                _paidAmtBox.Text = d.PaymentLines.Sum(l => l.Amount).ToString("0");
                var tid = d.PaymentLines[0].TreasuryAccountId;
                if (tid.HasValue)
                    foreach (var it in _treasuryBox.Items)
                        if (it is VoucherComboOption<TreasuryAccount> o && o.Value.Id == tid.Value) _treasuryBox.SelectedItem = it;
            }
        }

        var sp = new StackPanel { Margin = new Thickness(16) };
        var r1 = new WrapPanel();
        r1.Children.Add(Field("تاریخ خرید (شمسی):", _dateBox));
        r1.Children.Add(Field("کد دارایی (خالی = خودکار):", _codeBox));
        r1.Children.Add(Field("نام دارایی:", _nameBox));
        sp.Children.Add(r1);

        var r2 = new WrapPanel();
        r2.Children.Add(Field("گروه دارایی:", _groupBox));
        r2.Children.Add(Field("فروشنده (طرف حساب):", _vendorBox));
        sp.Children.Add(r2);

        var r3 = new WrapPanel();
        r3.Children.Add(Field("تعداد:", _qtyBox));
        r3.Children.Add(Field("بهای واحد (ریال):", _unitCostBox));
        r3.Children.Add(Field("استهلاک انباشته اولیه:", _deprBox));
        sp.Children.Add(r3);

        sp.Children.Add(new Border { Background = BankUiUtil.TryBrush("InfoBgBrush", Color.FromRgb(0xE0, 0xF2, 0xFE)), BorderBrush = BankUiUtil.TryBrush("InfoBorderBrush", Color.FromRgb(0x7D, 0xD3, 0xFC)), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(6), Child = _summaryText, Margin = new Thickness(0, 0, 0, 10) });

        var r4 = new WrapPanel();
        r4.Children.Add(Field("نوع تسویه:", _settlementBox));
        r4.Children.Add(Field("مبلغ پرداختی نقد/بانک:", _paidAmtBox));
        r4.Children.Add(Field("حساب پرداخت:", _treasuryBox));
        sp.Children.Add(r4);

        sp.Children.Add(Field("مشخصات فنی / سریال:", _specsBox));
        sp.Children.Add(Field("یادداشت:", _notesBox));

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var saveBtn = new Button { Content = "ذخیره و ثبت سند ورود دارایی", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        decimal.TryParse(BankHelper.NormalizeDigits(_qtyBox.Text), out var qty);
        BankUiUtil.TryParseMoney(_unitCostBox.Text, out var unit);
        var total = qty * unit;
        _summaryText.Text = $"ارزش کل اولیه دارایی: {PersianNumberHelper.FormatMoneyRial(total)}";
        if (_editing is null && (_settlementBox.SelectedItem as VoucherComboOption<AssetSettlementKind>)?.Value == AssetSettlementKind.Cash)
            _paidAmtBox.Text = total.ToString("0");
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_groupBox.SelectedItem is not VoucherComboOption<AssetGroup> grp) throw new InvalidOperationException("گروه دارایی را انتخاب کنید.");
            var date = BankUiUtil.ParseJalaliDate(_dateBox.Text) ?? throw new InvalidOperationException("تاریخ شمسی معتبر نیست.");
            if (!decimal.TryParse(BankHelper.NormalizeDigits(_qtyBox.Text), out var qty) || qty <= 0m) throw new InvalidOperationException("تعداد معتبر نیست.");
            if (!BankUiUtil.TryParseMoney(_unitCostBox.Text, out var unit) || unit <= 0m) throw new InvalidOperationException("بهای واحد معتبر نیست.");
            BankUiUtil.TryParseMoney(_deprBox.Text, out var depr);
            BankUiUtil.TryParseMoney(_paidAmtBox.Text, out var paid);
            var settle = ((VoucherComboOption<AssetSettlementKind>)_settlementBox.SelectedItem).Value;
            var vendorId = (_vendorBox.SelectedItem as VoucherComboOption<Party?>)?.Value?.Id;

            var payLines = new List<FixedAssetPaymentLineInput>();
            if (settle == AssetSettlementKind.Cash) paid = qty * unit;
            if (settle != AssetSettlementKind.Credit && paid > 0m)
            {
                if (_treasuryBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc)
                    throw new InvalidOperationException("حساب صندوق/بانک پرداخت را انتخاب کنید.");
                var method = acc.Value.Type == TreasuryAccountType.Cash ? VoucherMethodKind.Cash : VoucherMethodKind.BankTransfer;
                payLines.Add(new FixedAssetPaymentLineInput(method, paid, acc.Value.Id));
            }

            var req = new FixedAssetRequest(
                _fiscalYearId, date, _codeBox.Text, _nameBox.Text, grp.Value.Id,
                qty, unit, depr, _specsBox.Text, vendorId, settle, _notesBox.Text, payLines, _username);
            SavedAsset = _editing is null ? _svc.Create(req) : _svc.Update(_editing.Id, req);
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در ثبت دارایی ثابت", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 12, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}

public sealed class FixedAssetDetailsDialog : Window
{
    public FixedAssetDetailsDialog(Company company, FixedAssetDetails details)
    {
        Title = $"جزئیات دارایی {details.Asset.Code} — {details.Asset.Name} | NovinBin";
        Width = 760;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var a = details.Asset;
        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var hdr = new TextBlock
        {
            Text = $"کد: {a.Code} | نام: {a.Name} | گروه: {details.GroupName} | فروشنده: {details.VendorName}\nتعداد اولیه: {a.Quantity:0.##} | باقی‌مانده: {a.RemainingQuantity:0.##} | ارزش اولیه: {PersianNumberHelper.FormatMoneyRial(a.InitialValue)} | استهلاک انباشته: {PersianNumberHelper.FormatMoneyRial(a.AccumulatedDepreciation)}",
            FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        };
        Grid.SetRow(hdr, 0);
        root.Children.Add(hdr);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 30 };
        grid.Columns.Add(BankUiUtil.Col("شماره خروج", "Num", 90));
        grid.Columns.Add(BankUiUtil.Col("تاریخ", "Date", 95));
        grid.Columns.Add(BankUiUtil.Col("علت", "Reason", 110));
        grid.Columns.Add(BankUiUtil.Col("تعداد", "Qty", 75));
        grid.Columns.Add(BankUiUtil.Col("ارزش دفتری", "Bv", 120));
        grid.Columns.Add(BankUiUtil.Col("فروش", "Sale", 120));
        grid.Columns.Add(BankUiUtil.Col("سود/زیان", "Gl", 120));
        grid.ItemsSource = details.Disposals.Select(d => new
        {
            Num = d.DisposalNumber,
            Date = BankHelper.FormatJalali(d.DisposalDate),
            Reason = FixedAssetLabels.DisposalReason(d.Reason),
            Qty = d.Quantity.ToString("0.##"),
            Bv = PersianNumberHelper.FormatMoney(d.BookValue),
            Sale = PersianNumberHelper.FormatMoney(d.SaleAmount),
            Gl = PersianNumberHelper.FormatMoney(d.GainOrLoss),
        }).ToList();
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var pBtn = new Button { Content = "چاپ سند ورود", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        pBtn.Click += (_, _) => DashtModulePrintHelper.PrintFixedAssetEntry(this, company, details);
        var cBtn = new Button { Content = "بستن", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cBtn.Click += (_, _) => Close();
        btns.Children.Add(pBtn);
        btns.Children.Add(cBtn);
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);
        Content = root;
    }
}

public sealed class FixedAssetDisposalDialog : Window
{
    private readonly FixedAssetDisposalService _svc;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly ComboBox _assetBox = new() { DisplayMemberPath = "Label", MinWidth = 280 };
    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _qtyBox = new() { Width = 90, Text = "1", TextAlignment = TextAlignment.Center };
    private readonly ComboBox _reasonBox = new() { Width = 160 };
    private readonly ComboBox _buyerBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBox _saleAmtBox = new() { Width = 160, Text = "0", TextAlignment = TextAlignment.Center };
    private readonly ComboBox _methodBox = new() { Width = 160 };
    private readonly ComboBox _treasuryBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBox _descBox = new() { MinHeight = 38, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _previewText = new() { FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 8) };

    public FixedAssetDisposal? SavedDisposal { get; private set; }

    public FixedAssetDisposalDialog(string dbPath, int fiscalYearId, string username, int? presetAssetId = null)
    {
        _svc = new FixedAssetDisposalService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "ثبت خروج دارایی ثابت (فروش / واگذاری / اسقاط) | NovinBin";
        Width = 620;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        _dateBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        BankUiUtil.AttachMoneyFormatter(_saleAmtBox);

        var assets = new FixedAssetService(dbPath).GetAll(fiscalYearId, includeCancelled: false)
            .Where(a => a.Entity.Status is FixedAssetStatus.Active or FixedAssetStatus.PartiallyDisposed && a.Entity.RemainingQuantity > 0m)
            .ToList();
        foreach (var a in assets)
            _assetBox.Items.Add(new VoucherComboOption<FixedAsset> { Value = a.Entity, Label = $"{a.Entity.Code} — {a.Entity.Name} (مانده: {a.Entity.RemainingQuantity:0.##})" });
        if (presetAssetId.HasValue)
            foreach (var it in _assetBox.Items)
                if (it is VoucherComboOption<FixedAsset> o && o.Value.Id == presetAssetId.Value) _assetBox.SelectedItem = it;
        if (_assetBox.SelectedIndex < 0 && _assetBox.Items.Count > 0) _assetBox.SelectedIndex = 0;

        _reasonBox.Items.Add(new VoucherComboOption<AssetDisposalReason> { Value = AssetDisposalReason.Sale, Label = "فروش" });
        _reasonBox.Items.Add(new VoucherComboOption<AssetDisposalReason> { Value = AssetDisposalReason.Transfer, Label = "واگذاری / انتقال" });
        _reasonBox.Items.Add(new VoucherComboOption<AssetDisposalReason> { Value = AssetDisposalReason.Scrap, Label = "اسقاط" });
        _reasonBox.SelectedIndex = 0;

        _buyerBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— اختیاری —" });
        foreach (var p in new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName))
            _buyerBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _buyerBox.SelectedIndex = 0;

        _methodBox.Items.Add(new VoucherComboOption<VoucherMethodKind> { Value = VoucherMethodKind.Cash, Label = "نقدی" });
        _methodBox.Items.Add(new VoucherComboOption<VoucherMethodKind> { Value = VoucherMethodKind.BankTransfer, Label = "بانکی" });
        _methodBox.Items.Add(new VoucherComboOption<VoucherMethodKind> { Value = VoucherMethodKind.PartyCredit, Label = "نسیه (حساب خریدار)" });
        _methodBox.SelectedIndex = 0;

        foreach (var a in new TreasuryService(dbPath).GetAccounts().Where(t => t.IsActive).OrderBy(t => t.Type).ThenBy(t => t.Name))
            _treasuryBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")}: {a.Name}" });
        if (_treasuryBox.Items.Count > 0) _treasuryBox.SelectedIndex = 0;

        _assetBox.SelectionChanged += (_, _) => UpdatePreview();
        _qtyBox.TextChanged += (_, _) => UpdatePreview();
        _reasonBox.SelectionChanged += (_, _) => UpdatePreview();
        _saleAmtBox.TextChanged += (_, _) => UpdatePreview();

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(Field("دارایی ثابت:", _assetBox));
        var r1 = new WrapPanel();
        r1.Children.Add(Field("تاریخ خروج (شمسی):", _dateBox));
        r1.Children.Add(Field("تعداد خروجی:", _qtyBox));
        r1.Children.Add(Field("علت خروج:", _reasonBox));
        sp.Children.Add(r1);

        var r2 = new WrapPanel();
        r2.Children.Add(Field("مبلغ فروش (ریال):", _saleAmtBox));
        r2.Children.Add(Field("روش دریافت:", _methodBox));
        sp.Children.Add(r2);

        sp.Children.Add(Field("خریدار / تحویل‌گیرنده (طرف حساب):", _buyerBox));
        sp.Children.Add(Field("حساب صندوق/بانک دریافت وجه:", _treasuryBox));
        sp.Children.Add(new Border { Background = BankUiUtil.TryBrush("InfoBgBrush", Color.FromRgb(0xE0, 0xF2, 0xFE)), BorderBrush = BankUiUtil.TryBrush("InfoBorderBrush", Color.FromRgb(0x7D, 0xD3, 0xFC)), BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(6), Child = _previewText, Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(Field("توضیحات:", _descBox));

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var saveBtn = new Button { Content = "ثبت خروج دارایی", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (_assetBox.SelectedItem is not VoucherComboOption<FixedAsset> a) { _previewText.Text = ""; return; }
        decimal.TryParse(BankHelper.NormalizeDigits(_qtyBox.Text), out var qty);
        BankUiUtil.TryParseMoney(_saleAmtBox.Text, out var sale);
        var reason = (_reasonBox.SelectedItem as VoucherComboOption<AssetDisposalReason>)?.Value ?? AssetDisposalReason.Sale;
        if (reason != AssetDisposalReason.Sale) sale = 0m;
        var ratio = a.Value.Quantity > 0m ? qty / a.Value.Quantity : 0m;
        var bv = Math.Max(0m, (a.Value.InitialValue - a.Value.AccumulatedDepreciation) * ratio);
        var gl = sale - bv;
        _previewText.Text = $"ارزش دفتری بخش خروجی: {PersianNumberHelper.FormatMoneyRial(bv)} | " +
                            (gl > 0.01m ? $"سود فروش (۴۲۳۰): {PersianNumberHelper.FormatMoneyRial(gl)}"
                                : gl < -0.01m ? $"زیان خروج (۵۲۳۰): {PersianNumberHelper.FormatMoneyRial(Math.Abs(gl))}"
                                : "بدون سود یا زیان");
        _previewText.Foreground = gl < -0.01m ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : BankUiUtil.TryBrush("SuccessBrush", Color.FromRgb(0x15, 0x80, 0x3D));
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_assetBox.SelectedItem is not VoucherComboOption<FixedAsset> a) throw new InvalidOperationException("دارایی فعالی انتخاب کنید.");
            var date = BankUiUtil.ParseJalaliDate(_dateBox.Text) ?? throw new InvalidOperationException("تاریخ معتبر نیست.");
            if (!decimal.TryParse(BankHelper.NormalizeDigits(_qtyBox.Text), out var qty) || qty <= 0m) throw new InvalidOperationException("تعداد خروجی معتبر نیست.");
            var reason = ((VoucherComboOption<AssetDisposalReason>)_reasonBox.SelectedItem).Value;
            BankUiUtil.TryParseMoney(_saleAmtBox.Text, out var sale);
            var method = ((VoucherComboOption<VoucherMethodKind>)_methodBox.SelectedItem).Value;
            var buyerId = (_buyerBox.SelectedItem as VoucherComboOption<Party?>)?.Value?.Id;
            var accId = (_treasuryBox.SelectedItem as VoucherComboOption<TreasuryAccount>)?.Value.Id;

            SavedDisposal = _svc.CreateDisposal(new FixedAssetDisposalRequest(
                _fiscalYearId, a.Value.Id, date, qty, reason, sale, buyerId,
                method, method == VoucherMethodKind.PartyCredit ? null : accId, null, _descBox.Text, _username));
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در ثبت خروج دارایی", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 12, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}
