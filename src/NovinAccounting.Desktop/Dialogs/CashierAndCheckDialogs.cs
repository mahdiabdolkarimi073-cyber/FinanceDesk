using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class CashierProfileDialog : Window
{
    private readonly CashierService _svc;
    private readonly string _username;
    private readonly CashierProfile? _editing;

    private readonly TextBox _codeBox = new() { Width = 110 };
    private readonly TextBox _nameBox = new() { MinWidth = 200 };
    private readonly ComboBox _cashBoxCombo = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBox _userBox = new() { Width = 150 };
    private readonly CheckBox _activeBox = new() { Content = "فعال", IsChecked = true };
    private readonly TextBox _notesBox = new() { MinHeight = 40, TextWrapping = TextWrapping.Wrap };

    public CashierProfile? SavedProfile { get; private set; }

    public CashierProfileDialog(string dbPath, string username, CashierProfile? editing = null)
    {
        _svc = new CashierService(dbPath);
        _username = username;
        _editing = editing;

        Title = editing is null ? "تعریف صندوق‌دار جدید | NovinBin" : $"ویرایش صندوق‌دار «{editing.DisplayName}» | NovinBin";
        Width = 520;
        Height = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        foreach (var a in new TreasuryService(dbPath).GetAccounts().Where(t => t.Type == TreasuryAccountType.Cash).OrderBy(t => t.Name))
            _cashBoxCombo.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{a.Name}{(a.IsCentralCashBox ? " (مرکزی)" : "")}" });
        if (_cashBoxCombo.Items.Count > 0) _cashBoxCombo.SelectedIndex = 0;

        _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— اختیاری —" });
        foreach (var p in new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName))
            _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _partyBox.SelectedIndex = 0;

        if (editing is not null)
        {
            _codeBox.Text = editing.Code;
            _nameBox.Text = editing.DisplayName;
            _userBox.Text = editing.Username ?? "";
            _activeBox.IsChecked = editing.IsActive;
            _notesBox.Text = editing.Notes ?? "";
            foreach (var it in _cashBoxCombo.Items)
                if (it is VoucherComboOption<TreasuryAccount> o && o.Value.Id == editing.TreasuryAccountId) _cashBoxCombo.SelectedItem = it;
            foreach (var it in _partyBox.Items)
                if (it is VoucherComboOption<Party?> o && o.Value?.Id == editing.PartyId) _partyBox.SelectedItem = it;
        }

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(Field("کد صندوق‌دار (خالی = خودکار):", _codeBox));
        sp.Children.Add(Field("نام و نام خانوادگی صندوق‌دار:", _nameBox));
        sp.Children.Add(Field("صندوق اختصاصی متصل:", _cashBoxCombo));
        sp.Children.Add(Field("طرف حساب مرتبط (اختیاری):", _partyBox));
        sp.Children.Add(Field("نام کاربری ورود (برای محدودیت دسترسی خود صندوق‌دار):", _userBox));
        sp.Children.Add(Field("یادداشت:", _notesBox));
        _activeBox.Margin = new Thickness(0, 6, 0, 12);
        sp.Children.Add(_activeBox);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var saveBtn = new Button { Content = "ذخیره صندوق‌دار", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = sp;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_cashBoxCombo.SelectedItem is not VoucherComboOption<TreasuryAccount> box)
                throw new InvalidOperationException("ابتدا یک صندوق انتخاب کنید.");
            var partyId = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value?.Id;
            SavedProfile = _svc.UpsertCashier(new CashierProfileUpsertRequest(
                _editing?.Id, _codeBox.Text, _nameBox.Text, partyId, _userBox.Text, box.Value.Id,
                _activeBox.IsChecked == true, _notesBox.Text), _username);
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}

public sealed class CashierTransferDialog : Window
{
    private readonly CashierService _svc;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly TextBox _dateBox = new() { Width = 120, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _srcBox = new() { DisplayMemberPath = "Label", MinWidth = 230 };
    private readonly ComboBox _dstBox = new() { DisplayMemberPath = "Label", MinWidth = 230 };
    private readonly TextBox _amountBox = new() { Width = 170, TextAlignment = TextAlignment.Center };
    private readonly TextBox _descBox = new() { MinHeight = 40, TextWrapping = TextWrapping.Wrap };

    public bool Completed { get; private set; }

    public CashierTransferDialog(string dbPath, int fiscalYearId, string username, int? presetSourceId = null, int? presetDestId = null)
    {
        _svc = new CashierService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "انتقال / تحویل وجه بین صندوق‌ها | NovinBin";
        Width = 500;
        Height = 390;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        _dateBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        BankUiUtil.AttachMoneyFormatter(_amountBox);

        var boxes = new TreasuryService(dbPath).GetAccounts().Where(t => t.Type == TreasuryAccountType.Cash && t.IsActive).OrderByDescending(t => t.IsCentralCashBox).ThenBy(t => t.Name).ToList();
        foreach (var b in boxes)
        {
            var lbl = $"{b.Name}{(b.IsCentralCashBox ? " (صندوق مرکزی)" : "")}";
            _srcBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = b, Label = lbl });
            _dstBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = b, Label = lbl });
        }
        if (presetSourceId.HasValue)
            foreach (var it in _srcBox.Items)
                if (it is VoucherComboOption<TreasuryAccount> o && o.Value.Id == presetSourceId.Value) _srcBox.SelectedItem = it;
        if (_srcBox.SelectedIndex < 0 && _srcBox.Items.Count > 0) _srcBox.SelectedIndex = 0;

        if (presetDestId.HasValue)
            foreach (var it in _dstBox.Items)
                if (it is VoucherComboOption<TreasuryAccount> o && o.Value.Id == presetDestId.Value) _dstBox.SelectedItem = it;
        if (_dstBox.SelectedIndex < 0 && _dstBox.Items.Count > 1) _dstBox.SelectedIndex = 1;

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(Field("تاریخ شمسی:", _dateBox));
        sp.Children.Add(Field("صندوق مبدأ:", _srcBox));
        sp.Children.Add(Field("صندوق مقصد:", _dstBox));
        sp.Children.Add(Field("مبلغ انتقال (ریال):", _amountBox));
        sp.Children.Add(Field("توضیحات:", _descBox));

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var saveBtn = new Button { Content = "ثبت انتقال دوطرفه", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = sp;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_srcBox.SelectedItem is not VoucherComboOption<TreasuryAccount> src || _dstBox.SelectedItem is not VoucherComboOption<TreasuryAccount> dst)
                throw new InvalidOperationException("صندوق مبدأ و مقصد را انتخاب کنید.");
            var date = BankUiUtil.ParseJalaliDate(_dateBox.Text) ?? throw new InvalidOperationException("تاریخ معتبر نیست.");
            if (!BankUiUtil.TryParseMoney(_amountBox.Text, out var amt) || amt <= 0m)
                throw new InvalidOperationException("مبلغ انتقال باید بزرگ‌تر از صفر باشد.");

            _svc.TransferBetweenCashBoxes(_fiscalYearId, date, src.Value.Id, dst.Value.Id, amt, _descBox.Text, username: _username);
            Completed = true;
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در انتقال", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}

public sealed class CashierCloseDialog : Window
{
    private readonly CashierCloseService _closeSvc;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly ComboBox _cashierBox = new() { DisplayMemberPath = "Label", MinWidth = 240 };
    private readonly TextBox _fromBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _toBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _closeDateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _previewText = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 8) };
    private readonly TextBox _countedBox = new() { Width = 170, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _diffText = new() { FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 8) };
    private readonly TextBox _reasonBox = new() { MinHeight = 36, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _handoverBox = new() { Width = 170, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly ComboBox _centralBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private CashierClosePreview? _preview;

    public CashierCloseRecord? SavedRecord { get; private set; }

    public CashierCloseDialog(string dbPath, int fiscalYearId, string username, int? presetCashierId = null)
    {
        _closeSvc = new CashierCloseService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "بستن حساب صندوق‌دار | NovinBin";
        Width = 600;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        _fromBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        _toBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        _closeDateBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        BankUiUtil.AttachMoneyFormatter(_countedBox);
        BankUiUtil.AttachMoneyFormatter(_handoverBox);
        _countedBox.TextChanged += (_, _) => UpdateDiff();

        var cashiers = new CashierService(dbPath).GetCashiers(fiscalYearId, username, includeInactive: false);
        foreach (var c in cashiers)
            _cashierBox.Items.Add(new VoucherComboOption<CashierProfile> { Value = c.Profile, Label = $"{c.Profile.DisplayName} — {c.CashBoxName}" });
        if (presetCashierId.HasValue)
            foreach (var it in _cashierBox.Items)
                if (it is VoucherComboOption<CashierProfile> o && o.Value.Id == presetCashierId.Value) _cashierBox.SelectedItem = it;
        if (_cashierBox.SelectedIndex < 0 && _cashierBox.Items.Count > 0) _cashierBox.SelectedIndex = 0;

        foreach (var a in new TreasuryService(dbPath).GetAccounts().Where(t => t.Type == TreasuryAccountType.Cash && t.IsActive).OrderByDescending(t => t.IsCentralCashBox))
            _centralBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{a.Name}{(a.IsCentralCashBox ? " (مرکزی)" : "")}" });
        if (_centralBox.Items.Count > 0) _centralBox.SelectedIndex = 0;

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(Field("صندوق‌دار:", _cashierBox));
        var dates = new WrapPanel();
        dates.Children.Add(Field("از تاریخ:", _fromBox));
        dates.Children.Add(Field("تا تاریخ:", _toBox));
        dates.Children.Add(Field("تاریخ بستن:", _closeDateBox));
        var calcBtn = new Button { Content = "محاسبه گردش سیستم", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 16, 0, 0) };
        calcBtn.Click += (_, _) => RefreshPreview();
        dates.Children.Add(calcBtn);
        sp.Children.Add(dates);

        sp.Children.Add(new Border { Background = BankUiUtil.TryBrush("InfoBgBrush", Color.FromRgb(0xE0, 0xF2, 0xFE)), BorderBrush = BankUiUtil.TryBrush("InfoBorderBrush", Color.FromRgb(0x7D, 0xD3, 0xFC)), BorderThickness = new Thickness(1), Padding = new Thickness(10), CornerRadius = new CornerRadius(6), Child = _previewText, Margin = new Thickness(0, 4, 0, 10) });
        sp.Children.Add(Field("موجودی واقعی شمارش‌شده (ریال):", _countedBox));
        sp.Children.Add(_diffText);
        sp.Children.Add(Field("علت کسری / اضافه صندوق (در صورت اختلاف الزامی):", _reasonBox));
        sp.Children.Add(Field("مبلغ تحویل به صندوق مرکزی (اختیاری):", _handoverBox));
        sp.Children.Add(Field("صندوق مرکزی مقصد تحویل:", _centralBox));

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var saveBtn = new Button { Content = "تأیید و بستن حساب", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        if (_cashierBox.SelectedItem is not null) RefreshPreview();
    }

    private void RefreshPreview()
    {
        try
        {
            if (_cashierBox.SelectedItem is not VoucherComboOption<CashierProfile> cp) return;
            var from = BankUiUtil.ParseJalaliDate(_fromBox.Text) ?? throw new InvalidOperationException("تاریخ شروع معتبر نیست.");
            var to = BankUiUtil.ParseJalaliDate(_toBox.Text) ?? throw new InvalidOperationException("تاریخ پایان معتبر نیست.");
            _preview = _closeSvc.ComputePreview(_fiscalYearId, cp.Value.Id, from, to, _username);
            _previewText.Text =
                $"اول دوره: {PersianNumberHelper.FormatMoneyRial(_preview.OpeningCash)} | دریافتی دوره: {PersianNumberHelper.FormatMoneyRial(_preview.PeriodReceipts)} | پرداختی دوره: {PersianNumberHelper.FormatMoneyRial(_preview.PeriodPayments)}\n" +
                $"موجودی مورد انتظار سیستم: {PersianNumberHelper.FormatMoneyRial(_preview.ExpectedCash)}" +
                (_preview.HasOverlapWarning ? $"\nهشدار: {_preview.OverlapMessage}" : "");
            _previewText.Foreground = _preview.HasOverlapWarning ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : BankUiUtil.TryBrush("PrimaryNavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A));
            UpdateDiff();
        }
        catch (Exception ex) { _previewText.Text = ex.Message; _previewText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)); }
    }

    private void UpdateDiff()
    {
        if (_preview is null || !BankUiUtil.TryParseMoney(_countedBox.Text, out var counted)) { _diffText.Text = ""; return; }
        var diff = counted - _preview.ExpectedCash;
        if (Math.Abs(diff) < 0.01m) { _diffText.Text = "وضعیت شمارش: مطابق با سیستم (بدون مغایرت)"; _diffText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)); }
        else if (diff > 0m) { _diffText.Text = $"اضافه صندوق: {PersianNumberHelper.FormatMoneyRial(diff)} (ثبت در حساب ۴۲۲۰)"; _diffText.Foreground = BankUiUtil.TryBrush("SuccessBrush", Color.FromRgb(0x15, 0x80, 0x3D)); }
        else { _diffText.Text = $"کسری صندوق: {PersianNumberHelper.FormatMoneyRial(Math.Abs(diff))} (ثبت در حساب ۵۲۲۰)"; _diffText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)); }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_cashierBox.SelectedItem is not VoucherComboOption<CashierProfile> cp)
                throw new InvalidOperationException("صندوق‌دار را انتخاب کنید.");
            var from = BankUiUtil.ParseJalaliDate(_fromBox.Text) ?? throw new InvalidOperationException("تاریخ شروع معتبر نیست.");
            var to = BankUiUtil.ParseJalaliDate(_toBox.Text) ?? throw new InvalidOperationException("تاریخ پایان معتبر نیست.");
            var closeDate = BankUiUtil.ParseJalaliDate(_closeDateBox.Text) ?? throw new InvalidOperationException("تاریخ بستن معتبر نیست.");
            if (!BankUiUtil.TryParseMoney(_countedBox.Text, out var counted) || counted < 0m)
                throw new InvalidOperationException("موجودی شمارش‌شده معتبر نیست.");
            BankUiUtil.TryParseMoney(_handoverBox.Text, out var handover);
            var centralId = (_centralBox.SelectedItem as VoucherComboOption<TreasuryAccount>)?.Value.Id;

            SavedRecord = _closeSvc.ClosePeriod(new CashierCloseRequest(
                _fiscalYearId, cp.Value.Id, from, to, closeDate, counted, handover, centralId, _reasonBox.Text, _username));
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در بستن حساب صندوق‌دار", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 12, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}

public sealed class CashierCloseDetailsDialog : Window
{
    public CashierCloseDetailsDialog(Company company, CashierCloseListRow row)
    {
        Title = $"جزئیات بستن حساب صندوق‌دار #{row.Entity.CloseNumber} | NovinBin";
        Width = 540;
        Height = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var r = row.Entity;
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock
        {
            Text = $"شماره سند: {PersianNumberHelper.ToPersianDigits(r.CloseNumber.ToString())}\n"
                   + $"صندوق‌دار: {row.CashierName} ({row.CashBoxName})\n"
                   + $"بازه: {BankHelper.FormatJalali(r.PeriodFrom)} تا {BankHelper.FormatJalali(r.PeriodTo)}\n"
                   + $"موجودی مورد انتظار: {PersianNumberHelper.FormatMoneyRial(r.ExpectedCash)}\n"
                   + $"موجودی شمارش‌شده: {PersianNumberHelper.FormatMoneyRial(r.CountedCash)}\n"
                   + $"مغایرت: {row.DifferenceStatusLabel}\n"
                   + $"علت مغایرت: {r.DifferenceReason ?? "—"}\n"
                   + $"مبلغ تحویل به صندوق مرکزی ({row.CentralCashBoxName}): {PersianNumberHelper.FormatMoneyRial(r.HandoverAmount)}\n"
                   + $"شماره سند حسابداری مغایرت: {(row.DifferenceDocNumber.HasValue ? PersianNumberHelper.ToPersianDigits(row.DifferenceDocNumber.Value.ToString()) : "—")}\n"
                   + $"وضعیت: {row.StatusLabel}",
            LineHeight = 26, FontSize = 13, TextWrapping = TextWrapping.Wrap,
        });

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
        var pBtn = new Button { Content = "چاپ رسید", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        pBtn.Click += (_, _) => DashtModulePrintHelper.PrintCashierClose(this, company, row);
        var cBtn = new Button { Content = "بستن", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cBtn.Click += (_, _) => Close();
        btns.Children.Add(pBtn);
        btns.Children.Add(cBtn);
        sp.Children.Add(btns);
        Content = sp;
    }
}

public sealed class CheckHistoryDialog : Window
{
    public CheckHistoryDialog(Check check, List<CheckStatusHistory> history)
    {
        Title = $"تاریخچه وضعیت چک {check.CheckNumber} | NovinBin";
        Width = 760;
        Height = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32, Margin = new Thickness(12) };
        grid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 100));
        grid.Columns.Add(BankUiUtil.Col("وضعیت قبلی", "FromText", 130));
        grid.Columns.Add(BankUiUtil.Col("وضعیت جدید", "ToText", 130));
        grid.Columns.Add(BankUiUtil.Col("حساب", "Account", 140));
        grid.Columns.Add(BankUiUtil.Col("کاربر", "User", 90));
        grid.Columns.Add(BankUiUtil.Col("توضیحات", "Description", 180, true));

        grid.ItemsSource = history.Select(h => new
        {
            DateText = BankHelper.FormatJalali(h.Date),
            FromText = h.FromStatus.HasValue ? BankHelper.CheckStatusLabel(h.FromStatus.Value) : "—",
            ToText = BankHelper.CheckStatusLabel(h.ToStatus),
            Account = h.TreasuryAccount?.Name ?? "—",
            User = h.CreatedBy,
            h.Description,
        }).ToList();

        Content = grid;
    }
}

public sealed class OpeningCheckDialog : Window
{
    private readonly CheckOperationsService _svc;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly ComboBox _typeBox = new() { Width = 140 };
    private readonly ComboBox _kindBox = new() { Width = 140 };
    private readonly ComboBox _statusBox = new() { Width = 180 };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label", MinWidth = 240 };
    private readonly TextBox _numBox = new() { Width = 150 };
    private readonly TextBox _sayadBox = new() { Width = 175 };
    private readonly TextBox _bankNameBox = new() { Width = 150 };
    private readonly TextBox _branchBox = new() { Width = 130 };
    private readonly TextBox _accNumBox = new() { Width = 170 };
    private readonly TextBox _holderBox = new() { Width = 180 };
    private readonly TextBox _amtBox = new() { Width = 170, TextAlignment = TextAlignment.Center };
    private readonly TextBox _issueBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _dueBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _treasuryBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBox _descBox = new() { MinHeight = 36, TextWrapping = TextWrapping.Wrap };

    public Check? SavedCheck { get; private set; }

    public OpeningCheckDialog(string dbPath, int fiscalYearId, string username)
    {
        _svc = new CheckOperationsService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "ثبت چک استقرار (افتتاحیه) | NovinBin";
        Width = 680;
        Height = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        _typeBox.Items.Add(new VoucherComboOption<CheckType> { Value = CheckType.Received, Label = "دریافتی" });
        _typeBox.Items.Add(new VoucherComboOption<CheckType> { Value = CheckType.Payable, Label = "پرداختنی" });
        _typeBox.SelectedIndex = 0;

        _kindBox.Items.Add(new VoucherComboOption<CheckKind> { Value = CheckKind.Normal, Label = "عادی" });
        _kindBox.Items.Add(new VoucherComboOption<CheckKind> { Value = CheckKind.Guarantee, Label = "ضمانتی" });
        _kindBox.SelectedIndex = 0;

        _typeBox.SelectionChanged += (_, _) => RebuildStatusOptions();
        _kindBox.SelectionChanged += (_, _) => RebuildStatusOptions();
        RebuildStatusOptions();

        foreach (var p in new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName))
            _partyBox.Items.Add(new VoucherComboOption<Party> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        if (_partyBox.Items.Count > 0) _partyBox.SelectedIndex = 0;

        _treasuryBox.Items.Add(new VoucherComboOption<TreasuryAccount?> { Value = null, Label = "— بدون اتصال بانکی —" });
        foreach (var a in new TreasuryService(dbPath).GetAccounts().Where(t => t.Type == TreasuryAccountType.Bank && t.IsActive))
            _treasuryBox.Items.Add(new VoucherComboOption<TreasuryAccount?> { Value = a, Label = a.Name });
        _treasuryBox.SelectedIndex = 0;

        _issueBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);
        _dueBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today.AddDays(30));
        BankUiUtil.AttachMoneyFormatter(_amtBox);

        var sp = new StackPanel { Margin = new Thickness(16) };
        var r1 = new WrapPanel();
        r1.Children.Add(Field("نوع چک:", _typeBox));
        r1.Children.Add(Field("ماهیت:", _kindBox));
        r1.Children.Add(Field("وضعیت اولیه:", _statusBox));
        sp.Children.Add(r1);

        sp.Children.Add(Field("طرف حساب:", _partyBox));

        var r2 = new WrapPanel();
        r2.Children.Add(Field("شماره چک:", _numBox));
        r2.Children.Add(Field("شناسه صیاد (۱۶ رقم اختیاری):", _sayadBox));
        r2.Children.Add(Field("مبلغ (ریال):", _amtBox));
        sp.Children.Add(r2);

        var r3 = new WrapPanel();
        r3.Children.Add(Field("نام بانک:", _bankNameBox));
        r3.Children.Add(Field("شعبه:", _branchBox));
        r3.Children.Add(Field("شماره حساب:", _accNumBox));
        r3.Children.Add(Field("صاحب حساب:", _holderBox));
        sp.Children.Add(r3);

        var r4 = new WrapPanel();
        r4.Children.Add(Field("تاریخ صدور (شمسی):", _issueBox));
        r4.Children.Add(Field("تاریخ سررسید (شمسی):", _dueBox));
        r4.Children.Add(Field("حساب بانکی مرتبط:", _treasuryBox));
        sp.Children.Add(r4);

        sp.Children.Add(Field("توضیحات:", _descBox));

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var saveBtn = new Button { Content = "ثبت چک استقرار", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        sp.Children.Add(btns);
        Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void RebuildStatusOptions()
    {
        var type = (_typeBox.SelectedItem as VoucherComboOption<CheckType>)?.Value ?? CheckType.Received;
        var kind = (_kindBox.SelectedItem as VoucherComboOption<CheckKind>)?.Value ?? CheckKind.Normal;
        _statusBox.Items.Clear();
        if (kind == CheckKind.Guarantee || type == CheckType.Payable)
        {
            _statusBox.Items.Add(new VoucherComboOption<CheckStatus> { Value = CheckStatus.InHand, Label = "نزد صندوق / در جریان" });
        }
        else
        {
            _statusBox.Items.Add(new VoucherComboOption<CheckStatus> { Value = CheckStatus.InHand, Label = "نزد صندوق" });
            _statusBox.Items.Add(new VoucherComboOption<CheckStatus> { Value = CheckStatus.Deposited, Label = "واگذارشده به بانک" });
            _statusBox.Items.Add(new VoucherComboOption<CheckStatus> { Value = CheckStatus.Protested, Label = "واخواست‌شده" });
        }
        _statusBox.SelectedIndex = 0;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            var type = ((VoucherComboOption<CheckType>)_typeBox.SelectedItem).Value;
            var kind = ((VoucherComboOption<CheckKind>)_kindBox.SelectedItem).Value;
            var status = ((VoucherComboOption<CheckStatus>)_statusBox.SelectedItem).Value;
            if (_partyBox.SelectedItem is not VoucherComboOption<Party> party)
                throw new InvalidOperationException("طرف حساب را انتخاب کنید.");
            if (!BankUiUtil.TryParseMoney(_amtBox.Text, out var amt) || amt <= 0m)
                throw new InvalidOperationException("مبلغ چک معتبر نیست.");
            var issue = BankUiUtil.ParseJalaliDate(_issueBox.Text) ?? throw new InvalidOperationException("تاریخ صدور معتبر نیست.");
            var due = BankUiUtil.ParseJalaliDate(_dueBox.Text) ?? throw new InvalidOperationException("تاریخ سررسید معتبر نیست.");
            var accId = (_treasuryBox.SelectedItem as VoucherComboOption<TreasuryAccount?>)?.Value?.Id;

            SavedCheck = _svc.RegisterOpeningCheck(new OpeningCheckRequest(
                _fiscalYearId, type, kind, status, party.Value.Id,
                _numBox.Text, _bankNameBox.Text, _branchBox.Text, _accNumBox.Text,
                _sayadBox.Text, _holderBox.Text, amt, issue, due, accId, _descBox.Text, _username));
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در ثبت چک استقرار", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Field(string label, FrameworkElement el)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 12, 8) };
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
        s.Children.Add(el);
        return s;
    }
}
