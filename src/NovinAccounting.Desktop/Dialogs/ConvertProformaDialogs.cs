using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class ConvertSalesProformaDialog : Window
{
    private readonly decimal _payableTotal;
    private readonly List<TreasuryAccount> _treasury;
    private readonly ObservableCollection<SalesCheckEntryVm> _checks = new();

    private readonly TextBox _jYearBox = new() { Width = 54, MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBox _jMonthBox = new() { Width = 36, MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBox _jDayBox = new() { Width = 36, MinHeight = 30, TextAlignment = TextAlignment.Center };

    private readonly TextBox _cashAmountBox = new() { Text = "0", MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _cashTreasuryBox = new() { MinHeight = 30, DisplayMemberPath = "Name" };

    private readonly TextBox _posAmountBox = new() { Text = "0", MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _posTreasuryBox = new() { MinHeight = 30, DisplayMemberPath = "Name" };
    private readonly TextBox _posRefBox = new() { MinHeight = 30, ToolTip = "شماره پیگیری تراکنش کارتخوان (اختیاری)" };

    private readonly TextBox _checkAmountBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center, ToolTip = "مبلغ چک" };
    private readonly TextBox _checkNumberBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center, ToolTip = "شماره چک" };
    private readonly TextBox _checkBankBox = new() { MinHeight = 28, ToolTip = "نام بانک" };
    private readonly TextBox _checkJYearBox = new() { Width = 46, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _checkJMonthBox = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _checkJDayBox = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };

    private readonly TextBox _creditAmountBox = new() { Text = "0", MinHeight = 30, TextAlignment = TextAlignment.Center };

    private readonly TextBlock _paidText = new() { FontSize = 12, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _diffText = new() { FontSize = 12, FontWeight = FontWeights.Bold };
    private readonly TextBlock _stateText = new() { FontSize = 12, FontWeight = FontWeights.Bold };
    private readonly Border _statusBorder = new() { CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 8, 12, 8), BorderThickness = new Thickness(1) };

    private readonly Border _validationBanner = new()
    {
        Visibility = Visibility.Collapsed,
        Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(10, 5, 10, 5),
        Margin = new Thickness(0, 0, 10, 0),
    };
    private readonly TextBlock _validationText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, TextWrapping = TextWrapping.Wrap };

    public DateTime InvoiceDate { get; private set; }
    public int DefaultCashAccountId { get; private set; }
    public List<SalesSettlementInput> Settlements { get; private set; } = new();

    public ConvertSalesProformaDialog(SalesProforma proforma, List<TreasuryAccount> treasury)
    {
        _payableTotal = AccountingEngine.Round(proforma.Total);
        _treasury = treasury;

        Title = $"تبدیل پیش‌فاکتور فروش {proforma.ProformaNumber} به فاکتور قطعی | NovinBin";
        Width = 760;
        Height = 560;
        MinWidth = 680;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header
        var header = new Border
        {
            Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"),
            Padding = new Thickness(18, 12, 18, 12),
        };
        var hStack = new StackPanel();
        hStack.Children.Add(new TextBlock
        {
            Text = $"تبدیل پیش‌فاکتور فروش شماره {PersianNumberHelper.ToPersianDigits(proforma.ProformaNumber.ToString())} به فاکتور قطعی",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        });
        hStack.Children.Add(new TextBlock
        {
            Text = $"مشتری: {proforma.Customer?.Name ?? "—"}   |   مبلغ قابل پرداخت: {PersianNumberHelper.FormatMoneyRial(_payableTotal)}",
            FontSize = 12,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("SidebarTextBrush"),
            Margin = new Thickness(0, 3, 0, 0),
        });
        header.Child = hStack;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Body
        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };

        // Date row
        var dateCard = MakeCard();
        var dateRow = new StackPanel { Orientation = Orientation.Horizontal };
        dateRow.Children.Add(new TextBlock
        {
            Text = "تاریخ فاکتور قطعی (شمسی):",
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        });
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        _jYearBox.Text = today.Year.ToString();
        _jMonthBox.Text = today.Month.ToString();
        _jDayBox.Text = today.Day.ToString();
        _checkJYearBox.Text = today.Year.ToString();
        _checkJMonthBox.Text = today.Month.ToString();
        _checkJDayBox.Text = today.Day.ToString();

        dateRow.Children.Add(_jYearBox);
        dateRow.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        dateRow.Children.Add(_jMonthBox);
        dateRow.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        dateRow.Children.Add(_jDayBox);
        dateCard.Child = dateRow;
        body.Children.Add(dateCard);

        // Settlement Card
        var setCard = MakeCard();
        var sStack = new StackPanel();

        var topBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topBar.Children.Add(new TextBlock
        {
            Text = "تسویه ترکیبی فاکتور قطعی",
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var presets = new StackPanel { Orientation = Orientation.Horizontal };
        presets.Children.Add(MakeSmallSecondary("تمام نقدی", () => ApplyPreset(_payableTotal, 0m, 0m)));
        presets.Children.Add(MakeSmallSecondary("تمام کارتخوان", () => ApplyPreset(0m, _payableTotal, 0m)));
        presets.Children.Add(MakeSmallSecondary("تمام نسیه", () => ApplyPreset(0m, 0m, _payableTotal)));
        presets.Children.Add(MakeSmallSecondary("پاک‌کردن", () => ApplyPreset(0m, 0m, 0m)));
        Grid.SetColumn(presets, 1);
        topBar.Children.Add(presets);
        sStack.Children.Add(topBar);

        var defaultCash = treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Cash) ?? treasury.FirstOrDefault();
        var defaultBank = treasury.FirstOrDefault(t => t.Type == TreasuryAccountType.Bank) ?? treasury.FirstOrDefault();
        _cashTreasuryBox.ItemsSource = treasury;
        _cashTreasuryBox.SelectedItem = defaultCash;
        _posTreasuryBox.ItemsSource = treasury;
        _posTreasuryBox.SelectedItem = defaultBank;

        _cashAmountBox.TextChanged += (_, _) => UpdateStatus();
        _posAmountBox.TextChanged += (_, _) => UpdateStatus();
        _creditAmountBox.TextChanged += (_, _) => UpdateStatus();

        // Cash row
        var cashRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        cashRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cashRow.Children.Add(MakeRowLabel("نقدی:"));
        Grid.SetColumn(_cashAmountBox, 1); cashRow.Children.Add(_cashAmountBox);
        Grid.SetColumn(_cashTreasuryBox, 3); cashRow.Children.Add(_cashTreasuryBox);
        var cashFill = MakeSmallSecondary("مانده", () =>
        {
            var rem = Math.Max(0m, _payableTotal - (ParsePos() + SumChecks() + ParseCredit()));
            _cashAmountBox.Text = rem.ToString("0");
        });
        Grid.SetColumn(cashFill, 5); cashRow.Children.Add(cashFill);
        sStack.Children.Add(cashRow);

        // POS row
        var posRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        posRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        posRow.Children.Add(MakeRowLabel("کارتخوان:"));
        Grid.SetColumn(_posAmountBox, 1); posRow.Children.Add(_posAmountBox);
        Grid.SetColumn(_posTreasuryBox, 3); posRow.Children.Add(_posTreasuryBox);
        Grid.SetColumn(_posRefBox, 5); posRow.Children.Add(_posRefBox);
        var posFill = MakeSmallSecondary("مانده", () =>
        {
            var rem = Math.Max(0m, _payableTotal - (ParseCash() + SumChecks() + ParseCredit()));
            _posAmountBox.Text = rem.ToString("0");
        });
        Grid.SetColumn(posFill, 7); posRow.Children.Add(posFill);
        sStack.Children.Add(posRow);

        // Check section
        var checkBox = new Border
        {
            Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceAltBrush"),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 6, 0, 6),
        };
        var checkStack = new StackPanel();
        var checkRow = new Grid();
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        checkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        checkRow.Children.Add(MakeRowLabel("چک:"));
        Grid.SetColumn(_checkAmountBox, 1); checkRow.Children.Add(_checkAmountBox);
        Grid.SetColumn(_checkNumberBox, 3); checkRow.Children.Add(_checkNumberBox);
        Grid.SetColumn(_checkBankBox, 5); checkRow.Children.Add(_checkBankBox);
        var checkDatePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        checkDatePanel.Children.Add(_checkJYearBox);
        checkDatePanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) });
        checkDatePanel.Children.Add(_checkJMonthBox);
        checkDatePanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) });
        checkDatePanel.Children.Add(_checkJDayBox);
        Grid.SetColumn(checkDatePanel, 7); checkRow.Children.Add(checkDatePanel);
        var addCheckBtn = new Button { Content = "+ چک", MinHeight = 28, Padding = new Thickness(10, 2, 10, 2), FontSize = 11.5 };
        addCheckBtn.Click += (_, _) => OnAddCheck();
        Grid.SetColumn(addCheckBtn, 9); checkRow.Children.Add(addCheckBtn);
        checkStack.Children.Add(checkRow);

        var checksPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        _checks.CollectionChanged += (_, _) =>
        {
            checksPanel.Children.Clear();
            foreach (var c in _checks)
            {
                var item = c;
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = item.DisplayLabel, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
                var rm = new Button
                {
                    Content = "×",
                    Style = (Style)System.Windows.Application.Current.FindResource("DangerButton"),
                    MinHeight = 20, Height = 20, Width = 22, Padding = new Thickness(0), FontSize = 11,
                };
                rm.Click += (_, _) => { _checks.Remove(item); UpdateStatus(); };
                Grid.SetColumn(rm, 1); row.Children.Add(rm);
                checksPanel.Children.Add(new Border
                {
                    Background = Brushes.White,
                    BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 2, 0, 2),
                    Child = row,
                });
            }
            UpdateStatus();
        };
        checkStack.Children.Add(checksPanel);
        checkBox.Child = checkStack;
        sStack.Children.Add(checkBox);

        // Credit row
        var creditRow = new Grid { Margin = new Thickness(0, 4, 0, 8) };
        creditRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        creditRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
        creditRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        creditRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        creditRow.Children.Add(MakeRowLabel("نسیه:"));
        Grid.SetColumn(_creditAmountBox, 1); creditRow.Children.Add(_creditAmountBox);
        var creditFill = MakeSmallSecondary("مانده", () =>
        {
            var rem = Math.Max(0m, _payableTotal - (ParseCash() + ParsePos() + SumChecks()));
            _creditAmountBox.Text = rem.ToString("0");
        });
        Grid.SetColumn(creditFill, 3); creditRow.Children.Add(creditFill);
        sStack.Children.Add(creditRow);

        // Status strip
        var statusGrid = new Grid();
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        statusGrid.Children.Add(_paidText);
        Grid.SetColumn(_diffText, 1); statusGrid.Children.Add(_diffText);
        Grid.SetColumn(_stateText, 2); statusGrid.Children.Add(_stateText);
        _statusBorder.Child = statusGrid;
        sStack.Children.Add(_statusBorder);

        setCard.Child = sStack;
        body.Children.Add(setCard);

        Grid.SetRow(body, 1);
        root.Children.Add(body);

        // Footer
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var fGrid = new Grid();
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _validationBanner.Child = _validationText;
        fGrid.Children.Add(_validationBanner);

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        var okBtn = new Button { Content = "ثبت و تبدیل به فاکتور فروش", MinWidth = 175, Margin = new Thickness(0, 0, 8, 0) };
        okBtn.Click += (_, _) => OnConfirm();
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 90 };
        btns.Children.Add(okBtn);
        btns.Children.Add(cancelBtn);
        Grid.SetColumn(btns, 1);
        fGrid.Children.Add(btns);
        footer.Child = fGrid;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        // Default to all-credit for easy safe conversion; user can switch preset with 1 click.
        ApplyPreset(0m, 0m, _payableTotal);
    }

    private void ApplyPreset(decimal cash, decimal pos, decimal credit)
    {
        _checks.Clear();
        _cashAmountBox.Text = cash.ToString("0");
        _posAmountBox.Text = pos.ToString("0");
        _creditAmountBox.Text = credit.ToString("0");
        UpdateStatus();
    }

    private decimal ParseCash() => InputValidation.TryParseNonNegativeDecimal(_cashAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal ParsePos() => InputValidation.TryParseNonNegativeDecimal(_posAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal ParseCredit() => InputValidation.TryParseNonNegativeDecimal(_creditAmountBox.Text, true, out var v) ? AccountingEngine.Round(v) : 0m;
    private decimal SumChecks() => _checks.Sum(c => c.Amount);

    private void UpdateStatus()
    {
        var sum = ParseCash() + ParsePos() + SumChecks() + ParseCredit();
        var diff = _payableTotal - sum;
        _paidText.Text = $"جمع تسویه‌ها: {PersianNumberHelper.FormatMoneyRial(sum)}";
        _diffText.Text = $"اختلاف: {PersianNumberHelper.FormatMoneyRial(diff)}";
        if (diff == 0m)
        {
            _statusBorder.Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));
            _statusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
            _diffText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            _stateText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
            _stateText.Text = "تراز کامل";
        }
        else if (diff > 0m)
        {
            _statusBorder.Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7));
            _statusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            _diffText.Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            _stateText.Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            _stateText.Text = "کسر تسویه";
        }
        else
        {
            _statusBorder.Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2));
            _statusBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            _diffText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            _stateText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
            _stateText.Text = "اضافه‌پرداخت";
        }
    }

    private void OnAddCheck()
    {
        var rawAmt = _checkAmountBox.Text.Trim();
        decimal amt;
        if (string.IsNullOrEmpty(rawAmt))
        {
            amt = Math.Max(0m, _payableTotal - (ParseCash() + ParsePos() + SumChecks() + ParseCredit()));
            if (amt <= 0m) { ShowValidation("مبلغ چک را وارد کنید."); return; }
        }
        else if (!InputValidation.TryParsePositiveDecimal(rawAmt, out amt))
        {
            ShowValidation("مبلغ چک باید عدد مثبت باشد.");
            return;
        }
        amt = AccountingEngine.Round(amt);

        var num = _checkNumberBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(num)) { ShowValidation("شماره چک را وارد کنید."); return; }
        if (!InputValidation.TryParseJalaliDate(_checkJYearBox.Text, _checkJMonthBox.Text, _checkJDayBox.Text, out var dueDate))
        {
            ShowValidation("تاریخ سررسید چک نامعتبر است.");
            return;
        }
        var bank = string.IsNullOrWhiteSpace(_checkBankBox.Text) ? null : _checkBankBox.Text.Trim();
        if (_checks.Any(c => string.Equals(c.CheckNumber, num, StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(c.BankName ?? "", bank ?? "", StringComparison.OrdinalIgnoreCase)))
        {
            ShowValidation("این چک قبلاً اضافه شده است.");
            return;
        }
        _checks.Add(new SalesCheckEntryVm { Amount = amt, CheckNumber = num, BankName = bank, DueDate = dueDate });
        _checkAmountBox.Clear();
        _checkNumberBox.Clear();
        _checkBankBox.Clear();
        _validationBanner.Visibility = Visibility.Collapsed;
    }

    private void OnConfirm()
    {
        _validationBanner.Visibility = Visibility.Collapsed;
        if (!InputValidation.TryParseJalaliDate(_jYearBox.Text, _jMonthBox.Text, _jDayBox.Text, out var invDate))
        {
            ShowValidation("تاریخ فاکتور نامعتبر است.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(_cashAmountBox.Text, true, out var cashAmt)
            || !InputValidation.TryParseNonNegativeDecimal(_posAmountBox.Text, true, out var posAmt)
            || !InputValidation.TryParseNonNegativeDecimal(_creditAmountBox.Text, true, out var creditAmt))
        {
            ShowValidation("مبالغ تسویه نامعتبر هستند.");
            return;
        }

        cashAmt = AccountingEngine.Round(cashAmt);
        posAmt = AccountingEngine.Round(posAmt);
        creditAmt = AccountingEngine.Round(creditAmt);

        var list = new List<SalesSettlementInput>();
        if (cashAmt > 0m)
        {
            if (_cashTreasuryBox.SelectedItem is not TreasuryAccount cAcc) { ShowValidation("حساب صندوق/بانک نقدی را انتخاب کنید."); return; }
            list.Add(new SalesSettlementInput(SettlementMethod.Cash, cashAmt, cAcc.Id));
        }
        if (posAmt > 0m)
        {
            if (_posTreasuryBox.SelectedItem is not TreasuryAccount pAcc) { ShowValidation("حساب بانکی کارتخوان را انتخاب کنید."); return; }
            var refNo = string.IsNullOrWhiteSpace(_posRefBox.Text) ? null : _posRefBox.Text.Trim();
            list.Add(new SalesSettlementInput(SettlementMethod.Pos, posAmt, pAcc.Id, ReferenceNumber: refNo));
        }
        foreach (var ch in _checks)
        {
            list.Add(new SalesSettlementInput(SettlementMethod.Check, ch.Amount, CheckNumber: ch.CheckNumber, BankName: ch.BankName, CheckDueDate: ch.DueDate));
        }
        if (creditAmt > 0m)
            list.Add(new SalesSettlementInput(SettlementMethod.Credit, creditAmt));

        var sum = list.Sum(x => x.Amount);
        if (_payableTotal > 0m && sum != _payableTotal)
        {
            ShowValidation($"جمع تسویه‌ها ({PersianNumberHelper.FormatMoneyRial(sum)}) باید دقیقاً برابر با مبلغ قابل پرداخت ({PersianNumberHelper.FormatMoneyRial(_payableTotal)}) باشد.");
            return;
        }
        if (_payableTotal == 0m && sum > 0m)
        {
            ShowValidation("برای فاکتور صفر ریالی نباید پرداخت ثبت شود.");
            return;
        }

        InvoiceDate = invDate;
        DefaultCashAccountId = (_cashTreasuryBox.SelectedItem as TreasuryAccount)?.Id ?? _treasury.First().Id;
        Settlements = list;
        DialogResult = true;
    }

    private void ShowValidation(string msg)
    {
        _validationText.Text = msg;
        _validationBanner.Visibility = Visibility.Visible;
    }

    private static Border MakeCard() => new()
    {
        Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel"),
        Padding = new Thickness(14, 12, 14, 12),
        Margin = new Thickness(0, 0, 0, 10),
    };

    private static TextBlock MakeRowLabel(string text) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Button MakeSmallSecondary(string text, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"),
            MinHeight = 26,
            Padding = new Thickness(9, 2, 9, 2),
            FontSize = 11.5,
            Margin = new Thickness(0, 0, 4, 0),
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }
}

public sealed class ConvertPurchaseProformaDialog : Window
{
    private readonly List<TreasuryAccount> _treasury;
    private readonly TextBox _jYearBox = new() { Width = 54, MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBox _jMonthBox = new() { Width = 36, MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBox _jDayBox = new() { Width = 36, MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _typeBox = new() { MinHeight = 32, ItemsSource = new[] { "نسیه", "نقدی" }, SelectedIndex = 0 };
    private readonly ComboBox _treasuryBox = new() { MinHeight = 32, DisplayMemberPath = "Name" };
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };

    public DateTime InvoiceDate { get; private set; }
    public InvoiceType InvoiceType { get; private set; }
    public int CashAccountId { get; private set; }

    public ConvertPurchaseProformaDialog(PurchaseProforma proforma, List<TreasuryAccount> treasury)
    {
        _treasury = treasury;
        Title = $"تبدیل پیش‌فاکتور خرید {proforma.ProformaNumber} به فاکتور قطعی | NovinBin";
        Width = 480;
        Height = 340;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border
        {
            Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"),
            Padding = new Thickness(18, 12, 18, 12),
        };
        var hStack = new StackPanel();
        hStack.Children.Add(new TextBlock
        {
            Text = $"تبدیل پیش‌فاکتور خرید شماره {PersianNumberHelper.ToPersianDigits(proforma.ProformaNumber.ToString())}",
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        });
        hStack.Children.Add(new TextBlock
        {
            Text = $"تأمین‌کننده: {proforma.Supplier?.Name ?? "—"} | جمع کل: {PersianNumberHelper.FormatMoneyRial(proforma.Total)}",
            FontSize = 11.5,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("SidebarTextBrush"),
            Margin = new Thickness(0, 3, 0, 0),
        });
        header.Child = hStack;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(18, 14, 18, 12) };
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        _jYearBox.Text = today.Year.ToString();
        _jMonthBox.Text = today.Month.ToString();
        _jDayBox.Text = today.Day.ToString();

        body.Children.Add(new TextBlock { Text = "تاریخ فاکتور قطعی (شمسی)", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel") });
        var dateRow = new StackPanel { Orientation = Orientation.Horizontal };
        dateRow.Children.Add(_jYearBox);
        dateRow.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        dateRow.Children.Add(_jMonthBox);
        dateRow.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        dateRow.Children.Add(_jDayBox);
        body.Children.Add(dateRow);

        body.Children.Add(new TextBlock { Text = "نوع تسویه فاکتور خرید", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel") });
        body.Children.Add(_typeBox);

        body.Children.Add(new TextBlock { Text = "حساب صندوق / بانک (برای خرید نقدی)", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel") });
        _treasuryBox.ItemsSource = treasury;
        _treasuryBox.SelectedIndex = treasury.Count > 0 ? 0 : -1;
        body.Children.Add(_treasuryBox);
        body.Children.Add(_errText);

        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var okBtn = new Button { Content = "ثبت و تبدیل به فاکتور خرید", MinWidth = 170, Margin = new Thickness(0, 0, 8, 0) };
        okBtn.Click += (_, _) => OnConfirm();
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 85 };
        btns.Children.Add(okBtn);
        btns.Children.Add(cancelBtn);
        footer.Child = btns;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private void OnConfirm()
    {
        _errText.Visibility = Visibility.Collapsed;
        if (!InputValidation.TryParseJalaliDate(_jYearBox.Text, _jMonthBox.Text, _jDayBox.Text, out var dt))
        {
            _errText.Text = "تاریخ فاکتور نامعتبر است.";
            _errText.Visibility = Visibility.Visible;
            return;
        }
        var type = _typeBox.SelectedIndex == 1 ? InvoiceType.Cash : InvoiceType.Credit;
        if (_treasuryBox.SelectedItem is not TreasuryAccount acc)
        {
            _errText.Text = "یک حساب صندوق یا بانک انتخاب کنید.";
            _errText.Visibility = Visibility.Visible;
            return;
        }
        InvoiceDate = dt;
        InvoiceType = type;
        CashAccountId = acc.Id;
        DialogResult = true;
    }
}
