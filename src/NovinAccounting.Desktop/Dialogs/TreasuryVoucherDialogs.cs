using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

internal sealed class VoucherComboOption<T>
{
    public required T Value { get; init; }
    public required string Label { get; init; }
    public override string ToString() => Label;
}

internal sealed class AllocationLineVm
{
    public required AllocatableTargetRow Target { get; init; }
    public string TargetLabel => Target.Label;
    public string DateText => VoucherLabels.FormatJalali(Target.Date);
    public string TotalText => PersianNumberHelper.FormatMoney(Target.Total);
    public string SettledText => PersianNumberHelper.FormatMoney(Target.AlreadySettled);
    public string RemainingText => PersianNumberHelper.FormatMoney(Target.Remaining);
    public decimal AllocatedAmount { get; set; }
    public string AllocatedText
    {
        get => AllocatedAmount > 0m ? AllocatedAmount.ToString("0") : "";
        set => AllocatedAmount = decimal.TryParse(BankHelper.NormalizeDigits(value).Replace(",", ""), out var v) && v >= 0m ? v : 0m;
    }
}

public sealed class VoucherMethodLineVm
{
    public VoucherMethodKind Method { get; set; }
    public string MethodLabel => VoucherLabels.Method(Method);
    public decimal Amount { get; set; }
    public string AmountText => PersianNumberHelper.FormatMoney(Amount);
    public int? TreasuryAccountId { get; set; }
    public string AccountName { get; set; } = "—";
    public int? ExistingCheckId { get; set; }
    public bool IsEndorsedCheck { get; set; }
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public string? AccountHolderName { get; set; }
    public DateTime? DueDate { get; set; }
    public int? PosTerminalId { get; set; }
    public int? PosTransactionId { get; set; }
    public string? PosTerminalName { get; set; }
    public string? SlipNumber { get; set; }
    public DateTime? SlipDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public DateTime? TransferDate { get; set; }
    public string? Description { get; set; }
    public string DetailsText => Method switch
    {
        VoucherMethodKind.Cash => $"صندوق: {AccountName}",
        VoucherMethodKind.Pos => $"POS: {PosTerminalName ?? "—"} | مرجع: {ReferenceNumber ?? "—"}",
        VoucherMethodKind.Check => $"{(IsEndorsedCheck ? "خرج چک" : "چک")} {CheckNumber ?? "—"} | بانک: {BankName ?? "—"} | سررسید: {(DueDate.HasValue ? VoucherLabels.FormatJalali(DueDate.Value) : "—")}",
        VoucherMethodKind.DepositSlip or VoucherMethodKind.BankTransfer => $"حساب: {AccountName} | مرجع/فیش: {SlipNumber ?? ReferenceNumber ?? "—"}",
        VoucherMethodKind.Discount => "تخفیف دریافتی",
        _ => Description ?? "—",
    };
}

/// <summary>
/// Dialog for creating or editing a PaymentOperationType (نوع پرداخت / دریافت / انتقال).
/// </summary>
public sealed class PaymentTypeDialog : Window
{
    private readonly PaymentOperationTypeService _service;
    private readonly PaymentOperationType? _editing;

    private readonly TextBox _titleBox = new();
    private readonly TextBox _codeBox = new();
    private readonly ComboBox _categoryBox = new() { DisplayMemberPath = "Label" };
    private readonly ComboBox _natureBox = new() { DisplayMemberPath = "Label" };
    private readonly ComboBox _ledgerBox = new() { DisplayMemberPath = "Label" };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label" };
    private readonly CheckBox _isExpenseBox = new() { Content = "ماهیت هزینه‌ای دارد", Margin = new Thickness(0, 0, 18, 0) };
    private readonly CheckBox _isAssetBox = new() { Content = "ماهیت دارایی / انتقالی دارد" };
    private readonly CheckBox _isActiveBox = new() { Content = "فعال باشد", IsChecked = true };
    private readonly TextBox _sortBox = new() { Text = "50", Width = 80 };
    private readonly TextBox _descBox = new() { AcceptsReturn = true, MinHeight = 56, TextWrapping = TextWrapping.Wrap };

    public PaymentOperationType? SavedType { get; private set; }

    public PaymentTypeDialog(string dbPath, int fiscalYearId, PaymentOperationType? editing = null)
    {
        _service = new PaymentOperationTypeService(dbPath);
        _editing = editing;

        Title = editing is null ? "تعریف نوع عملیات جدید | NovinBin" : $"ویرایش نوع عملیات: {editing.Title} | NovinBin";
        Width = 560;
        Height = 540;
        MinWidth = 460;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var accounts = new AccountService(dbPath).GetAll(fiscalYearId).Where(a => !a.IsGroup && a.IsActive).OrderBy(a => a.Code).ToList();
        var parties = new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName).ToList();

        _categoryBox.Items.Add(new VoucherComboOption<PaymentOperationCategory> { Value = PaymentOperationCategory.Payment, Label = "پرداخت" });
        _categoryBox.Items.Add(new VoucherComboOption<PaymentOperationCategory> { Value = PaymentOperationCategory.Receipt, Label = "دریافت" });
        _categoryBox.Items.Add(new VoucherComboOption<PaymentOperationCategory> { Value = PaymentOperationCategory.Transfer, Label = "انتقال بین حساب‌ها" });
        _categoryBox.SelectedIndex = 0;

        foreach (PaymentAccountingNature n in Enum.GetValues(typeof(PaymentAccountingNature)))
            _natureBox.Items.Add(new VoucherComboOption<PaymentAccountingNature> { Value = n, Label = VoucherLabels.Nature(n) });
        _natureBox.SelectedIndex = 0;

        _ledgerBox.Items.Add(new VoucherComboOption<int?> { Value = null, Label = "— پیش‌فرض سیستم —" });
        foreach (var a in accounts)
            _ledgerBox.Items.Add(new VoucherComboOption<int?> { Value = a.Id, Label = $"{a.Code} - {a.Name}" });
        _ledgerBox.SelectedIndex = 0;

        _partyBox.Items.Add(new VoucherComboOption<int?> { Value = null, Label = "— بدون طرف حساب ثابت —" });
        foreach (var p in parties)
            _partyBox.Items.Add(new VoucherComboOption<int?> { Value = p.Id, Label = $"{p.Code} - {p.DisplayName}" });
        _partyBox.SelectedIndex = 0;

        if (editing is not null)
        {
            _titleBox.Text = editing.Title;
            _codeBox.Text = editing.Code;
            _codeBox.IsReadOnly = true;
            SelectCombo(_categoryBox, editing.Category);
            if (editing.IsSystem) _categoryBox.IsEnabled = false;
            SelectCombo(_natureBox, editing.Nature);
            SelectCombo(_ledgerBox, editing.LedgerAccountId);
            SelectCombo(_partyBox, editing.DetailPartyId);
            _isExpenseBox.IsChecked = editing.IsExpense;
            _isAssetBox.IsChecked = editing.IsAsset;
            _isActiveBox.IsChecked = editing.IsActive;
            _sortBox.Text = editing.SortOrder.ToString();
            _descBox.Text = editing.Description ?? "";
        }

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var sp = new StackPanel();
        sp.Children.Add(Field("عنوان نوع پرداخت / دریافت *", _titleBox));
        sp.Children.Add(Field("کد یکتا (اختیاری — برای سیستم خودکار ساخته می‌شود)", _codeBox));
        sp.Children.Add(Field("دسته‌بندی عملیات *", _categoryBox));
        sp.Children.Add(Field("ماهیت حسابداری", _natureBox));
        sp.Children.Add(Field("حساب معین / تفصیلی مرتبط (اختیاری)", _ledgerBox));
        sp.Children.Add(Field("طرف حساب تفصیلی ثابت (اختیاری)", _partyBox));

        var flags = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
        flags.Children.Add(_isExpenseBox);
        flags.Children.Add(_isAssetBox);
        sp.Children.Add(flags);

        var rowSort = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        rowSort.Children.Add(_isActiveBox);
        rowSort.Children.Add(new TextBlock { Text = "ترتیب نمایش:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 8, 0) });
        rowSort.Children.Add(_sortBox);
        sp.Children.Add(rowSort);

        sp.Children.Add(Field("توضیحات", _descBox));
        root.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var saveBtn = new Button { Content = "ذخیره", IsDefault = true, MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        saveBtn.Click += OnSave;
        footer.Children.Add(saveBtn);
        footer.Children.Add(cancelBtn);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);
        Content = root;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            var cat = ((VoucherComboOption<PaymentOperationCategory>)_categoryBox.SelectedItem).Value;
            var nat = ((VoucherComboOption<PaymentAccountingNature>)_natureBox.SelectedItem).Value;
            var ledgerId = ((VoucherComboOption<int?>)_ledgerBox.SelectedItem).Value;
            var partyId = ((VoucherComboOption<int?>)_partyBox.SelectedItem).Value;
            int.TryParse(BankHelper.NormalizeDigits(_sortBox.Text), out var sort);

            SavedType = _service.Save(new PaymentOperationTypeUpsertRequest(
                _editing?.Id, _codeBox.Text, _titleBox.Text, cat, nat,
                _isExpenseBox.IsChecked == true, _isAssetBox.IsChecked == true,
                ledgerId, partyId, _isActiveBox.IsChecked == true, sort, _descBox.Text));
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ذخیره", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static FrameworkElement Field(string label, FrameworkElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        sp.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(control);
        return sp;
    }

    private static void SelectCombo<T>(ComboBox box, T value)
    {
        foreach (var item in box.Items)
        {
            if (item is VoucherComboOption<T> opt && EqualityComparer<T>.Default.Equals(opt.Value, value))
            {
                box.SelectedItem = item;
                return;
            }
        }
    }
}

/// <summary>
/// Full Dasht-aligned Receipt Voucher dialog supporting multi-method receipts (Cash, Check, Multi-POS, Deposit Slip),
/// strict شارژ صندوق mode, live balance display, and multi-invoice allocation.
/// </summary>
public sealed class ReceiptVoucherDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly Receipt? _editing;
    private readonly ReceiptVoucherService _voucherService;
    private readonly PosTerminalService _posService;

    private readonly TextBox _numberBox = new() { IsReadOnly = true, Width = 95, TextAlignment = TextAlignment.Center };
    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _opTypeBox = new() { DisplayMemberPath = "Label", MinWidth = 185 };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly ComboBox _primaryAccountBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBlock _liveBalanceText = new() { FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBox _refBox = new() { Width = 160 };
    private readonly TextBox _attachBox = new() { IsReadOnly = true };
    private readonly TextBox _descBox = new() { MinHeight = 42, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true };
    private readonly TextBlock _chargeNotice = new()
    {
        Text = "حالت «شارژ صندوق»: انتخاب طرف حساب، چک، کارتخوان، فیش واریزی و تخصیص فاکتور غیرفعال است و فقط مبلغ نقدی برای صندوق ثبت می‌شود.",
        Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        Visibility = Visibility.Collapsed,
        Margin = new Thickness(0, 4, 0, 4),
    };

    // Method builder controls
    private readonly List<VoucherMethodLineVm> _lines = new();
    private readonly DataGrid _linesGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32, MinHeight = 135 };
    private readonly TabControl _methodTabs = new();
    private readonly TabItem _tabCash = new() { Header = "نقدی" };
    private readonly TabItem _tabCheck = new() { Header = "چک" };
    private readonly TabItem _tabPos = new() { Header = "کارتخوان (POS)" };
    private readonly TabItem _tabSlip = new() { Header = "فیش واریزی / حواله" };

    // Cash controls
    private readonly ComboBox _cashBoxPicker = new() { DisplayMemberPath = "Label", MinWidth = 200 };
    private readonly TextBox _cashAmountBox = new() { Width = 150, TextAlignment = TextAlignment.Center };

    // Check controls
    private readonly ComboBox _existingCheckBox = new() { DisplayMemberPath = "Label", MinWidth = 240 };
    private readonly TextBox _chkNumBox = new() { Width = 140 };
    private readonly TextBox _chkBankBox = new() { Width = 130 };
    private readonly TextBox _chkBranchBox = new() { Width = 120 };
    private readonly TextBox _chkHolderBox = new() { Width = 150 };
    private readonly TextBox _chkDueBox = new() { Width = 110, TextAlignment = TextAlignment.Center };
    private readonly TextBox _chkAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };

    // POS controls (multiple POS terminals allowed in one receipt!)
    private readonly ComboBox _posTerminalBox = new() { DisplayMemberPath = "Label", MinWidth = 230 };
    private readonly TextBox _posAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };
    private readonly TextBox _posRefBox = new() { Width = 140 };

    // Slip controls
    private readonly ComboBox _slipBankBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBox _slipNumBox = new() { Width = 140 };
    private readonly TextBox _slipDateBox = new() { Width = 110, TextAlignment = TextAlignment.Center };
    private readonly TextBox _slipAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };

    // Allocation controls
    private readonly GroupBox _allocGroup = new() { Header = "تخصیص و تسویه فاکتورها / اسناد برگشتی (اختیاری)" };
    private readonly DataGrid _allocGrid = new() { AutoGenerateColumns = false, RowHeight = 30, MinHeight = 100 };
    private readonly List<AllocationLineVm> _allocVms = new();

    private readonly TextBlock _totalSummary = new() { FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)) };

    private List<PaymentOperationType> _receiptTypes = new();
    private List<TreasuryAccount> _allAccounts = new();
    private List<Party> _parties = new();
    private List<PosTerminal> _terminals = new();
    private List<Check> _existingPartyChecks = new();
    private bool _loading;

    public Receipt? SavedReceipt { get; private set; }

    public ReceiptVoucherDialog(
        string dbPath, int fiscalYearId, string username, Receipt? editing = null,
        string? presetOperationCode = null, int? presetPartyId = null,
        IReadOnlyList<(string TargetType, int TargetId, decimal Amount)>? presetAllocations = null)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _editing = editing;
        _voucherService = new ReceiptVoucherService(dbPath);
        _posService = new PosTerminalService(dbPath);

        Title = editing is null ? "ثبت رسید دریافت جدید | NovinBin" : $"ویرایش رسید دریافت #{editing.ReceiptNumber} | NovinBin";
        Width = 1060;
        Height = 760;
        MinWidth = 880;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        LoadLookups();
        BuildUi();
        if (editing is null && !string.IsNullOrWhiteSpace(presetOperationCode))
        {
            foreach (var item in _opTypeBox.Items)
                if (item is VoucherComboOption<PaymentOperationType> o && o.Value.Code == presetOperationCode)
                    _opTypeBox.SelectedItem = item;
        }
        ApplyOperationMode();
        if (editing is not null)
        {
            PopulateExisting(editing.Id);
        }
        else if (presetPartyId.HasValue)
        {
            foreach (var item in _partyBox.Items)
                if (item is VoucherComboOption<Party?> o && o.Value?.Id == presetPartyId.Value)
                    _partyBox.SelectedItem = item;
            RefreshPartyData();
            if (presetAllocations is { Count: > 0 })
            {
                decimal sum = 0m;
                foreach (var pa in presetAllocations)
                {
                    var match = _allocVms.FirstOrDefault(v => v.Target.TargetType == pa.TargetType && v.Target.TargetId == pa.TargetId);
                    if (match is not null)
                    {
                        match.AllocatedAmount = Math.Min(pa.Amount, match.Target.Remaining);
                        sum += match.AllocatedAmount;
                    }
                }
                _allocGrid.Items.Refresh();
                if (sum > 0m) _cashAmountBox.Text = sum.ToString("0");
            }
        }
        RefreshSummary();
    }

    private void LoadLookups()
    {
        _loading = true;
        _receiptTypes = new PaymentOperationTypeService(_dbPath).GetForReceipt(activeOnly: true);
        _allAccounts = new TreasuryService(_dbPath).GetAccounts().Where(t => t.IsActive).OrderBy(t => t.Type).ThenBy(t => t.Name).ToList();
        _parties = new PartyService(_dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName).ToList();
        _terminals = _posService.GetTerminals(includeInactive: false);

        _numberBox.Text = (_editing?.ReceiptNumber ?? _voucherService.GetNextReceiptNumber()).ToString();
        _dateBox.Text = VoucherLabels.FormatJalali(_editing?.Date ?? DateTime.Today);
        _chkDueBox.Text = VoucherLabels.FormatJalali(DateTime.Today.AddDays(30));
        _slipDateBox.Text = VoucherLabels.FormatJalali(DateTime.Today);

        _opTypeBox.Items.Clear();
        foreach (var t in _receiptTypes)
            _opTypeBox.Items.Add(new VoucherComboOption<PaymentOperationType> { Value = t, Label = t.Title });
        if (_opTypeBox.Items.Count > 0) _opTypeBox.SelectedIndex = 0;

        _partyBox.Items.Clear();
        _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— بدون طرف حساب —" });
        foreach (var p in _parties)
            _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _partyBox.SelectedIndex = 0;

        _primaryAccountBox.Items.Clear();
        foreach (var a in _allAccounts)
            _primaryAccountBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")}: {a.Name}" });
        var defRec = _allAccounts.FirstOrDefault(a => a.IsDefaultReceipt) ?? _allAccounts.FirstOrDefault();
        if (defRec is not null) SelectAccount(_primaryAccountBox, defRec.Id);

        _cashBoxPicker.Items.Clear();
        foreach (var a in _allAccounts.Where(x => x.Type == TreasuryAccountType.Cash))
            _cashBoxPicker.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = a.Name });
        if (_cashBoxPicker.Items.Count > 0) _cashBoxPicker.SelectedIndex = 0;

        _slipBankBox.Items.Clear();
        foreach (var a in _allAccounts.Where(x => x.Type == TreasuryAccountType.Bank))
            _slipBankBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = a.Name });
        if (_slipBankBox.Items.Count > 0) _slipBankBox.SelectedIndex = 0;

        _posTerminalBox.Items.Clear();
        foreach (var term in _terminals)
            _posTerminalBox.Items.Add(new VoucherComboOption<PosTerminal> { Value = term, Label = $"{term.Name} ({term.TreasuryAccount?.Name ?? "—"}){(term.IsDefault ? " [پیش‌فرض]" : "")}" });
        if (_posTerminalBox.Items.Count > 0) _posTerminalBox.SelectedIndex = 0;

        _loading = false;
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var scrollContent = new StackPanel();

        // Header card
        var hBox = new GroupBox { Header = "اطلاعات پایه رسید دریافت", Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8) };
        var hStack = new StackPanel();
        var r1 = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
        r1.Children.Add(Lbl("شماره:")); r1.Children.Add(M(_numberBox));
        r1.Children.Add(Lbl("تاریخ (شمسی):")); r1.Children.Add(M(_dateBox));
        r1.Children.Add(Lbl("نوع دریافت:")); r1.Children.Add(M(_opTypeBox));
        r1.Children.Add(Lbl("طرف حساب:")); r1.Children.Add(M(_partyBox));
        hStack.Children.Add(r1);

        var r2 = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
        r2.Children.Add(Lbl("حساب اصلی مقصد:")); r2.Children.Add(M(_primaryAccountBox));
        r2.Children.Add(_liveBalanceText);
        r2.Children.Add(Lbl("شماره مرجع:", 18)); r2.Children.Add(M(_refBox));
        hStack.Children.Add(r2);

        hStack.Children.Add(_chargeNotice);

        var r3 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });

        var descStack = new StackPanel();
        descStack.Children.Add(new TextBlock { Text = "شرح رسید:", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        descStack.Children.Add(_descBox);
        r3.Children.Add(descStack);

        var attStack = new StackPanel();
        attStack.Children.Add(new TextBlock { Text = "پیوست فایل / تصویر (اختیاری):", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        var attRow = new DockPanel();
        var btnBrowse = new Button { Content = "انتخاب فایل...", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 3, 10, 3) };
        btnBrowse.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog { Filter = "تمام فایل‌ها|*.*|تصاویر و PDF|*.png;*.jpg;*.jpeg;*.pdf" };
            if (ofd.ShowDialog(this) == true) _attachBox.Text = ofd.FileName;
        };
        DockPanel.SetDock(btnBrowse, Dock.Left);
        attRow.Children.Add(btnBrowse);
        attRow.Children.Add(_attachBox);
        attStack.Children.Add(attRow);
        Grid.SetColumn(attStack, 2);
        r3.Children.Add(attStack);
        hStack.Children.Add(r3);
        hBox.Content = hStack;
        scrollContent.Children.Add(hBox);

        // Method tabs
        BuildMethodTabs();
        var mGroup = new GroupBox { Header = "افزودن روش‌های دریافت (قابل ترکیب در یک رسید)", Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
        var mStack = new StackPanel();
        mStack.Children.Add(_methodTabs);

        _linesGrid.Columns.Add(BankUiUtil.Col("روش دریافت", "MethodLabel", 140));
        _linesGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 130));
        _linesGrid.Columns.Add(BankUiUtil.Col("جزئیات", "DetailsText", 260, isStar: true));
        var delCol = new DataGridTemplateColumn { Header = "حذف", Width = 68 };
        var btnFactory = new FrameworkElementFactory(typeof(Button));
        btnFactory.SetValue(Button.ContentProperty, "حذف");
        btnFactory.SetValue(Button.PaddingProperty, new Thickness(6, 1, 6, 1));
        btnFactory.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is Button { DataContext: VoucherMethodLineVm vm })
            {
                _lines.Remove(vm);
                RefreshLinesGrid();
            }
        }));
        delCol.CellTemplate = new DataTemplate { VisualTree = btnFactory };
        _linesGrid.Columns.Add(delCol);
        mStack.Children.Add(new Border { Child = _linesGrid, Margin = new Thickness(0, 8, 0, 0) });
        mGroup.Content = mStack;
        scrollContent.Children.Add(mGroup);

        // Allocations
        _allocGrid.Columns.Add(BankUiUtil.Col("سند / فاکتور", "TargetLabel", 150, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 95, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("مبلغ کل", "TotalText", 120, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("تسویه‌شده", "SettledText", 120, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("مانده", "RemainingText", 120, readOnly: true));
        _allocGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "مبلغ تخصیص این رسید",
            Binding = new Binding("AllocatedText") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus },
            Width = 155,
            IsReadOnly = false,
        });
        var aStack = new StackPanel();
        var btnAutoAlloc = new Button { Content = "تخصیص خودکار از قدیمی‌ترین فاکتور", Style = BankUiUtil.TryStyle("SecondaryButton"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(10, 3, 10, 3) };
        btnAutoAlloc.Click += OnAutoAllocate;
        aStack.Children.Add(btnAutoAlloc);
        aStack.Children.Add(_allocGrid);
        _allocGroup.Padding = new Thickness(8);
        _allocGroup.Content = aStack;
        scrollContent.Children.Add(_allocGroup);

        root.Children.Add(new ScrollViewer { Content = scrollContent, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        // Footer
        var footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _totalSummary.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_totalSummary);

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        var saveBtn = new Button { Content = "ثبت رسید دریافت", IsDefault = true, MinWidth = 140, Margin = new Thickness(0, 0, 8, 0) };
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        saveBtn.Click += OnSave;
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        Grid.SetColumn(btns, 1);
        footer.Children.Add(btns);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);
        Content = root;

        _opTypeBox.SelectionChanged += (_, _) => { if (!_loading) ApplyOperationMode(); };
        _partyBox.SelectionChanged += (_, _) => { if (!_loading) RefreshPartyData(); };
        _primaryAccountBox.SelectionChanged += (_, _) => UpdateLiveBalance();
    }

    private void BuildMethodTabs()
    {
        // Cash
        var cp = new WrapPanel { Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };
        cp.Children.Add(Lbl("صندوق مقصد:")); cp.Children.Add(M(_cashBoxPicker));
        cp.Children.Add(Lbl("مبلغ (ریال):")); cp.Children.Add(M(_cashAmountBox));
        var btnAddCash = new Button { Content = "+ افزودن نقدی", Padding = new Thickness(12, 3, 12, 3) };
        btnAddCash.Click += (_, _) =>
        {
            if (_cashBoxPicker.SelectedItem is not VoucherComboOption<TreasuryAccount> box) return;
            if (!TryParseMoney(_cashAmountBox.Text, out var amt)) { ShowWarn("مبلغ نقدی معتبر وارد کنید."); return; }
            _lines.Add(new VoucherMethodLineVm { Method = VoucherMethodKind.Cash, Amount = amt, TreasuryAccountId = box.Value.Id, AccountName = box.Value.Name });
            _cashAmountBox.Clear();
            RefreshLinesGrid();
        };
        cp.Children.Add(btnAddCash);
        _tabCash.Content = cp;

        // Check
        var chkPanel = new StackPanel { Margin = new Thickness(6) };
        var cr1 = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        cr1.Children.Add(Lbl("انتخاب چک موجود:")); cr1.Children.Add(M(_existingCheckBox));
        cr1.Children.Add(new TextBlock { Text = "(یا ثبت چک جدید در زیر)", Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        chkPanel.Children.Add(cr1);

        var cr2 = new WrapPanel();
        cr2.Children.Add(Lbl("شماره چک:")); cr2.Children.Add(M(_chkNumBox));
        cr2.Children.Add(Lbl("بانک:")); cr2.Children.Add(M(_chkBankBox));
        cr2.Children.Add(Lbl("شعبه:")); cr2.Children.Add(M(_chkBranchBox));
        cr2.Children.Add(Lbl("صاحب حساب:")); cr2.Children.Add(M(_chkHolderBox));
        cr2.Children.Add(Lbl("سررسید:")); cr2.Children.Add(M(_chkDueBox));
        cr2.Children.Add(Lbl("مبلغ:")); cr2.Children.Add(M(_chkAmtBox));
        var btnAddChk = new Button { Content = "+ افزودن چک", Padding = new Thickness(12, 3, 12, 3) };
        btnAddChk.Click += (_, _) =>
        {
            if (_existingCheckBox.SelectedItem is VoucherComboOption<Check?> { Value: { } exChk })
            {
                if (_lines.Any(l => l.ExistingCheckId == exChk.Id)) { ShowWarn("این چک قبلاً به لیست اضافه شده است."); return; }
                _lines.Add(new VoucherMethodLineVm
                {
                    Method = VoucherMethodKind.Check, Amount = exChk.Amount, ExistingCheckId = exChk.Id,
                    CheckNumber = exChk.CheckNumber, BankName = exChk.BankName, DueDate = exChk.DueDate,
                });
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_chkNumBox.Text)) { ShowWarn("شماره چک الزامی است."); return; }
                if (!TryParseMoney(_chkAmtBox.Text, out var amt)) { ShowWarn("مبلغ چک معتبر وارد کنید."); return; }
                if (!TryParseJalali(_chkDueBox.Text, out var due)) { ShowWarn("تاریخ سررسید معتبر وارد کنید (مثلاً ۱۴۰۵/۰۴/۰۱)."); return; }
                _lines.Add(new VoucherMethodLineVm
                {
                    Method = VoucherMethodKind.Check, Amount = amt, CheckNumber = _chkNumBox.Text.Trim(),
                    BankName = _chkBankBox.Text.Trim(), BranchName = _chkBranchBox.Text.Trim(),
                    AccountHolderName = _chkHolderBox.Text.Trim(), DueDate = due,
                });
                _chkNumBox.Clear(); _chkAmtBox.Clear();
            }
            RefreshLinesGrid();
        };
        cr2.Children.Add(btnAddChk);
        chkPanel.Children.Add(cr2);
        _tabCheck.Content = chkPanel;

        // POS (multiple terminals supported!)
        var posPanel = new WrapPanel { Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };
        posPanel.Children.Add(Lbl("دستگاه کارتخوان:")); posPanel.Children.Add(M(_posTerminalBox));
        posPanel.Children.Add(Lbl("مبلغ (ریال):")); posPanel.Children.Add(M(_posAmtBox));
        posPanel.Children.Add(Lbl("مرجع / پیگیری:")); posPanel.Children.Add(M(_posRefBox));
        var btnAddPosManual = new Button { Content = "+ افزودن کارتخوان", Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(12, 3, 12, 3) };
        btnAddPosManual.Click += (_, _) =>
        {
            if (_posTerminalBox.SelectedItem is not VoucherComboOption<PosTerminal> term) { ShowWarn("ابتدا یک دستگاه کارتخوان انتخاب کنید."); return; }
            if (!TryParseMoney(_posAmtBox.Text, out var amt)) { ShowWarn("مبلغ کارتخوان معتبر وارد کنید."); return; }
            _lines.Add(new VoucherMethodLineVm
            {
                Method = VoucherMethodKind.Pos, Amount = amt,
                PosTerminalId = term.Value.Id, PosTerminalName = term.Value.Name,
                TreasuryAccountId = term.Value.TreasuryAccountId,
                AccountName = term.Value.TreasuryAccount?.Name ?? "—",
                ReferenceNumber = string.IsNullOrWhiteSpace(_posRefBox.Text) ? null : _posRefBox.Text.Trim(),
            });
            _posAmtBox.Clear(); _posRefBox.Clear();
            RefreshLinesGrid();
        };
        posPanel.Children.Add(btnAddPosManual);
        _tabPos.Content = posPanel;

        // Deposit Slip / Bank Transfer
        var slipPanel = new WrapPanel { Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };
        slipPanel.Children.Add(Lbl("حساب بانکی مقصد:")); slipPanel.Children.Add(M(_slipBankBox));
        slipPanel.Children.Add(Lbl("شماره فیش/حواله:")); slipPanel.Children.Add(M(_slipNumBox));
        slipPanel.Children.Add(Lbl("تاریخ فیش:")); slipPanel.Children.Add(M(_slipDateBox));
        slipPanel.Children.Add(Lbl("مبلغ:")); slipPanel.Children.Add(M(_slipAmtBox));
        var btnAddSlip = new Button { Content = "+ افزودن فیش/حواله", Padding = new Thickness(12, 3, 12, 3) };
        btnAddSlip.Click += (_, _) =>
        {
            if (_slipBankBox.SelectedItem is not VoucherComboOption<TreasuryAccount> bank) { ShowWarn("یک حساب بانکی فعال انتخاب کنید."); return; }
            if (!TryParseMoney(_slipAmtBox.Text, out var amt)) { ShowWarn("مبلغ فیش واریزی معتبر وارد کنید."); return; }
            if (!TryParseJalali(_slipDateBox.Text, out var sd)) { ShowWarn("تاریخ فیش معتبر وارد کنید."); return; }
            _lines.Add(new VoucherMethodLineVm
            {
                Method = VoucherMethodKind.DepositSlip, Amount = amt,
                TreasuryAccountId = bank.Value.Id, AccountName = bank.Value.Name,
                SlipNumber = string.IsNullOrWhiteSpace(_slipNumBox.Text) ? null : _slipNumBox.Text.Trim(),
                ReferenceNumber = string.IsNullOrWhiteSpace(_slipNumBox.Text) ? null : _slipNumBox.Text.Trim(),
                SlipDate = sd,
            });
            _slipNumBox.Clear(); _slipAmtBox.Clear();
            RefreshLinesGrid();
        };
        slipPanel.Children.Add(btnAddSlip);
        _tabSlip.Content = slipPanel;

        _methodTabs.Items.Add(_tabCash);
        _methodTabs.Items.Add(_tabCheck);
        _methodTabs.Items.Add(_tabPos);
        _methodTabs.Items.Add(_tabSlip);
    }

    private void ApplyOperationMode()
    {
        var op = (_opTypeBox.SelectedItem as VoucherComboOption<PaymentOperationType>)?.Value;
        var isCashCharge = op?.Code == PaymentOperationCodes.ReceiveCashCharge;

        _chargeNotice.Visibility = isCashCharge ? Visibility.Visible : Visibility.Collapsed;
        _partyBox.IsEnabled = !isCashCharge;
        _tabCheck.IsEnabled = !isCashCharge;
        _tabPos.IsEnabled = !isCashCharge;
        _tabSlip.IsEnabled = !isCashCharge;
        _allocGroup.IsEnabled = !isCashCharge;

        if (isCashCharge)
        {
            _partyBox.SelectedIndex = 0;
            _methodTabs.SelectedItem = _tabCash;
            _lines.RemoveAll(l => l.Method != VoucherMethodKind.Cash);
            RefreshLinesGrid();
            _allocVms.Clear();
            _allocGrid.ItemsSource = null;

            var firstCash = _allAccounts.FirstOrDefault(a => a.Type == TreasuryAccountType.Cash);
            if (firstCash is not null) SelectAccount(_primaryAccountBox, firstCash.Id);
        }
        else
        {
            RefreshPartyData();
        }
        UpdateLiveBalance();
    }

    private void RefreshPartyData()
    {
        var op = (_opTypeBox.SelectedItem as VoucherComboOption<PaymentOperationType>)?.Value;
        var party = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value;
        if (op is null || party is null || op.Code == PaymentOperationCodes.ReceiveCashCharge)
        {
            _existingCheckBox.Items.Clear();
            _existingCheckBox.Items.Add(new VoucherComboOption<Check?> { Value = null, Label = "— ثبت چک جدید —" });
            _existingCheckBox.SelectedIndex = 0;
            _allocVms.Clear();
            _allocGrid.ItemsSource = null;
            return;
        }

        // Load existing party checks
        int? custId, supId;
        using (var db = new NovinAccounting.Infrastructure.NovinDbContext(_dbPath))
        {
            custId = db.Customers.Where(c => c.PartyId == party.Id).Select(c => (int?)c.Id).FirstOrDefault();
            supId = db.Suppliers.Where(s => s.PartyId == party.Id).Select(s => (int?)s.Id).FirstOrDefault();
        }
        _existingPartyChecks = _voucherService.GetExistingPartyChecks(_fiscalYearId, custId, supId);
        _existingCheckBox.Items.Clear();
        _existingCheckBox.Items.Add(new VoucherComboOption<Check?> { Value = null, Label = "— ثبت چک جدید —" });
        foreach (var c in _existingPartyChecks)
            _existingCheckBox.Items.Add(new VoucherComboOption<Check?> { Value = c, Label = $"چک {c.CheckNumber} ({PersianNumberHelper.FormatMoney(c.Amount)})" });
        _existingCheckBox.SelectedIndex = 0;

        // Load allocatable invoices/returns
        var targets = _voucherService.GetAllocatableTargets(_fiscalYearId, op.Code, party.Id, custId, supId);
        _allocVms.Clear();
        foreach (var t in targets)
            _allocVms.Add(new AllocationLineVm { Target = t });
        _allocGrid.ItemsSource = null;
        _allocGrid.ItemsSource = _allocVms;
    }

    private void OnAutoAllocate(object sender, RoutedEventArgs e)
    {
        var remaining = _lines.Sum(l => l.Amount);
        foreach (var vm in _allocVms)
        {
            var alloc = Math.Min(remaining, vm.Target.Remaining);
            vm.AllocatedAmount = alloc;
            remaining -= alloc;
        }
        _allocGrid.Items.Refresh();
    }

    private void UpdateLiveBalance()
    {
        if (_primaryAccountBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc)
        {
            _liveBalanceText.Text = "";
            return;
        }
        var bal = _voucherService.GetTreasuryBalance(_fiscalYearId, acc.Value.Id);
        _liveBalanceText.Text = $"موجودی فعلی: {PersianNumberHelper.FormatMoneyRial(bal)}";
        _liveBalanceText.Foreground = bal >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
    }

    private void PopulateExisting(int receiptId)
    {
        var d = _voucherService.GetDetails(receiptId);
        _loading = true;
        _descBox.Text = d.Receipt.Description;
        _refBox.Text = d.Receipt.ReferenceNumber ?? "";
        _attachBox.Text = d.Receipt.AttachmentPath ?? "";
        if (d.Receipt.OperationTypeId.HasValue)
        {
            foreach (var item in _opTypeBox.Items)
                if (item is VoucherComboOption<PaymentOperationType> o && o.Value.Id == d.Receipt.OperationTypeId.Value)
                    _opTypeBox.SelectedItem = item;
        }
        if (d.Receipt.PartyId.HasValue)
        {
            foreach (var item in _partyBox.Items)
                if (item is VoucherComboOption<Party?> o && o.Value?.Id == d.Receipt.PartyId.Value)
                    _partyBox.SelectedItem = item;
        }
        SelectAccount(_primaryAccountBox, d.Receipt.TreasuryAccountId);
        _lines.Clear();
        foreach (var l in d.Lines)
        {
            _lines.Add(new VoucherMethodLineVm
            {
                Method = l.Method,
                Amount = l.Amount,
                TreasuryAccountId = l.TreasuryAccountId,
                AccountName = l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "—") : "—",
                ExistingCheckId = l.CheckId,
                CheckNumber = l.ReferenceNumber,
                BankName = l.BankName,
                BranchName = l.BranchName,
                AccountHolderName = l.AccountHolderName,
                DueDate = l.DueDate,
                PosTerminalId = l.PosTerminalId,
                PosTransactionId = l.PosTransactionId,
                PosTerminalName = l.PosTerminalId.HasValue ? d.TerminalNames.GetValueOrDefault(l.PosTerminalId.Value, "—") : null,
                SlipNumber = l.SlipNumber,
                SlipDate = l.SlipDate,
                ReferenceNumber = l.ReferenceNumber,
                Description = l.Description,
            });
        }
        _loading = false;
        RefreshLinesGrid();
        ApplyOperationMode();
    }

    private void RefreshLinesGrid()
    {
        _linesGrid.ItemsSource = null;
        _linesGrid.ItemsSource = _lines;
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        var total = _lines.Sum(l => l.Amount);
        _totalSummary.Text = $"تعداد ردیف‌ها: {PersianNumberHelper.ToPersianDigits(_lines.Count.ToString())} | جمع کل رسید دریافت: {PersianNumberHelper.FormatMoneyRial(total)}";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            _allocGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            _allocGrid.CommitEdit(DataGridEditingUnit.Row, true);
            if (!TryParseJalali(_dateBox.Text, out var date)) { ShowWarn("تاریخ رسید نامعتبر است (مثال: ۱۴۰۵/۰۱/۱۵)."); return; }
            if (_opTypeBox.SelectedItem is not VoucherComboOption<PaymentOperationType> op) { ShowWarn("نوع دریافت را انتخاب کنید."); return; }
            if (_primaryAccountBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc) { ShowWarn("حساب مقصد را انتخاب کنید."); return; }
            var party = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value;

            var lineInputs = _lines.Select(l => new VoucherMethodLineInput(
                l.Method, l.Amount, l.TreasuryAccountId, l.ExistingCheckId, false,
                l.CheckNumber, l.BankName, l.BranchName, l.AccountHolderName, l.DueDate,
                l.PosTerminalId, l.PosTransactionId, l.SlipNumber, l.SlipDate, l.ReferenceNumber, null, l.Description)).ToList();

            var allocInputs = _allocVms.Where(a => a.AllocatedAmount > 0m)
                .Select(a => new VoucherAllocationInput(a.Target.TargetType, a.Target.TargetId, a.AllocatedAmount)).ToList();

            var req = new ReceiptVoucherRequest(
                _fiscalYearId, date, op.Value.Id, acc.Value.Id,
                op.Value.Code == PaymentOperationCodes.ReceiveCashCharge ? null : party?.Id,
                null, null, _descBox.Text, _refBox.Text, _attachBox.Text, _username,
                _editing is null ? Guid.NewGuid().ToString("N") : null,
                lineInputs, allocInputs);

            SavedReceipt = _editing is null
                ? _voucherService.Create(req)
                : _voucherService.Update(_editing.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ثبت رسید دریافت", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ShowWarn(string msg) => MessageBox.Show(this, msg, "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);

    private static void SelectAccount(ComboBox box, int id)
    {
        foreach (var item in box.Items)
            if (item is VoucherComboOption<TreasuryAccount> opt && opt.Value.Id == id)
            { box.SelectedItem = item; return; }
    }

    private static bool TryParseMoney(string? s, out decimal val)
    {
        val = 0m;
        if (string.IsNullOrWhiteSpace(s)) return false;
        var clean = BankHelper.NormalizeDigits(s).Replace(",", "").Replace("ریال", "").Trim();
        return decimal.TryParse(clean, out val) && val > 0m;
    }

    private static bool TryParseJalali(string? s, out DateTime date)
    {
        date = DateTime.Today;
        var parts = BankHelper.NormalizeDigits(s ?? "").Trim().Split('/');
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out var y) || !int.TryParse(parts[1], out var m) || !int.TryParse(parts[2], out var d)) return false;
        try { date = PersianCalendarHelper.ToGregorian(y, m, d); return true; }
        catch { return false; }
    }

    private static TextBlock Lbl(string text, double leftMargin = 0) => new()
    {
        Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(leftMargin, 0, 5, 4),
    };

    private static FrameworkElement M(FrameworkElement el)
    {
        el.Margin = new Thickness(0, 0, 10, 4);
        return el;
    }
}

/// <summary>
/// Full Dasht-aligned Payment Voucher & Atomic Transfer dialog supporting multi-method payments
/// (Cash with balance guard, Check endorse/issue, Bank Transfer, Received Discount), invoice allocations,
/// and all 4 atomic transfer operations (Cash→Bank, Bank→Cash, Bank→Bank with fee, Cashier Charge).
/// </summary>
public sealed class PaymentVoucherDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly Payment? _editing;
    private readonly string? _presetOpCode;
    private readonly PaymentVoucherService _voucherService;

    private readonly TextBox _numberBox = new() { IsReadOnly = true, Width = 95, TextAlignment = TextAlignment.Center };
    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _opTypeBox = new() { DisplayMemberPath = "Label", MinWidth = 200 };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly ComboBox _primaryAccountBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBlock _liveBalanceText = new() { FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBox _refBox = new() { Width = 160 };
    private readonly TextBox _attachBox = new() { IsReadOnly = true };
    private readonly TextBox _descBox = new() { MinHeight = 42, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true };

    // Transfer panel (shown for 4 transfer operation types)
    private readonly GroupBox _transferGroup = new() { Header = "تنظیمات عملیات انتقالی دوطرفه (اتمیک)", Visibility = Visibility.Collapsed, Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8) };
    private readonly ComboBox _destAccountBox = new() { DisplayMemberPath = "Label", MinWidth = 230 };
    private readonly TextBox _transferAmountBox = new() { Width = 160, TextAlignment = TextAlignment.Center };
    private readonly TextBox _bankFeeBox = new() { Width = 140, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly Label _destLabel = new() { Content = "حساب مقصد:", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };

    // Normal payment method section
    private readonly GroupBox _methodsGroup = new() { Header = "روش‌های پرداخت (قابل ترکیب در یک رسید)", Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
    private readonly List<VoucherMethodLineVm> _lines = new();
    private readonly DataGrid _linesGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32, MinHeight = 125 };
    private readonly TextBox _discountBox = new() { Width = 150, TextAlignment = TextAlignment.Center, Text = "0" };

    // Cash
    private readonly ComboBox _cashBoxPicker = new() { DisplayMemberPath = "Label", MinWidth = 200 };
    private readonly TextBox _cashAmountBox = new() { Width = 150, TextAlignment = TextAlignment.Center };
    // Check (endorse OR new payable)
    private readonly ComboBox _endorseCheckBox = new() { DisplayMemberPath = "Label", MinWidth = 250 };
    private readonly ComboBox _chkBankAccountBox = new() { DisplayMemberPath = "Label", MinWidth = 200 };
    private readonly TextBox _chkNumBox = new() { Width = 135 };
    private readonly TextBox _chkBankBox = new() { Width = 130 };
    private readonly TextBox _chkDueBox = new() { Width = 110, TextAlignment = TextAlignment.Center };
    private readonly TextBox _chkAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };
    // Transfer
    private readonly ComboBox _trfBankBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBox _trfRefBox = new() { Width = 140 };
    private readonly TextBox _trfDateBox = new() { Width = 110, TextAlignment = TextAlignment.Center };
    private readonly TextBox _trfAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };

    // Allocation
    private readonly GroupBox _allocGroup = new() { Header = "تخصیص و تسویه فاکتورها / اسناد برگشتی (اختیاری)", Padding = new Thickness(8) };
    private readonly DataGrid _allocGrid = new() { AutoGenerateColumns = false, RowHeight = 30, MinHeight = 100 };
    private readonly List<AllocationLineVm> _allocVms = new();

    private readonly TextBlock _totalSummary = new() { FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)) };

    private List<PaymentOperationType> _paymentTypes = new();
    private List<TreasuryAccount> _allAccounts = new();
    private List<Party> _parties = new();
    private bool _loading;

    public Payment? SavedPayment { get; private set; }

    public PaymentVoucherDialog(
        string dbPath, int fiscalYearId, string username, Payment? editing = null,
        string? presetOperationCode = null, int? presetPartyId = null,
        IReadOnlyList<(string TargetType, int TargetId, decimal Amount)>? presetAllocations = null)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _editing = editing;
        _presetOpCode = presetOperationCode;
        _voucherService = new PaymentVoucherService(dbPath);

        Title = editing is null ? "ثبت رسید پرداخت / انتقال وجه | NovinBin" : $"ویرایش رسید پرداخت #{editing.PaymentNumber} | NovinBin";
        Width = 1060;
        Height = 770;
        MinWidth = 880;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        LoadLookups();
        BuildUi();
        ApplyOperationMode();
        if (editing is not null)
        {
            PopulateExisting(editing.Id);
        }
        else if (presetPartyId.HasValue)
        {
            foreach (var item in _partyBox.Items)
                if (item is VoucherComboOption<Party?> o && o.Value?.Id == presetPartyId.Value)
                    _partyBox.SelectedItem = item;
            RefreshPartyData();
            if (presetAllocations is { Count: > 0 })
            {
                decimal sum = 0m;
                foreach (var pa in presetAllocations)
                {
                    var match = _allocVms.FirstOrDefault(v => v.Target.TargetType == pa.TargetType && v.Target.TargetId == pa.TargetId);
                    if (match is not null)
                    {
                        match.AllocatedAmount = Math.Min(pa.Amount, match.Target.Remaining);
                        sum += match.AllocatedAmount;
                    }
                }
                _allocGrid.Items.Refresh();
                if (sum > 0m) _cashAmountBox.Text = sum.ToString("0");
            }
        }
        RefreshSummary();
    }

    private void LoadLookups()
    {
        _loading = true;
        _paymentTypes = new PaymentOperationTypeService(_dbPath).GetForPayment(includeTransfers: _editing is null, activeOnly: true);
        _allAccounts = new TreasuryService(_dbPath).GetAccounts().Where(t => t.IsActive).OrderBy(t => t.Type).ThenBy(t => t.Name).ToList();
        _parties = new PartyService(_dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName).ToList();

        _numberBox.Text = (_editing?.PaymentNumber ?? _voucherService.GetNextPaymentNumber()).ToString();
        _dateBox.Text = VoucherLabels.FormatJalali(_editing?.Date ?? DateTime.Today);
        _chkDueBox.Text = VoucherLabels.FormatJalali(DateTime.Today.AddDays(30));
        _trfDateBox.Text = VoucherLabels.FormatJalali(DateTime.Today);

        _opTypeBox.Items.Clear();
        foreach (var t in _paymentTypes)
            _opTypeBox.Items.Add(new VoucherComboOption<PaymentOperationType> { Value = t, Label = t.Title });
        if (!string.IsNullOrWhiteSpace(_presetOpCode))
        {
            foreach (var item in _opTypeBox.Items)
                if (item is VoucherComboOption<PaymentOperationType> o && o.Value.Code == _presetOpCode)
                    _opTypeBox.SelectedItem = item;
        }
        if (_opTypeBox.SelectedIndex < 0 && _opTypeBox.Items.Count > 0) _opTypeBox.SelectedIndex = 0;

        _partyBox.Items.Clear();
        _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— بدون طرف حساب —" });
        foreach (var p in _parties)
            _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _partyBox.SelectedIndex = 0;

        FillAccountCombo(_primaryAccountBox, _allAccounts);
        var defPay = _allAccounts.FirstOrDefault(a => a.IsDefaultPayment) ?? _allAccounts.FirstOrDefault();
        if (defPay is not null) SelectAccount(_primaryAccountBox, defPay.Id);

        FillAccountCombo(_destAccountBox, _allAccounts);
        FillAccountCombo(_cashBoxPicker, _allAccounts.Where(a => a.Type == TreasuryAccountType.Cash));
        FillAccountCombo(_chkBankAccountBox, _allAccounts.Where(a => a.Type == TreasuryAccountType.Bank));
        FillAccountCombo(_trfBankBox, _allAccounts.Where(a => a.Type == TreasuryAccountType.Bank));

        var inHand = _voucherService.GetInHandReceivedChecks(_fiscalYearId);
        _endorseCheckBox.Items.Clear();
        _endorseCheckBox.Items.Add(new VoucherComboOption<Check?> { Value = null, Label = "— صدور چک پرداختنی جدید —" });
        foreach (var c in inHand)
            _endorseCheckBox.Items.Add(new VoucherComboOption<Check?> { Value = c, Label = $"خرج چک {c.CheckNumber} ({PersianNumberHelper.FormatMoney(c.Amount)}) — {c.BankName ?? ""}" });
        _endorseCheckBox.SelectedIndex = 0;
        _loading = false;
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var sc = new StackPanel();

        // Header
        var hBox = new GroupBox { Header = "اطلاعات پایه رسید پرداخت / انتقال", Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8) };
        var hs = new StackPanel();
        var r1 = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
        r1.Children.Add(Lbl("شماره:")); r1.Children.Add(M(_numberBox));
        r1.Children.Add(Lbl("تاریخ (شمسی):")); r1.Children.Add(M(_dateBox));
        r1.Children.Add(Lbl("نوع عملیات:")); r1.Children.Add(M(_opTypeBox));
        r1.Children.Add(Lbl("طرف حساب / صندوقدار:")); r1.Children.Add(M(_partyBox));
        hs.Children.Add(r1);

        var r2 = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
        r2.Children.Add(Lbl("حساب مبدأ:")); r2.Children.Add(M(_primaryAccountBox));
        r2.Children.Add(_liveBalanceText);
        r2.Children.Add(Lbl("شماره مرجع:", 18)); r2.Children.Add(M(_refBox));
        hs.Children.Add(r2);

        var r3 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        var ds = new StackPanel();
        ds.Children.Add(new TextBlock { Text = "شرح:", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        ds.Children.Add(_descBox);
        r3.Children.Add(ds);

        var att = new StackPanel();
        att.Children.Add(new TextBlock { Text = "پیوست فایل / تصویر:", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) });
        var attRow = new DockPanel();
        var btnBrowse = new Button { Content = "انتخاب فایل...", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 3, 10, 3) };
        btnBrowse.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog { Filter = "تمام فایل‌ها|*.*|تصاویر و PDF|*.png;*.jpg;*.jpeg;*.pdf" };
            if (ofd.ShowDialog(this) == true) _attachBox.Text = ofd.FileName;
        };
        DockPanel.SetDock(btnBrowse, Dock.Left);
        attRow.Children.Add(btnBrowse);
        attRow.Children.Add(_attachBox);
        att.Children.Add(attRow);
        Grid.SetColumn(att, 2);
        r3.Children.Add(att);
        hs.Children.Add(r3);
        hBox.Content = hs;
        sc.Children.Add(hBox);

        // Transfer section
        var tw = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        tw.Children.Add(_destLabel); tw.Children.Add(M(_destAccountBox));
        tw.Children.Add(Lbl("مبلغ انتقال (ریال):")); tw.Children.Add(M(_transferAmountBox));
        tw.Children.Add(Lbl("کارمزد بانکی (اختیاری):")); tw.Children.Add(M(_bankFeeBox));
        _transferGroup.Content = tw;
        sc.Children.Add(_transferGroup);

        // Normal payment method tabs
        var mStack = new StackPanel();
        var tabs = new TabControl();

        var cashTab = new WrapPanel { Margin = new Thickness(6) };
        cashTab.Children.Add(Lbl("صندوق مبدأ:")); cashTab.Children.Add(M(_cashBoxPicker));
        cashTab.Children.Add(Lbl("مبلغ (ریال):")); cashTab.Children.Add(M(_cashAmountBox));
        var btnCash = new Button { Content = "+ افزودن نقدی", Padding = new Thickness(12, 3, 12, 3) };
        btnCash.Click += (_, _) =>
        {
            if (_cashBoxPicker.SelectedItem is not VoucherComboOption<TreasuryAccount> box) return;
            if (!TryParseMoney(_cashAmountBox.Text, out var amt)) { ShowWarn("مبلغ نقدی معتبر وارد کنید."); return; }
            _lines.Add(new VoucherMethodLineVm { Method = VoucherMethodKind.Cash, Amount = amt, TreasuryAccountId = box.Value.Id, AccountName = box.Value.Name });
            _cashAmountBox.Clear();
            RefreshLinesGrid();
        };
        cashTab.Children.Add(btnCash);
        tabs.Items.Add(new TabItem { Header = "نقد", Content = cashTab });

        var chkStack = new StackPanel { Margin = new Thickness(6) };
        var cr1 = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        cr1.Children.Add(Lbl("خرج چک دریافتی موجود:")); cr1.Children.Add(M(_endorseCheckBox));
        chkStack.Children.Add(cr1);
        var cr2 = new WrapPanel();
        cr2.Children.Add(Lbl("بانک چک پرداختنی:")); cr2.Children.Add(M(_chkBankAccountBox));
        cr2.Children.Add(Lbl("شماره چک:")); cr2.Children.Add(M(_chkNumBox));
        cr2.Children.Add(Lbl("نام بانک:")); cr2.Children.Add(M(_chkBankBox));
        cr2.Children.Add(Lbl("سررسید:")); cr2.Children.Add(M(_chkDueBox));
        cr2.Children.Add(Lbl("مبلغ:")); cr2.Children.Add(M(_chkAmtBox));
        var btnChk = new Button { Content = "+ افزودن چک", Padding = new Thickness(12, 3, 12, 3) };
        btnChk.Click += (_, _) =>
        {
            if (_endorseCheckBox.SelectedItem is VoucherComboOption<Check?> { Value: { } ex })
            {
                if (_lines.Any(l => l.ExistingCheckId == ex.Id)) { ShowWarn("این چک قبلاً اضافه شده است."); return; }
                _lines.Add(new VoucherMethodLineVm
                {
                    Method = VoucherMethodKind.Check, Amount = ex.Amount, ExistingCheckId = ex.Id,
                    IsEndorsedCheck = true, CheckNumber = ex.CheckNumber, BankName = ex.BankName, DueDate = ex.DueDate,
                });
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_chkNumBox.Text)) { ShowWarn("شماره چک الزامی است."); return; }
                if (!TryParseMoney(_chkAmtBox.Text, out var amt)) { ShowWarn("مبلغ چک معتبر وارد کنید."); return; }
                if (!TryParseJalali(_chkDueBox.Text, out var due)) { ShowWarn("تاریخ سررسید معتبر وارد کنید."); return; }
                var bankAcc = (_chkBankAccountBox.SelectedItem as VoucherComboOption<TreasuryAccount>)?.Value;
                _lines.Add(new VoucherMethodLineVm
                {
                    Method = VoucherMethodKind.Check, Amount = amt, IsEndorsedCheck = false,
                    TreasuryAccountId = bankAcc?.Id, AccountName = bankAcc?.Name ?? "—",
                    CheckNumber = _chkNumBox.Text.Trim(), BankName = string.IsNullOrWhiteSpace(_chkBankBox.Text) ? bankAcc?.BankName : _chkBankBox.Text.Trim(), DueDate = due,
                });
                _chkNumBox.Clear(); _chkAmtBox.Clear();
            }
            RefreshLinesGrid();
        };
        cr2.Children.Add(btnChk);
        chkStack.Children.Add(cr2);
        tabs.Items.Add(new TabItem { Header = "چک (خرج / صدور جدید)", Content = chkStack });

        var trfTab = new WrapPanel { Margin = new Thickness(6) };
        trfTab.Children.Add(Lbl("حساب بانکی مبدأ:")); trfTab.Children.Add(M(_trfBankBox));
        trfTab.Children.Add(Lbl("کد پیگیری/مرجع:")); trfTab.Children.Add(M(_trfRefBox));
        trfTab.Children.Add(Lbl("تاریخ حواله:")); trfTab.Children.Add(M(_trfDateBox));
        trfTab.Children.Add(Lbl("مبلغ:")); trfTab.Children.Add(M(_trfAmtBox));
        var btnTrf = new Button { Content = "+ افزودن حواله", Padding = new Thickness(12, 3, 12, 3) };
        btnTrf.Click += (_, _) =>
        {
            if (_trfBankBox.SelectedItem is not VoucherComboOption<TreasuryAccount> bank) { ShowWarn("حساب بانکی انتخاب کنید."); return; }
            if (!TryParseMoney(_trfAmtBox.Text, out var amt)) { ShowWarn("مبلغ حواله معتبر وارد کنید."); return; }
            if (!TryParseJalali(_trfDateBox.Text, out var td)) { ShowWarn("تاریخ حواله معتبر وارد کنید."); return; }
            _lines.Add(new VoucherMethodLineVm
            {
                Method = VoucherMethodKind.BankTransfer, Amount = amt,
                TreasuryAccountId = bank.Value.Id, AccountName = bank.Value.Name,
                ReferenceNumber = string.IsNullOrWhiteSpace(_trfRefBox.Text) ? null : _trfRefBox.Text.Trim(),
                TransferDate = td,
            });
            _trfRefBox.Clear(); _trfAmtBox.Clear();
            RefreshLinesGrid();
        };
        trfTab.Children.Add(btnTrf);
        tabs.Items.Add(new TabItem { Header = "حواله بانکی", Content = trfTab });
        mStack.Children.Add(tabs);

        _linesGrid.Columns.Add(BankUiUtil.Col("روش پرداخت", "MethodLabel", 130));
        _linesGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 130));
        _linesGrid.Columns.Add(BankUiUtil.Col("جزئیات", "DetailsText", 260, isStar: true));
        var delCol = new DataGridTemplateColumn { Header = "حذف", Width = 68 };
        var bf = new FrameworkElementFactory(typeof(Button));
        bf.SetValue(Button.ContentProperty, "حذف");
        bf.SetValue(Button.PaddingProperty, new Thickness(6, 1, 6, 1));
        bf.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is Button { DataContext: VoucherMethodLineVm vm }) { _lines.Remove(vm); RefreshLinesGrid(); }
        }));
        delCol.CellTemplate = new DataTemplate { VisualTree = bf };
        _linesGrid.Columns.Add(delCol);
        mStack.Children.Add(new Border { Child = _linesGrid, Margin = new Thickness(0, 8, 0, 6) });

        var discRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        discRow.Children.Add(Lbl("تخفیف دریافتی (ریال):"));
        discRow.Children.Add(M(_discountBox));
        _discountBox.TextChanged += (_, _) => RefreshSummary();
        mStack.Children.Add(discRow);
        _methodsGroup.Content = mStack;
        sc.Children.Add(_methodsGroup);

        // Allocations
        _allocGrid.Columns.Add(BankUiUtil.Col("سند / فاکتور", "TargetLabel", 150, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 95, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("مبلغ کل", "TotalText", 120, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("تسویه‌شده", "SettledText", 120, readOnly: true));
        _allocGrid.Columns.Add(BankUiUtil.Col("مانده", "RemainingText", 120, readOnly: true));
        _allocGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "مبلغ تخصیص این رسید",
            Binding = new Binding("AllocatedText") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus },
            Width = 155,
            IsReadOnly = false,
        });
        var aStack = new StackPanel();
        var btnAutoAlloc = new Button { Content = "تخصیص خودکار از قدیمی‌ترین فاکتور", Style = BankUiUtil.TryStyle("SecondaryButton"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(10, 3, 10, 3) };
        btnAutoAlloc.Click += (_, _) =>
        {
            var disc = ParseNonNeg(_discountBox.Text);
            var rem = _lines.Sum(l => l.Amount) + disc;
            foreach (var vm in _allocVms)
            {
                var al = Math.Min(rem, vm.Target.Remaining);
                vm.AllocatedAmount = al;
                rem -= al;
            }
            _allocGrid.Items.Refresh();
        };
        aStack.Children.Add(btnAutoAlloc);
        aStack.Children.Add(_allocGrid);
        _allocGroup.Content = aStack;
        sc.Children.Add(_allocGroup);

        root.Children.Add(new ScrollViewer { Content = sc, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        // Footer
        var footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _totalSummary.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_totalSummary);
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        var saveBtn = new Button { Content = "ثبت رسید پرداخت / انتقال", IsDefault = true, MinWidth = 160, Margin = new Thickness(0, 0, 8, 0) };
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        saveBtn.Click += OnSave;
        btns.Children.Add(saveBtn); btns.Children.Add(cancelBtn);
        Grid.SetColumn(btns, 1);
        footer.Children.Add(btns);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);
        Content = root;

        _opTypeBox.SelectionChanged += (_, _) => { if (!_loading) ApplyOperationMode(); };
        _partyBox.SelectionChanged += (_, _) => { if (!_loading) RefreshPartyData(); };
        _primaryAccountBox.SelectionChanged += (_, _) => UpdateLiveBalance();
        _transferAmountBox.TextChanged += (_, _) => RefreshSummary();
        _bankFeeBox.TextChanged += (_, _) => RefreshSummary();
    }

    private void ApplyOperationMode()
    {
        var op = (_opTypeBox.SelectedItem as VoucherComboOption<PaymentOperationType>)?.Value;
        var isTransfer = op is not null && PaymentOperationCodes.IsTransferCode(op.Code);

        _transferGroup.Visibility = isTransfer ? Visibility.Visible : Visibility.Collapsed;
        _methodsGroup.Visibility = isTransfer ? Visibility.Collapsed : Visibility.Visible;
        _allocGroup.Visibility = isTransfer ? Visibility.Collapsed : Visibility.Visible;

        if (isTransfer && op is not null)
        {
            _bankFeeBox.IsEnabled = op.Code == PaymentOperationCodes.TransferBankToBank;
            if (!_bankFeeBox.IsEnabled) _bankFeeBox.Text = "0";
            _destLabel.Content = op.Code == PaymentOperationCodes.TransferCashierCharge ? "صندوق صندوقدار:" : "حساب مقصد:";

            var srcFilter = op.Code switch
            {
                PaymentOperationCodes.TransferCashToBank or PaymentOperationCodes.TransferCashierCharge => _allAccounts.Where(a => a.Type == TreasuryAccountType.Cash),
                _ => _allAccounts.Where(a => a.Type == TreasuryAccountType.Bank),
            };
            var dstFilter = op.Code switch
            {
                PaymentOperationCodes.TransferBankToCash or PaymentOperationCodes.TransferCashierCharge => _allAccounts.Where(a => a.Type == TreasuryAccountType.Cash),
                _ => _allAccounts.Where(a => a.Type == TreasuryAccountType.Bank),
            };
            FillAccountCombo(_primaryAccountBox, srcFilter);
            FillAccountCombo(_destAccountBox, dstFilter);
            if (_destAccountBox.Items.Count > 1 && op.Code is PaymentOperationCodes.TransferBankToBank or PaymentOperationCodes.TransferCashierCharge)
                _destAccountBox.SelectedIndex = 1;
        }
        else
        {
            FillAccountCombo(_primaryAccountBox, _allAccounts);
            RefreshPartyData();
        }
        UpdateLiveBalance();
        RefreshSummary();
    }

    private void RefreshPartyData()
    {
        var op = (_opTypeBox.SelectedItem as VoucherComboOption<PaymentOperationType>)?.Value;
        var party = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value;
        if (op is null || party is null || PaymentOperationCodes.IsTransferCode(op.Code))
        {
            _allocVms.Clear(); _allocGrid.ItemsSource = null; return;
        }
        int? custId, supId;
        using (var db = new NovinAccounting.Infrastructure.NovinDbContext(_dbPath))
        {
            custId = db.Customers.Where(c => c.PartyId == party.Id).Select(c => (int?)c.Id).FirstOrDefault();
            supId = db.Suppliers.Where(s => s.PartyId == party.Id).Select(s => (int?)s.Id).FirstOrDefault();
        }
        var targets = _voucherService.GetAllocatableTargets(_fiscalYearId, op.Code, party.Id, custId, supId);
        _allocVms.Clear();
        foreach (var t in targets) _allocVms.Add(new AllocationLineVm { Target = t });
        _allocGrid.ItemsSource = null;
        _allocGrid.ItemsSource = _allocVms;
    }

    private void UpdateLiveBalance()
    {
        if (_primaryAccountBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc) { _liveBalanceText.Text = ""; return; }
        var bal = _voucherService.GetTreasuryBalance(_fiscalYearId, acc.Value.Id);
        _liveBalanceText.Text = $"موجودی قابل پرداخت: {PersianNumberHelper.FormatMoneyRial(bal)}";
        _liveBalanceText.Foreground = bal >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
    }

    private void PopulateExisting(int paymentId)
    {
        var d = _voucherService.GetDetails(paymentId);
        _loading = true;
        _descBox.Text = d.Payment.Description;
        _refBox.Text = d.Payment.ReferenceNumber ?? "";
        _attachBox.Text = d.Payment.AttachmentPath ?? "";
        _discountBox.Text = d.Payment.DiscountAmount.ToString("0");
        if (d.Payment.OperationTypeId.HasValue)
        {
            foreach (var item in _opTypeBox.Items)
                if (item is VoucherComboOption<PaymentOperationType> o && o.Value.Id == d.Payment.OperationTypeId.Value)
                    _opTypeBox.SelectedItem = item;
        }
        if (d.Payment.PartyId.HasValue)
        {
            foreach (var item in _partyBox.Items)
                if (item is VoucherComboOption<Party?> o && o.Value?.Id == d.Payment.PartyId.Value)
                    _partyBox.SelectedItem = item;
        }
        SelectAccount(_primaryAccountBox, d.Payment.TreasuryAccountId);
        _lines.Clear();
        foreach (var l in d.Lines.Where(x => x.Method != VoucherMethodKind.Discount))
        {
            _lines.Add(new VoucherMethodLineVm
            {
                Method = l.Method, Amount = l.Amount, TreasuryAccountId = l.TreasuryAccountId,
                AccountName = l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "—") : "—",
                ExistingCheckId = l.CheckId, IsEndorsedCheck = l.IsEndorsedCheck,
                CheckNumber = l.ReferenceNumber, BankName = l.BankName, DueDate = l.DueDate,
                ReferenceNumber = l.ReferenceNumber, TransferDate = l.TransferDate, Description = l.Description,
            });
        }
        _loading = false;
        RefreshLinesGrid();
        ApplyOperationMode();
    }

    private void RefreshLinesGrid()
    {
        _linesGrid.ItemsSource = null;
        _linesGrid.ItemsSource = _lines;
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        var op = (_opTypeBox.SelectedItem as VoucherComboOption<PaymentOperationType>)?.Value;
        if (op is not null && PaymentOperationCodes.IsTransferCode(op.Code))
        {
            var amt = ParseNonNeg(_transferAmountBox.Text);
            var fee = ParseNonNeg(_bankFeeBox.Text);
            _totalSummary.Text = $"مبلغ انتقال: {PersianNumberHelper.FormatMoneyRial(amt)}{(fee > 0m ? $" | کارمزد: {PersianNumberHelper.FormatMoneyRial(fee)}" : "")}";
        }
        else
        {
            var net = _lines.Sum(l => l.Amount);
            var disc = ParseNonNeg(_discountBox.Text);
            _totalSummary.Text = $"خالص پرداخت: {PersianNumberHelper.FormatMoneyRial(net)} | تخفیف دریافتی: {PersianNumberHelper.FormatMoneyRial(disc)} | جمع تسویه: {PersianNumberHelper.FormatMoneyRial(net + disc)}";
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            _allocGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            _allocGrid.CommitEdit(DataGridEditingUnit.Row, true);
            if (!TryParseJalali(_dateBox.Text, out var date)) { ShowWarn("تاریخ نامعتبر است."); return; }
            if (_opTypeBox.SelectedItem is not VoucherComboOption<PaymentOperationType> op) { ShowWarn("نوع عملیات را انتخاب کنید."); return; }
            if (_primaryAccountBox.SelectedItem is not VoucherComboOption<TreasuryAccount> src) { ShowWarn("حساب مبدأ را انتخاب کنید."); return; }
            var party = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value;

            if (PaymentOperationCodes.IsTransferCode(op.Value.Code))
            {
                if (_destAccountBox.SelectedItem is not VoucherComboOption<TreasuryAccount> dst) { ShowWarn("حساب مقصد را انتخاب کنید."); return; }
                if (!TryParseMoney(_transferAmountBox.Text, out var tAmt)) { ShowWarn("مبلغ انتقال معتبر وارد کنید."); return; }
                var fee = ParseNonNeg(_bankFeeBox.Text);
                var trfRes = _voucherService.ExecuteTransfer(new TransferOperationRequest(
                    _fiscalYearId, date, op.Value.Code, src.Value.Id, dst.Value.Id,
                    tAmt, fee, party?.Id, _refBox.Text, _descBox.Text, _attachBox.Text,
                    _username, Guid.NewGuid().ToString("N")));
                SavedPayment = trfRes.OutgoingPayment;
                DialogResult = true;
                return;
            }

            var disc = ParseNonNeg(_discountBox.Text);
            var lineInputs = _lines.Select(l => new VoucherMethodLineInput(
                l.Method, l.Amount, l.TreasuryAccountId, l.ExistingCheckId, l.IsEndorsedCheck,
                l.CheckNumber, l.BankName, l.BranchName, l.AccountHolderName, l.DueDate,
                null, null, null, null, l.ReferenceNumber, l.TransferDate, l.Description)).ToList();
            var allocInputs = _allocVms.Where(a => a.AllocatedAmount > 0m)
                .Select(a => new VoucherAllocationInput(a.Target.TargetType, a.Target.TargetId, a.AllocatedAmount)).ToList();

            var req = new PaymentVoucherRequest(
                _fiscalYearId, date, op.Value.Id, src.Value.Id, null,
                party?.Id, null, null, disc, 0m, _descBox.Text, _refBox.Text, _attachBox.Text,
                _username, _editing is null ? Guid.NewGuid().ToString("N") : null, lineInputs, allocInputs);

            SavedPayment = _editing is null
                ? _voucherService.Create(req)
                : _voucherService.Update(_editing.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ثبت رسید پرداخت", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ShowWarn(string msg) => MessageBox.Show(this, msg, "توجه", MessageBoxButton.OK, MessageBoxImage.Warning);

    private static void FillAccountCombo(ComboBox box, IEnumerable<TreasuryAccount> accounts)
    {
        box.Items.Clear();
        foreach (var a in accounts)
            box.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")}: {a.Name}" });
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private static void SelectAccount(ComboBox box, int id)
    {
        foreach (var item in box.Items)
            if (item is VoucherComboOption<TreasuryAccount> opt && opt.Value.Id == id)
            { box.SelectedItem = item; return; }
    }

    private static decimal ParseNonNeg(string? s)
    {
        var clean = BankHelper.NormalizeDigits(s ?? "").Replace(",", "").Trim();
        return decimal.TryParse(clean, out var v) && v >= 0m ? v : 0m;
    }

    private static bool TryParseMoney(string? s, out decimal val)
    {
        val = 0m;
        var clean = BankHelper.NormalizeDigits(s ?? "").Replace(",", "").Replace("ریال", "").Trim();
        return decimal.TryParse(clean, out val) && val > 0m;
    }

    private static bool TryParseJalali(string? s, out DateTime date)
    {
        date = DateTime.Today;
        var parts = BankHelper.NormalizeDigits(s ?? "").Trim().Split('/');
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out var y) || !int.TryParse(parts[1], out var m) || !int.TryParse(parts[2], out var d)) return false;
        try { date = PersianCalendarHelper.ToGregorian(y, m, d); return true; }
        catch { return false; }
    }

    private static TextBlock Lbl(string text, double leftMargin = 0) => new()
    {
        Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(leftMargin, 0, 5, 4),
    };

    private static FrameworkElement M(FrameworkElement el) { el.Margin = new Thickness(0, 0, 10, 4); return el; }
}

/// <summary>
/// Displays full details of a Receipt or Payment voucher with print preview and attachment open.
/// </summary>
public sealed class VoucherDetailsDialog : Window
{
    public VoucherDetailsDialog(Window owner, Company company, ReceiptVoucherDetails? receiptDetails = null, PaymentVoucherDetails? paymentDetails = null)
    {
        Owner = owner;
        var isRec = receiptDetails is not null;
        Title = isRec
            ? $"جزئیات رسید دریافت #{receiptDetails!.Receipt.ReceiptNumber} | NovinBin"
            : $"جزئیات رسید پرداخت #{paymentDetails!.Payment.PaymentNumber} | NovinBin";
        Width = 820;
        Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = Brushes.White;

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var sp = new StackPanel();
        var cancelled = isRec ? receiptDetails!.Receipt.IsCancelled : paymentDetails!.Payment.IsCancelled;
        if (cancelled)
        {
            sp.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock
                {
                    Text = $"این رسید ابطال شده است. علت: {(isRec ? receiptDetails!.Receipt.CancelReason : paymentDetails!.Payment.CancelReason) ?? "—"}",
                    Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontWeight = FontWeights.Bold,
                }
            });
        }

        string? attachment = isRec ? receiptDetails!.Receipt.AttachmentPath : paymentDetails!.Payment.AttachmentPath;
        sp.Children.Add(new TextBlock
        {
            Text = isRec ? $"رسید دریافت شماره {receiptDetails!.Receipt.ReceiptNumber} — {receiptDetails.OperationTypeTitle}"
                         : $"رسید پرداخت شماره {paymentDetails!.Payment.PaymentNumber} — {paymentDetails.OperationTypeTitle}",
            FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            Margin = new Thickness(0, 0, 0, 8),
        });

        var meta = isRec
            ? $"تاریخ: {VoucherLabels.FormatJalali(receiptDetails!.Receipt.Date)}  |  طرف حساب: {receiptDetails.PartyName}  |  حساب: {receiptDetails.AccountName}  |  سند: {(receiptDetails.DocumentNumber?.ToString() ?? "—")}  |  جمع کل: {PersianNumberHelper.FormatMoneyRial(receiptDetails.Receipt.Amount)}"
            : $"تاریخ: {VoucherLabels.FormatJalali(paymentDetails!.Payment.Date)}  |  طرف حساب: {paymentDetails.PartyName}  |  حساب مبدأ: {paymentDetails.AccountName}  |  سند: {(paymentDetails.DocumentNumber?.ToString() ?? "—")}  |  خالص: {PersianNumberHelper.FormatMoneyRial(paymentDetails.Payment.Amount)}  |  تخفیف: {PersianNumberHelper.FormatMoneyRial(paymentDetails.Payment.DiscountAmount)}";
        sp.Children.Add(new TextBlock { Text = meta, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), FontSize = 12 });

        var desc = isRec ? receiptDetails!.Receipt.Description : paymentDetails!.Payment.Description;
        sp.Children.Add(new TextBlock { Text = $"شرح: {desc}", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12), Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)) });

        sp.Children.Add(new TextBlock { Text = "روش‌های ثبت‌شده:", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 4) });
        var mGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 30, MaxHeight = 190 };
        mGrid.Columns.Add(BankUiUtil.Col("روش", "MethodLabel", 140));
        mGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 130));
        mGrid.Columns.Add(BankUiUtil.Col("جزئیات", "Details", 260, isStar: true));
        if (isRec)
        {
            mGrid.ItemsSource = receiptDetails!.Lines.Select(l => new
            {
                MethodLabel = VoucherLabels.Method(l.Method),
                AmountText = PersianNumberHelper.FormatMoney(l.Amount),
                Details = $"{(l.PosTerminalId.HasValue ? $"POS: {receiptDetails.TerminalNames.GetValueOrDefault(l.PosTerminalId.Value, "—")} | " : "")}{l.ReferenceNumber ?? l.SlipNumber ?? l.Description ?? "—"}",
            }).ToList();
        }
        else
        {
            mGrid.ItemsSource = paymentDetails!.Lines.Select(l => new
            {
                MethodLabel = VoucherLabels.Method(l.Method),
                AmountText = PersianNumberHelper.FormatMoney(l.Amount),
                Details = $"{(l.IsEndorsedCheck ? "خرج چک | " : "")}{l.ReferenceNumber ?? l.Description ?? "—"}",
            }).ToList();
        }
        sp.Children.Add(mGrid);

        var allocs = isRec ? receiptDetails!.Allocations : paymentDetails!.Allocations;
        if (allocs.Count > 0)
        {
            sp.Children.Add(new TextBlock { Text = "فاکتورها / اسناد تسویه‌شده:", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 4) });
            var aGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 30, MaxHeight = 160 };
            aGrid.Columns.Add(BankUiUtil.Col("سند / فاکتور", "TargetLabel", 160));
            aGrid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 100));
            aGrid.Columns.Add(BankUiUtil.Col("مبلغ تخصیص (ریال)", "AmountText", 150));
            aGrid.ItemsSource = allocs.Select(a => new
            {
                a.TargetLabel,
                DateText = VoucherLabels.FormatJalali(a.DocumentDate),
                AmountText = PersianNumberHelper.FormatMoney(a.AllocatedAmount),
            }).ToList();
            sp.Children.Add(aGrid);
        }

        root.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        if (!string.IsNullOrWhiteSpace(attachment) && File.Exists(attachment))
        {
            var openAtt = new Button { Content = "باز کردن پیوست", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
            openAtt.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(attachment) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message); } };
            footer.Children.Add(openAtt);
        }
        var printBtn = new Button { Content = "پیش‌نمایش و چاپ", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) =>
        {
            if (isRec) VoucherPrintHelper.ShowReceiptPreview(this, company, receiptDetails!);
            else VoucherPrintHelper.ShowPaymentPreview(this, company, paymentDetails!);
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 88, Style = BankUiUtil.TryStyle("SecondaryButton") };
        footer.Children.Add(printBtn);
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);
        Content = root;
    }
}

/// <summary>
/// Unified dialog exposing all 11 Dasht receipt/payment reports with Excel XML, CSV, and Persian Print Preview.
/// </summary>
public sealed class TreasuryReportsDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly TreasuryVoucherReportService _reportService;
    private readonly Company _company;

    private readonly ComboBox _reportBox = new() { MinWidth = 240, DisplayMemberPath = "Label" };
    private readonly ComboBox _accountBox = new() { MinWidth = 180, DisplayMemberPath = "Label" };
    private readonly TextBox _fromBox = new() { Width = 100, TextAlignment = TextAlignment.Center, ToolTip = "1405/01/01" };
    private readonly TextBox _toBox = new() { Width = 100, TextAlignment = TextAlignment.Center, ToolTip = "1405/12/29" };
    private readonly TextBox _searchBox = new() { Width = 150, ToolTip = "نام طرف حساب" };
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
    private readonly TextBlock _summaryText = new() { FontWeight = FontWeights.SemiBold, Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)) };

    private TreasuryVoucherReportService.GenericReportResult? _current;

    public TreasuryReportsDialog(string dbPath, int fiscalYearId, int initialReportIndex = 0)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _reportService = new TreasuryVoucherReportService(dbPath);
        _company = new CompanyService(dbPath).GetCompany();

        Title = "گزارش‌های دریافت، پرداخت، صندوق و بانک (۱۱ گزارش) | NovinBin";
        Width = 1140;
        Height = 700;
        MinWidth = 900;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var reports = new (int Id, string Title)[]
        {
            (1, "۱. گزارش دریافت روزانه"),
            (2, "۲. گزارش پرداخت روزانه"),
            (3, "۳. گزارش گردش صندوق"),
            (4, "۴. گزارش گردش بانک"),
            (5, "۵. گزارش دریافت از مشتریان"),
            (6, "۶. گزارش پرداخت به تأمین‌کنندگان"),
            (7, "۷. گزارش دریافت و پرداخت سایر"),
            (8, "۸. گزارش انتقال‌های بین حساب‌ها"),
            (9, "۹. گزارش عملکرد صندوقداران"),
            (10, "۱۰. گزارش رسیدهای ابطال‌شده"),
            (11, "۱۱. گزارش رسیدهای مرتبط با فاکتورها"),
        };
        foreach (var r in reports) _reportBox.Items.Add(new VoucherComboOption<int> { Value = r.Id, Label = r.Title });
        _reportBox.SelectedIndex = Math.Clamp(initialReportIndex, 0, reports.Length - 1);

        _accountBox.Items.Add(new VoucherComboOption<int?> { Value = null, Label = "همه حساب‌ها" });
        foreach (var a in new TreasuryService(dbPath).GetAccounts().OrderBy(x => x.Type).ThenBy(x => x.Name))
            _accountBox.Items.Add(new VoucherComboOption<int?> { Value = a.Id, Label = $"{(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")}: {a.Name}" });
        _accountBox.SelectedIndex = 0;

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var bar = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 10) };
        var wp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        wp.Children.Add(Lbl("گزارش:")); wp.Children.Add(M(_reportBox));
        wp.Children.Add(Lbl("از تاریخ:")); wp.Children.Add(M(_fromBox));
        wp.Children.Add(Lbl("تا تاریخ:")); wp.Children.Add(M(_toBox));
        wp.Children.Add(Lbl("حساب:")); wp.Children.Add(M(_accountBox));
        wp.Children.Add(Lbl("طرف حساب:")); wp.Children.Add(M(_searchBox));
        var btnRun = new Button { Content = "نمایش گزارش", Padding = new Thickness(14, 3, 14, 3) };
        btnRun.Click += (_, _) => RunReport();
        wp.Children.Add(btnRun);
        bar.Child = wp;
        root.Children.Add(bar);

        Grid.SetRow(_grid, 1);
        root.Children.Add(_grid);

        var footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _summaryText.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_summaryText);

        var acts = new StackPanel { Orientation = Orientation.Horizontal };
        var btnPrint = new Button { Content = "چاپ گزارش", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnExcel = new Button { Content = "خروجی Excel", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnCsv = new Button { Content = "خروجی CSV", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnClose = new Button { Content = "بستن", IsCancel = true, Style = BankUiUtil.TryStyle("SecondaryButton"), MinWidth = 86 };
        btnPrint.Click += OnPrint;
        btnExcel.Click += (_, _) => Export(isExcel: true);
        btnCsv.Click += (_, _) => Export(isExcel: false);
        acts.Children.Add(btnPrint); acts.Children.Add(btnExcel); acts.Children.Add(btnCsv); acts.Children.Add(btnClose);
        Grid.SetColumn(acts, 1);
        footer.Children.Add(acts);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        _reportBox.SelectionChanged += (_, _) => RunReport();
        RunReport();
    }

    private void RunReport()
    {
        if (_reportBox.SelectedItem is not VoucherComboOption<int> sel) return;
        DateTime? from = ParseJalaliOpt(_fromBox.Text);
        DateTime? to = ParseJalaliOpt(_toBox.Text);
        int? accId = (_accountBox.SelectedItem as VoucherComboOption<int?>)?.Value;
        var search = _searchBox.Text?.Trim();

        _current = sel.Value switch
        {
            1 => _reportService.GetDailyReceipts(_fiscalYearId, from, to),
            2 => _reportService.GetDailyPayments(_fiscalYearId, from, to),
            3 => _reportService.GetCashBoxTurnover(_fiscalYearId, accId, from, to),
            4 => _reportService.GetBankTurnover(_fiscalYearId, accId, from, to),
            5 => _reportService.GetCustomerReceipts(_fiscalYearId, from, to, search),
            6 => _reportService.GetSupplierPayments(_fiscalYearId, from, to, search),
            7 => _reportService.GetOtherReceiptsAndPayments(_fiscalYearId, from, to),
            8 => _reportService.GetAccountTransfers(_fiscalYearId, from, to),
            9 => _reportService.GetCashierPerformance(_fiscalYearId, from, to),
            10 => _reportService.GetCancelledVouchers(_fiscalYearId, from, to),
            11 => _reportService.GetInvoiceLinkedVouchers(_fiscalYearId, from, to),
            _ => _reportService.GetDailyReceipts(_fiscalYearId, from, to),
        };

        _grid.Columns.Clear();
        for (int i = 0; i < _current.Headers.Count; i++)
        {
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = _current.Headers[i],
                Binding = new Binding($"[{i}]"),
                Width = i == _current.Headers.Count - 1 ? new DataGridLength(1, DataGridLengthUnitType.Star) : DataGridLength.Auto,
            });
        }

        _grid.ItemsSource = _current.Rows.Select(r => r.Select(v =>
            v is decimal dec ? PersianNumberHelper.FormatMoney(dec) : (v?.ToString() ?? "")).ToArray()).ToList();
        _summaryText.Text = $"{_current.Title} — {_current.SummaryText}";
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        if (_current is null) return;
        var strRows = _current.Rows.Select(r => (IReadOnlyList<string>)r.Select(v =>
            v is decimal dec ? PersianNumberHelper.FormatMoney(dec) : (v?.ToString() ?? "")).ToList()).ToList();
        BankPrintHelper.ShowTableReportPreview(this, _company, _current.Title, "گزارش خزانه‌داری و دریافت و پرداخت", _current.Headers, strRows, _current.SummaryText);
    }

    private void Export(bool isExcel)
    {
        if (_current is null) return;
        var sfd = new SaveFileDialog
        {
            Filter = isExcel ? "Excel XML (*.xls)|*.xls" : "CSV UTF-8 (*.csv)|*.csv",
            FileName = $"{_current.Title.Replace(" ", "_")}_{(isExcel ? ".xls" : ".csv")}",
        };
        if (sfd.ShowDialog(this) != true) return;
        if (isExcel)
            BankExcelExporter.ExportToExcelXml(sfd.FileName, _current.Title, _current.Headers, _current.Rows);
        else
            BankExcelExporter.ExportToCsv(sfd.FileName, _current.Headers, _current.Rows);
        MessageBox.Show(this, "فایل گزارش با موفقیت ذخیره شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static DateTime? ParseJalaliOpt(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var parts = BankHelper.NormalizeDigits(s).Trim().Split('/');
        if (parts.Length != 3) return null;
        if (!int.TryParse(parts[0], out var y) || !int.TryParse(parts[1], out var m) || !int.TryParse(parts[2], out var d)) return null;
        try { return PersianCalendarHelper.ToGregorian(y, m, d); } catch { return null; }
    }

    private static TextBlock Lbl(string text) => new() { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 4) };
    private static FrameworkElement M(FrameworkElement el) { el.Margin = new Thickness(0, 0, 10, 4); return el; }
}
