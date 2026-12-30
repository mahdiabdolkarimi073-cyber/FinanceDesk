using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

internal static class FyUi
{
    public static SolidColorBrush HeaderBlue => new(Color.FromRgb(0x17, 0x6F, 0x9F));
    public static SolidColorBrush AccentTeal => new(Color.FromRgb(0x20, 0x7F, 0xAE));
    public static SolidColorBrush CardBorder => new(Color.FromRgb(0xD5, 0xDF, 0xE8));
    public static SolidColorBrush SurfaceBg => new(Color.FromRgb(0xF4, 0xF7, 0xFA));
    public static SolidColorBrush GreenBg => new(Color.FromRgb(0xE8, 0xF7, 0xEE));
    public static SolidColorBrush GreenFg => new(Color.FromRgb(0x14, 0x7A, 0x3D));
    public static SolidColorBrush AmberBg => new(Color.FromRgb(0xFF, 0xF7, 0xE6));
    public static SolidColorBrush AmberFg => new(Color.FromRgb(0x9A, 0x5B, 0x00));
    public static SolidColorBrush RedBg => new(Color.FromRgb(0xFD, 0xEC, 0xEC));
    public static SolidColorBrush RedFg => new(Color.FromRgb(0xB4, 0x23, 0x18));
    public static SolidColorBrush MutedFg => new(Color.FromRgb(0x5B, 0x6B, 0x7A));

    public static Border HeaderBar(string title, string subtitle)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        });
        sp.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 11.2,
            Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0xEE, 0xF8)),
            Margin = new Thickness(0, 2, 0, 0),
        });
        return new Border
        {
            Background = HeaderBlue,
            Padding = new Thickness(16, 11, 16, 11),
            Child = sp,
        };
    }

    public static Border KpiMini(string label, string value, Brush? valueColor = null)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10.8,
            Foreground = MutedFg,
            Margin = new Thickness(0, 0, 0, 2),
        });
        sp.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = valueColor ?? HeaderBlue,
        });
        return new Border
        {
            Background = Brushes.White,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 6, 6),
            Child = sp,
        };
    }

    public static string Jalali(DateTime? dt)
    {
        if (!dt.HasValue) return "—";
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt.Value);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    public static string JalaliDateTime(DateTime? dt)
    {
        if (!dt.HasValue) return "—";
        var local = dt.Value.Kind == DateTimeKind.Utc ? dt.Value.ToLocalTime() : dt.Value;
        var (y, m, d) = PersianCalendarHelper.ToJalali(local);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00} {local:HH:mm}");
    }
}

public sealed class CreateFiscalYearWizardDialog : Window
{
    private readonly FiscalYearManagementService _svc;
    private readonly string _username;
    private readonly List<FiscalYearSummaryRow> _existingYears;

    private readonly TextBox _titleBox = new() { MinHeight = 32, Padding = new Thickness(8, 2, 8, 2) };
    private readonly TextBox _startBox = new() { MinHeight = 32, Padding = new Thickness(8, 2, 8, 2), Width = 140 };
    private readonly TextBox _endBox = new() { MinHeight = 32, Padding = new Thickness(8, 2, 8, 2), Width = 140 };
    private readonly TextBox _descBox = new() { MinHeight = 56, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 4, 8, 4) };
    private readonly CheckBox _makeDefaultBox = new() { Content = "فعال‌سازی به‌عنوان سال مالی جاری پس از ایجاد", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };

    private readonly RadioButton _noCarryRadio = new() { Content = "شروع بدون انتقال مانده (در صورت نیاز می‌توانید بعداً انتقال دهید)", GroupName = "cf", Margin = new Thickness(0, 4, 0, 4) };
    private readonly RadioButton _carryRadio = new() { Content = "انتقال مانده حساب‌های ترازنامه‌ای از سال مالی قبل", GroupName = "cf", IsChecked = true, Margin = new Thickness(0, 4, 0, 4) };
    private readonly ComboBox _sourceYearCombo = new() { MinHeight = 32, DisplayMemberPath = "Label" };
    private readonly CheckBox _executeNowBox = new() { Content = "اجرای هم‌زمان انتقال مانده‌ها پس از ایجاد سال مالی", IsChecked = false, Margin = new Thickness(18, 4, 0, 2) };
    private readonly CheckBox _closeTempBox = new() { Content = "بستن خودکار حساب‌های موقت (درآمد/هزینه) به سود و زیان انباشته قبل از انتقال", IsChecked = true, Margin = new Thickness(18, 2, 0, 0) };

    private readonly TextBlock _validationText = new() { FontSize = 11.8, TextWrapping = TextWrapping.Wrap };
    private readonly Border _validationBox = new() { CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _summaryText = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };

    public FiscalYearCreateResult? Result { get; private set; }

    public CreateFiscalYearWizardDialog(string dbPath, string username)
    {
        _svc = new FiscalYearManagementService(dbPath);
        _username = username;
        _existingYears = _svc.GetSummaries();

        var suggestedYear = _svc.GetNextSuggestedJalaliYear();
        _titleBox.Text = $"سال مالی {PersianNumberHelper.ToPersianDigits(suggestedYear.ToString())}";
        _startBox.Text = BankUiUtil.ToJalaliInput(PersianCalendarHelper.StartOfJalaliYear(suggestedYear));
        _endBox.Text = BankUiUtil.ToJalaliInput(PersianCalendarHelper.EndOfJalaliYear(suggestedYear));

        foreach (var fy in _existingYears)
            _sourceYearCombo.Items.Add(new VoucherComboOption<FiscalYearSummaryRow>
            {
                Value = fy,
                Label = $"{fy.Title} ({fy.StatusLabel} — {PersianNumberHelper.ToPersianDigits(fy.DocumentCount.ToString())} سند)",
            });
        if (_sourceYearCombo.Items.Count > 0)
            _sourceYearCombo.SelectedIndex = 0;
        else
        {
            _noCarryRadio.IsChecked = true;
            _carryRadio.IsEnabled = false;
            _sourceYearCombo.IsEnabled = false;
            _executeNowBox.IsEnabled = false;
            _closeTempBox.IsEnabled = false;
        }

        Title = "ایجاد سال مالی جدید | NovinBin";
        Width = 690;
        Height = 560;
        MinWidth = 620;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = FyUi.SurfaceBg;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            "ویزارد ایجاد سال مالی جدید",
            "اطلاعات تمام سال‌های مالی گذشته در همان پایگاه داده به‌طور کامل حفظ می‌شود و هیچ داده‌ای حذف یا بازنویسی نخواهد شد.");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 16, 12) };
        var body = new StackPanel();

        // Card 1: Basic Info & Dates
        var infoCard = CreateCard("۱. مشخصات و بازه تاریخ (شمسی)");
        var infoSp = (StackPanel)infoCard.Child;
        infoSp.Children.Add(Label("عنوان سال مالی *"));
        infoSp.Children.Add(_titleBox);

        var datesGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        datesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        datesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        datesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var startSp = new StackPanel();
        startSp.Children.Add(Label("تاریخ شروع (YYYY/MM/DD) *"));
        startSp.Children.Add(_startBox);
        Grid.SetColumn(startSp, 0);
        datesGrid.Children.Add(startSp);
        var endSp = new StackPanel();
        endSp.Children.Add(Label("تاریخ پایان (YYYY/MM/DD) *"));
        endSp.Children.Add(_endBox);
        Grid.SetColumn(endSp, 2);
        datesGrid.Children.Add(endSp);
        infoSp.Children.Add(datesGrid);

        infoSp.Children.Add(Label("توضیحات (اختیاری)", 8));
        infoSp.Children.Add(_descBox);
        infoSp.Children.Add(_makeDefaultBox);
        body.Children.Add(infoCard);

        // Card 2: Carry-Forward Method
        var cfCard = CreateCard("۲. روش انتقال مانده‌ها");
        var cfSp = (StackPanel)cfCard.Child;
        cfSp.Children.Add(_noCarryRadio);
        cfSp.Children.Add(_carryRadio);
        var srcRow = new StackPanel { Margin = new Thickness(18, 4, 0, 2) };
        srcRow.Children.Add(Label("سال مالی مبدأ:"));
        srcRow.Children.Add(_sourceYearCombo);
        cfSp.Children.Add(srcRow);
        cfSp.Children.Add(_executeNowBox);
        cfSp.Children.Add(_closeTempBox);
        body.Children.Add(cfCard);

        // Card 3: Preview & Validation
        var prevCard = CreateCard("۳. پیش‌نمایش و بررسی اعتبارسنجی");
        var prevSp = (StackPanel)prevCard.Child;
        prevSp.Children.Add(_summaryText);
        _validationBox.Child = _validationText;
        prevSp.Children.Add(_validationBox);
        body.Children.Add(prevCard);

        scroll.Content = body;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        // Footer buttons
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var fPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var createBtn = new Button { Content = "ایجاد سال مالی جدید", Padding = new Thickness(18, 6, 18, 6), Margin = new Thickness(0, 0, 8, 0) };
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => DialogResult = false;
        createBtn.Click += OnCreateClick;
        fPanel.Children.Add(createBtn);
        fPanel.Children.Add(cancelBtn);
        footer.Child = fPanel;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        // Live preview wiring
        _titleBox.TextChanged += (_, _) => RefreshValidationPreview();
        _startBox.TextChanged += (_, _) => RefreshValidationPreview();
        _endBox.TextChanged += (_, _) => RefreshValidationPreview();
        _makeDefaultBox.Checked += (_, _) => RefreshValidationPreview();
        _makeDefaultBox.Unchecked += (_, _) => RefreshValidationPreview();
        _carryRadio.Checked += (_, _) => UpdateCarryControls();
        _noCarryRadio.Checked += (_, _) => UpdateCarryControls();
        _executeNowBox.Checked += (_, _) => RefreshValidationPreview();
        _executeNowBox.Unchecked += (_, _) => RefreshValidationPreview();
        _sourceYearCombo.SelectionChanged += (_, _) => RefreshValidationPreview();

        UpdateCarryControls();
    }

    private void UpdateCarryControls()
    {
        var enabled = _carryRadio.IsChecked == true && _existingYears.Count > 0;
        _sourceYearCombo.IsEnabled = enabled;
        _executeNowBox.IsEnabled = enabled;
        _closeTempBox.IsEnabled = enabled && _executeNowBox.IsChecked == true;
        RefreshValidationPreview();
    }

    private void RefreshValidationPreview()
    {
        var start = BankUiUtil.ParseJalaliDate(_startBox.Text);
        var end = BankUiUtil.ParseJalaliDate(_endBox.Text);
        var title = _titleBox.Text.Trim();
        var src = (_sourceYearCombo.SelectedItem as VoucherComboOption<FiscalYearSummaryRow>)?.Value;

        var carryTxt = _carryRadio.IsChecked == true && src is not null
            ? (_executeNowBox.IsChecked == true
                ? $"انتقال مانده‌ها بلافاصله پس از ایجاد از «{src.Title}» اجرا می‌شود."
                : $"سال مالی مبدأ «{src.Title}» ثبت می‌شود؛ انتقال مانده‌ها را می‌توانید بعداً از پنجره مستقل «انتقال مانده‌ها» انجام دهید.")
            : "بدون انتقال مانده خودکار در این مرحله.";

        _summaryText.Text =
            $"• عنوان: {(string.IsNullOrEmpty(title) ? "—" : title)}\n" +
            $"• بازه: {_startBox.Text.Trim()} تا {_endBox.Text.Trim()} | فعال‌سازی فوری: {(_makeDefaultBox.IsChecked == true ? "بله" : "خیر")}\n" +
            $"• {carryTxt}\n" +
            $"• قبل از ایجاد، نسخه پشتیبان امن SQLite (WAL-Safe) گرفته و بررسی سلامت می‌شود.";

        if (!start.HasValue || !end.HasValue)
        {
            SetValidation(false, "لطفاً تاریخ شروع و پایان را با فرمت شمسی صحیح (مثال: 1405/01/01) وارد کنید.");
            return;
        }

        var (ok, err) = _svc.ValidateNewFiscalYear(title, start.Value, end.Value);
        if (!ok)
            SetValidation(false, err ?? "اطلاعات نامعتبر است.");
        else
            SetValidation(true, "اطلاعات معتبر است؛ هیچ هم‌پوشانی یا تکراری با سال‌های موجود وجود ندارد.");
    }

    private void SetValidation(bool ok, string msg)
    {
        _validationBox.Background = ok ? FyUi.GreenBg : FyUi.RedBg;
        _validationBox.BorderBrush = ok ? FyUi.GreenFg : FyUi.RedFg;
        _validationBox.BorderThickness = new Thickness(1);
        _validationText.Foreground = ok ? FyUi.GreenFg : FyUi.RedFg;
        _validationText.Text = (ok ? "✓ " : "⚠ ") + msg;
    }

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        var start = BankUiUtil.ParseJalaliDate(_startBox.Text);
        var end = BankUiUtil.ParseJalaliDate(_endBox.Text);
        if (!start.HasValue || !end.HasValue)
        {
            MessageBox.Show(this, "لطفاً تاریخ شروع و پایان شمسی معتبر وارد کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var isCarry = _carryRadio.IsChecked == true;
        var src = (_sourceYearCombo.SelectedItem as VoucherComboOption<FiscalYearSummaryRow>)?.Value;
        if (isCarry && src is null)
        {
            MessageBox.Show(this, "لطفاً سال مالی مبدأ را انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var req = new FiscalYearCreateRequest(
                Title: _titleBox.Text.Trim(),
                StartDate: start.Value,
                EndDate: end.Value,
                Description: _descBox.Text.Trim(),
                MakeDefault: _makeDefaultBox.IsChecked == true,
                CarryForwardMode: isCarry ? CarryForwardMode.FromPreviousYear : CarryForwardMode.None,
                SourceFiscalYearId: isCarry ? src?.Id : null,
                AutoCloseSourceTemporaryAccounts: isCarry && _executeNowBox.IsChecked == true && _closeTempBox.IsChecked == true,
                ExecuteCarryForwardNow: isCarry && _executeNowBox.IsChecked == true);

            Result = _svc.CreateFiscalYearWizard(req, _username);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ایجاد سال مالی", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static Border CreateCard(string title)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.6,
            FontWeight = FontWeights.Bold,
            Foreground = FyUi.HeaderBlue,
            Margin = new Thickness(0, 0, 0, 8),
        });
        return new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 10),
            Child = sp,
        };
    }

    private static TextBlock Label(string text, double topMargin = 0) => new()
    {
        Text = text,
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = FyUi.MutedFg,
        Margin = new Thickness(0, topMargin, 0, 3),
    };
}

public sealed class CarryForwardDialog : Window
{
    private readonly FiscalYearManagementService _svc;
    private readonly string _username;
    private readonly ComboBox _sourceCombo = new() { MinWidth = 210, MinHeight = 30, DisplayMemberPath = "Label" };
    private readonly ComboBox _targetCombo = new() { MinWidth = 210, MinHeight = 30, DisplayMemberPath = "Label" };
    private readonly CheckBox _autoCloseTempBox = new() { Content = "ابتدا حساب‌های موقت سال مبدأ به سود و زیان انباشته (۳۲۰۰) بسته شوند", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private readonly WrapPanel _kpiPanel = new() { Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBlock _warningsText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 11.6 };
    private readonly Border _warningsBorder = new() { CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 8) };
    private readonly DataGrid _openingGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 28 };
    private readonly DataGrid _cashBankGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 28 };
    private readonly DataGrid _customerGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 28 };
    private readonly DataGrid _supplierGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 28 };
    private readonly Button _closeTempBtn = new() { Content = "بستن حساب‌های موقت مبدأ", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _executeBtn = new() { Content = "اجرای انتقال مانده‌ها", Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 8, 0) };
    private CarryForwardPreview? _preview;

    public bool HasChanges { get; private set; }

    public CarryForwardDialog(string dbPath, string username, int? defaultSourceFyId = null, int? defaultTargetFyId = null)
    {
        _svc = new FiscalYearManagementService(dbPath);
        _username = username;

        Title = "انتقال مانده‌ها از سال مالی قبل | NovinBin";
        Width = 960;
        Height = 660;
        MinWidth = 820;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = FyUi.SurfaceBg;

        var years = _svc.GetSummaries();
        foreach (var fy in years)
        {
            _sourceCombo.Items.Add(new VoucherComboOption<FiscalYearSummaryRow> { Value = fy, Label = $"{fy.Title} ({fy.StatusLabel})" });
            _targetCombo.Items.Add(new VoucherComboOption<FiscalYearSummaryRow> { Value = fy, Label = $"{fy.Title} ({fy.StatusLabel})" });
        }

        SelectById(_targetCombo, defaultTargetFyId);
        SelectById(_sourceCombo, defaultSourceFyId);
        if (_targetCombo.SelectedIndex < 0 && _targetCombo.Items.Count > 0) _targetCombo.SelectedIndex = 0;
        if (_sourceCombo.SelectedIndex < 0 && _sourceCombo.Items.Count > 1) _sourceCombo.SelectedIndex = 1;

        SetupGrids();

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            "انتقال مانده حساب‌ها از سال مالی قبل",
            "حساب‌های درآمد و هزینه مستقیماً منتقل نمی‌شوند و تنها سود/زیان خالص آن‌ها به حساب ۳۲۰۰ (سود و زیان انباشته) منتقل می‌گردد.");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Selection & KPI panel
        var topStack = new StackPanel { Margin = new Thickness(14, 10, 14, 6) };
        var selBar = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8),
        };
        var selWp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        selWp.Children.Add(new TextBlock { Text = "سال مبدأ:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold });
        _sourceCombo.Margin = new Thickness(0, 0, 14, 0);
        selWp.Children.Add(_sourceCombo);
        selWp.Children.Add(new TextBlock { Text = "سال مقصد:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold });
        _targetCombo.Margin = new Thickness(0, 0, 12, 0);
        selWp.Children.Add(_targetCombo);
        var previewBtn = new Button { Content = "محاسبه پیش‌نمایش", Padding = new Thickness(12, 5, 12, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        previewBtn.Click += (_, _) => LoadPreview();
        selWp.Children.Add(previewBtn);
        selBar.Child = selWp;
        topStack.Children.Add(selBar);
        topStack.Children.Add(_kpiPanel);
        _warningsBorder.Child = _warningsText;
        topStack.Children.Add(_warningsBorder);
        Grid.SetRow(topStack, 1);
        root.Children.Add(topStack);

        // Tabs
        var tabs = new TabControl { Margin = new Thickness(14, 0, 14, 10) };
        tabs.Items.Add(new TabItem { Header = "اقلام سند افتتاحیه", Content = _openingGrid });
        tabs.Items.Add(new TabItem { Header = "صندوق و بانک", Content = _cashBankGrid });
        tabs.Items.Add(new TabItem { Header = "تفصیلی مشتریان (۱۲۱۰)", Content = _customerGrid });
        tabs.Items.Add(new TabItem { Header = "تفصیلی تأمین‌کنندگان (۲۱۱۱)", Content = _supplierGrid });
        Grid.SetRow(tabs, 2);
        root.Children.Add(tabs);

        // Footer
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var fGrid = new Grid();
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_autoCloseTempBox, 0);
        fGrid.Children.Add(_autoCloseTempBox);

        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        _closeTempBtn.Style = BankUiUtil.TryStyle("SecondaryButton");
        _closeTempBtn.Click += OnCloseTempClick;
        _executeBtn.Click += OnExecuteClick;
        var closeBtn = new Button { Content = "بستن", Padding = new Thickness(14, 5, 14, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        btns.Children.Add(_closeTempBtn);
        btns.Children.Add(_executeBtn);
        btns.Children.Add(closeBtn);
        Grid.SetColumn(btns, 1);
        fGrid.Children.Add(btns);
        footer.Child = fGrid;
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        _sourceCombo.SelectionChanged += (_, _) => LoadPreview();
        _targetCombo.SelectionChanged += (_, _) => LoadPreview();
        LoadPreview();
    }

    private void SetupGrids()
    {
        _openingGrid.Columns.Add(BankUiUtil.Col("کد", "Code", 78, readOnly: true));
        _openingGrid.Columns.Add(BankUiUtil.Col("نام حساب", "Name", 170, readOnly: true));
        _openingGrid.Columns.Add(BankUiUtil.Col("دسته‌بندی", "Category", 160, readOnly: true));
        _openingGrid.Columns.Add(BankUiUtil.Col("تفصیلی / توضیح", "Note", 180, isStar: true, readOnly: true));
        _openingGrid.Columns.Add(BankUiUtil.Col("بدهکار", "DebitText", 120, readOnly: true));
        _openingGrid.Columns.Add(BankUiUtil.Col("بستانکار", "CreditText", 120, readOnly: true));

        foreach (var g in new[] { _cashBankGrid, _customerGrid, _supplierGrid })
        {
            g.Columns.Add(BankUiUtil.Col("نوع", "Kind", 90, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("کد", "Code", 85, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("عنوان", "Name", 200, isStar: true, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("بدهکار", "DebitText", 120, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("بستانکار", "CreditText", 120, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("مانده خالص", "NetText", 125, readOnly: true));
            g.Columns.Add(BankUiUtil.Col("یادداشت", "Note", 150, readOnly: true));
        }
    }

    private void LoadPreview()
    {
        _kpiPanel.Children.Clear();
        var src = (_sourceCombo.SelectedItem as VoucherComboOption<FiscalYearSummaryRow>)?.Value;
        var tgt = (_targetCombo.SelectedItem as VoucherComboOption<FiscalYearSummaryRow>)?.Value;
        if (src is null || tgt is null || src.Id == tgt.Id)
        {
            _executeBtn.IsEnabled = false;
            _closeTempBtn.IsEnabled = false;
            _warningsBorder.Background = FyUi.AmberBg;
            _warningsText.Foreground = FyUi.AmberFg;
            _warningsText.Text = "لطفاً دو سال مالی متفاوت برای مبدأ و مقصد انتخاب کنید.";
            return;
        }

        try
        {
            var p = _svc.PreviewCarryForward(src.Id, tgt.Id);
            _preview = p;

            _kpiPanel.Children.Add(FyUi.KpiMini("نقد و بانک", PersianNumberHelper.FormatMoneyRial(p.CashAndBankTotal)));
            _kpiPanel.Children.Add(FyUi.KpiMini("دریافتنی مشتریان", PersianNumberHelper.FormatMoneyRial(p.ReceivablesTotal)));
            _kpiPanel.Children.Add(FyUi.KpiMini("پرداختنی تأمین‌کنندگان", PersianNumberHelper.FormatMoneyRial(p.PayablesTotal)));
            _kpiPanel.Children.Add(FyUi.KpiMini("موجودی کالا (دفتر کل)", PersianNumberHelper.FormatMoneyRial(p.InventoryLedgerTotal)));
            _kpiPanel.Children.Add(FyUi.KpiMini("چک‌های باز (دریافتنی / پرداختنی)",
                $"{PersianNumberHelper.ToPersianDigits(p.OpenChecks.OpenReceivedCount.ToString())} / {PersianNumberHelper.ToPersianDigits(p.OpenChecks.OpenPayableCount.ToString())}"));
            _kpiPanel.Children.Add(FyUi.KpiMini("سود/زیان انتقالی به ۳۲۰۰", PersianNumberHelper.FormatMoneyRial(p.ProjectedNetProfitToRetainedEarnings)));
            _kpiPanel.Children.Add(FyUi.KpiMini("جمع سند افتتاحیه",
                p.IsBalanced ? $"متوازن ({PersianNumberHelper.FormatMoney(p.TotalDebit)})" : "نامتوازن!",
                p.IsBalanced ? FyUi.GreenFg : FyUi.RedFg));

            if (p.Warnings.Count > 0)
            {
                _warningsBorder.Background = p.AlreadyCarriedForward || !p.IsBalanced ? FyUi.RedBg : FyUi.AmberBg;
                _warningsBorder.BorderBrush = p.AlreadyCarriedForward || !p.IsBalanced ? FyUi.RedFg : FyUi.AmberFg;
                _warningsBorder.BorderThickness = new Thickness(1);
                _warningsText.Foreground = p.AlreadyCarriedForward || !p.IsBalanced ? FyUi.RedFg : FyUi.AmberFg;
                _warningsText.Text = string.Join("\n", p.Warnings.Select(w => "• " + w));
            }
            else
            {
                _warningsBorder.Background = FyUi.GreenBg;
                _warningsBorder.BorderBrush = FyUi.GreenFg;
                _warningsBorder.BorderThickness = new Thickness(1);
                _warningsText.Foreground = FyUi.GreenFg;
                _warningsText.Text = "✓ همه مانده‌ها متوازن و آماده انتقال به سال مقصد هستند. حساب‌های درآمد و هزینه مستقیماً منتقل نمی‌شوند.";
            }

            _openingGrid.ItemsSource = p.OpeningLines.Select(l => new
            {
                Code = l.AccountCode,
                Name = l.AccountName,
                Category = l.Category,
                Note = l.SubLedgerNote ?? "—",
                DebitText = PersianNumberHelper.FormatMoney(l.OpeningDebit),
                CreditText = PersianNumberHelper.FormatMoney(l.OpeningCredit),
            }).ToList();

            _cashBankGrid.ItemsSource = MapSub(p.CashBankDetails);
            _customerGrid.ItemsSource = MapSub(p.CustomerDetails);
            _supplierGrid.ItemsSource = MapSub(p.SupplierDetails);

            _closeTempBtn.IsEnabled = !src.IsClosed && !p.SourceTemporaryAccountsClosed;
            _executeBtn.IsEnabled = !tgt.IsClosed && !p.AlreadyCarriedForward && p.IsBalanced && p.OpeningLines.Count >= 2;
        }
        catch (Exception ex)
        {
            _executeBtn.IsEnabled = false;
            _warningsBorder.Background = FyUi.RedBg;
            _warningsText.Foreground = FyUi.RedFg;
            _warningsText.Text = ex.Message;
        }
    }

    private sealed record SubLedgerGridRow(
        string Kind,
        string Code,
        string Name,
        string DebitText,
        string CreditText,
        string NetText,
        string Note);

    private static List<SubLedgerGridRow> MapSub(List<CarryForwardSubLedgerLine> list) =>
        list.Select(x => new SubLedgerGridRow(
            x.Kind,
            x.Code,
            x.Name,
            PersianNumberHelper.FormatMoney(x.Debit),
            PersianNumberHelper.FormatMoney(x.Credit),
            PersianNumberHelper.FormatMoney(x.NetBalance),
            x.Note)).ToList();

    private void OnCloseTempClick(object sender, RoutedEventArgs e)
    {
        var src = (_sourceCombo.SelectedItem as VoucherComboOption<FiscalYearSummaryRow>)?.Value;
        if (src is null) return;
        if (MessageBox.Show(this,
                $"آیا حساب‌های موقت (درآمد و هزینه) سال مالی «{src.Title}» با ثبت سند اختتامیه به سود و زیان انباشته (۳۲۰۰) بسته شوند؟\nقبل از اجرا نسخه پشتیبان امن گرفته می‌شود.",
                "تأیید بستن حساب‌های موقت", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            var res = _svc.CloseTemporaryAccounts(src.Id, _username);
            HasChanges = true;
            MessageBox.Show(this, $"{res.Message}\n\nمسیر پشتیبان:\n{res.BackupPath}", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            LoadPreview();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnExecuteClick(object sender, RoutedEventArgs e)
    {
        if (_preview is null) return;
        if (MessageBox.Show(this,
                $"آیا از انتقال مانده‌ها از «{_preview.SourceTitle}» به «{_preview.TargetTitle}» به جمع متوازن {PersianNumberHelper.FormatMoneyRial(_preview.TotalDebit)} اطمینان دارید؟\nقبل از ثبت سند افتتاحیه، نسخه پشتیبان امن SQLite گرفته و سلامت آن بررسی می‌شود.",
                "تأیید نهایی انتقال مانده‌ها", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            var res = _svc.ExecuteCarryForward(
                _preview.SourceFiscalYearId,
                _preview.TargetFiscalYearId,
                _username,
                _autoCloseTempBox.IsChecked == true);
            HasChanges = true;
            MessageBox.Show(this, $"{res.Message}\n\nمسیر پشتیبان تأییدشده:\n{res.BackupPath}", "انتقال موفق", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در انتقال مانده‌ها", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void SelectById(ComboBox cb, int? id)
    {
        if (!id.HasValue) return;
        foreach (var item in cb.Items)
        {
            if (item is VoucherComboOption<FiscalYearSummaryRow> opt && opt.Value.Id == id.Value)
            {
                cb.SelectedItem = item;
                break;
            }
        }
    }
}

public sealed class CloseFiscalYearDialog : Window
{
    private readonly FiscalYearManagementService _svc;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly TextBox _noteBox = new() { MinHeight = 46, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 4, 8, 4) };
    private readonly CheckBox _confirmBox = new() { Content = "تأیید می‌کنم پس از بستن سال مالی، تمام اسناد آن فقط‌خواندنی و غیرقابل حذف/ویرایش شوند.", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _closeFyBtn = new() { Content = "بستن نهایی سال مالی", Padding = new Thickness(18, 6, 18, 6), Margin = new Thickness(0, 0, 8, 0), IsEnabled = false };

    public bool HasClosed { get; private set; }

    public CloseFiscalYearDialog(string dbPath, int fiscalYearId, string username)
    {
        _svc = new FiscalYearManagementService(dbPath);
        _fiscalYearId = fiscalYearId;
        _username = username;

        var preview = _svc.PreviewCloseFiscalYear(fiscalYearId);

        Title = $"بستن سال مالی — {preview.Title} | NovinBin";
        Width = 760;
        Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = FyUi.SurfaceBg;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            $"چک‌لیست بستن سال مالی «{preview.Title}»",
            "عملیات بستن سال مالی کاملاً مستقل از ایجاد سال جدید است و قبل از اجرا نسخه پشتیبان تأییدشده SQLite ایجاد می‌شود.");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var kpis = new WrapPanel { Margin = new Thickness(14, 10, 14, 6) };
        kpis.Children.Add(FyUi.KpiMini("تعداد کل اسناد", PersianNumberHelper.ToPersianDigits(preview.TotalDocuments.ToString())));
        kpis.Children.Add(FyUi.KpiMini("اسناد نامتوازن", PersianNumberHelper.ToPersianDigits(preview.UnbalancedDocuments.ToString()), preview.UnbalancedDocuments == 0 ? FyUi.GreenFg : FyUi.RedFg));
        kpis.Children.Add(FyUi.KpiMini("اسناد پیش‌نویس", PersianNumberHelper.ToPersianDigits(preview.DraftDocuments.ToString()), preview.DraftDocuments == 0 ? FyUi.GreenFg : FyUi.RedFg));
        kpis.Children.Add(FyUi.KpiMini("جمع دارایی‌ها", PersianNumberHelper.FormatMoneyRial(preview.TotalAssets)));
        kpis.Children.Add(FyUi.KpiMini("سود (زیان) دوره", PersianNumberHelper.FormatMoneyRial(preview.NetProfit)));
        Grid.SetRow(kpis, 1);
        root.Children.Add(kpis);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 32, Margin = new Thickness(14, 0, 14, 8) };
        grid.Columns.Add(BankUiUtil.Col("#", "OrderText", 42, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("مورد بررسی", "Title", 185, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("وضعیت", "StatusText", 130, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("توضیحات", "Details", 260, isStar: true, readOnly: true));
        grid.ItemsSource = preview.Checklist.Select(c => new
        {
            OrderText = PersianNumberHelper.ToPersianDigits(c.Order.ToString()),
            c.Title,
            StatusText = (c.IsPassed ? "✓ " : (c.IsBlocking ? "✗ " : "⚠ ")) + c.StatusText,
            c.Details,
        }).ToList();
        Grid.SetRow(grid, 2);
        root.Children.Add(grid);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var fSp = new StackPanel();
        fSp.Children.Add(new TextBlock { Text = "یادداشت بستن سال مالی (اختیاری):", FontSize = 11.4, Foreground = FyUi.MutedFg, Margin = new Thickness(0, 0, 0, 3) });
        fSp.Children.Add(_noteBox);
        fSp.Children.Add(_confirmBox);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        _confirmBox.Checked += (_, _) => _closeFyBtn.IsEnabled = preview.CanClose;
        _confirmBox.Unchecked += (_, _) => _closeFyBtn.IsEnabled = false;
        _closeFyBtn.Style = BankUiUtil.TryStyle("DangerButton");
        _closeFyBtn.Click += OnCloseFiscalYearClick;
        var cancelBtn = new Button { Content = "انصراف", Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        cancelBtn.Click += (_, _) => DialogResult = false;
        btns.Children.Add(_closeFyBtn);
        btns.Children.Add(cancelBtn);
        fSp.Children.Add(btns);
        footer.Child = fSp;
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
    }

    private void OnCloseFiscalYearClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var res = _svc.CloseFiscalYear(_fiscalYearId, _username, _noteBox.Text.Trim());
            HasClosed = true;
            MessageBox.Show(this,
                $"{res.Message}\n\nمسیر پشتیبان تأییدشده:\n{res.BackupPath}",
                "سال مالی بسته شد", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در بستن سال مالی", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}

public sealed class FiscalYearDetailsDialog : Window
{
    public bool HasChanges { get; private set; }

    public FiscalYearDetailsDialog(string dbPath, FiscalYearSummaryRow fy, string username, bool isAdmin)
    {
        var svc = new FiscalYearManagementService(dbPath);
        var logs = svc.GetAuditHistory(fy.Id);

        Title = $"جزئیات سال مالی — {fy.Title} | NovinBin";
        Width = 760;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = FyUi.SurfaceBg;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            $"اطلاعات کامل {fy.Title} ({fy.StatusLabel})",
            $"بازه: {FyUi.Jalali(fy.StartDate)} تا {FyUi.Jalali(fy.EndDate)}");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var infoCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(14, 10, 14, 8),
        };
        var infoText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            LineHeight = 22,
            Text =
                $"• وضعیت: {fy.StatusLabel}   |   سال جاری: {(fy.IsDefault ? "بله" : "خیر")}   |   تعداد اسناد: {PersianNumberHelper.ToPersianDigits(fy.DocumentCount.ToString())} (پیش‌نویس: {PersianNumberHelper.ToPersianDigits(fy.DraftCount.ToString())}، نامتوازن: {PersianNumberHelper.ToPersianDigits(fy.UnbalancedCount.ToString())})\n" +
                $"• ایجاد توسط: {fy.CreatedBy ?? "—"} ({FyUi.JalaliDateTime(fy.CreatedAt)})\n" +
                $"• انتقال مانده: {(fy.CarryForwardCompleted ? $"انجام شده از «{fy.SourceFiscalYearTitle ?? "—"}» توسط {fy.CarryForwardBy ?? "—"} ({FyUi.JalaliDateTime(fy.CarryForwardAt)})" : "انجام نشده")}\n" +
                $"• حساب‌های موقت: {(fy.TemporaryAccountsClosed ? "بسته شده" : "باز")}   |   آخرین فعالیت: {FyUi.JalaliDateTime(fy.LastActivityAt)}\n" +
                $"• بستن سال: {(fy.IsClosed ? $"بسته شده توسط {fy.ClosedBy ?? "—"} ({FyUi.JalaliDateTime(fy.ClosedAt)}) — {fy.CloseNote ?? "-"}" : "—")}\n" +
                $"• آخرین بازگشایی: {(fy.ReopenedAt.HasValue ? $"{fy.ReopenedBy ?? "—"} ({FyUi.JalaliDateTime(fy.ReopenedAt)}) — دلیل: {fy.ReopenReason ?? "-"}" : "—")}\n" +
                $"• توضیحات: {fy.Description ?? "—"}"
        };
        infoCard.Child = infoText;
        Grid.SetRow(infoCard, 1);
        root.Children.Add(infoCard);

        var auditGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 28, Margin = new Thickness(14, 0, 14, 8) };
        auditGrid.Columns.Add(BankUiUtil.Col("زمان", "TimeText", 130, readOnly: true));
        auditGrid.Columns.Add(BankUiUtil.Col("کاربر", "Username", 95, readOnly: true));
        auditGrid.Columns.Add(BankUiUtil.Col("عملیات", "ActionText", 145, readOnly: true));
        auditGrid.Columns.Add(BankUiUtil.Col("جزئیات / مسیر پشتیبان", "Details", 300, isStar: true, readOnly: true));
        auditGrid.ItemsSource = logs.Select(l => new
        {
            TimeText = FyUi.JalaliDateTime(l.Timestamp),
            Username = l.Username ?? "—",
            ActionText = l.Action switch
            {
                "FiscalYear.Create" => "ایجاد سال مالی",
                "FiscalYear.Activate" => "فعال‌سازی سال مالی",
                "FiscalYear.CarryForward" => "انتقال مانده‌ها",
                "FiscalYear.CloseTemporaryAccounts" => "بستن حساب‌های موقت",
                "FiscalYear.Close" => "بستن سال مالی",
                "FiscalYear.Reopen" => "بازگشایی سال مالی",
                _ => l.Action,
            },
            l.Details,
        }).ToList();
        Grid.SetRow(auditGrid, 2);
        root.Children.Add(auditGrid);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var fStack = new StackPanel();
        if (fy.IsClosed && isAdmin)
        {
            var reasonBox = new TextBox { MinHeight = 30, Margin = new Thickness(0, 3, 8, 0), Padding = new Thickness(8, 2, 8, 2) };
            var reopenGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            reopenGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            reopenGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            reopenGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            reopenGrid.Children.Add(new TextBlock { Text = "دلیل بازگشایی:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontWeight = FontWeights.SemiBold });
            Grid.SetColumn(reasonBox, 1);
            reopenGrid.Children.Add(reasonBox);
            var reopenBtn = new Button { Content = "بازگشایی سال مالی (مدیر)", Padding = new Thickness(12, 5, 12, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
            reopenBtn.Click += (_, _) =>
            {
                try
                {
                    var res = svc.ReopenFiscalYear(fy.Id, username, reasonBox.Text.Trim());
                    HasChanges = true;
                    MessageBox.Show(this, $"{res.Message}\n\nمسیر پشتیبان:\n{res.BackupPath}", "بازگشایی موفق", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            Grid.SetColumn(reopenBtn, 2);
            reopenGrid.Children.Add(reopenBtn);
            fStack.Children.Add(reopenGrid);
        }

        var closeBtn = new Button { Content = "بستن پنجره", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 5, 16, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        closeBtn.Click += (_, _) => Close();
        fStack.Children.Add(closeBtn);
        footer.Child = fStack;
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
    }
}

public sealed class MultiYearCompareDialog : Window
{
    public MultiYearCompareDialog(string dbPath)
    {
        var svc = new FiscalYearManagementService(dbPath);
        var years = svc.GetSummaries();

        Title = "مقایسه گزارش‌های چندساله | NovinBin";
        Width = 920;
        Height = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = FyUi.SurfaceBg;

        var checks = new List<(CheckBox Box, FiscalYearSummaryRow Fy)>();
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = FyUi.HeaderBar(
            "مقایسه سود و زیان و تراز آزمایشی چندساله",
            "سال‌های مالی مورد نظر را انتخاب کنید تا ارقام هر سال به‌طور مستقل کنار یکدیگر مقایسه شوند.");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var bar = new Border
        {
            Background = Brushes.White,
            BorderBrush = FyUi.CardBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 8, 14, 8),
        };
        var wp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var fy in years)
        {
            var cb = new CheckBox
            {
                Content = $"{fy.Title} ({fy.StatusLabel})",
                IsChecked = true,
                Margin = new Thickness(0, 0, 14, 2),
                VerticalAlignment = VerticalAlignment.Center,
            };
            checks.Add((cb, fy));
            wp.Children.Add(cb);
        }

        var pnlBtn = new Button { Content = "مقایسه سود و زیان", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(10, 0, 8, 0) };
        var tbBtn = new Button { Content = "تراز آزمایشی چندساله", Padding = new Thickness(12, 5, 12, 5), Style = BankUiUtil.TryStyle("SecondaryButton") };
        wp.Children.Add(pnlBtn);
        wp.Children.Add(tbBtn);
        bar.Child = wp;
        Grid.SetRow(bar, 1);
        root.Children.Add(bar);

        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 30, Margin = new Thickness(14, 10, 14, 14) };
        Grid.SetRow(grid, 2);
        root.Children.Add(grid);

        void ShowPnl()
        {
            var selected = checks.Where(c => c.Box.IsChecked == true).Select(c => c.Fy).ToList();
            if (selected.Count == 0) return;

            var rows = svc.GetMultiYearProfitLoss(selected.Select(y => y.Id));
            grid.Columns.Clear();
            grid.Columns.Add(BankUiUtil.Col("سرفصل صورت سود و زیان", "Label", 230, isStar: true, readOnly: true));
            for (var i = 0; i < selected.Count; i++)
                grid.Columns.Add(BankUiUtil.Col(selected[i].Title, $"Y{i}", 155, readOnly: true));

            var data = rows.Select(r =>
            {
                IDictionary<string, object?> exp = new System.Dynamic.ExpandoObject();
                exp["Label"] = r.Label;
                for (var i = 0; i < selected.Count; i++)
                {
                    var val = r.AmountsByFiscalYear.TryGetValue(selected[i].Id, out var v) ? v : 0m;
                    exp[$"Y{i}"] = PersianNumberHelper.FormatMoney(val);
                }
                return exp;
            }).ToList();
            grid.ItemsSource = data;
        }

        void ShowTb()
        {
            var selected = checks.Where(c => c.Box.IsChecked == true).Select(c => c.Fy).ToList();
            if (selected.Count == 0) return;

            var rows = svc.GetMultiYearTrialBalance(selected.Select(y => y.Id));
            grid.Columns.Clear();
            grid.Columns.Add(BankUiUtil.Col("سال مالی", "FiscalYearTitle", 130, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("کد", "AccountCode", 78, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("نام حساب", "AccountName", 180, isStar: true, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("گردش بدهکار", "TotalDebit", 125, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("گردش بستانکار", "TotalCredit", 125, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("مانده بدهکار", "BalanceDebit", 125, readOnly: true));
            grid.Columns.Add(BankUiUtil.Col("مانده بستانکار", "BalanceCredit", 125, readOnly: true));
            grid.ItemsSource = rows.Select(r => new
            {
                r.FiscalYearTitle,
                r.AccountCode,
                r.AccountName,
                TotalDebit = PersianNumberHelper.FormatMoney(r.TotalDebit),
                TotalCredit = PersianNumberHelper.FormatMoney(r.TotalCredit),
                BalanceDebit = PersianNumberHelper.FormatMoney(r.BalanceDebit),
                BalanceCredit = PersianNumberHelper.FormatMoney(r.BalanceCredit),
            }).ToList();
        }

        pnlBtn.Click += (_, _) => ShowPnl();
        tbBtn.Click += (_, _) => ShowTb();
        Content = root;
        ShowPnl();
    }
}
