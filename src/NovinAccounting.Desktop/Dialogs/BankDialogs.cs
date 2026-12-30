using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

internal static class BankUiUtil
{
    public static FontFamily ResolveFont() =>
        System.Windows.Application.Current?.TryFindResource("AppFontFamily") as FontFamily ?? new FontFamily("Segoe UI");

    public static Style? TryStyle(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Style;

    public static Brush TryBrush(string key, Color fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);

    public static DateTime? ParseJalaliDate(string? text)
    {
        var norm = BankHelper.NormalizeDigits(text).Trim();
        if (string.IsNullOrEmpty(norm)) return null;
        var parts = norm.Split('/', '-', '.');
        if (parts.Length != 3) return null;
        if (!int.TryParse(parts[0], out var y) || !int.TryParse(parts[1], out var m) || !int.TryParse(parts[2], out var d))
            return null;
        try { return PersianCalendarHelper.ToGregorian(y, m, d); }
        catch { return null; }
    }

    public static string ToJalaliInput(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return $"{y:0000}/{m:00}/{d:00}";
    }

    public static bool TryParseMoney(string? text, out decimal amount)
    {
        amount = 0m;
        var clean = BankHelper.NormalizeDigits(text)
            .Replace(",", "")
            .Replace("٬", "")
            .Replace(" ", "")
            .Trim();
        if (string.IsNullOrEmpty(clean)) return false;
        return decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out amount);
    }

    public static void AttachMoneyFormatter(TextBox tb)
    {
        var updating = false;
        tb.TextChanged += (_, _) =>
        {
            if (updating) return;
            var raw = BankHelper.NormalizeDigits(tb.Text).Replace(",", "").Replace("٬", "");
            if (string.IsNullOrWhiteSpace(raw)) return;
            if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var val)) return;
            if (raw.EndsWith('.')) return;
            updating = true;
            var caretFromEnd = tb.Text.Length - tb.CaretIndex;
            tb.Text = val.ToString("N0", CultureInfo.InvariantCulture);
            tb.CaretIndex = Math.Max(0, tb.Text.Length - caretFromEnd);
            updating = false;
        };
    }

    public static DataGridTextColumn Col(string header, string bindingPath, double width = 120, bool isStar = false, bool readOnly = false)
    {
        return new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(bindingPath),
            Width = isStar ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width),
            MinWidth = isStar ? Math.Max(120, width) : 50,
            IsReadOnly = readOnly,
        };
    }
}

/// <summary>
/// Two-tab dialog for managing Banks and Bank Accounts (TreasuryAccount Type == Bank).
/// </summary>
public sealed class BankManageDialog : Window
{
    private readonly BankService _bankService;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly DataGrid _banksGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _accountsGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 36 };

    private List<Bank> _banks = new();
    private List<BankAccountSummaryRow> _accounts = new();

    public bool HasChanges { get; private set; }

    public BankManageDialog(string dbPath, int fiscalYearId, string username, int initialTab = 0)
    {
        _bankService = new BankService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "مدیریت بانک‌ها و حساب‌های بانکی | NovinBin";
        Width = 1040;
        Height = 680;
        MinWidth = 860;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var tabs = new TabControl();

        // Tab 1: Bank Accounts
        var accTab = new TabItem { Header = "حساب‌های بانکی" };
        var accGrid = new Grid { Margin = new Thickness(8) };
        accGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        accGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var accBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var btnAddAcc = new Button { Content = "+ حساب بانکی جدید", Margin = new Thickness(0, 0, 8, 0) };
        var btnEditAcc = new Button { Content = "ویرایش مشخصات", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnToggleAcc = new Button { Content = "فعال / غیرفعال", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnDelAcc = new Button { Content = "حذف حساب", Style = BankUiUtil.TryStyle("DangerButton") };
        btnAddAcc.Click += OnAddAccount;
        btnEditAcc.Click += OnEditAccount;
        btnToggleAcc.Click += OnToggleAccount;
        btnDelAcc.Click += OnDeleteAccount;
        accBar.Children.Add(btnAddAcc);
        accBar.Children.Add(btnEditAcc);
        accBar.Children.Add(btnToggleAcc);
        accBar.Children.Add(btnDelAcc);
        accGrid.Children.Add(accBar);

        _accountsGrid.Columns.Add(BankUiUtil.Col("عنوان حساب", "Name", 170));
        _accountsGrid.Columns.Add(BankUiUtil.Col("بانک", "BankName", 130));
        _accountsGrid.Columns.Add(BankUiUtil.Col("شماره حساب", "AccountNumber", 125));
        _accountsGrid.Columns.Add(BankUiUtil.Col("شبا (IBAN)", "Iban", 195));
        _accountsGrid.Columns.Add(BankUiUtil.Col("پیش‌فرض", "DefaultsText", 110));
        _accountsGrid.Columns.Add(BankUiUtil.Col("موجودی فعلی (ریال)", "BalanceText", 135));
        _accountsGrid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusText", 75));
        _accountsGrid.MouseDoubleClick += (_, _) => OnEditAccount(this, new RoutedEventArgs());
        Grid.SetRow(_accountsGrid, 1);
        accGrid.Children.Add(_accountsGrid);
        accTab.Content = accGrid;

        // Tab 2: Banks
        var bankTab = new TabItem { Header = "تعریف بانک‌ها" };
        var bankGrid = new Grid { Margin = new Thickness(8) };
        bankGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bankGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bankBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var btnAddBank = new Button { Content = "+ بانک جدید", Margin = new Thickness(0, 0, 8, 0) };
        var btnEditBank = new Button { Content = "ویرایش بانک", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnToggleBank = new Button { Content = "فعال / غیرفعال", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnDelBank = new Button { Content = "حذف بانک", Style = BankUiUtil.TryStyle("DangerButton") };
        btnAddBank.Click += OnAddBank;
        btnEditBank.Click += OnEditBank;
        btnToggleBank.Click += OnToggleBank;
        btnDelBank.Click += OnDeleteBank;
        bankBar.Children.Add(btnAddBank);
        bankBar.Children.Add(btnEditBank);
        bankBar.Children.Add(btnToggleBank);
        bankBar.Children.Add(btnDelBank);
        bankGrid.Children.Add(bankBar);

        _banksGrid.Columns.Add(BankUiUtil.Col("کد", "Code", 75));
        _banksGrid.Columns.Add(BankUiUtil.Col("نام بانک", "Name", 190, isStar: true));
        _banksGrid.Columns.Add(BankUiUtil.Col("نام کوتاه", "ShortName", 110));
        _banksGrid.Columns.Add(BankUiUtil.Col("تعداد حساب", "AccountCount", 95));
        _banksGrid.Columns.Add(BankUiUtil.Col("تلفن پشتیبانی", "SupportPhone", 130));
        _banksGrid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusText", 85));
        _banksGrid.MouseDoubleClick += (_, _) => OnEditBank(this, new RoutedEventArgs());
        Grid.SetRow(_banksGrid, 1);
        bankGrid.Children.Add(_banksGrid);
        bankTab.Content = bankGrid;

        tabs.Items.Add(accTab);
        tabs.Items.Add(bankTab);
        tabs.SelectedIndex = Math.Clamp(initialTab, 0, 1);
        root.Children.Add(tabs);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 100, Style = BankUiUtil.TryStyle("SecondaryButton") };
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);

        Content = root;
        Reload();
    }

    private void Reload()
    {
        _banks = _bankService.GetBanks(includeInactive: true);
        _accounts = _bankService.GetBankAccountsWithSummary(_fiscalYearId, includeInactive: true);

        _banksGrid.ItemsSource = _banks.Select(b => new
        {
            b.Id,
            b.Code,
            b.Name,
            ShortName = b.ShortName ?? "—",
            AccountCount = PersianNumberHelper.ToPersianDigits(b.Accounts.Count.ToString()),
            SupportPhone = b.SupportPhone ?? "—",
            StatusText = b.IsActive ? "فعال" : "غیرفعال",
        }).ToList();

        _accountsGrid.ItemsSource = _accounts.Select(a => new
        {
            a.Account.Id,
            a.Account.Name,
            BankName = a.Bank?.Name ?? a.Account.BankName ?? "—",
            AccountNumber = a.Account.AccountNumber ?? "—",
            Iban = a.Account.Iban ?? "—",
            DefaultsText = BuildDefaultsText(a.Account),
            BalanceText = PersianNumberHelper.FormatMoney(a.CurrentBalance),
            StatusText = a.Account.IsActive ? "فعال" : "غیرفعال",
        }).ToList();
    }

    private static string BuildDefaultsText(TreasuryAccount a)
    {
        if (a.IsDefaultReceipt && a.IsDefaultPayment) return "دریافت / پرداخت";
        if (a.IsDefaultReceipt) return "دریافت";
        if (a.IsDefaultPayment) return "پرداخت";
        return "—";
    }

    private int? SelectedBankId()
    {
        if (_banksGrid.SelectedItem is null) return null;
        return _banksGrid.SelectedItem.GetType().GetProperty("Id")?.GetValue(_banksGrid.SelectedItem) as int?;
    }

    private int? SelectedAccountId()
    {
        if (_accountsGrid.SelectedItem is null) return null;
        return _accountsGrid.SelectedItem.GetType().GetProperty("Id")?.GetValue(_accountsGrid.SelectedItem) as int?;
    }

    private void OnAddBank(object sender, RoutedEventArgs e)
    {
        var dlg = new BankEditDialog(null) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _bankService.SaveBank(null, dlg.BankCode, dlg.BankName, dlg.ShortName, dlg.Website, dlg.SupportPhone, dlg.IsBankActive, dlg.Notes, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnEditBank(object sender, RoutedEventArgs e)
    {
        var id = SelectedBankId();
        var bank = _banks.FirstOrDefault(b => b.Id == id);
        if (bank is null) return;
        var dlg = new BankEditDialog(bank) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _bankService.SaveBank(bank.Id, dlg.BankCode, dlg.BankName, dlg.ShortName, dlg.Website, dlg.SupportPhone, dlg.IsBankActive, dlg.Notes, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnToggleBank(object sender, RoutedEventArgs e)
    {
        var id = SelectedBankId();
        var bank = _banks.FirstOrDefault(b => b.Id == id);
        if (bank is null) return;
        try
        {
            _bankService.ToggleBankActive(bank.Id, !bank.IsActive, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnDeleteBank(object sender, RoutedEventArgs e)
    {
        var id = SelectedBankId();
        var bank = _banks.FirstOrDefault(b => b.Id == id);
        if (bank is null) return;
        if (MessageBox.Show(this, $"آیا از حذف بانک «{bank.Name}» اطمینان دارید؟", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            _bankService.DeleteBank(bank.Id, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "امکان حذف وجود ندارد", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OnAddAccount(object sender, RoutedEventArgs e)
    {
        var activeBanks = _banks.Where(b => b.IsActive).ToList();
        var dlg = new BankAccountEditDialog(activeBanks, null) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _bankService.CreateBankAccount(
                _fiscalYearId, dlg.SelectedBankId, dlg.AccountTitle, dlg.AccountNumber,
                dlg.Iban, dlg.CardNumber, dlg.BranchName, dlg.AccountHolderName, dlg.Description,
                dlg.IsDefaultReceipt, dlg.IsDefaultPayment, dlg.OpeningBalance, dlg.OpeningDate, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnEditAccount(object sender, RoutedEventArgs e)
    {
        var id = SelectedAccountId();
        var row = _accounts.FirstOrDefault(a => a.Account.Id == id);
        if (row is null) return;
        var dlg = new BankAccountEditDialog(_banks, row.Account) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _bankService.UpdateBankAccount(
                row.Account.Id, dlg.SelectedBankId, dlg.AccountTitle, dlg.AccountNumber,
                dlg.Iban, dlg.CardNumber, dlg.BranchName, dlg.AccountHolderName, dlg.Description,
                dlg.IsDefaultReceipt, dlg.IsDefaultPayment, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnToggleAccount(object sender, RoutedEventArgs e)
    {
        var id = SelectedAccountId();
        var row = _accounts.FirstOrDefault(a => a.Account.Id == id);
        if (row is null) return;
        var actionText = row.Account.IsActive ? "غیرفعال" : "فعال";
        if (MessageBox.Show(this, $"آیا حساب «{row.Account.Name}» {actionText} شود؟", "تأیید", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            _bankService.ToggleBankAccountActive(row.Account.Id, !row.Account.IsActive, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnDeleteAccount(object sender, RoutedEventArgs e)
    {
        var id = SelectedAccountId();
        var row = _accounts.FirstOrDefault(a => a.Account.Id == id);
        if (row is null) return;
        if (MessageBox.Show(this, $"آیا از حذف حساب «{row.Account.Name}» اطمینان دارید؟", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            _bankService.DeleteBankAccount(row.Account.Id, _username);
            HasChanges = true;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "امکان حذف وجود ندارد", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}

public sealed class BankEditDialog : Window
{
    private readonly TextBox _codeBox = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _shortBox = new();
    private readonly TextBox _phoneBox = new();
    private readonly TextBox _webBox = new();
    private readonly TextBox _notesBox = new() { AcceptsReturn = true, MinHeight = 60, TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _activeBox = new() { Content = "بانک فعال است", IsChecked = true };

    public string BankCode => _codeBox.Text.Trim();
    public string BankName => _nameBox.Text.Trim();
    public string? ShortName => string.IsNullOrWhiteSpace(_shortBox.Text) ? null : _shortBox.Text.Trim();
    public string? SupportPhone => string.IsNullOrWhiteSpace(_phoneBox.Text) ? null : _phoneBox.Text.Trim();
    public string? Website => string.IsNullOrWhiteSpace(_webBox.Text) ? null : _webBox.Text.Trim();
    public string? Notes => string.IsNullOrWhiteSpace(_notesBox.Text) ? null : _notesBox.Text.Trim();
    public bool IsBankActive => _activeBox.IsChecked == true;

    public BankEditDialog(Bank? existing)
    {
        Title = existing is null ? "تعریف بانک جدید" : $"ویرایش بانک — {existing.Name}";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        ResizeMode = ResizeMode.NoResize;

        var stack = new StackPanel { Margin = new Thickness(18) };
        stack.Children.Add(Lbl("کد بانک *")); stack.Children.Add(_codeBox);
        stack.Children.Add(Lbl("نام بانک *")); stack.Children.Add(_nameBox);
        stack.Children.Add(Lbl("نام کوتاه")); stack.Children.Add(_shortBox);
        stack.Children.Add(Lbl("تلفن پشتیبانی")); stack.Children.Add(_phoneBox);
        stack.Children.Add(Lbl("وب‌سایت")); stack.Children.Add(_webBox);
        stack.Children.Add(Lbl("توضیحات")); stack.Children.Add(_notesBox);
        _activeBox.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(_activeBox);

        if (existing is not null)
        {
            _codeBox.Text = existing.Code;
            _nameBox.Text = existing.Name;
            _shortBox.Text = existing.ShortName ?? "";
            _phoneBox.Text = existing.SupportPhone ?? "";
            _webBox.Text = existing.Website ?? "";
            _notesBox.Text = existing.Notes ?? "";
            _activeBox.IsChecked = existing.IsActive;
        }

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        var ok = new Button { Content = "ذخیره", IsDefault = true, MinWidth = 96, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "انصراف", IsCancel = true, MinWidth = 88, Style = BankUiUtil.TryStyle("SecondaryButton") };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(BankCode) || string.IsNullOrWhiteSpace(BankName))
            {
                MessageBox.Show(this, "کد و نام بانک الزامی هستند.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        };
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        stack.Children.Add(btns);
        Content = stack;
    }

    private static TextBlock Lbl(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 3), FontWeight = FontWeights.SemiBold, FontSize = 12 };
}

public sealed class BankAccountEditDialog : Window
{
    private readonly ComboBox _bankCombo = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id", MinHeight = 32 };
    private readonly TextBox _titleBox = new();
    private readonly TextBox _accountNumBox = new();
    private readonly TextBox _ibanBox = new() { FlowDirection = FlowDirection.LeftToRight };
    private readonly TextBox _cardBox = new() { FlowDirection = FlowDirection.LeftToRight };
    private readonly TextBox _branchBox = new();
    private readonly TextBox _holderBox = new();
    private readonly TextBox _descBox = new() { AcceptsReturn = true, MinHeight = 52, TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _defReceiptBox = new() { Content = "حساب پیش‌فرض دریافت‌ها", Margin = new Thickness(0, 8, 16, 0) };
    private readonly CheckBox _defPaymentBox = new() { Content = "حساب پیش‌فرض پرداخت‌ها", Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _openingBalBox = new() { Text = "0" };
    private readonly TextBox _openingDateBox = new() { Text = BankUiUtil.ToJalaliInput(DateTime.Today) };

    public int? SelectedBankId => _bankCombo.SelectedValue as int?;
    public string AccountTitle => _titleBox.Text.Trim();
    public string? AccountNumber => string.IsNullOrWhiteSpace(_accountNumBox.Text) ? null : _accountNumBox.Text.Trim();
    public string? Iban => string.IsNullOrWhiteSpace(_ibanBox.Text) ? null : _ibanBox.Text.Trim();
    public string? CardNumber => string.IsNullOrWhiteSpace(_cardBox.Text) ? null : _cardBox.Text.Trim();
    public string? BranchName => string.IsNullOrWhiteSpace(_branchBox.Text) ? null : _branchBox.Text.Trim();
    public string? AccountHolderName => string.IsNullOrWhiteSpace(_holderBox.Text) ? null : _holderBox.Text.Trim();
    public string? Description => string.IsNullOrWhiteSpace(_descBox.Text) ? null : _descBox.Text.Trim();
    public bool IsDefaultReceipt => _defReceiptBox.IsChecked == true;
    public bool IsDefaultPayment => _defPaymentBox.IsChecked == true;
    public decimal OpeningBalance { get; private set; }
    public DateTime? OpeningDate { get; private set; }

    public BankAccountEditDialog(List<Bank> banks, TreasuryAccount? existing)
    {
        Title = existing is null ? "تعریف حساب بانکی جدید" : $"ویرایش مشخصات حساب — {existing.Name}";
        Width = 600;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        ResizeMode = ResizeMode.NoResize;

        BankUiUtil.AttachMoneyFormatter(_openingBalBox);
        _bankCombo.ItemsSource = banks;

        var root = new StackPanel { Margin = new Thickness(18) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel();
        left.Children.Add(Lbl("بانک *")); left.Children.Add(_bankCombo);
        left.Children.Add(Lbl("شماره حساب")); left.Children.Add(_accountNumBox);
        left.Children.Add(Lbl("شماره کارت (۱۶ رقم)")); left.Children.Add(_cardBox);
        left.Children.Add(Lbl("نام صاحب حساب")); left.Children.Add(_holderBox);
        Grid.SetColumn(left, 0);

        var right = new StackPanel();
        right.Children.Add(Lbl("عنوان حساب *")); right.Children.Add(_titleBox);
        right.Children.Add(Lbl("شماره شبا (IR + ۲۴ رقم)")); right.Children.Add(_ibanBox);
        right.Children.Add(Lbl("نام / کد شعبه")); right.Children.Add(_branchBox);
        Grid.SetColumn(right, 2);

        grid.Children.Add(left);
        grid.Children.Add(right);
        root.Children.Add(grid);

        if (existing is null)
        {
            var openGrid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            openGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            openGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            openGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var ob1 = new StackPanel(); ob1.Children.Add(Lbl("موجودی اول دوره (ریال) — ثبت سند افتتاحیه")); ob1.Children.Add(_openingBalBox);
            var ob2 = new StackPanel(); ob2.Children.Add(Lbl("تاریخ سند افتتاحیه (شمسی)")); ob2.Children.Add(_openingDateBox);
            Grid.SetColumn(ob2, 2);
            openGrid.Children.Add(ob1); openGrid.Children.Add(ob2);
            root.Children.Add(openGrid);
        }
        else
        {
            root.Children.Add(new TextBlock
            {
                Text = "توجه: ویرایش مشخصات حساب هیچ تغییری در اسناد حسابداری و گردش‌های قبلی ایجاد نمی‌کند.",
                FontSize = 11.2,
                Foreground = BankUiUtil.TryBrush("InfoBrush", Colors.SteelBlue),
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        root.Children.Add(Lbl("توضیحات"));
        root.Children.Add(_descBox);

        var flags = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        flags.Children.Add(_defReceiptBox);
        flags.Children.Add(_defPaymentBox);
        root.Children.Add(flags);

        if (existing is not null)
        {
            _bankCombo.SelectedValue = existing.BankId;
            _titleBox.Text = existing.Name;
            _accountNumBox.Text = existing.AccountNumber ?? "";
            _ibanBox.Text = existing.Iban ?? "";
            _cardBox.Text = existing.CardNumber ?? "";
            _branchBox.Text = existing.BranchName ?? "";
            _holderBox.Text = existing.AccountHolderName ?? "";
            _descBox.Text = existing.Description ?? "";
            _defReceiptBox.IsChecked = existing.IsDefaultReceipt;
            _defPaymentBox.IsChecked = existing.IsDefaultPayment;
        }
        else if (banks.Count > 0)
        {
            _bankCombo.SelectedIndex = 0;
        }

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        var ok = new Button { Content = "ذخیره حساب", IsDefault = true, MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "انصراف", IsCancel = true, MinWidth = 88, Style = BankUiUtil.TryStyle("SecondaryButton") };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(AccountTitle))
            {
                MessageBox.Show(this, "عنوان حساب بانکی الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (existing is null)
            {
                if (!string.IsNullOrWhiteSpace(_openingBalBox.Text) && (!BankUiUtil.TryParseMoney(_openingBalBox.Text, out var ob) || ob < 0m))
                {
                    MessageBox.Show(this, "موجودی اول دوره نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                BankUiUtil.TryParseMoney(_openingBalBox.Text, out var opening);
                OpeningBalance = opening;
                OpeningDate = BankUiUtil.ParseJalaliDate(_openingDateBox.Text);
                if (opening > 0m && !OpeningDate.HasValue)
                {
                    MessageBox.Show(this, "تاریخ سند افتتاحیه نامعتبر است (مثال: 1405/01/01).", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            DialogResult = true;
        };
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        root.Children.Add(btns);
        Content = root;
    }

    private static TextBlock Lbl(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 3), FontWeight = FontWeights.SemiBold, FontSize = 12 };
}

/// <summary>
/// Unified dialog for all 8 bank operation types.
/// </summary>
public sealed class BankOperationDialog : Window
{
    private readonly List<TreasuryAccount> _bankAccounts;
    private readonly List<TreasuryAccount> _cashAccounts;
    private readonly List<Party> _parties;
    private readonly List<ExpenseCategory> _expenseCategories;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly ComboBox _typeCombo = new() { MinHeight = 32 };
    private readonly ComboBox _bankCombo = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id", MinHeight = 32 };
    private readonly StackPanel _counterpartyPanel = new();
    private readonly TextBlock _counterpartyLabel = new() { FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 8, 0, 3) };
    private readonly ComboBox _counterpartyCombo = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id", MinHeight = 32 };
    private readonly StackPanel _partyPanel = new();
    private readonly ComboBox _partyCombo = new() { DisplayMemberPath = "DisplayName", SelectedValuePath = "Id", MinHeight = 32, IsEditable = true };
    private readonly StackPanel _expensePanel = new();
    private readonly ComboBox _expenseCombo = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id", MinHeight = 32 };
    private readonly TextBox _dateBox = new() { Text = BankUiUtil.ToJalaliInput(DateTime.Today) };
    private readonly TextBox _amountBox = new();
    private readonly TextBox _refBox = new();
    private readonly TextBox _descBox = new() { AcceptsReturn = true, MinHeight = 56, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _attachBox = new() { IsReadOnly = true };

    public BankOperationRequest? Request { get; private set; }

    private sealed record OpTypeOption(BankTransactionType Type, string Label);

    private static readonly OpTypeOption[] OpOptions =
    {
        new(BankTransactionType.Receipt, "دریافت به حساب بانکی"),
        new(BankTransactionType.Payment, "پرداخت از حساب بانکی"),
        new(BankTransactionType.CashDeposit, "واریز نقدی از صندوق به بانک"),
        new(BankTransactionType.CashWithdrawal, "برداشت نقدی از بانک به صندوق"),
        new(BankTransactionType.TransferOut, "انتقال وجه بین حساب‌های بانکی"),
        new(BankTransactionType.ExpensePayment, "پرداخت هزینه از حساب بانکی"),
        new(BankTransactionType.PartyReceipt, "دریافت از طرف حساب به بانک"),
        new(BankTransactionType.PartyPayment, "پرداخت از بانک به طرف حساب"),
    };

    public BankOperationDialog(
        int fiscalYearId,
        string username,
        List<TreasuryAccount> activeBankAccounts,
        List<TreasuryAccount> activeCashAccounts,
        List<Party> activeParties,
        List<ExpenseCategory> expenseCategories,
        BankTransactionType initialType = BankTransactionType.Receipt,
        int? initialBankAccountId = null)
    {
        _fiscalYearId = fiscalYearId;
        _username = username;
        _bankAccounts = activeBankAccounts;
        _cashAccounts = activeCashAccounts;
        _parties = activeParties;
        _expenseCategories = expenseCategories;

        Title = "ثبت عملیات بانکی | NovinBin";
        Width = 540;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        ResizeMode = ResizeMode.NoResize;

        BankUiUtil.AttachMoneyFormatter(_amountBox);

        _typeCombo.ItemsSource = OpOptions;
        _typeCombo.DisplayMemberPath = "Label";
        _typeCombo.SelectedValuePath = "Type";
        _typeCombo.SelectedValue = initialType;
        _typeCombo.SelectionChanged += (_, _) => UpdateDynamicFields();

        _bankCombo.ItemsSource = _bankAccounts;
        if (initialBankAccountId.HasValue)
            _bankCombo.SelectedValue = initialBankAccountId.Value;
        else
            SelectDefaultAccountForType(initialType);

        _partyCombo.ItemsSource = _parties;
        _expenseCombo.ItemsSource = _expenseCategories;
        if (_expenseCategories.Count > 0) _expenseCombo.SelectedIndex = 0;

        var stack = new StackPanel { Margin = new Thickness(18) };
        stack.Children.Add(Lbl("نوع عملیات بانکی *"));
        stack.Children.Add(_typeCombo);
        stack.Children.Add(Lbl("حساب بانکی *"));
        stack.Children.Add(_bankCombo);

        _counterpartyPanel.Children.Add(_counterpartyLabel);
        _counterpartyPanel.Children.Add(_counterpartyCombo);
        stack.Children.Add(_counterpartyPanel);

        _partyPanel.Children.Add(Lbl("طرف حساب *"));
        _partyPanel.Children.Add(_partyCombo);
        stack.Children.Add(_partyPanel);

        _expensePanel.Children.Add(Lbl("سرفصل هزینه (اختیاری)"));
        _expensePanel.Children.Add(_expenseCombo);
        stack.Children.Add(_expensePanel);

        var row = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var c1 = new StackPanel(); c1.Children.Add(Lbl("مبلغ (ریال) *")); c1.Children.Add(_amountBox);
        var c2 = new StackPanel(); c2.Children.Add(Lbl("تاریخ شمسی *")); c2.Children.Add(_dateBox);
        Grid.SetColumn(c2, 2);
        row.Children.Add(c1); row.Children.Add(c2);
        stack.Children.Add(row);

        stack.Children.Add(Lbl("شماره پیگیری / ارجاع بانکی"));
        stack.Children.Add(_refBox);

        stack.Children.Add(Lbl("شرح عملیات"));
        stack.Children.Add(_descBox);

        stack.Children.Add(Lbl("پیوست رسید / فیش (اختیاری)"));
        var attachGrid = new Grid();
        attachGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        attachGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        attachGrid.Children.Add(_attachBox);
        var pickBtn = new Button { Content = "انتخاب فایل...", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(8, 0, 0, 0), MinWidth = 96 };
        pickBtn.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog { Title = "انتخاب فایل پیوست رسید بانکی", Filter = "همه فایل‌ها|*.*|تصاویر و PDF|*.png;*.jpg;*.jpeg;*.pdf" };
            if (ofd.ShowDialog() == true) _attachBox.Text = ofd.FileName;
        };
        Grid.SetColumn(pickBtn, 1);
        attachGrid.Children.Add(pickBtn);
        stack.Children.Add(attachGrid);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
        var ok = new Button { Content = "ثبت عملیات و صدور سند", IsDefault = true, MinWidth = 155, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "انصراف", IsCancel = true, MinWidth = 88, Style = BankUiUtil.TryStyle("SecondaryButton") };
        ok.Click += OnSaveClick;
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        stack.Children.Add(btns);

        Content = stack;
        UpdateDynamicFields();
    }

    private void SelectDefaultAccountForType(BankTransactionType type)
    {
        var isIncoming = type is BankTransactionType.Receipt or BankTransactionType.CashDeposit or BankTransactionType.PartyReceipt;
        var def = isIncoming
            ? _bankAccounts.FirstOrDefault(a => a.IsDefaultReceipt)
            : _bankAccounts.FirstOrDefault(a => a.IsDefaultPayment);
        if (def is not null) _bankCombo.SelectedValue = def.Id;
        else if (_bankAccounts.Count > 0) _bankCombo.SelectedIndex = 0;
    }

    private void UpdateDynamicFields()
    {
        if (_typeCombo.SelectedValue is not BankTransactionType type) return;
        _counterpartyPanel.Visibility = Visibility.Collapsed;
        _partyPanel.Visibility = Visibility.Collapsed;
        _expensePanel.Visibility = Visibility.Collapsed;

        switch (type)
        {
            case BankTransactionType.CashDeposit:
                _counterpartyLabel.Text = "صندوق مبدأ *";
                _counterpartyCombo.ItemsSource = _cashAccounts;
                if (_cashAccounts.Count > 0) _counterpartyCombo.SelectedIndex = 0;
                _counterpartyPanel.Visibility = Visibility.Visible;
                break;
            case BankTransactionType.CashWithdrawal:
                _counterpartyLabel.Text = "صندوق مقصد *";
                _counterpartyCombo.ItemsSource = _cashAccounts;
                if (_cashAccounts.Count > 0) _counterpartyCombo.SelectedIndex = 0;
                _counterpartyPanel.Visibility = Visibility.Visible;
                break;
            case BankTransactionType.TransferOut:
                _counterpartyLabel.Text = "حساب بانکی مقصد *";
                _counterpartyCombo.ItemsSource = _bankAccounts;
                if (_bankAccounts.Count > 1) _counterpartyCombo.SelectedIndex = 1;
                _counterpartyPanel.Visibility = Visibility.Visible;
                break;
            case BankTransactionType.ExpensePayment:
                _expensePanel.Visibility = Visibility.Visible;
                break;
            case BankTransactionType.PartyReceipt:
            case BankTransactionType.PartyPayment:
                _partyPanel.Visibility = Visibility.Visible;
                break;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_typeCombo.SelectedValue is not BankTransactionType type) return;
        if (_bankCombo.SelectedValue is not int bankAccountId)
        {
            MessageBox.Show(this, "لطفاً یک حساب بانکی فعال انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var date = BankUiUtil.ParseJalaliDate(_dateBox.Text);
        if (!date.HasValue)
        {
            MessageBox.Show(this, "تاریخ شمسی نامعتبر است (مثال: 1405/10/07).", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!BankUiUtil.TryParseMoney(_amountBox.Text, out var amount) || amount <= 0m)
        {
            MessageBox.Show(this, "مبلغ باید عدد مثبت و بزرگ‌تر از صفر باشد.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int? counterpartyId = null;
        if (type is BankTransactionType.CashDeposit or BankTransactionType.CashWithdrawal or BankTransactionType.TransferOut)
        {
            if (_counterpartyCombo.SelectedValue is not int cpId)
            {
                MessageBox.Show(this, "انتخاب حساب مقابل الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (type == BankTransactionType.TransferOut && cpId == bankAccountId)
            {
                MessageBox.Show(this, "حساب بانکی مبدأ و مقصد نمی‌توانند یکسان باشند.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            counterpartyId = cpId;
        }

        int? partyId = null;
        if (type is BankTransactionType.PartyReceipt or BankTransactionType.PartyPayment)
        {
            if (_partyCombo.SelectedValue is not int pId)
            {
                MessageBox.Show(this, "انتخاب طرف حساب الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            partyId = pId;
        }

        int? expenseCatId = type == BankTransactionType.ExpensePayment ? _expenseCombo.SelectedValue as int? : null;

        Request = new BankOperationRequest(
            FiscalYearId: _fiscalYearId,
            Date: date.Value,
            Type: type,
            BankAccountId: bankAccountId,
            Amount: amount,
            Description: _descBox.Text.Trim(),
            ReferenceNumber: string.IsNullOrWhiteSpace(_refBox.Text) ? null : _refBox.Text.Trim(),
            CounterpartyTreasuryAccountId: counterpartyId,
            PartyId: partyId,
            ExpenseCategoryId: expenseCatId,
            AttachmentPath: string.IsNullOrWhiteSpace(_attachBox.Text) ? null : _attachBox.Text.Trim(),
            Username: _username);
        DialogResult = true;
    }

    private static TextBlock Lbl(string text) => new() { Text = text, Margin = new Thickness(0, 8, 0, 3), FontWeight = FontWeights.SemiBold, FontSize = 12 };
}

/// <summary>
/// Comprehensive bank account details view with computed balances, turnover tabs, filters, and receipt printing.
/// </summary>
public sealed class BankAccountDetailsDialog : Window
{
    private readonly string _dbPath;
    private readonly BankService _bankService;
    private readonly BankOperationService _opService;
    private readonly BankReportService _reportService;
    private readonly CompanyService _companyService;
    private readonly int _fiscalYearId;
    private readonly int _treasuryAccountId;

    private readonly TextBox _fromBox = new() { Width = 105, MinHeight = 28 };
    private readonly TextBox _toBox = new() { Width = 105, MinHeight = 28 };
    private readonly ComboBox _typeFilter = new() { Width = 165, MinHeight = 28 };

    private readonly TextBlock _kpiOpening = new();
    private readonly TextBlock _kpiDebit = new();
    private readonly TextBlock _kpiCredit = new();
    private readonly TextBlock _kpiCurrent = new();
    private readonly TextBlock _kpiAvailable = new();

    private readonly DataGrid _allGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _receiptsGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _paymentsGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _transfersGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _checksGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };

    private List<BankTurnoverRow> _lastTurnover = new();
    private BankAccountSummaryRow? _summary;

    public BankAccountDetailsDialog(string dbPath, int fiscalYearId, int treasuryAccountId)
    {
        _dbPath = dbPath;
        _bankService = new BankService(dbPath);
        _opService = new BankOperationService(dbPath);
        _reportService = new BankReportService(dbPath);
        _companyService = new CompanyService(dbPath);
        _fiscalYearId = fiscalYearId;
        _treasuryAccountId = treasuryAccountId;

        _summary = _bankService.GetAccountSummary(fiscalYearId, treasuryAccountId);

        Title = $"جزئیات و گردش حساب بانکی — {_summary.Account.Name} | NovinBin";
        Width = 1140;
        Height = 760;
        MinWidth = 900;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Specs Card
        var acc = _summary.Account;
        var specsBorder = new Border
        {
            Style = BankUiUtil.TryStyle("SurfacePanel"),
            Margin = new Thickness(0, 0, 0, 10),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var specsGrid = new Grid();
        specsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        specsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        specsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var sp1 = new StackPanel();
        sp1.Children.Add(new TextBlock { Text = $"{_summary.Bank?.Name ?? acc.BankName ?? "—"} — {acc.Name}", FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = BankUiUtil.TryBrush("NavyBrush", Colors.Navy) });
        sp1.Children.Add(new TextBlock { Text = $"صاحب حساب: {acc.AccountHolderName ?? "—"}  |  شعبه: {acc.BranchName ?? "—"}", FontSize = 11.5, Foreground = BankUiUtil.TryBrush("TextSecondaryBrush", Color.FromRgb(0x64, 0x74, 0x8B)), Margin = new Thickness(0, 3, 0, 0) });
        var sp2 = new StackPanel();
        sp2.Children.Add(new TextBlock { Text = $"شماره حساب: {acc.AccountNumber ?? "—"}", FontSize = 11.8 });
        sp2.Children.Add(new TextBlock { Text = $"شماره کارت: {BankHelper.FormatCardNumber(acc.CardNumber)}", FontSize = 11.8, Margin = new Thickness(0, 3, 0, 0) });
        var sp3 = new StackPanel();
        sp3.Children.Add(new TextBlock { Text = $"شبا: {acc.Iban ?? "—"}", FontSize = 11.5 });
        sp3.Children.Add(new TextBlock { Text = $"کد معین دفتر: {acc.LedgerAccount.Code}  |  وضعیت: {(acc.IsActive ? "فعال" : "غیرفعال")}", FontSize = 11.5, Foreground = acc.IsActive ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), Margin = new Thickness(0, 3, 0, 0) });
        Grid.SetColumn(sp2, 1); Grid.SetColumn(sp3, 2);
        specsGrid.Children.Add(sp1); specsGrid.Children.Add(sp2); specsGrid.Children.Add(sp3);
        specsBorder.Child = specsGrid;
        root.Children.Add(specsBorder);

        // KPI Row
        var kpis = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 10) };
        kpis.Children.Add(BuildKpi("موجودی اول دوره (سند)", _kpiOpening, Color.FromRgb(0x47, 0x55, 0x69)));
        kpis.Children.Add(BuildKpi("گردش بدهکار (واریزی)", _kpiDebit, Color.FromRgb(0x15, 0x80, 0x3D)));
        kpis.Children.Add(BuildKpi("گردش بستانکار (برداشتی)", _kpiCredit, Color.FromRgb(0xB9, 0x1C, 0x1C)));
        kpis.Children.Add(BuildKpi("موجودی فعلی (دفتر)", _kpiCurrent, Color.FromRgb(0x03, 0x69, 0xA1)));
        kpis.Children.Add(BuildKpi("موجودی قابل برداشت", _kpiAvailable, Color.FromRgb(0xB4, 0x53, 0x09)));
        Grid.SetRow(kpis, 1);
        root.Children.Add(kpis);

        // Filters
        var filterBar = new Border { Style = BankUiUtil.TryStyle("SurfacePanel"), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 10) };
        var fw = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        fw.Children.Add(new TextBlock { Text = "از تاریخ:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        fw.Children.Add(_fromBox);
        fw.Children.Add(new TextBlock { Text = "تا تاریخ:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) });
        fw.Children.Add(_toBox);
        fw.Children.Add(new TextBlock { Text = "نوع عملیات:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) });
        _typeFilter.Items.Add(new ComboBoxItem { Content = "همه عملیات‌ها", Tag = null });
        foreach (BankTransactionType t in Enum.GetValues<BankTransactionType>())
            _typeFilter.Items.Add(new ComboBoxItem { Content = BankHelper.TransactionTypeLabel(t), Tag = t });
        _typeFilter.SelectedIndex = 0;
        fw.Children.Add(_typeFilter);
        var applyBtn = new Button { Content = "اعمال فیلتر", Margin = new Thickness(12, 0, 8, 0), MinHeight = 28, Padding = new Thickness(12, 2, 12, 2) };
        applyBtn.Click += (_, _) => Reload();
        var clearBtn = new Button { Content = "پاک‌کردن", Style = BankUiUtil.TryStyle("SecondaryButton"), MinHeight = 28, Padding = new Thickness(10, 2, 10, 2) };
        clearBtn.Click += (_, _) => { _fromBox.Text = ""; _toBox.Text = ""; _typeFilter.SelectedIndex = 0; Reload(); };
        fw.Children.Add(applyBtn);
        fw.Children.Add(clearBtn);
        filterBar.Child = fw;
        Grid.SetRow(filterBar, 2);
        root.Children.Add(filterBar);

        // Tabs
        ConfigureTurnoverGrid(_allGrid);
        ConfigureTurnoverGrid(_receiptsGrid);
        ConfigureTurnoverGrid(_paymentsGrid);
        ConfigureTurnoverGrid(_transfersGrid);
        _checksGrid.Columns.Add(BankUiUtil.Col("شماره چک", "CheckNumber", 110));
        _checksGrid.Columns.Add(BankUiUtil.Col("نوع", "TypeLabel", 85));
        _checksGrid.Columns.Add(BankUiUtil.Col("طرف حساب", "PartyName", 170));
        _checksGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 130));
        _checksGrid.Columns.Add(BankUiUtil.Col("سررسید", "DueDateText", 95));
        _checksGrid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusLabel", 145));
        _checksGrid.Columns.Add(BankUiUtil.Col("شرح", "Description", 160, isStar: true));

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "کل گردش حساب", Content = _allGrid });
        tabs.Items.Add(new TabItem { Header = "دریافت‌ها / واریزی‌ها", Content = _receiptsGrid });
        tabs.Items.Add(new TabItem { Header = "پرداخت‌ها / برداشتی‌ها", Content = _paymentsGrid });
        tabs.Items.Add(new TabItem { Header = "انتقال‌های ورودی و خروجی", Content = _transfersGrid });
        tabs.Items.Add(new TabItem { Header = "چک‌های متصل به حساب", Content = _checksGrid });
        Grid.SetRow(tabs, 3);
        root.Children.Add(tabs);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var printReceiptBtn = new Button { Content = "چاپ رسید ردیف انتخاب‌شده", Margin = new Thickness(0, 0, 8, 0) };
        printReceiptBtn.Click += OnPrintSelectedReceipt;
        var printTurnoverBtn = new Button { Content = "چاپ گردش حساب", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        printTurnoverBtn.Click += OnPrintTurnover;
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        footer.Children.Add(printReceiptBtn);
        footer.Children.Add(printTurnoverBtn);
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 4);
        root.Children.Add(footer);

        Content = root;
        Reload();
    }

    private static void ConfigureTurnoverGrid(DataGrid g)
    {
        g.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 92));
        g.Columns.Add(BankUiUtil.Col("ش. سند", "DocNumberText", 70));
        g.Columns.Add(BankUiUtil.Col("نوع عملیات", "TypeLabel", 145));
        g.Columns.Add(BankUiUtil.Col("طرف حساب / مقابل", "PartyOrCounter", 150));
        g.Columns.Add(BankUiUtil.Col("شماره پیگیری", "RefText", 110));
        g.Columns.Add(BankUiUtil.Col("واریز / بدهکار", "DebitText", 120));
        g.Columns.Add(BankUiUtil.Col("برداشت / بستانکار", "CreditText", 120));
        g.Columns.Add(BankUiUtil.Col("مانده لحظه‌ای", "RunningText", 130));
        g.Columns.Add(BankUiUtil.Col("شرح", "Description", 160, isStar: true));
    }

    private static Border BuildKpi(string label, TextBlock valueTb, Color accent)
    {
        valueTb.FontSize = 13.5;
        valueTb.FontWeight = FontWeights.Bold;
        valueTb.Foreground = new SolidColorBrush(accent);
        valueTb.Margin = new Thickness(0, 4, 0, 0);
        return new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(accent),
            BorderThickness = new Thickness(0, 3, 0, 0),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 8, 0),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = label, FontSize = 10.8, Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)) },
                    valueTb,
                },
            },
        };
    }

    private void Reload()
    {
        var from = BankUiUtil.ParseJalaliDate(_fromBox.Text);
        var to = BankUiUtil.ParseJalaliDate(_toBox.Text);
        BankTransactionType? typeFilter = (_typeFilter.SelectedItem as ComboBoxItem)?.Tag as BankTransactionType?;

        _summary = _bankService.GetAccountSummary(_fiscalYearId, _treasuryAccountId);
        _kpiOpening.Text = PersianNumberHelper.FormatMoneyRial(_summary.OpeningBalance);
        _kpiDebit.Text = PersianNumberHelper.FormatMoneyRial(_summary.TotalDebit);
        _kpiCredit.Text = PersianNumberHelper.FormatMoneyRial(_summary.TotalCredit);
        _kpiCurrent.Text = PersianNumberHelper.FormatMoneyRial(_summary.CurrentBalance);
        _kpiAvailable.Text = PersianNumberHelper.FormatMoneyRial(_summary.AvailableBalance);

        _lastTurnover = _bankService.GetAccountTurnover(_fiscalYearId, _treasuryAccountId, from, to, typeFilter);
        object MapRow(BankTurnoverRow r) => new
        {
            r.BankTransactionId,
            DateText = BankHelper.FormatJalali(r.Date),
            DocNumberText = r.DocNumber > 0 ? PersianNumberHelper.ToPersianDigits(r.DocNumber.ToString()) : "—",
            r.TypeLabel,
            PartyOrCounter = r.PartyName ?? r.CounterpartyAccountName ?? "—",
            RefText = r.ReferenceNumber ?? "—",
            DebitText = r.Debit > 0m ? PersianNumberHelper.FormatMoney(r.Debit) : "—",
            CreditText = r.Credit > 0m ? PersianNumberHelper.FormatMoney(r.Credit) : "—",
            RunningText = PersianNumberHelper.FormatMoney(r.RunningBalance),
            r.Description,
        };

        _allGrid.ItemsSource = _lastTurnover.Select(MapRow).ToList();
        _receiptsGrid.ItemsSource = _lastTurnover.Where(r => r.Debit > 0m).Select(MapRow).ToList();
        _paymentsGrid.ItemsSource = _lastTurnover.Where(r => r.Credit > 0m).Select(MapRow).ToList();
        _transfersGrid.ItemsSource = _lastTurnover
            .Where(r => r.Type is BankTransactionType.TransferIn or BankTransactionType.TransferOut or BankTransactionType.CashDeposit or BankTransactionType.CashWithdrawal)
            .Select(MapRow).ToList();

        var checks = _reportService.GetBankChecksReport(_fiscalYearId, _treasuryAccountId, from, to);
        _checksGrid.ItemsSource = checks.Select(c => new
        {
            c.Check.CheckNumber,
            c.TypeLabel,
            c.PartyName,
            AmountText = PersianNumberHelper.FormatMoney(c.Check.Amount),
            DueDateText = BankHelper.FormatJalali(c.Check.DueDate),
            c.StatusLabel,
            Description = c.Check.Description ?? "—",
        }).ToList();
    }

    private void OnPrintSelectedReceipt(object sender, RoutedEventArgs e)
    {
        if (_allGrid.SelectedItem is null)
        {
            MessageBox.Show(this, "لطفاً یک ردیف از تب «کل گردش حساب» انتخاب کنید.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var btId = _allGrid.SelectedItem.GetType().GetProperty("BankTransactionId")?.GetValue(_allGrid.SelectedItem) as int?;
        if (!btId.HasValue)
        {
            MessageBox.Show(this, "این ردیف فاقد رسید مستقیم عملیات بانکی است.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var txn = _opService.GetById(btId.Value);
        if (txn is null) return;
        var company = _companyService.GetCompany();
        BankPrintHelper.ShowTransactionReceiptPreview(
            this, company, txn,
            txn.TreasuryAccount.Bank?.Name ?? txn.TreasuryAccount.BankName ?? "—",
            txn.TreasuryAccount.Name,
            txn.CounterpartyTreasuryAccount?.Name,
            txn.Party?.DisplayName ?? txn.Customer?.Name ?? txn.Supplier?.Name,
            null);
    }

    private void OnPrintTurnover(object sender, RoutedEventArgs e)
    {
        if (_summary is null) return;
        var company = _companyService.GetCompany();
        var headers = new[] { "تاریخ", "ش. سند", "نوع", "طرف حساب", "پیگیری", "واریز", "برداشت", "مانده", "شرح" };
        var rows = _lastTurnover.Select(r => (IReadOnlyList<string>)new[]
        {
            BankHelper.FormatJalali(r.Date),
            r.DocNumber > 0 ? r.DocNumber.ToString() : "—",
            r.TypeLabel,
            r.PartyName ?? r.CounterpartyAccountName ?? "—",
            r.ReferenceNumber ?? "—",
            PersianNumberHelper.FormatMoney(r.Debit),
            PersianNumberHelper.FormatMoney(r.Credit),
            PersianNumberHelper.FormatMoney(r.RunningBalance),
            r.Description,
        }).ToList();

        var footer = $"جمع واریز: {PersianNumberHelper.FormatMoneyRial(_summary.TotalDebit)}   |   جمع برداشت: {PersianNumberHelper.FormatMoneyRial(_summary.TotalCredit)}   |   مانده فعلی: {PersianNumberHelper.FormatMoneyRial(_summary.CurrentBalance)}";
        BankPrintHelper.ShowTableReportPreview(this, company, $"گردش حساب بانکی — {_summary.Account.Name}",
            $"بانک: {_summary.Bank?.Name ?? _summary.Account.BankName ?? "—"}  |  شبا: {_summary.Account.Iban ?? "—"}",
            headers, rows, footer);
    }
}

/// <summary>
/// Manual bank reconciliation dialog: ZERO auto-posting on statement entry.
/// Adjustments require explicit user confirmation.
/// </summary>
public sealed class BankReconciliationDialog : Window
{
    private readonly BankService _bankService;
    private readonly BankReconciliationService _reconService;
    private readonly int _fiscalYearId;
    private readonly string _username;

    private readonly ComboBox _accountCombo = new() { DisplayMemberPath = "Name", SelectedValuePath = "Id", Width = 240, MinHeight = 30 };
    private readonly TextBox _stmtDateBox = new() { Width = 98, MinHeight = 28, Text = BankUiUtil.ToJalaliInput(DateTime.Today) };
    private readonly TextBox _stmtAmountBox = new() { Width = 125, MinHeight = 28 };
    private readonly ComboBox _stmtDirCombo = new() { Width = 115, MinHeight = 28 };
    private readonly TextBox _stmtRefBox = new() { Width = 115, MinHeight = 28 };
    private readonly TextBox _stmtDescBox = new() { Width = 180, MinHeight = 28 };

    private readonly DataGrid _entriesGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _sysGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly TextBlock _summaryText = new() { FontWeight = FontWeights.SemiBold };

    private List<BankReconciliationEntry> _entries = new();
    private List<BankTransaction> _unmatchedSys = new();

    public BankReconciliationDialog(string dbPath, int fiscalYearId, string username, int? initialAccountId = null)
    {
        _bankService = new BankService(dbPath);
        _reconService = new BankReconciliationService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        Title = "مغایرت‌گیری بانکی | NovinBin";
        Width = 1140;
        Height = 760;
        MinWidth = 920;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        BankUiUtil.AttachMoneyFormatter(_stmtAmountBox);
        var accounts = _bankService.GetBankAccounts(includeInactive: true);
        _accountCombo.ItemsSource = accounts;
        if (initialAccountId.HasValue) _accountCombo.SelectedValue = initialAccountId.Value;
        else if (accounts.Count > 0) _accountCombo.SelectedIndex = 0;
        _accountCombo.SelectionChanged += (_, _) => Reload();

        _stmtDirCombo.Items.Add(new ComboBoxItem { Content = "واریز به حساب", Tag = BankTransactionDirection.In });
        _stmtDirCombo.Items.Add(new ComboBoxItem { Content = "برداشت از حساب", Tag = BankTransactionDirection.Out });
        _stmtDirCombo.SelectedIndex = 0;

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border { Style = BankUiUtil.TryStyle("SurfacePanel"), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 10) };
        var hw = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        hw.Children.Add(new TextBlock { Text = "حساب بانکی:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold });
        hw.Children.Add(_accountCombo);
        hw.Children.Add(new TextBlock
        {
            Text = "توجه: ثبت ردیف‌های صورت‌حساب بانکی هیچ سند حسابداری خودکار صادر نمی‌کند.",
            Foreground = BankUiUtil.TryBrush("InfoBrush", Colors.SteelBlue),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
            FontSize = 11.5,
        });
        header.Child = hw;
        root.Children.Add(header);

        var entryBar = new Border { Style = BankUiUtil.TryStyle("SurfacePanel"), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 10) };
        var ew = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        ew.Children.Add(LblInline("تاریخ:")); ew.Children.Add(_stmtDateBox);
        ew.Children.Add(LblInline("مبلغ (ریال):")); ew.Children.Add(_stmtAmountBox);
        ew.Children.Add(LblInline("نوع:")); ew.Children.Add(_stmtDirCombo);
        ew.Children.Add(LblInline("پیگیری:")); ew.Children.Add(_stmtRefBox);
        ew.Children.Add(LblInline("شرح:")); ew.Children.Add(_stmtDescBox);
        var addRowBtn = new Button { Content = "+ افزودن ردیف صورت‌حساب", Margin = new Thickness(10, 0, 0, 0), MinHeight = 28 };
        addRowBtn.Click += OnAddStatementRow;
        ew.Children.Add(addRowBtn);
        entryBar.Child = ew;
        Grid.SetRow(entryBar, 1);
        root.Children.Add(entryBar);

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftDock = new DockPanel();
        var leftTitle = new TextBlock { Text = "ردیف‌های صورت‌حساب بانکی", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(leftTitle, Dock.Top);
        var leftBtns = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var autoBtn = new Button { Content = "تطبیق خودکار", Margin = new Thickness(0, 0, 6, 4) };
        var manualBtn = new Button { Content = "تطبیق دستی با ردیف سمت چپ", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 6, 4) };
        var reviewBtn = new Button { Content = "تأیید بررسی اختلاف", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 6, 4) };
        var adjBtn = new Button { Content = "ثبت سند اصلاحی (با تأیید)", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 6, 4) };
        var unmatchBtn = new Button { Content = "لغو تطبیق", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 6, 4) };
        var delBtn = new Button { Content = "حذف ردیف", Style = BankUiUtil.TryStyle("DangerButton"), Margin = new Thickness(0, 0, 0, 4) };
        autoBtn.Click += OnAutoMatch;
        manualBtn.Click += OnManualMatch;
        reviewBtn.Click += OnMarkReviewed;
        adjBtn.Click += OnPostAdjustment;
        unmatchBtn.Click += OnUnmatch;
        delBtn.Click += OnDeleteRow;
        leftBtns.Children.Add(autoBtn); leftBtns.Children.Add(manualBtn); leftBtns.Children.Add(reviewBtn);
        leftBtns.Children.Add(adjBtn); leftBtns.Children.Add(unmatchBtn); leftBtns.Children.Add(delBtn);
        DockPanel.SetDock(leftBtns, Dock.Bottom);
        _entriesGrid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 86));
        _entriesGrid.Columns.Add(BankUiUtil.Col("نوع", "DirText", 85));
        _entriesGrid.Columns.Add(BankUiUtil.Col("مبلغ", "AmountText", 105));
        _entriesGrid.Columns.Add(BankUiUtil.Col("پیگیری", "RefText", 92));
        _entriesGrid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusText", 132));
        _entriesGrid.Columns.Add(BankUiUtil.Col("شرح / یادداشت", "DescText", 130, isStar: true));
        leftDock.Children.Add(leftTitle); leftDock.Children.Add(leftBtns); leftDock.Children.Add(_entriesGrid);
        split.Children.Add(leftDock);

        var rightDock = new DockPanel();
        var rightTitle = new TextBlock { Text = "تراکنش‌های تطبیق‌نشده سیستم", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(rightTitle, Dock.Top);
        _sysGrid.Columns.Add(BankUiUtil.Col("ش. تراکنش", "TxnNo", 70));
        _sysGrid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 85));
        _sysGrid.Columns.Add(BankUiUtil.Col("جهت", "DirText", 78));
        _sysGrid.Columns.Add(BankUiUtil.Col("مبلغ", "AmountText", 105));
        _sysGrid.Columns.Add(BankUiUtil.Col("پیگیری", "RefText", 90));
        _sysGrid.Columns.Add(BankUiUtil.Col("شرح", "Description", 120, isStar: true));
        rightDock.Children.Add(rightTitle); rightDock.Children.Add(_sysGrid);
        Grid.SetColumn(rightDock, 2);
        split.Children.Add(rightDock);

        Grid.SetRow(split, 2);
        root.Children.Add(split);

        var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _summaryText.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_summaryText);
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        Grid.SetColumn(closeBtn, 1);
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        Reload();
    }

    private static TextBlock LblInline(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0), FontSize = 11.5 };

    private int? SelectedAccountId() => _accountCombo.SelectedValue as int?;
    private int? SelectedEntryId() => _entriesGrid.SelectedItem?.GetType().GetProperty("Id")?.GetValue(_entriesGrid.SelectedItem) as int?;
    private int? SelectedSysTxnId() => _sysGrid.SelectedItem?.GetType().GetProperty("Id")?.GetValue(_sysGrid.SelectedItem) as int?;

    private void Reload()
    {
        var accId = SelectedAccountId();
        if (!accId.HasValue) return;
        _entries = _reconService.GetEntries(accId.Value);
        _unmatchedSys = _reconService.GetUnmatchedSystemTransactions(_fiscalYearId, accId.Value);

        _entriesGrid.ItemsSource = _entries.Select(e => new
        {
            e.Id,
            DateText = BankHelper.FormatJalali(e.StatementDate),
            DirText = e.Direction == BankTransactionDirection.In ? "واریز" : "برداشت",
            AmountText = PersianNumberHelper.FormatMoney(e.Amount),
            RefText = e.ReferenceNumber ?? "—",
            StatusText = BankHelper.ReconciliationStatusLabel(e.Status),
            DescText = string.IsNullOrWhiteSpace(e.ReviewedNote) ? e.Description : $"{e.Description} ({e.ReviewedNote})",
        }).ToList();

        _sysGrid.ItemsSource = _unmatchedSys.Select(t => new
        {
            t.Id,
            TxnNo = PersianNumberHelper.ToPersianDigits(t.TransactionNumber.ToString()),
            DateText = BankHelper.FormatJalali(t.Date),
            DirText = t.Direction == BankTransactionDirection.In ? "واریز" : "برداشت",
            AmountText = PersianNumberHelper.FormatMoney(t.Amount),
            RefText = t.ReferenceNumber ?? "—",
            t.Description,
        }).ToList();

        var matched = _entries.Count(e => e.Status == BankReconciliationStatus.Matched);
        var unmatched = _entries.Count(e => e.Status == BankReconciliationStatus.Unmatched);
        var reviewed = _entries.Count(e => e.Status == BankReconciliationStatus.ReviewedDiscrepancy);
        _summaryText.Text = $"تطبیق‌شده: {PersianNumberHelper.ToPersianDigits(matched.ToString())}  |  مغایر: {PersianNumberHelper.ToPersianDigits(unmatched.ToString())}  |  بررسی‌شده: {PersianNumberHelper.ToPersianDigits(reviewed.ToString())}  |  تراکنش‌های تطبیق‌نشده سیستم: {PersianNumberHelper.ToPersianDigits(_unmatchedSys.Count.ToString())}";
    }

    private void OnAddStatementRow(object sender, RoutedEventArgs e)
    {
        var accId = SelectedAccountId();
        if (!accId.HasValue) return;
        var dt = BankUiUtil.ParseJalaliDate(_stmtDateBox.Text);
        if (!dt.HasValue) { MessageBox.Show(this, "تاریخ شمسی نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        if (!BankUiUtil.TryParseMoney(_stmtAmountBox.Text, out var amount) || amount <= 0m)
        {
            MessageBox.Show(this, "مبلغ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dir = (_stmtDirCombo.SelectedItem as ComboBoxItem)?.Tag as BankTransactionDirection? ?? BankTransactionDirection.In;
        try
        {
            _reconService.AddStatementRow(accId.Value, dt.Value, amount, dir, _stmtRefBox.Text, _stmtDescBox.Text, _username);
            _stmtAmountBox.Text = ""; _stmtRefBox.Text = ""; _stmtDescBox.Text = "";
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnAutoMatch(object sender, RoutedEventArgs e)
    {
        var accId = SelectedAccountId();
        if (!accId.HasValue) return;
        try
        {
            var count = _reconService.AutoMatch(_fiscalYearId, accId.Value, dateToleranceDays: 3, username: _username);
            Reload();
            MessageBox.Show(this, $"تعداد {PersianNumberHelper.ToPersianDigits(count.ToString())} ردیف به‌صورت خودکار تطبیق داده شد.", "تطبیق خودکار", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnManualMatch(object sender, RoutedEventArgs e)
    {
        var entryId = SelectedEntryId();
        var sysId = SelectedSysTxnId();
        if (!entryId.HasValue || !sysId.HasValue)
        {
            MessageBox.Show(this, "ابتدا یک ردیف صورت‌حساب و یک تراکنش سیستم را انتخاب کنید.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            _reconService.ManualMatch(entryId.Value, sysId.Value, null, "تطبیق دستی", _username);
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnMarkReviewed(object sender, RoutedEventArgs e)
    {
        var entryId = SelectedEntryId();
        if (!entryId.HasValue) return;
        var note = PromptText("تأیید بررسی اختلاف", "یادداشت یا توضیح علت اختلاف:");
        if (note is null) return;
        try
        {
            _reconService.MarkDiscrepancyReviewed(entryId.Value, note, _username);
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnPostAdjustment(object sender, RoutedEventArgs e)
    {
        var entryId = SelectedEntryId();
        var entry = _entries.FirstOrDefault(x => x.Id == entryId);
        if (entry is null) return;
        var opType = entry.Direction == BankTransactionDirection.In ? BankTransactionType.Receipt : BankTransactionType.Payment;
        var confirm = MessageBox.Show(this,
            $"آیا مطمئن هستید که برای ردیف صورت‌حساب به مبلغ {PersianNumberHelper.FormatMoneyRial(entry.Amount)} یک سند حسابداری واقعی ({BankHelper.TransactionTypeLabel(opType)}) ثبت شود؟",
            "تأیید صدور سند اصلاحی", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;
        try
        {
            var txn = _reconService.PostConfirmedAdjustment(entry.Id, _fiscalYearId, opType, null, null, entry.Description, _username);
            Reload();
            MessageBox.Show(this, $"تراکنش اصلاحی شماره {PersianNumberHelper.ToPersianDigits(txn.TransactionNumber.ToString())} و سند حسابداری متوازن آن ثبت شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnUnmatch(object sender, RoutedEventArgs e)
    {
        var entryId = SelectedEntryId();
        if (!entryId.HasValue) return;
        try { _reconService.Unmatch(entryId.Value, _username); Reload(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnDeleteRow(object sender, RoutedEventArgs e)
    {
        var entryId = SelectedEntryId();
        if (!entryId.HasValue) return;
        if (MessageBox.Show(this, "این ردیف از لیست صورت‌حساب حذف شود؟ (هیچ سند حسابداری تغییر نمی‌کند)", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try { _reconService.DeleteStatementRow(entryId.Value, _username); Reload(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private string? PromptText(string title, string label)
    {
        var w = new Window
        {
            Owner = this, Title = title, Width = 400, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft,
            FontFamily = BankUiUtil.ResolveFont(), ResizeMode = ResizeMode.NoResize,
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 6), FontWeight = FontWeights.SemiBold });
        var tb = new TextBox { MinHeight = 60, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        sp.Children.Add(tb);
        var bs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "تأیید", IsDefault = true, MinWidth = 85, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => w.DialogResult = true;
        var cancel = new Button { Content = "انصراف", IsCancel = true, MinWidth = 80, Style = BankUiUtil.TryStyle("SecondaryButton") };
        bs.Children.Add(ok); bs.Children.Add(cancel); sp.Children.Add(bs);
        w.Content = sp;
        return w.ShowDialog() == true ? tb.Text.Trim() : null;
    }
}

/// <summary>
/// Full bank reporting dialog supporting all 8 required reports with Print & Excel/CSV export.
/// </summary>
public sealed class BankReportsDialog : Window
{
    private readonly BankService _bankService;
    private readonly BankReportService _reportService;
    private readonly PartyService _partyService;
    private readonly CompanyService _companyService;
    private readonly int _fiscalYearId;

    private readonly ComboBox _reportCombo = new() { Width = 235, MinHeight = 30 };
    private readonly ComboBox _bankFilter = new() { Width = 155, MinHeight = 30 };
    private readonly ComboBox _accountFilter = new() { Width = 185, MinHeight = 30 };
    private readonly ComboBox _partyFilter = new() { Width = 175, MinHeight = 30 };
    private readonly TextBox _fromBox = new() { Width = 96, MinHeight = 28 };
    private readonly TextBox _toBox = new() { Width = 96, MinHeight = 28 };
    private readonly DataGrid _grid = new() { AutoGenerateColumns = true, IsReadOnly = true, RowHeight = 32 };
    private readonly TextBlock _footerText = new() { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };

    private string _currentTitle = "گزارش بانکی";
    private string[] _currentHeaders = Array.Empty<string>();
    private List<IReadOnlyList<object?>> _currentExportRows = new();

    public BankReportsDialog(string dbPath, int fiscalYearId, int? initialAccountId = null)
    {
        _bankService = new BankService(dbPath);
        _reportService = new BankReportService(dbPath);
        _partyService = new PartyService(dbPath);
        _companyService = new CompanyService(dbPath);
        _fiscalYearId = fiscalYearId;

        Title = "گزارش‌های بانکی | NovinBin";
        Width = 1140;
        Height = 760;
        MinWidth = 920;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var reportItems = new[]
        {
            (Key: "balances", Label: "۱. مانده تمام حساب‌های بانکی"),
            (Key: "turnover", Label: "۲. گردش حساب بانکی"),
            (Key: "recpay", Label: "۳. دریافت‌ها و پرداخت‌های بانکی"),
            (Key: "transfers", Label: "۴. انتقال بین حساب‌ها"),
            (Key: "daily", Label: "۵. عملیات روزانه بانکی"),
            (Key: "monthly", Label: "۶. عملیات ماهانه بانکی"),
            (Key: "bybank", Label: "۷. گزارش بر اساس بانک و بازه تاریخ"),
            (Key: "byparty", Label: "۸. تراکنش‌های بانکی به تفکیک طرف حساب"),
            (Key: "checks", Label: "۹. چک‌های متصل به حساب بانکی"),
        };
        foreach (var r in reportItems)
            _reportCombo.Items.Add(new ComboBoxItem { Content = r.Label, Tag = r.Key });
        _reportCombo.SelectedIndex = 0;
        _reportCombo.SelectionChanged += (_, _) => RunReport();

        _bankFilter.Items.Add(new ComboBoxItem { Content = "همه بانک‌ها", Tag = null });
        foreach (var b in _bankService.GetBanks(true))
            _bankFilter.Items.Add(new ComboBoxItem { Content = b.Name, Tag = b.Id });
        _bankFilter.SelectedIndex = 0;

        _accountFilter.Items.Add(new ComboBoxItem { Content = "همه حساب‌ها", Tag = null });
        var accs = _bankService.GetBankAccounts(true);
        foreach (var a in accs)
            _accountFilter.Items.Add(new ComboBoxItem { Content = a.Name, Tag = a.Id });
        _accountFilter.SelectedIndex = 0;
        if (initialAccountId.HasValue)
        {
            foreach (ComboBoxItem item in _accountFilter.Items)
            {
                if (item.Tag is int id && id == initialAccountId.Value)
                {
                    _accountFilter.SelectedItem = item;
                    break;
                }
            }
        }

        _partyFilter.Items.Add(new ComboBoxItem { Content = "همه طرف حساب‌ها", Tag = null });
        foreach (var p in _partyService.GetParties())
            _partyFilter.Items.Add(new ComboBoxItem { Content = p.Party.DisplayName, Tag = p.Party.Id });
        _partyFilter.SelectedIndex = 0;

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var bar = new Border { Style = BankUiUtil.TryStyle("SurfacePanel"), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 10) };
        var wp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        wp.Children.Add(Lbl("نوع گزارش:")); wp.Children.Add(_reportCombo);
        wp.Children.Add(Lbl("بانک:")); wp.Children.Add(_bankFilter);
        wp.Children.Add(Lbl("حساب:")); wp.Children.Add(_accountFilter);
        wp.Children.Add(Lbl("طرف حساب:")); wp.Children.Add(_partyFilter);
        wp.Children.Add(Lbl("از تاریخ:")); wp.Children.Add(_fromBox);
        wp.Children.Add(Lbl("تا تاریخ:")); wp.Children.Add(_toBox);
        var runBtn = new Button { Content = "اجرای گزارش", Margin = new Thickness(12, 4, 0, 0), MinHeight = 28 };
        runBtn.Click += (_, _) => RunReport();
        wp.Children.Add(runBtn);
        bar.Child = wp;
        root.Children.Add(bar);

        Grid.SetRow(_grid, 1);
        root.Children.Add(_grid);

        var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(_footerText);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var printBtn = new Button { Content = "پیش‌نمایش و چاپ", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += OnPrint;
        var excelBtn = new Button { Content = "خروجی Excel", Margin = new Thickness(0, 0, 8, 0) };
        excelBtn.Click += OnExportExcel;
        var csvBtn = new Button { Content = "خروجی CSV", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        csvBtn.Click += OnExportCsv;
        var closeBtn = new Button { Content = "بستن", IsCancel = true, Style = BankUiUtil.TryStyle("SecondaryButton"), MinWidth = 85 };
        actions.Children.Add(printBtn); actions.Children.Add(excelBtn); actions.Children.Add(csvBtn); actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        RunReport();
    }

    private static TextBlock Lbl(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 4, 4, 0), FontSize = 11.5 };

    private void RunReport()
    {
        var key = (_reportCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "balances";
        int? bankId = (_bankFilter.SelectedItem as ComboBoxItem)?.Tag as int?;
        int? accId = (_accountFilter.SelectedItem as ComboBoxItem)?.Tag as int?;
        int? partyId = (_partyFilter.SelectedItem as ComboBoxItem)?.Tag as int?;
        var from = BankUiUtil.ParseJalaliDate(_fromBox.Text);
        var to = BankUiUtil.ParseJalaliDate(_toBox.Text);

        _grid.AutoGenerateColumns = false;
        _grid.Columns.Clear();
        _currentExportRows = new List<IReadOnlyList<object?>>();

        switch (key)
        {
            case "balances":
            {
                _currentTitle = "گزارش مانده تمام حساب‌های بانکی";
                var rows = _reportService.GetAllBankBalancesReport(_fiscalYearId, bankId);
                _currentHeaders = new[] { "بانک", "عنوان حساب", "شماره حساب", "اول دوره", "گردش بدهکار", "گردش بستانکار", "موجودی فعلی", "چک پرداختنی در جریان", "قابل برداشت", "وضعیت" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = r.Bank?.Name ?? r.Account.BankName ?? "—",
                    C1 = r.Account.Name,
                    C2 = r.Account.AccountNumber ?? "—",
                    C3 = PersianNumberHelper.FormatMoney(r.OpeningBalance),
                    C4 = PersianNumberHelper.FormatMoney(r.TotalDebit),
                    C5 = PersianNumberHelper.FormatMoney(r.TotalCredit),
                    C6 = PersianNumberHelper.FormatMoney(r.CurrentBalance),
                    C7 = PersianNumberHelper.FormatMoney(r.PendingPayableChecks),
                    C8 = PersianNumberHelper.FormatMoney(r.AvailableBalance),
                    C9 = r.Account.IsActive ? "فعال" : "غیرفعال",
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    r.Bank?.Name ?? r.Account.BankName ?? "—", r.Account.Name, r.Account.AccountNumber ?? "",
                    r.OpeningBalance, r.TotalDebit, r.TotalCredit, r.CurrentBalance, r.PendingPayableChecks, r.AvailableBalance, r.Account.IsActive ? "فعال" : "غیرفعال",
                }).ToList();
                _footerText.Text = $"جمع کل موجودی فعلی: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.CurrentBalance))}  |  جمع قابل برداشت: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.AvailableBalance))}";
                break;
            }
            case "turnover":
            {
                var targetAcc = accId ?? _bankService.GetBankAccounts(true).FirstOrDefault()?.Id;
                if (!targetAcc.HasValue) { _grid.ItemsSource = null; _footerText.Text = "حساب بانکی تعریف نشده است."; return; }
                _currentTitle = "گزارش گردش حساب بانکی";
                var rows = _reportService.GetAccountTurnoverReport(_fiscalYearId, targetAcc.Value, from, to);
                _currentHeaders = new[] { "تاریخ", "ش. سند", "نوع", "طرف حساب", "پیگیری", "واریز", "برداشت", "مانده", "شرح" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = BankHelper.FormatJalali(r.Date),
                    C1 = r.DocNumber > 0 ? r.DocNumber.ToString() : "—",
                    C2 = r.TypeLabel,
                    C3 = r.PartyName ?? r.CounterpartyAccountName ?? "—",
                    C4 = r.ReferenceNumber ?? "—",
                    C5 = PersianNumberHelper.FormatMoney(r.Debit),
                    C6 = PersianNumberHelper.FormatMoney(r.Credit),
                    C7 = PersianNumberHelper.FormatMoney(r.RunningBalance),
                    C8 = r.Description,
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    BankHelper.FormatJalali(r.Date), r.DocNumber, r.TypeLabel, r.PartyName ?? r.CounterpartyAccountName ?? "",
                    r.ReferenceNumber ?? "", r.Debit, r.Credit, r.RunningBalance, r.Description,
                }).ToList();
                _footerText.Text = $"جمع واریز: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.Debit))}  |  جمع برداشت: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.Credit))}";
                break;
            }
            case "recpay":
            {
                _currentTitle = "گزارش دریافت‌ها و پرداخت‌های بانکی";
                var rows = _reportService.GetReceiptsAndPaymentsReport(_fiscalYearId, bankId, accId, from, to);
                _currentHeaders = new[] { "تاریخ", "نوع", "شماره", "بانک", "حساب", "طرف حساب", "پیگیری", "دریافت", "پرداخت", "شرح" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = BankHelper.FormatJalali(r.Date), C1 = r.Kind, C2 = r.Number.ToString(), C3 = r.BankName,
                    C4 = r.AccountName, C5 = r.PartyName ?? "—", C6 = r.ReferenceNumber ?? "—",
                    C7 = PersianNumberHelper.FormatMoney(r.AmountIn), C8 = PersianNumberHelper.FormatMoney(r.AmountOut), C9 = r.Description,
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    BankHelper.FormatJalali(r.Date), r.Kind, r.Number, r.BankName, r.AccountName, r.PartyName ?? "",
                    r.ReferenceNumber ?? "", r.AmountIn, r.AmountOut, r.Description,
                }).ToList();
                _footerText.Text = $"جمع دریافت: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.AmountIn))}  |  جمع پرداخت: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.AmountOut))}";
                break;
            }
            case "transfers":
            {
                _currentTitle = "گزارش انتقال بین حساب‌ها";
                var rows = _reportService.GetTransfersReport(_fiscalYearId, accId, from, to);
                _currentHeaders = new[] { "تاریخ", "ش. تراکنش", "از حساب", "به حساب", "مبلغ", "پیگیری", "ش. سند", "وضعیت", "شرح" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = BankHelper.FormatJalali(r.Date), C1 = r.TransactionNumber.ToString(), C2 = r.FromAccountName, C3 = r.ToAccountName,
                    C4 = PersianNumberHelper.FormatMoney(r.Amount), C5 = r.ReferenceNumber ?? "—", C6 = r.DocumentNumber?.ToString() ?? "—",
                    C7 = r.IsCancelled ? "ابطال‌شده" : "فعال", C8 = r.Description,
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    BankHelper.FormatJalali(r.Date), r.TransactionNumber, r.FromAccountName, r.ToAccountName,
                    r.Amount, r.ReferenceNumber ?? "", r.DocumentNumber, r.IsCancelled ? "ابطال‌شده" : "فعال", r.Description,
                }).ToList();
                _footerText.Text = $"جمع مبلغ انتقال‌های فعال: {PersianNumberHelper.FormatMoneyRial(rows.Where(r => !r.IsCancelled).Sum(r => r.Amount))}";
                break;
            }
            case "daily":
            {
                _currentTitle = "گزارش عملیات روزانه بانکی";
                var rows = _reportService.GetDailySummaryReport(_fiscalYearId, accId, from, to);
                _currentHeaders = new[] { "تاریخ", "تعداد تراکنش", "جمع واریز", "جمع برداشت", "خالص روز" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = r.DateText, C1 = r.Count.ToString(), C2 = PersianNumberHelper.FormatMoney(r.TotalIn),
                    C3 = PersianNumberHelper.FormatMoney(r.TotalOut), C4 = PersianNumberHelper.FormatMoney(r.Net),
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[] { r.DateText, r.Count, r.TotalIn, r.TotalOut, r.Net }).ToList();
                _footerText.Text = $"جمع خالص دوره: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.Net))}";
                break;
            }
            case "monthly":
            {
                _currentTitle = "گزارش عملیات ماهانه بانکی";
                var rows = _reportService.GetMonthlySummaryReport(_fiscalYearId, accId, from, to);
                _currentHeaders = new[] { "ماه / سال", "تعداد تراکنش", "جمع واریز", "جمع برداشت", "خالص ماه" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = r.PeriodLabel, C1 = r.Count.ToString(), C2 = PersianNumberHelper.FormatMoney(r.TotalIn),
                    C3 = PersianNumberHelper.FormatMoney(r.TotalOut), C4 = PersianNumberHelper.FormatMoney(r.Net),
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[] { r.PeriodLabel, r.Count, r.TotalIn, r.TotalOut, r.Net }).ToList();
                _footerText.Text = $"جمع خالص کل: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.Net))}";
                break;
            }
            case "bybank":
            case "byparty":
            {
                var isParty = key == "byparty";
                _currentTitle = isParty ? "تراکنش‌های بانکی به تفکیک طرف حساب" : "عملیات بانکی بر اساس بانک و بازه تاریخ";
                var rows = isParty
                    ? _reportService.GetByPartyReport(_fiscalYearId, partyId, from, to)
                    : _reportService.GetByBankReport(_fiscalYearId, bankId, from, to);
                _currentHeaders = new[] { "تاریخ", "ش. تراکنش", "بانک", "حساب", "نوع", "طرف حساب", "مبلغ", "پیگیری", "وضعیت", "شرح" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = BankHelper.FormatJalali(r.Transaction.Date), C1 = r.Transaction.TransactionNumber.ToString(),
                    C2 = r.BankName, C3 = r.AccountName, C4 = r.TypeLabel, C5 = r.PartyName ?? "—",
                    C6 = PersianNumberHelper.FormatMoney(r.Transaction.Amount), C7 = r.Transaction.ReferenceNumber ?? "—",
                    C8 = r.Transaction.IsCancelled ? "ابطال‌شده" : "فعال", C9 = r.Transaction.Description,
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    BankHelper.FormatJalali(r.Transaction.Date), r.Transaction.TransactionNumber, r.BankName, r.AccountName,
                    r.TypeLabel, r.PartyName ?? "", r.Transaction.Amount, r.Transaction.ReferenceNumber ?? "",
                    r.Transaction.IsCancelled ? "ابطال‌شده" : "فعال", r.Transaction.Description,
                }).ToList();
                _footerText.Text = $"تعداد تراکنش: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())}  |  جمع مبالغ فعال: {PersianNumberHelper.FormatMoneyRial(rows.Where(r => !r.Transaction.IsCancelled).Sum(r => r.Transaction.Amount))}";
                break;
            }
            case "checks":
            {
                _currentTitle = "چک‌های متصل به حساب بانکی";
                var rows = _reportService.GetBankChecksReport(_fiscalYearId, accId, from, to);
                _currentHeaders = new[] { "شماره چک", "حساب بانکی", "نوع", "طرف حساب", "مبلغ", "سررسید", "وضعیت", "تعداد تغییرات وضعیت" };
                AddCols(_currentHeaders);
                _grid.ItemsSource = rows.Select(r => new
                {
                    C0 = r.Check.CheckNumber, C1 = r.BankAccountName, C2 = r.TypeLabel, C3 = r.PartyName,
                    C4 = PersianNumberHelper.FormatMoney(r.Check.Amount), C5 = BankHelper.FormatJalali(r.Check.DueDate),
                    C6 = r.StatusLabel, C7 = r.HistoryCount.ToString(),
                }).ToList();
                _currentExportRows = rows.Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    r.Check.CheckNumber, r.BankAccountName, r.TypeLabel, r.PartyName, r.Check.Amount,
                    BankHelper.FormatJalali(r.Check.DueDate), r.StatusLabel, r.HistoryCount,
                }).ToList();
                _footerText.Text = $"جمع مبلغ چک‌ها: {PersianNumberHelper.FormatMoneyRial(rows.Sum(r => r.Check.Amount))}";
                break;
            }
        }
    }

    private void AddCols(IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
            _grid.Columns.Add(BankUiUtil.Col(headers[i], $"C{i}", i == headers.Count - 1 ? 150 : 110, isStar: i == headers.Count - 1));
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        var company = _companyService.GetCompany();
        var strRows = _currentExportRows.Select(r => (IReadOnlyList<string>)r.Select(v =>
            v is decimal d ? PersianNumberHelper.FormatMoney(d) : v?.ToString() ?? "—").ToList()).ToList();
        BankPrintHelper.ShowTableReportPreview(this, company, _currentTitle, "", _currentHeaders, strRows, _footerText.Text);
    }

    private void OnExportExcel(object sender, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "ذخیره خروجی Excel",
            Filter = "فایل Excel (*.xls)|*.xls",
            FileName = $"{_currentTitle.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.xls",
        };
        if (sfd.ShowDialog() != true) return;
        try
        {
            BankExcelExporter.ExportToExcelXml(sfd.FileName, _currentTitle, _currentHeaders, _currentExportRows);
            MessageBox.Show(this, "خروجی Excel با موفقیت ذخیره شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnExportCsv(object sender, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "ذخیره خروجی CSV",
            Filter = "فایل CSV (*.csv)|*.csv",
            FileName = $"{_currentTitle.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd}.csv",
        };
        if (sfd.ShowDialog() != true) return;
        try
        {
            BankExcelExporter.ExportToCsv(sfd.FileName, _currentHeaders, _currentExportRows);
            MessageBox.Show(this, "خروجی CSV با موفقیت ذخیره شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
}

/// <summary>
/// Shows full lifecycle status history for a check.
/// </summary>
public sealed class CheckStatusHistoryDialog : Window
{
    public CheckStatusHistoryDialog(Check check, List<CheckStatusHistory> history)
    {
        Title = $"تاریخچه وضعیت چک شماره {check.CheckNumber} | NovinBin";
        Width = 760;
        Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        root.Children.Add(new TextBlock
        {
            Text = $"چک {(check.Type == CheckType.Received ? "دریافتی" : "پرداختنی")} شماره {check.CheckNumber} — مبلغ: {PersianNumberHelper.FormatMoneyRial(check.Amount)} — وضعیت فعلی: {BankHelper.CheckStatusLabel(check.Status)}",
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 10),
        });

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
        grid.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 92));
        grid.Columns.Add(BankUiUtil.Col("از وضعیت", "FromText", 125));
        grid.Columns.Add(BankUiUtil.Col("به وضعیت", "ToText", 130));
        grid.Columns.Add(BankUiUtil.Col("حساب بانکی", "AccountText", 130));
        grid.Columns.Add(BankUiUtil.Col("شرح", "Description", 160, isStar: true));
        grid.ItemsSource = history.Select(h => new
        {
            DateText = BankHelper.FormatJalali(h.Date),
            FromText = h.FromStatus.HasValue ? BankHelper.CheckStatusLabel(h.FromStatus.Value) : "ثبت اولیه",
            ToText = BankHelper.CheckStatusLabel(h.ToStatus),
            AccountText = h.TreasuryAccount?.Name ?? "—",
            h.Description,
        }).ToList();
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var close = new Button { Content = "بستن", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 90, Margin = new Thickness(0, 10, 0, 0), Style = BankUiUtil.TryStyle("SecondaryButton") };
        Grid.SetRow(close, 2);
        root.Children.Add(close);
        Content = root;
    }
}
