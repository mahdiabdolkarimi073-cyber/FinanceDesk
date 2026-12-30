using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class ExpenseCategoryManageDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly ExpenseSheetService _svc;
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
    private readonly TextBox _nameBox = new() { MinWidth = 180 };
    private readonly ComboBox _ledgerBox = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBox _descBox = new() { MinWidth = 180 };
    private readonly CheckBox _activeBox = new() { Content = "فعال", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private int? _editingId;

    public bool HasChanges { get; private set; }

    public ExpenseCategoryManageDialog(string dbPath, int fiscalYearId)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _svc = new ExpenseSheetService(dbPath);

        Title = "مدیریت انواع هزینه | NovinBin";
        Width = 780;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        _grid.Columns.Add(BankUiUtil.Col("عنوان نوع هزینه", "Name", 180, true));
        _grid.Columns.Add(BankUiUtil.Col("حساب معین", "LedgerLabel", 200));
        _grid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusLabel", 80));
        _grid.Columns.Add(BankUiUtil.Col("توضیحات", "Description", 160));
        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedItem is CatVm vm)
            {
                _editingId = vm.Entity.Id;
                _nameBox.Text = vm.Entity.Name;
                _descBox.Text = vm.Entity.Description ?? "";
                _activeBox.IsChecked = vm.Entity.IsActive;
                foreach (var item in _ledgerBox.Items)
                    if (item is VoucherComboOption<Account> o && o.Value.Id == vm.Entity.LedgerAccountId)
                        _ledgerBox.SelectedItem = item;
            }
        };

        var accounts = new AccountService(dbPath).GetAll(fiscalYearId)
            .Where(a => !a.IsGroup && (a.Type == AccountType.Expense || a.Code.StartsWith("5")))
            .OrderBy(a => a.Code).ToList();
        foreach (var a in accounts)
            _ledgerBox.Items.Add(new VoucherComboOption<Account> { Value = a, Label = $"{a.Code} — {a.Name}" });
        var defAcc = _ledgerBox.Items.OfType<VoucherComboOption<Account>>().FirstOrDefault(o => o.Value.Code == "5200");
        if (defAcc is not null) _ledgerBox.SelectedItem = defAcc;
        else if (_ledgerBox.Items.Count > 0) _ledgerBox.SelectedIndex = 0;

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var form = new Border { Background = Brushes.White, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10) };
        var wp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        wp.Children.Add(new TextBlock { Text = "عنوان:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _nameBox.Margin = new Thickness(0, 0, 12, 6);
        wp.Children.Add(_nameBox);
        wp.Children.Add(new TextBlock { Text = "حساب معین:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _ledgerBox.Margin = new Thickness(0, 0, 12, 6);
        wp.Children.Add(_ledgerBox);
        wp.Children.Add(new TextBlock { Text = "توضیحات:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _descBox.Margin = new Thickness(0, 0, 12, 6);
        wp.Children.Add(_descBox);
        _activeBox.Margin = new Thickness(0, 0, 12, 6);
        wp.Children.Add(_activeBox);

        var saveBtn = new Button { Content = "ذخیره نوع هزینه", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 6), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)), Foreground = Brushes.White };
        saveBtn.Click += OnSave;
        wp.Children.Add(saveBtn);

        var newBtn = new Button { Content = "جدید", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 6) };
        newBtn.Click += (_, _) => { _editingId = null; _nameBox.Text = ""; _descBox.Text = ""; _activeBox.IsChecked = true; _grid.SelectedItem = null; };
        wp.Children.Add(newBtn);

        var delBtn = new Button { Content = "حذف انتخاب‌شده", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 0, 6) };
        delBtn.Click += OnDelete;
        wp.Children.Add(delBtn);

        form.Child = wp;
        Grid.SetRow(form, 0);
        root.Children.Add(form);

        Grid.SetRow(_grid, 1);
        root.Children.Add(_grid);

        var closeBtn = new Button { Content = "بستن", Width = 100, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(10, 5, 10, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        Grid.SetRow(closeBtn, 2);
        root.Children.Add(closeBtn);

        Content = root;
        Reload();
    }

    private void Reload()
    {
        var list = _svc.GetCategories(includeInactive: true)
            .Select(c => new CatVm(c, $"{c.LedgerAccount?.Code} — {c.LedgerAccount?.Name}", c.IsActive ? "فعال" : "غیرفعال", c.Description ?? "—"))
            .ToList();
        _grid.ItemsSource = list;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            var ledgerId = (_ledgerBox.SelectedItem as VoucherComboOption<Account>)?.Value.Id;
            _svc.UpsertCategory(_fiscalYearId, _editingId, _nameBox.Text, ledgerId, _descBox.Text, _activeBox.IsChecked == true);
            HasChanges = true;
            _editingId = null;
            _nameBox.Text = "";
            _descBox.Text = "";
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not CatVm vm) return;
        if (MessageBox.Show(this, $"آیا نوع هزینه «{vm.Entity.Name}» حذف شود؟", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            _svc.DeleteCategory(vm.Entity.Id);
            HasChanges = true;
            _editingId = null;
            Reload();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private sealed record CatVm(ExpenseCategory Entity, string LedgerLabel, string StatusLabel, string Description)
    {
        public string Name => Entity.Name;
    }
}

public sealed class ExpenseSheetDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly Expense? _editing;
    private readonly ExpenseSheetService _svc;

    private readonly TextBox _numberBox = new() { IsReadOnly = true, Width = 90, TextAlignment = TextAlignment.Center };
    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _catBox = new() { DisplayMemberPath = "Label", MinWidth = 200 };
    private readonly ComboBox _partyBox = new() { DisplayMemberPath = "Label", MinWidth = 210 };
    private readonly TextBox _refBox = new() { Width = 140 };
    private readonly TextBox _descBox = new() { MinHeight = 36, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _notesBox = new() { MinHeight = 34, TextWrapping = TextWrapping.Wrap };

    // Multi-method payment lines
    private readonly List<ExpLineVm> _lines = new();
    private readonly DataGrid _linesGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32, MinHeight = 140 };
    private readonly TextBox _cashAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _cashAccBox = new() { DisplayMemberPath = "Label", MinWidth = 190 };
    private readonly TextBox _bankAmtBox = new() { Width = 140, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _bankAccBox = new() { DisplayMemberPath = "Label", MinWidth = 190 };
    private readonly TextBox _bankRefBox = new() { Width = 130 };
    private readonly TextBox _chkAmtBox = new() { Width = 130, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _chkBankAccBox = new() { DisplayMemberPath = "Label", MinWidth = 180 };
    private readonly TextBox _chkNumBox = new() { Width = 120 };
    private readonly TextBox _chkSayadBox = new() { Width = 145 };
    private readonly TextBox _chkDueBox = new() { Width = 110, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _totalText = new() { FontSize = 13.5, FontWeight = FontWeights.Bold };

    public Expense? SavedExpense { get; private set; }

    public ExpenseSheetDialog(string dbPath, int fiscalYearId, string username, Expense? editing = null)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _editing = editing;
        _svc = new ExpenseSheetService(dbPath);

        Title = editing is null ? "ثبت صورت هزینه جدید | NovinBin" : $"ویرایش صورت هزینه #{editing.ExpenseNumber} | NovinBin";
        Width = 980;
        Height = 700;
        MinWidth = 840;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        BankUiUtil.AttachMoneyFormatter(_cashAmtBox);
        BankUiUtil.AttachMoneyFormatter(_bankAmtBox);
        BankUiUtil.AttachMoneyFormatter(_chkAmtBox);

        LoadLookups();
        BuildUi();
        if (editing is not null) PopulateExisting(editing.Id);
        RefreshLines();
    }

    private void LoadLookups()
    {
        _numberBox.Text = (_editing?.ExpenseNumber ?? _svc.GetNextExpenseNumber()).ToString();
        _dateBox.Text = BankUiUtil.ToJalaliInput(_editing?.Date ?? DateTime.Today);
        _chkDueBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today.AddDays(30));

        _catBox.Items.Clear();
        foreach (var c in _svc.GetCategories(includeInactive: false))
            _catBox.Items.Add(new VoucherComboOption<ExpenseCategory> { Value = c, Label = c.Name });
        if (_catBox.Items.Count > 0) _catBox.SelectedIndex = 0;

        _partyBox.Items.Clear();
        _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = null, Label = "— بدون طرف حساب —" });
        foreach (var p in new PartyService(_dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(x => x.DisplayName))
            _partyBox.Items.Add(new VoucherComboOption<Party?> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        _partyBox.SelectedIndex = 0;

        var accounts = new TreasuryService(_dbPath).GetAccounts().Where(t => t.IsActive).OrderBy(t => t.Name).ToList();
        foreach (var a in accounts.Where(x => x.Type == TreasuryAccountType.Cash))
            _cashAccBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = a.Name });
        if (_cashAccBox.Items.Count > 0) _cashAccBox.SelectedIndex = 0;

        foreach (var a in accounts.Where(x => x.Type == TreasuryAccountType.Bank))
        {
            _bankAccBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = a.Name });
            _chkBankAccBox.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = a.Name });
        }
        if (_bankAccBox.Items.Count > 0) _bankAccBox.SelectedIndex = 0;
        if (_chkBankAccBox.Items.Count > 0) _chkBankAccBox.SelectedIndex = 0;
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var stack = new StackPanel();
        var hdrGroup = new GroupBox { Header = "اطلاعات پایه صورت هزینه", Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8) };
        var wp1 = new WrapPanel();
        wp1.Children.Add(Labeled("شماره:", _numberBox));
        wp1.Children.Add(Labeled("تاریخ شمسی:", _dateBox));
        wp1.Children.Add(Labeled("نوع هزینه:", _catBox));
        wp1.Children.Add(Labeled("طرف حساب (اختیاری):", _partyBox));
        wp1.Children.Add(Labeled("شماره مرجع/فاکتور:", _refBox));
        hdrGroup.Content = wp1;
        stack.Children.Add(hdrGroup);

        var tabs = new TabControl { Margin = new Thickness(0, 0, 0, 8) };
        var cashPanel = new WrapPanel { Margin = new Thickness(8) };
        cashPanel.Children.Add(Labeled("صندوق:", _cashAccBox));
        cashPanel.Children.Add(Labeled("مبلغ نقد (ریال):", _cashAmtBox));
        var addCashBtn = new Button { Content = "+ افزودن پرداخت نقدی", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 14, 0, 0) };
        addCashBtn.Click += OnAddCash;
        cashPanel.Children.Add(addCashBtn);
        tabs.Items.Add(new TabItem { Header = "نقدی (صندوق)", Content = cashPanel });

        var bankPanel = new WrapPanel { Margin = new Thickness(8) };
        bankPanel.Children.Add(Labeled("حساب بانکی:", _bankAccBox));
        bankPanel.Children.Add(Labeled("شماره پیگیری:", _bankRefBox));
        bankPanel.Children.Add(Labeled("مبلغ بانکی (ریال):", _bankAmtBox));
        var addBankBtn = new Button { Content = "+ افزودن پرداخت بانکی", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 14, 0, 0) };
        addBankBtn.Click += OnAddBank;
        bankPanel.Children.Add(addBankBtn);
        tabs.Items.Add(new TabItem { Header = "حواله / کارت بانکی", Content = bankPanel });

        var chkPanel = new WrapPanel { Margin = new Thickness(8) };
        chkPanel.Children.Add(Labeled("حساب بانکی چک:", _chkBankAccBox));
        chkPanel.Children.Add(Labeled("شماره چک:", _chkNumBox));
        chkPanel.Children.Add(Labeled("شناسه صیاد (اختیاری):", _chkSayadBox));
        chkPanel.Children.Add(Labeled("سررسید (شمسی):", _chkDueBox));
        chkPanel.Children.Add(Labeled("مبلغ چک (ریال):", _chkAmtBox));
        var addChkBtn = new Button { Content = "+ افزودن چک پرداختی", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 14, 0, 0) };
        addChkBtn.Click += OnAddCheck;
        chkPanel.Children.Add(addChkBtn);
        tabs.Items.Add(new TabItem { Header = "چک پرداختی", Content = chkPanel });
        stack.Children.Add(tabs);

        _linesGrid.Columns.Add(BankUiUtil.Col("روش", "MethodLabel", 110));
        _linesGrid.Columns.Add(BankUiUtil.Col("حساب / بانک", "AccountLabel", 180, true));
        _linesGrid.Columns.Add(BankUiUtil.Col("شماره چک / پیگیری", "Reference", 130));
        _linesGrid.Columns.Add(BankUiUtil.Col("سررسید", "DueDateText", 100));
        _linesGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 130));

        var linesGroup = new GroupBox { Header = "اقلام پرداخت ثبت‌شده", Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
        var lg = new DockPanel();
        var remBtn = new Button { Content = "حذف ردیف انتخاب‌شده", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
        remBtn.Click += (_, _) => { if (_linesGrid.SelectedItem is ExpLineVm vm) { _lines.Remove(vm); RefreshLines(); } };
        DockPanel.SetDock(remBtn, Dock.Bottom);
        lg.Children.Add(remBtn);
        lg.Children.Add(_linesGrid);
        linesGroup.Content = lg;
        stack.Children.Add(linesGroup);

        var noteGroup = new GroupBox { Header = "شرح و توضیحات", Padding = new Thickness(8) };
        var np = new StackPanel();
        np.Children.Add(new TextBlock { Text = "شرح هزینه:" });
        np.Children.Add(_descBox);
        np.Children.Add(new TextBlock { Text = "یادداشت تکمیلی:", Margin = new Thickness(0, 6, 0, 0) });
        np.Children.Add(_notesBox);
        noteGroup.Content = np;
        stack.Children.Add(noteGroup);

        var sc = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(sc, 0);
        root.Children.Add(sc);

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        _totalText.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_totalText);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var saveBtn = new Button { Content = "ذخیره و ثبت سند حسابداری", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        DockPanel.SetDock(btns, Dock.Left);
        footer.Children.Add(btns);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);
        Content = root;
    }

    private void PopulateExisting(int expenseId)
    {
        var d = _svc.GetDetails(expenseId);
        _descBox.Text = d.Expense.Description;
        _refBox.Text = d.Expense.ReferenceNumber ?? "";
        _notesBox.Text = d.Expense.Notes ?? "";
        foreach (var item in _catBox.Items)
            if (item is VoucherComboOption<ExpenseCategory> o && o.Value.Id == d.Expense.CategoryId) _catBox.SelectedItem = item;
        foreach (var item in _partyBox.Items)
            if (item is VoucherComboOption<Party?> o && o.Value?.Id == d.Expense.PartyId) _partyBox.SelectedItem = item;
        _lines.Clear();
        foreach (var l in d.Lines)
        {
            var accName = l.TreasuryAccountId.HasValue && d.AccountNames.TryGetValue(l.TreasuryAccountId.Value, out var n) ? n : "—";
            _lines.Add(new ExpLineVm
            {
                Input = new ExpensePaymentLineInput(l.Method, l.Amount, l.TreasuryAccountId, l.ReferenceNumber, l.BankName, l.BranchName, null, null, l.DueDate, l.ReferenceNumber, l.Description),
                AccountLabel = accName,
            });
        }
    }

    private void OnAddCash(object sender, RoutedEventArgs e)
    {
        if (_cashAccBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc) { MessageBox.Show(this, "صندوقی انتخاب نشده است."); return; }
        if (!BankUiUtil.TryParseMoney(_cashAmtBox.Text, out var amt) || amt <= 0m) { MessageBox.Show(this, "مبلغ نقد معتبر وارد کنید."); return; }
        _lines.Add(new ExpLineVm { Input = new ExpensePaymentLineInput(VoucherMethodKind.Cash, amt, acc.Value.Id), AccountLabel = acc.Value.Name });
        _cashAmtBox.Text = "";
        RefreshLines();
    }

    private void OnAddBank(object sender, RoutedEventArgs e)
    {
        if (_bankAccBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc) { MessageBox.Show(this, "حساب بانکی انتخاب نشده است."); return; }
        if (!BankUiUtil.TryParseMoney(_bankAmtBox.Text, out var amt) || amt <= 0m) { MessageBox.Show(this, "مبلغ بانکی معتبر وارد کنید."); return; }
        _lines.Add(new ExpLineVm { Input = new ExpensePaymentLineInput(VoucherMethodKind.BankTransfer, amt, acc.Value.Id, ReferenceNumber: _bankRefBox.Text.Trim()), AccountLabel = acc.Value.Name });
        _bankAmtBox.Text = "";
        _bankRefBox.Text = "";
        RefreshLines();
    }

    private void OnAddCheck(object sender, RoutedEventArgs e)
    {
        if (_chkBankAccBox.SelectedItem is not VoucherComboOption<TreasuryAccount> acc) { MessageBox.Show(this, "حساب بانکی چک انتخاب نشده است."); return; }
        if (!BankUiUtil.TryParseMoney(_chkAmtBox.Text, out var amt) || amt <= 0m) { MessageBox.Show(this, "مبلغ چک معتبر وارد کنید."); return; }
        if (string.IsNullOrWhiteSpace(_chkNumBox.Text)) { MessageBox.Show(this, "شماره چک الزامی است."); return; }
        var due = BankUiUtil.ParseJalaliDate(_chkDueBox.Text) ?? DateTime.Today.AddDays(30);
        _lines.Add(new ExpLineVm
        {
            Input = new ExpensePaymentLineInput(VoucherMethodKind.Check, amt, acc.Value.Id,
                CheckNumber: _chkNumBox.Text.Trim(), BankName: acc.Value.BankName ?? acc.Value.Name,
                SayadId: string.IsNullOrWhiteSpace(_chkSayadBox.Text) ? null : _chkSayadBox.Text.Trim(),
                DueDate: due, ReferenceNumber: _chkNumBox.Text.Trim()),
            AccountLabel = acc.Value.Name,
        });
        _chkAmtBox.Text = "";
        _chkNumBox.Text = "";
        _chkSayadBox.Text = "";
        RefreshLines();
    }

    private void RefreshLines()
    {
        _linesGrid.ItemsSource = null;
        _linesGrid.ItemsSource = _lines;
        _totalText.Text = $"جمع کل صورت هزینه: {PersianNumberHelper.FormatMoneyRial(_lines.Sum(l => l.Input.Amount))}";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_catBox.SelectedItem is not VoucherComboOption<ExpenseCategory> cat)
                throw new InvalidOperationException("ابتدا یک نوع هزینه انتخاب کنید (یا از دکمه مدیریت انواع هزینه تعریف نمایید).");
            var date = BankUiUtil.ParseJalaliDate(_dateBox.Text)
                ?? throw new InvalidOperationException("تاریخ شمسی معتبر نیست (مثال: ۱۴۰۳/۱۰/۰۱).");
            var partyId = (_partyBox.SelectedItem as VoucherComboOption<Party?>)?.Value?.Id;
            var req = new ExpenseSheetRequest(
                _fiscalYearId, date, cat.Value.Id, partyId,
                _descBox.Text, _refBox.Text, _notesBox.Text,
                _lines.Select(l => l.Input).ToList(), _username);
            SavedExpense = _editing is null ? _svc.Create(req) : _svc.Update(_editing.Id, req);
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در ثبت صورت هزینه", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static StackPanel Labeled(string text, FrameworkElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 12, 6) };
        sp.Children.Add(new TextBlock { Text = text, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(control);
        return sp;
    }

    private sealed class ExpLineVm
    {
        public required ExpensePaymentLineInput Input { get; init; }
        public string AccountLabel { get; init; } = "—";
        public string MethodLabel => VoucherLabels.Method(Input.Method);
        public string Reference => Input.ReferenceNumber ?? Input.CheckNumber ?? "—";
        public string DueDateText => Input.DueDate.HasValue ? BankHelper.FormatJalali(Input.DueDate.Value) : "—";
        public string AmountText => PersianNumberHelper.FormatMoney(Input.Amount);
    }
}

public sealed class ExpenseDetailsDialog : Window
{
    public ExpenseDetailsDialog(Company company, ExpenseSheetDetails details)
    {
        Title = $"جزئیات صورت هزینه #{details.Expense.ExpenseNumber} | NovinBin";
        Width = 760;
        Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var e = details.Expense;
        var info = new TextBlock
        {
            Text = $"شماره: {PersianNumberHelper.ToPersianDigits(e.ExpenseNumber.ToString())}   |   تاریخ: {BankHelper.FormatJalali(e.Date)}   |   نوع: {details.CategoryName}   |   طرف حساب: {details.PartyName}\nمبلغ کل: {PersianNumberHelper.FormatMoneyRial(e.Amount)}   |   وضعیت: {(e.IsCancelled ? "ابطال‌شده" : "تأییدشده")}   |   شرح: {e.Description}",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), FontWeight = FontWeights.SemiBold,
        };
        Grid.SetRow(info, 0);
        root.Children.Add(info);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
        grid.Columns.Add(BankUiUtil.Col("روش پرداخت", "Method", 120));
        grid.Columns.Add(BankUiUtil.Col("حساب", "Account", 180, true));
        grid.Columns.Add(BankUiUtil.Col("شماره پیگیری/چک", "Ref", 130));
        grid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "Amount", 130));
        grid.ItemsSource = details.Lines.Select(l => new
        {
            Method = VoucherLabels.Method(l.Method),
            Account = l.TreasuryAccountId.HasValue && details.AccountNames.TryGetValue(l.TreasuryAccountId.Value, out var n) ? n : "—",
            Ref = l.ReferenceNumber ?? "—",
            Amount = PersianNumberHelper.FormatMoney(l.Amount),
        }).ToList();
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var printBtn = new Button { Content = "چاپ / پیش‌نمایش", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) => DashtModulePrintHelper.PrintExpenseSheet(this, company, details);
        var closeBtn = new Button { Content = "بستن", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        btns.Children.Add(printBtn);
        btns.Children.Add(closeBtn);
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);
        Content = root;
    }
}

public sealed class ExpenseReportDialog : Window
{
    public ExpenseReportDialog(Company company, ExpenseReportResult report, string filterSummary)
    {
        Title = "گزارش تحلیلی صورت هزینه‌ها | NovinBin";
        Width = 900;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var hdr = new TextBlock
        {
            Text = $"{filterSummary}   |   تعداد: {PersianNumberHelper.ToPersianDigits(report.TotalCount.ToString())}   |   جمع کل: {PersianNumberHelper.FormatMoneyRial(report.TotalAmount)}",
            FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8),
        };
        Grid.SetRow(hdr, 0);
        root.Children.Add(hdr);

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "بر اساس نوع هزینه", Content = MakeBucketGrid(report.ByCategory) });
        tabs.Items.Add(new TabItem { Header = "بر اساس طرف حساب", Content = MakeBucketGrid(report.ByParty) });
        tabs.Items.Add(new TabItem { Header = "بر اساس حساب پرداخت", Content = MakeBucketGrid(report.ByAccount) });
        Grid.SetRow(tabs, 1);
        root.Children.Add(tabs);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var printBtn = new Button { Content = "چاپ گزارش", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) => DashtModulePrintHelper.PrintExpenseReport(this, company, report, filterSummary);
        var closeBtn = new Button { Content = "بستن", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        btns.Children.Add(printBtn);
        btns.Children.Add(closeBtn);
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);
        Content = root;
    }

    private static DataGrid MakeBucketGrid(List<ExpenseReportBucket> items)
    {
        var g = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
        g.Columns.Add(BankUiUtil.Col("عنوان", "Label", 260, true));
        g.Columns.Add(BankUiUtil.Col("تعداد", "CountText", 90));
        g.Columns.Add(BankUiUtil.Col("جمع مبلغ (ریال)", "TotalText", 160));
        g.ItemsSource = items.Select(b => new { b.Label, CountText = PersianNumberHelper.ToPersianDigits(b.Count.ToString()), TotalText = PersianNumberHelper.FormatMoney(b.TotalAmount) }).ToList();
        return g;
    }
}

public sealed class AccountOffsetDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly AccountOffsetService _svc;

    private readonly TextBox _dateBox = new() { Width = 115, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _party1Box = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly ComboBox _party2Box = new() { DisplayMemberPath = "Label", MinWidth = 220 };
    private readonly TextBlock _p1BalText = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
    private readonly TextBlock _p2BalText = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
    private readonly DataGrid _p1Grid = new() { AutoGenerateColumns = false, RowHeight = 30, MinHeight = 140 };
    private readonly DataGrid _p2Grid = new() { AutoGenerateColumns = false, RowHeight = 30, MinHeight = 140 };
    private readonly TextBox _amountBox = new() { Width = 160, TextAlignment = TextAlignment.Center };
    private readonly TextBox _descBox = new() { MinHeight = 36, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _previewText = new() { FontWeight = FontWeights.Bold, Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)) };

    private List<OffsetTargetVm> _p1Targets = new();
    private List<OffsetTargetVm> _p2Targets = new();
    private bool _loading;

    public AccountOffset? SavedOffset { get; private set; }

    public AccountOffsetDialog(string dbPath, int fiscalYearId, string username)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _svc = new AccountOffsetService(dbPath);

        Title = "ثبت سند تهاتر حساب‌ها | NovinBin";
        Width = 1040;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        BankUiUtil.AttachMoneyFormatter(_amountBox);
        _amountBox.TextChanged += (_, _) => UpdatePreview();
        _dateBox.Text = BankUiUtil.ToJalaliInput(DateTime.Today);

        _loading = true;
        var parties = new PartyService(dbPath).GetParties(isActive: true).Select(r => r.Party).OrderBy(p => p.DisplayName).ToList();
        foreach (var p in parties)
        {
            _party1Box.Items.Add(new VoucherComboOption<Party> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
            _party2Box.Items.Add(new VoucherComboOption<Party> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        }
        _party1Box.SelectionChanged += (_, _) => { if (!_loading) ReloadPartyOne(); };
        _party2Box.SelectionChanged += (_, _) => { if (!_loading) ReloadPartyTwo(); };
        _loading = false;

        BuildTargetGrid(_p1Grid);
        BuildTargetGrid(_p2Grid);

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        top.Children.Add(new TextBlock { Text = "تاریخ شمسی:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _dateBox.Margin = new Thickness(0, 0, 16, 0);
        top.Children.Add(_dateBox);
        top.Children.Add(new TextBlock { Text = "طرف اول (کاهش مطالبه / بستانکار):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _party1Box.Margin = new Thickness(0, 0, 16, 0);
        top.Children.Add(_party1Box);
        top.Children.Add(new TextBlock { Text = "طرف دوم (کاهش بدهی / بدهکار):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        top.Children.Add(_party2Box);
        Grid.SetRow(top, 0);
        root.Children.Add(top);

        var mid = new Grid();
        mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var g1 = new GroupBox { Header = "اسناد باز طرف اول", Padding = new Thickness(6) };
        var d1 = new DockPanel();
        DockPanel.SetDock(_p1BalText, Dock.Top);
        d1.Children.Add(_p1BalText);
        d1.Children.Add(_p1Grid);
        g1.Content = d1;
        Grid.SetColumn(g1, 0);
        mid.Children.Add(g1);

        var g2 = new GroupBox { Header = "اسناد باز طرف دوم", Padding = new Thickness(6) };
        var d2 = new DockPanel();
        DockPanel.SetDock(_p2BalText, Dock.Top);
        d2.Children.Add(_p2BalText);
        d2.Children.Add(_p2Grid);
        g2.Content = d2;
        Grid.SetColumn(g2, 2);
        mid.Children.Add(g2);

        Grid.SetRow(mid, 1);
        root.Children.Add(mid);

        var bottom = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        var calcRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        calcRow.Children.Add(new TextBlock { Text = "مبلغ تهاتر (ریال):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _amountBox.Margin = new Thickness(0, 0, 10, 0);
        calcRow.Children.Add(_amountBox);
        var autoBtn = new Button { Content = "محاسبه خودکار مبلغ مشترک", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 12, 0) };
        autoBtn.Click += OnAutoCompute;
        calcRow.Children.Add(autoBtn);
        _previewText.VerticalAlignment = VerticalAlignment.Center;
        calcRow.Children.Add(_previewText);
        bottom.Children.Add(calcRow);

        bottom.Children.Add(new TextBlock { Text = "شرح سند تهاتر:" });
        bottom.Children.Add(_descBox);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
        var saveBtn = new Button { Content = "تأیید و ثبت سند تهاتر", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Background = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)), Foreground = Brushes.White, FontWeight = FontWeights.Bold };
        saveBtn.Click += OnSave;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 7, 14, 7), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => Close();
        btns.Children.Add(saveBtn);
        btns.Children.Add(cancelBtn);
        bottom.Children.Add(btns);

        Grid.SetRow(bottom, 2);
        root.Children.Add(bottom);
        Content = root;
    }

    private void BuildTargetGrid(DataGrid g)
    {
        g.Columns.Add(new DataGridCheckBoxColumn { Header = "انتخاب", Binding = new Binding("IsSelected"), Width = 58 });
        g.Columns.Add(BankUiUtil.Col("سند", "Label", 140, true));
        g.Columns.Add(BankUiUtil.Col("تاریخ", "DateText", 90));
        g.Columns.Add(BankUiUtil.Col("مانده", "RemainingText", 110));
        g.Columns.Add(new DataGridTextColumn { Header = "مبلغ تهاتر", Binding = new Binding("OffsetText"), Width = 110 });
    }

    private void ReloadPartyOne()
    {
        if (_party1Box.SelectedItem is not VoucherComboOption<Party> p) return;
        var snap = _svc.GetPartyBalanceSnapshot(_fiscalYearId, p.Value.Id);
        _p1BalText.Text = $"بدهکار: {PersianNumberHelper.FormatMoney(snap.TotalDebit)} | بستانکار: {PersianNumberHelper.FormatMoney(snap.TotalCredit)} | مانده خالص: {PersianNumberHelper.FormatMoney(Math.Abs(snap.NetBalance))} ({snap.BalanceLabel})";
        _p1Targets = _svc.GetOffsettableTargets(_fiscalYearId, p.Value.Id).Select(t => new OffsetTargetVm(t)).ToList();
        _p1Grid.ItemsSource = _p1Targets;
        UpdatePreview();
    }

    private void ReloadPartyTwo()
    {
        if (_party2Box.SelectedItem is not VoucherComboOption<Party> p) return;
        var snap = _svc.GetPartyBalanceSnapshot(_fiscalYearId, p.Value.Id);
        _p2BalText.Text = $"بدهکار: {PersianNumberHelper.FormatMoney(snap.TotalDebit)} | بستانکار: {PersianNumberHelper.FormatMoney(snap.TotalCredit)} | مانده خالص: {PersianNumberHelper.FormatMoney(Math.Abs(snap.NetBalance))} ({snap.BalanceLabel})";
        _p2Targets = _svc.GetOffsettableTargets(_fiscalYearId, p.Value.Id).Select(t => new OffsetTargetVm(t)).ToList();
        _p2Grid.ItemsSource = _p2Targets;
        UpdatePreview();
    }

    private void OnAutoCompute(object sender, RoutedEventArgs e)
    {
        var s1 = _p1Targets.Where(t => t.IsSelected).Sum(t => t.Target.RemainingAmount);
        var s2 = _p2Targets.Where(t => t.IsSelected).Sum(t => t.Target.RemainingAmount);
        var common = (s1 > 0m && s2 > 0m) ? Math.Min(s1, s2) : Math.Max(s1, s2);
        if (common <= 0m) { MessageBox.Show(this, "ابتدا اسناد مورد نظر را از دو طرف انتخاب کنید."); return; }
        _amountBox.Text = common.ToString("0");
        Distribute(_p1Targets, common);
        Distribute(_p2Targets, common);
        _p1Grid.Items.Refresh();
        _p2Grid.Items.Refresh();
        UpdatePreview();
    }

    private static void Distribute(List<OffsetTargetVm> list, decimal total)
    {
        var rem = total;
        foreach (var item in list.Where(x => x.IsSelected))
        {
            var amt = Math.Min(rem, item.Target.RemainingAmount);
            item.OffsetAmount = amt;
            rem -= amt;
        }
    }

    private void UpdatePreview()
    {
        if (!BankUiUtil.TryParseMoney(_amountBox.Text, out var amt) || amt <= 0m)
        {
            _previewText.Text = "";
            return;
        }
        _previewText.Text = $"پیش‌نمایش: کسر {PersianNumberHelper.FormatMoneyRial(amt)} از حساب طرفین";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_party1Box.SelectedItem is not VoucherComboOption<Party> p1 || _party2Box.SelectedItem is not VoucherComboOption<Party> p2)
                throw new InvalidOperationException("هر دو طرف حساب را انتخاب کنید.");
            var date = BankUiUtil.ParseJalaliDate(_dateBox.Text) ?? throw new InvalidOperationException("تاریخ شمسی معتبر نیست.");
            if (!BankUiUtil.TryParseMoney(_amountBox.Text, out var amt) || amt <= 0m)
                throw new InvalidOperationException("مبلغ تهاتر باید بزرگ‌تر از صفر باشد.");

            var lines = new List<AccountOffsetLineInput>();
            foreach (var t in _p1Targets.Where(x => x.IsSelected && x.OffsetAmount > 0m))
                lines.Add(new AccountOffsetLineInput(p1.Value.Id, OffsetDirection.Receivable, t.Target.TargetType, t.Target.TargetId, t.OffsetAmount, t.Target.Label));
            foreach (var t in _p2Targets.Where(x => x.IsSelected && x.OffsetAmount > 0m))
                lines.Add(new AccountOffsetLineInput(p2.Value.Id, OffsetDirection.Payable, t.Target.TargetType, t.Target.TargetId, t.OffsetAmount, t.Target.Label));

            if (MessageBox.Show(this, $"آیا سند تهاتر به مبلغ {PersianNumberHelper.FormatMoneyRial(amt)} بین «{p1.Value.DisplayName}» و «{p2.Value.DisplayName}» ثبت شود؟",
                    "تأیید نهایی تهاتر", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            SavedOffset = _svc.Create(new AccountOffsetRequest(_fiscalYearId, date, p1.Value.Id, p2.Value.Id, amt, _descBox.Text, lines, _username));
            DialogResult = true;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا در ثبت تهاتر", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private sealed class OffsetTargetVm
    {
        public PartyOffsetTargetRow Target { get; }
        public OffsetTargetVm(PartyOffsetTargetRow t) { Target = t; OffsetAmount = t.RemainingAmount; }
        public bool IsSelected { get; set; }
        public string Label => Target.Label;
        public string DateText => BankHelper.FormatJalali(Target.Date);
        public string RemainingText => PersianNumberHelper.FormatMoney(Target.RemainingAmount);
        public decimal OffsetAmount { get; set; }
        public string OffsetText
        {
            get => OffsetAmount > 0m ? OffsetAmount.ToString("0") : "";
            set => OffsetAmount = BankUiUtil.TryParseMoney(value, out var v) && v >= 0m ? v : 0m;
        }
    }
}

public sealed class AccountOffsetDetailsDialog : Window
{
    public AccountOffsetDetailsDialog(Company company, AccountOffsetDetails details)
    {
        Title = $"جزئیات سند تهاتر #{details.Offset.OffsetNumber} | NovinBin";
        Width = 760;
        Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var o = details.Offset;
        var hdrBlock = new TextBlock
        {
            Text = $"شماره: {PersianNumberHelper.ToPersianDigits(o.OffsetNumber.ToString())}   |   تاریخ: {BankHelper.FormatJalali(o.Date)}   |   مبلغ: {PersianNumberHelper.FormatMoneyRial(o.Amount)}\nطرف اول: {details.PartyOneName}   |   طرف دوم: {details.PartyTwoName}   |   وضعیت: {(o.IsCancelled ? "ابطال‌شده" : "تأییدشده")}",
            FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        };
        Grid.SetRow(hdrBlock, 0);
        root.Children.Add(hdrBlock);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32 };
        grid.Columns.Add(BankUiUtil.Col("طرف حساب", "Party", 180, true));
        grid.Columns.Add(BankUiUtil.Col("جهت", "Dir", 140));
        grid.Columns.Add(BankUiUtil.Col("سند", "Target", 150));
        grid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "Amount", 130));
        grid.ItemsSource = details.Lines.Select(l => new
        {
            Party = details.PartyNames.TryGetValue(l.PartyId, out var pn) ? pn : "—",
            Dir = l.Direction == OffsetDirection.Receivable ? "مطالبات (طرف اول)" : "بدهی (طرف دوم)",
            Target = l.TargetType is not null && l.TargetId.HasValue ? $"{VoucherLabels.TargetTypeLabel(l.TargetType)} #{l.TargetId}" : "کلی",
            Amount = PersianNumberHelper.FormatMoney(l.Amount),
        }).ToList();
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var printBtn = new Button { Content = "چاپ / پیش‌نمایش", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) => DashtModulePrintHelper.PrintAccountOffset(this, company, details);
        var closeBtn = new Button { Content = "بستن", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        btns.Children.Add(printBtn);
        btns.Children.Add(closeBtn);
        Grid.SetRow(btns, 2);
        root.Children.Add(btns);
        Content = root;
    }
}
