using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

internal static class PartyDialogHelpers
{
    public static FontFamily Font => (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
    public static Brush BrushRes(string key) => (Brush)System.Windows.Application.Current.FindResource(key);
    public static Style StyleRes(string key) => (Style)System.Windows.Application.Current.FindResource(key);

    public static Border MakeCard(Thickness? margin = null) => new()
    {
        Style = StyleRes("SurfacePanel"),
        Padding = new Thickness(14, 12, 14, 12),
        Margin = margin ?? new Thickness(0, 0, 0, 10),
    };

    public static void AddLabeled(Grid grid, int col, string label, UIElement control)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushRes("TextLightBrush"),
            Margin = new Thickness(0, 0, 0, 4),
        });
        sp.Children.Add(control);
        Grid.SetColumn(sp, col);
        grid.Children.Add(sp);
    }

    public static StackPanel MakeJalaliDatePanel(TextBox y, TextBox m, TextBox d)
    {
        y.Width = 58; y.MinHeight = 30; y.TextAlignment = TextAlignment.Center;
        m.Width = 38; m.MinHeight = 30; m.TextAlignment = TextAlignment.Center;
        d.Width = 38; d.MinHeight = 30; d.TextAlignment = TextAlignment.Center;
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        p.Children.Add(y);
        p.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 3, 0) });
        p.Children.Add(m);
        p.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 3, 0) });
        p.Children.Add(d);
        return p;
    }

    public static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    public static Border MakeHeader(string title, string subtitle)
    {
        var header = new Border { Background = BrushRes("NavyBrush"), Padding = new Thickness(18, 12, 18, 12) };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        stack.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = BrushRes("BrandOrangeBrush"), Margin = new Thickness(0, 3, 0, 0) });
        header.Child = stack;
        return header;
    }

    public static Border MakeFooter(string okLabel, Action onOk, string cancelLabel, TextBlock? errText = null)
    {
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (errText is not null)
        {
            errText.VerticalAlignment = VerticalAlignment.Center;
            errText.Margin = new Thickness(0, 0, 12, 0);
            errText.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(errText, 0);
            g.Children.Add(errText);
        }

        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = okLabel, MinWidth = 135, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => onOk();
        var cancel = new Button { Content = cancelLabel, IsCancel = true, Style = StyleRes("SecondaryButton"), MinWidth = 90 };
        panel.Children.Add(ok);
        panel.Children.Add(cancel);
        Grid.SetColumn(panel, 1);
        g.Children.Add(panel);
        footer.Child = g;
        return footer;
    }

    public static void InitWindow(Window win, string title, double width, double height, double minW, double minH)
    {
        win.Title = title;
        win.Width = width;
        win.Height = height;
        win.MinWidth = minW;
        win.MinHeight = minH;
        win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        win.FlowDirection = FlowDirection.RightToLeft;
        win.FontFamily = Font;
        win.Background = BrushRes("SurfaceBrush");
    }
}

public sealed class PartyGroupOption
{
    public int? Id { get; init; }
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

public sealed class PartyPhoneRowVm
{
    public PartyPhoneType Type { get; set; }
    public string Number { get; set; } = "";
    public string? Label { get; set; }
    public bool IsPrimary { get; set; }
    public string TypeLabel => Type == PartyPhoneType.Mobile ? "موبایل" : "تلفن ثابت";
    public string PrimaryLabel => IsPrimary ? "اصلی" : "—";
}

public sealed class PartyBankRowVm
{
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string? Iban { get; set; }
    public string? CardNumber { get; set; }
    public string? AccountHolderName { get; set; }
    public bool IsPrimary { get; set; }
    public string PrimaryLabel => IsPrimary ? "اصلی" : "—";
}

public sealed class PartyEditorDialog : Window
{
    private readonly int? _editingId;
    private readonly string _suggestedCode;
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Visibility = Visibility.Collapsed };

    // Tab 1: Basic Info
    private readonly TextBox _codeBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly ComboBox _typeBox = new() { MinHeight = 32 };
    private readonly Grid _individualPanel = new();
    private readonly Grid _legalPanel = new();
    private readonly TextBox _firstNameBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _lastNameBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _companyNameBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _nationalIdBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBlock _nationalIdLabel = new() { Text = "کد ملی", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush"), Margin = new Thickness(0, 0, 0, 4) };
    private readonly TextBox _economicCodeBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly CheckBox _isCustomerBox = new() { Content = "مشتری", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 0) };
    private readonly CheckBox _isSupplierBox = new() { Content = "تأمین‌کننده", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 0) };
    private readonly CheckBox _isSellerBox = new() { Content = "فروشنده", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 0) };
    private readonly ComboBox _groupBox = new() { MinHeight = 32, DisplayMemberPath = "Label" };
    private readonly CheckBox _isActiveBox = new() { Content = "طرف حساب فعال است (امکان انتخاب در فاکتورها، پیش‌فاکتورها و چک‌های جدید)", IsChecked = true, FontWeight = FontWeights.SemiBold };

    // Tab 2: Financial Info
    private readonly TextBox _openingBalanceBox = new() { MinHeight = 32, Text = "0", TextAlignment = TextAlignment.Center };
    private readonly ComboBox _openingNatureBox = new() { MinHeight = 32 };
    private readonly TextBox _creditLimitBox = new() { MinHeight = 32, Text = "0", TextAlignment = TextAlignment.Center };
    private readonly ComboBox _creditBehaviorBox = new() { MinHeight = 32 };
    private readonly CheckBox _allowCheckBox = new() { Content = "مجاز به دریافت چک از این مشتری (در فاکتور فروش و ثبت چک دریافتی)", IsChecked = true, FontWeight = FontWeights.SemiBold };

    // Tab 3: Contact Info
    private readonly ObservableCollection<PartyPhoneRowVm> _phones = new();
    private readonly ComboBox _newPhoneTypeBox = new() { MinHeight = 30, Width = 110 };
    private readonly TextBox _newPhoneNumberBox = new() { MinHeight = 30, Width = 175, TextAlignment = TextAlignment.Center };
    private readonly TextBox _newPhoneLabelBox = new() { MinHeight = 30, Width = 130 };
    private readonly CheckBox _newPhonePrimaryBox = new() { Content = "شماره اصلی", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly DataGrid _phonesGrid = new() { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, Height = 190 };
    private readonly TextBox _emailBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };

    // Tab 4: Extra Info & Bank Accounts
    private readonly ComboBox _genderBox = new() { MinHeight = 32 };
    private readonly TextBox _birthY = new(), _birthM = new(), _birthD = new();
    private readonly TextBox _marY = new(), _marM = new(), _marD = new();
    private readonly TextBox _provinceBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _cityBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _postalCodeBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3), TextAlignment = TextAlignment.Center };
    private readonly TextBox _addressBox = new() { MinHeight = 56, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 6, 8, 6) };
    private readonly TextBox _notesBox = new() { MinHeight = 56, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 6, 8, 6) };

    private readonly ObservableCollection<PartyBankRowVm> _banks = new();
    private readonly TextBox _bankNameBox = new() { MinHeight = 28 };
    private readonly TextBox _bankAccNumBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _bankIbanBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _bankCardBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _bankHolderBox = new() { MinHeight = 28 };
    private readonly CheckBox _bankPrimaryBox = new() { Content = "حساب اصلی", VerticalAlignment = VerticalAlignment.Center };
    private readonly DataGrid _banksGrid = new() { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, Height = 135 };

    public PartySaveInput? ResultInput { get; private set; }

    public PartyEditorDialog(List<PartyGroup> groups, string suggestedCode, Party? existing = null)
    {
        _editingId = existing?.Id;
        _suggestedCode = suggestedCode;

        PartyDialogHelpers.InitWindow(
            this,
            existing is null ? "تعریف طرف حساب جدید | NovinBin" : $"ویرایش طرف حساب «{existing.DisplayName}» | NovinBin",
            860, 680, 740, 560);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = PartyDialogHelpers.MakeHeader(
            existing is null ? "طرف حساب جدید" : $"ویرایش طرف حساب — {existing.DisplayName}",
            "مدیریت یکپارچه اطلاعات اصلی، مالی، تماس و حساب‌های بانکی (الگوگرفته از حسابداری دشت)");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var tabs = new TabControl { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(12, 10, 12, 6) };
        tabs.Items.Add(BuildTab1Basic(groups));
        tabs.Items.Add(BuildTab2Financial());
        tabs.Items.Add(BuildTab3Contact());
        tabs.Items.Add(BuildTab4Extra());
        Grid.SetRow(tabs, 1);
        root.Children.Add(tabs);

        var footer = PartyDialogHelpers.MakeFooter(
            existing is null ? "ثبت طرف حساب" : "ذخیره تغییرات",
            OnSave,
            "انصراف",
            _errText);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        if (existing is not null)
            LoadExisting(existing, groups);
        else
        {
            _codeBox.Text = suggestedCode;
            UpdateTypePanels();
        }
    }

    private TabItem BuildTab1Basic(List<PartyGroup> groups)
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4, 10, 4, 4) };
        var body = new StackPanel();

        // Code & Type Card
        var c1 = PartyDialogHelpers.MakeCard();
        var g1 = new Grid();
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        PartyDialogHelpers.AddLabeled(g1, 0, "کد یکتای طرف حساب *", _codeBox);

        var autoBtn = new Button
        {
            Content = "کد خودکار",
            Style = PartyDialogHelpers.StyleRes("SecondaryButton"),
            MinHeight = 32,
            Margin = new Thickness(6, 20, 0, 0),
            Padding = new Thickness(10, 2, 10, 2),
        };
        autoBtn.Click += (_, _) => _codeBox.Text = _suggestedCode;
        Grid.SetColumn(autoBtn, 1);
        g1.Children.Add(autoBtn);

        _typeBox.ItemsSource = new[] { "شخص حقیقی", "شخص حقوقی (شرکت/سازمان)" };
        _typeBox.SelectedIndex = 0;
        _typeBox.SelectionChanged += (_, _) => UpdateTypePanels();
        PartyDialogHelpers.AddLabeled(g1, 3, "نوع طرف حساب", _typeBox);

        var groupOptions = new List<PartyGroupOption> { new() { Id = null, Label = "— بدون گروه —" } };
        foreach (var g in groups.OrderBy(x => x.Name))
            groupOptions.Add(new PartyGroupOption { Id = g.Id, Label = $"{g.Code} — {g.Name}{(g.IsActive ? "" : " (غیرفعال)")}" });
        _groupBox.ItemsSource = groupOptions;
        _groupBox.SelectedIndex = 0;
        PartyDialogHelpers.AddLabeled(g1, 5, "گروه طرف حساب", _groupBox);
        c1.Child = g1;
        body.Children.Add(c1);

        // Name / ID Card
        var c2 = PartyDialogHelpers.MakeCard();
        var s2 = new StackPanel();

        _individualPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _individualPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        _individualPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(_individualPanel, 0, "نام", _firstNameBox);
        PartyDialogHelpers.AddLabeled(_individualPanel, 2, "نام خانوادگی *", _lastNameBox);
        s2.Children.Add(_individualPanel);

        _legalPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(_legalPanel, 0, "نام شرکت / سازمان *", _companyNameBox);
        _legalPanel.Visibility = Visibility.Collapsed;
        s2.Children.Add(_legalPanel);

        var idGrid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var nidStack = new StackPanel();
        nidStack.Children.Add(_nationalIdLabel);
        nidStack.Children.Add(_nationalIdBox);
        Grid.SetColumn(nidStack, 0);
        idGrid.Children.Add(nidStack);

        PartyDialogHelpers.AddLabeled(idGrid, 2, "کد اقتصادی", _economicCodeBox);
        s2.Children.Add(idGrid);
        c2.Child = s2;
        body.Children.Add(c2);

        // Roles & Status Card
        var c3 = PartyDialogHelpers.MakeCard();
        var s3 = new StackPanel();
        s3.Children.Add(new TextBlock
        {
            Text = "نقش طرف حساب (امکان انتخاب همزمان چند نقش وجود دارد) *",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 10),
        });
        var rolesRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        rolesRow.Children.Add(_isCustomerBox);
        rolesRow.Children.Add(_isSupplierBox);
        rolesRow.Children.Add(_isSellerBox);
        s3.Children.Add(rolesRow);

        var sep = new Border { Height = 1, Background = PartyDialogHelpers.BrushRes("BorderBrush"), Margin = new Thickness(0, 0, 0, 12) };
        s3.Children.Add(sep);
        s3.Children.Add(_isActiveBox);
        c3.Child = s3;
        body.Children.Add(c3);

        scroll.Content = body;
        return new TabItem { Header = "  ۱. اطلاعات اصلی  ", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Content = scroll };
    }

    private TabItem BuildTab2Financial()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4, 10, 4, 4) };
        var body = new StackPanel();

        var c1 = PartyDialogHelpers.MakeCard();
        var s1 = new StackPanel();
        s1.Children.Add(new TextBlock
        {
            Text = "مانده اولیه حساب (سند افتتاحیه متوازن)",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });
        var g1 = new Grid();
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(g1, 0, "مبلغ مانده اولیه (ریال)", _openingBalanceBox);
        _openingNatureBox.ItemsSource = new[] { "بدهکار (طرف حساب بدهکار است)", "بستانکار (طرف حساب بستانکار است)" };
        _openingNatureBox.SelectedIndex = 0;
        PartyDialogHelpers.AddLabeled(g1, 2, "ماهیت مانده اولیه", _openingNatureBox);
        s1.Children.Add(g1);

        s1.Children.Add(new Border
        {
            Background = PartyDialogHelpers.BrushRes("BrandBlueSoftBrush"),
            BorderBrush = PartyDialogHelpers.BrushRes("BrandBlueBrush"),
            BorderThickness = new Thickness(0, 0, 3, 0),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 12, 0, 0),
            Child = new TextBlock
            {
                Text = "مانده اولیه به‌صورت سند حسابداری واقعی و متوازن بین حساب دریافتنی/پرداختنی طرف حساب (۱۲۱۰ یا ۲۱۱۱) و سرمایه (۳۱۰۰) ثبت می‌شود. در صورت ویرایش مانده اولیه، سند قبلی به‌صورت خودکار برگشت داده شده و سند جدید ثبت می‌گردد.",
                FontSize = 11.5,
                Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
                TextWrapping = TextWrapping.Wrap,
            },
        });
        c1.Child = s1;
        body.Children.Add(c1);

        var c2 = PartyDialogHelpers.MakeCard();
        var s2 = new StackPanel();
        s2.Children.Add(new TextBlock
        {
            Text = "اعتبار مشتری و کنترل دریافت چک",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });
        var g2 = new Grid();
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(g2, 0, "سقف اعتبار مشتری (ریال، ۰ = نامحدود)", _creditLimitBox);
        _creditBehaviorBox.ItemsSource = new[] { "هشدار (ثبت با تأیید کاربر)", "جلوگیری از ثبت فاکتور نسیه" };
        _creditBehaviorBox.SelectedIndex = 0;
        PartyDialogHelpers.AddLabeled(g2, 2, "رفتار سیستم هنگام عبور از سقف اعتبار", _creditBehaviorBox);
        s2.Children.Add(g2);

        _allowCheckBox.Margin = new Thickness(0, 14, 0, 0);
        s2.Children.Add(_allowCheckBox);
        c2.Child = s2;
        body.Children.Add(c2);

        scroll.Content = body;
        return new TabItem { Header = "  ۲. اطلاعات مالی  ", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Content = scroll };
    }

    private TabItem BuildTab3Contact()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4, 10, 4, 4) };
        var body = new StackPanel();

        var c1 = PartyDialogHelpers.MakeCard();
        var s1 = new StackPanel();
        s1.Children.Add(new TextBlock
        {
            Text = "شماره‌های تماس (امکان ثبت چندین شماره موبایل و تلفن ثابت)",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });

        _newPhoneTypeBox.ItemsSource = new[] { "موبایل", "تلفن ثابت" };
        _newPhoneTypeBox.SelectedIndex = 0;

        var addRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        addRow.Children.Add(new TextBlock { Text = "نوع:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        addRow.Children.Add(_newPhoneTypeBox);
        addRow.Children.Add(new TextBlock { Text = "شماره:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        addRow.Children.Add(_newPhoneNumberBox);
        addRow.Children.Add(new TextBlock { Text = "عنوان:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        addRow.Children.Add(_newPhoneLabelBox);
        addRow.Children.Add(_newPhonePrimaryBox);
        var addPhoneBtn = new Button { Content = "+ افزودن", MinHeight = 30, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(10, 0, 0, 0) };
        addPhoneBtn.Click += (_, _) => OnAddPhone();
        addRow.Children.Add(addPhoneBtn);
        s1.Children.Add(addRow);

        _phonesGrid.Columns.Add(new DataGridTextColumn { Header = "نوع", Binding = new Binding("TypeLabel"), Width = new DataGridLength(90) });
        _phonesGrid.Columns.Add(new DataGridTextColumn { Header = "شماره تماس", Binding = new Binding("Number"), Width = new DataGridLength(175) });
        _phonesGrid.Columns.Add(new DataGridTextColumn { Header = "عنوان / توضیح", Binding = new Binding("Label"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _phonesGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("PrimaryLabel"), Width = new DataGridLength(80) });
        _phonesGrid.ItemsSource = _phones;
        s1.Children.Add(_phonesGrid);

        var phoneActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var setPrimaryBtn = new Button { Content = "تعیین به‌عنوان شماره اصلی", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Margin = new Thickness(0, 0, 8, 0) };
        setPrimaryBtn.Click += (_, _) => OnSetPrimaryPhone();
        var removePhoneBtn = new Button { Content = "حذف شماره انتخاب‌شده", Style = PartyDialogHelpers.StyleRes("DangerButton"), MinHeight = 28 };
        removePhoneBtn.Click += (_, _) => OnRemovePhone();
        phoneActions.Children.Add(setPrimaryBtn);
        phoneActions.Children.Add(removePhoneBtn);
        s1.Children.Add(phoneActions);
        c1.Child = s1;
        body.Children.Add(c1);

        var c2 = PartyDialogHelpers.MakeCard();
        var emailGrid = new Grid();
        emailGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        emailGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        emailGrid.Children.Add(new TextBlock { Text = "پست الکترونیک (Email):", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_emailBox, 1);
        emailGrid.Children.Add(_emailBox);
        c2.Child = emailGrid;
        body.Children.Add(c2);

        scroll.Content = body;
        return new TabItem { Header = "  ۳. اطلاعات تماس  ", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Content = scroll };
    }

    private TabItem BuildTab4Extra()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(4, 10, 4, 4) };
        var body = new StackPanel();

        // Personal & Address Info
        var c1 = PartyDialogHelpers.MakeCard();
        var s1 = new StackPanel();
        var pRow = new Grid();
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _genderBox.ItemsSource = new[] { "نامشخص", "مرد", "زن" };
        _genderBox.SelectedIndex = 0;
        PartyDialogHelpers.AddLabeled(pRow, 0, "جنسیت", _genderBox);
        PartyDialogHelpers.AddLabeled(pRow, 2, "تاریخ تولد (شمسی)", PartyDialogHelpers.MakeJalaliDatePanel(_birthY, _birthM, _birthD));
        PartyDialogHelpers.AddLabeled(pRow, 4, "تاریخ ازدواج (شمسی)", PartyDialogHelpers.MakeJalaliDatePanel(_marY, _marM, _marD));
        s1.Children.Add(pRow);

        var locRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(locRow, 0, "استان", _provinceBox);
        PartyDialogHelpers.AddLabeled(locRow, 2, "شهر", _cityBox);
        PartyDialogHelpers.AddLabeled(locRow, 4, "کد پستی", _postalCodeBox);
        s1.Children.Add(locRow);

        var addrGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        addrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(addrGrid, 0, "آدرس کامل", _addressBox);
        s1.Children.Add(addrGrid);
        c1.Child = s1;
        body.Children.Add(c1);

        // Bank Accounts Card
        var c2 = PartyDialogHelpers.MakeCard();
        var s2 = new StackPanel();
        s2.Children.Add(new TextBlock
        {
            Text = "حساب‌های بانکی طرف حساب",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });
        var bRow1 = new Grid();
        bRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(bRow1, 0, "نام بانک", _bankNameBox);
        PartyDialogHelpers.AddLabeled(bRow1, 2, "شماره حساب", _bankAccNumBox);
        PartyDialogHelpers.AddLabeled(bRow1, 4, "شماره شبا (IBAN)", _bankIbanBox);
        s2.Children.Add(bRow1);

        var bRow2 = new Grid { Margin = new Thickness(0, 8, 0, 8) };
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        bRow2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        PartyDialogHelpers.AddLabeled(bRow2, 0, "شماره کارت", _bankCardBox);
        PartyDialogHelpers.AddLabeled(bRow2, 2, "نام صاحب حساب", _bankHolderBox);
        Grid.SetColumn(_bankPrimaryBox, 4);
        _bankPrimaryBox.Margin = new Thickness(0, 18, 0, 0);
        bRow2.Children.Add(_bankPrimaryBox);
        var addBankBtn = new Button { Content = "+ افزودن حساب", MinHeight = 28, Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(10, 2, 10, 2) };
        addBankBtn.Click += (_, _) => OnAddBank();
        Grid.SetColumn(addBankBtn, 6);
        bRow2.Children.Add(addBankBtn);
        s2.Children.Add(bRow2);

        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "نام بانک", Binding = new Binding("BankName"), Width = new DataGridLength(110) });
        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "شماره حساب", Binding = new Binding("AccountNumber"), Width = new DataGridLength(130) });
        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "شماره شبا", Binding = new Binding("Iban"), Width = new DataGridLength(180) });
        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "شماره کارت", Binding = new Binding("CardNumber"), Width = new DataGridLength(145) });
        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "صاحب حساب", Binding = new Binding("AccountHolderName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _banksGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("PrimaryLabel"), Width = new DataGridLength(65) });
        _banksGrid.ItemsSource = _banks;
        s2.Children.Add(_banksGrid);

        var bankActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        var setMainBankBtn = new Button { Content = "تعیین حساب اصلی", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 26, Margin = new Thickness(0, 0, 8, 0) };
        setMainBankBtn.Click += (_, _) => OnSetPrimaryBank();
        var remBankBtn = new Button { Content = "حذف حساب انتخاب‌شده", Style = PartyDialogHelpers.StyleRes("DangerButton"), MinHeight = 26 };
        remBankBtn.Click += (_, _) => OnRemoveBank();
        bankActions.Children.Add(setMainBankBtn);
        bankActions.Children.Add(remBankBtn);
        s2.Children.Add(bankActions);
        c2.Child = s2;
        body.Children.Add(c2);

        // Notes Card
        var c3 = PartyDialogHelpers.MakeCard();
        var notesGrid = new Grid();
        notesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(notesGrid, 0, "توضیحات / یادداشت", _notesBox);
        c3.Child = notesGrid;
        body.Children.Add(c3);

        scroll.Content = body;
        return new TabItem { Header = "  ۴. اطلاعات تکمیلی و بانکی  ", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Content = scroll };
    }

    private void UpdateTypePanels()
    {
        var isLegal = _typeBox.SelectedIndex == 1;
        _individualPanel.Visibility = isLegal ? Visibility.Collapsed : Visibility.Visible;
        _legalPanel.Visibility = isLegal ? Visibility.Visible : Visibility.Collapsed;
        _nationalIdLabel.Text = isLegal ? "شناسه ملی شرکت" : "کد ملی";
    }

    private void LoadExisting(Party existing, List<PartyGroup> groups)
    {
        _codeBox.Text = existing.Code;
        _typeBox.SelectedIndex = existing.Type == PartyType.Legal ? 1 : 0;
        UpdateTypePanels();
        _firstNameBox.Text = existing.FirstName ?? "";
        _lastNameBox.Text = existing.LastName ?? "";
        _companyNameBox.Text = existing.CompanyName ?? "";
        _nationalIdBox.Text = existing.NationalId ?? "";
        _economicCodeBox.Text = existing.EconomicCode ?? "";
        _isCustomerBox.IsChecked = existing.IsCustomer;
        _isSupplierBox.IsChecked = existing.IsSupplier;
        _isSellerBox.IsChecked = existing.IsSeller;
        _isActiveBox.IsChecked = existing.IsActive;

        if (existing.PartyGroupId.HasValue && _groupBox.ItemsSource is IEnumerable<PartyGroupOption> opts)
        {
            var match = opts.FirstOrDefault(o => o.Id == existing.PartyGroupId.Value);
            if (match is not null) _groupBox.SelectedItem = match;
        }

        _openingBalanceBox.Text = existing.OpeningBalance.ToString("0");
        _openingNatureBox.SelectedIndex = existing.OpeningBalanceNature == PartyBalanceNature.Credit ? 1 : 0;
        _creditLimitBox.Text = existing.CreditLimit.ToString("0");
        _creditBehaviorBox.SelectedIndex = existing.CreditLimitBehavior == CreditLimitBehavior.Block ? 1 : 0;
        _allowCheckBox.IsChecked = existing.AllowCheckReceipt;

        _emailBox.Text = existing.Email ?? "";
        foreach (var ph in existing.Phones.OrderByDescending(x => x.IsPrimary))
        {
            _phones.Add(new PartyPhoneRowVm { Type = ph.Type, Number = ph.Number, Label = ph.Label, IsPrimary = ph.IsPrimary });
        }

        _genderBox.SelectedIndex = existing.Gender switch
        {
            PartyGender.Male => 1,
            PartyGender.Female => 2,
            _ => 0,
        };
        if (existing.BirthDate.HasValue)
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(existing.BirthDate.Value);
            _birthY.Text = y.ToString(); _birthM.Text = m.ToString(); _birthD.Text = d.ToString();
        }
        if (existing.MarriageDate.HasValue)
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(existing.MarriageDate.Value);
            _marY.Text = y.ToString(); _marM.Text = m.ToString(); _marD.Text = d.ToString();
        }
        _provinceBox.Text = existing.Province ?? "";
        _cityBox.Text = existing.City ?? "";
        _postalCodeBox.Text = existing.PostalCode ?? "";
        _addressBox.Text = existing.Address ?? "";
        _notesBox.Text = existing.Notes ?? "";

        foreach (var b in existing.BankAccounts.OrderByDescending(x => x.IsPrimary))
        {
            _banks.Add(new PartyBankRowVm
            {
                BankName = b.BankName,
                AccountNumber = b.AccountNumber,
                Iban = b.Iban,
                CardNumber = b.CardNumber,
                AccountHolderName = b.AccountHolderName,
                IsPrimary = b.IsPrimary,
            });
        }
    }

    private void OnAddPhone()
    {
        var num = InputValidation.NormalizeDigits(_newPhoneNumberBox.Text).Trim();
        if (string.IsNullOrWhiteSpace(num))
        {
            ShowErr("شماره تماس را وارد کنید.");
            return;
        }
        var isPrimary = _newPhonePrimaryBox.IsChecked == true || _phones.Count == 0;
        if (isPrimary)
        {
            foreach (var p in _phones) p.IsPrimary = false;
        }
        _phones.Add(new PartyPhoneRowVm
        {
            Type = _newPhoneTypeBox.SelectedIndex == 0 ? PartyPhoneType.Mobile : PartyPhoneType.Landline,
            Number = num,
            Label = string.IsNullOrWhiteSpace(_newPhoneLabelBox.Text) ? null : _newPhoneLabelBox.Text.Trim(),
            IsPrimary = isPrimary,
        });
        _phonesGrid.Items.Refresh();
        _newPhoneNumberBox.Clear();
        _newPhoneLabelBox.Clear();
        _newPhonePrimaryBox.IsChecked = false;
        HideErr();
    }

    private void OnSetPrimaryPhone()
    {
        if (_phonesGrid.SelectedItem is not PartyPhoneRowVm sel) return;
        foreach (var p in _phones) p.IsPrimary = ReferenceEquals(p, sel);
        _phonesGrid.Items.Refresh();
    }

    private void OnRemovePhone()
    {
        if (_phonesGrid.SelectedItem is not PartyPhoneRowVm sel) return;
        _phones.Remove(sel);
        if (_phones.Count > 0 && !_phones.Any(p => p.IsPrimary))
            _phones[0].IsPrimary = true;
        _phonesGrid.Items.Refresh();
    }

    private void OnAddBank()
    {
        var bankName = _bankNameBox.Text.Trim();
        var accNum = InputValidation.NormalizeDigits(_bankAccNumBox.Text).Trim();
        if (string.IsNullOrWhiteSpace(bankName) || string.IsNullOrWhiteSpace(accNum))
        {
            ShowErr("نام بانک و شماره حساب بانکی الزامی است.");
            return;
        }
        var isPrimary = _bankPrimaryBox.IsChecked == true || _banks.Count == 0;
        if (isPrimary)
        {
            foreach (var b in _banks) b.IsPrimary = false;
        }
        _banks.Add(new PartyBankRowVm
        {
            BankName = bankName,
            AccountNumber = accNum,
            Iban = string.IsNullOrWhiteSpace(_bankIbanBox.Text) ? null : InputValidation.NormalizeDigits(_bankIbanBox.Text).Trim(),
            CardNumber = string.IsNullOrWhiteSpace(_bankCardBox.Text) ? null : InputValidation.NormalizeDigits(_bankCardBox.Text).Trim(),
            AccountHolderName = string.IsNullOrWhiteSpace(_bankHolderBox.Text) ? null : _bankHolderBox.Text.Trim(),
            IsPrimary = isPrimary,
        });
        _banksGrid.Items.Refresh();
        _bankNameBox.Clear();
        _bankAccNumBox.Clear();
        _bankIbanBox.Clear();
        _bankCardBox.Clear();
        _bankHolderBox.Clear();
        _bankPrimaryBox.IsChecked = false;
        HideErr();
    }

    private void OnSetPrimaryBank()
    {
        if (_banksGrid.SelectedItem is not PartyBankRowVm sel) return;
        foreach (var b in _banks) b.IsPrimary = ReferenceEquals(b, sel);
        _banksGrid.Items.Refresh();
    }

    private void OnRemoveBank()
    {
        if (_banksGrid.SelectedItem is not PartyBankRowVm sel) return;
        _banks.Remove(sel);
        if (_banks.Count > 0 && !_banks.Any(b => b.IsPrimary))
            _banks[0].IsPrimary = true;
        _banksGrid.Items.Refresh();
    }

    private bool TryParseOptionalJalali(TextBox y, TextBox m, TextBox d, string label, out DateTime? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(y.Text) && string.IsNullOrWhiteSpace(m.Text) && string.IsNullOrWhiteSpace(d.Text))
            return true;
        if (!InputValidation.TryParseJalaliDate(y.Text, m.Text, d.Text, out var dt))
        {
            ShowErr($"{label} نامعتبر است.");
            return false;
        }
        result = dt;
        return true;
    }

    private void OnSave()
    {
        HideErr();
        var code = InputValidation.NormalizeDigits(_codeBox.Text).Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            ShowErr("کد طرف حساب الزامی است.");
            return;
        }
        var type = _typeBox.SelectedIndex == 1 ? PartyType.Legal : PartyType.Individual;
        if (type == PartyType.Individual && string.IsNullOrWhiteSpace(_firstNameBox.Text) && string.IsNullOrWhiteSpace(_lastNameBox.Text))
        {
            ShowErr("برای شخص حقیقی، نام یا نام خانوادگی را وارد کنید.");
            return;
        }
        if (type == PartyType.Legal && string.IsNullOrWhiteSpace(_companyNameBox.Text))
        {
            ShowErr("برای شخص حقوقی، نام شرکت/سازمان را وارد کنید.");
            return;
        }
        var isCustomer = _isCustomerBox.IsChecked == true;
        var isSupplier = _isSupplierBox.IsChecked == true;
        var isSeller = _isSellerBox.IsChecked == true;
        if (!isCustomer && !isSupplier && !isSeller)
        {
            ShowErr("حداقل یک نقش (مشتری، تأمین‌کننده یا فروشنده) باید انتخاب شود.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(_openingBalanceBox.Text, true, out var openingBal))
        {
            ShowErr("مبلغ مانده اولیه نامعتبر است.");
            return;
        }
        if (openingBal > 0m && !isCustomer && !isSupplier)
        {
            ShowErr("برای ثبت مانده اولیه، طرف حساب باید نقش مشتری یا تأمین‌کننده داشته باشد.");
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(_creditLimitBox.Text, true, out var creditLimit))
        {
            ShowErr("مبلغ سقف اعتبار نامعتبر است.");
            return;
        }
        if (!TryParseOptionalJalali(_birthY, _birthM, _birthD, "تاریخ تولد", out var birthDate)) return;
        if (!TryParseOptionalJalali(_marY, _marM, _marD, "تاریخ ازدواج", out var marriageDate)) return;

        ResultInput = new PartySaveInput
        {
            Id = _editingId,
            Code = code,
            Type = type,
            FirstName = type == PartyType.Individual ? _firstNameBox.Text : null,
            LastName = type == PartyType.Individual ? _lastNameBox.Text : null,
            CompanyName = type == PartyType.Legal ? _companyNameBox.Text : null,
            NationalId = _nationalIdBox.Text,
            EconomicCode = _economicCodeBox.Text,
            IsCustomer = isCustomer,
            IsSupplier = isSupplier,
            IsSeller = isSeller,
            PartyGroupId = (_groupBox.SelectedItem as PartyGroupOption)?.Id,
            IsActive = _isActiveBox.IsChecked == true,
            OpeningBalance = AccountingEngine.Round(openingBal),
            OpeningBalanceNature = _openingNatureBox.SelectedIndex == 1 ? PartyBalanceNature.Credit : PartyBalanceNature.Debit,
            CreditLimit = AccountingEngine.Round(creditLimit),
            CreditLimitBehavior = _creditBehaviorBox.SelectedIndex == 1 ? CreditLimitBehavior.Block : CreditLimitBehavior.Warn,
            AllowCheckReceipt = _allowCheckBox.IsChecked == true,
            Email = _emailBox.Text,
            Gender = _genderBox.SelectedIndex switch { 1 => PartyGender.Male, 2 => PartyGender.Female, _ => PartyGender.Unspecified },
            BirthDate = birthDate,
            MarriageDate = marriageDate,
            Province = _provinceBox.Text,
            City = _cityBox.Text,
            PostalCode = _postalCodeBox.Text,
            Address = _addressBox.Text,
            Notes = _notesBox.Text,
            Phones = _phones.Select(p => new PartyPhoneInput(p.Type, p.Number, p.Label, p.IsPrimary)).ToList(),
            BankAccounts = _banks.Select(b => new PartyBankAccountInput(b.BankName, b.AccountNumber, b.Iban, b.CardNumber, b.AccountHolderName, b.IsPrimary)).ToList(),
        };
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }
    private void HideErr() { _errText.Text = ""; _errText.Visibility = Visibility.Collapsed; }
}

public sealed class PartyDetailsDialog : Window
{
    public PartyDetailsDialog(PartyHistorySummary history)
    {
        var p = history.Party;
        PartyDialogHelpers.InitWindow(this, $"پرونده و گردش حساب «{p.DisplayName}» | NovinBin", 1020, 680, 820, 520);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var roles = PartyService.BuildRolesLabel(p.IsCustomer, p.IsSupplier, p.IsSeller);
        var header = PartyDialogHelpers.MakeHeader(
            $"{p.Code} — {p.DisplayName}",
            $"نقش‌ها: {roles}  |  گروه: {p.PartyGroup?.Name ?? "بدون گروه"}  |  وضعیت: {(p.IsActive ? "فعال" : "غیرفعال")}");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Balance Strip
        var strip = new Border
        {
            Background = Brushes.White,
            BorderBrush = PartyDialogHelpers.BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var stripGrid = new Grid();
        stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });

        stripGrid.Children.Add(MakeStat("گردش بدهکار کل", PersianNumberHelper.FormatMoneyRial(history.Balance.DebitTotal), 0, Brushes.Black));
        stripGrid.Children.Add(MakeStat("گردش بستانکار کل", PersianNumberHelper.FormatMoneyRial(history.Balance.CreditTotal), 1, Brushes.Black));
        stripGrid.Children.Add(MakeStat("سقف اعتبار مشتری", p.CreditLimit > 0m ? PersianNumberHelper.FormatMoneyRial(p.CreditLimit) : "نامحدود", 2, PartyDialogHelpers.BrushRes("TextLightBrush")));
        var balColor = history.Balance.NetBalance > 0m ? PartyDialogHelpers.BrushRes("DangerBrush") : history.Balance.NetBalance < 0m ? PartyDialogHelpers.BrushRes("SuccessBrush") : PartyDialogHelpers.BrushRes("NavyBrush");
        stripGrid.Children.Add(MakeStat("مانده نهایی حساب", history.Balance.FormattedSummary, 3, balColor));
        strip.Child = stripGrid;
        Grid.SetRow(strip, 1);
        root.Children.Add(strip);

        var tabs = new TabControl { Margin = new Thickness(12, 10, 12, 8), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };

        // Tab 1: Ledger Turnover
        var turnGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new Binding("DateJalali"), Width = new DataGridLength(92) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "شماره سند", Binding = new Binding("DocNumber"), Width = new DataGridLength(74) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "نوع تراکنش", Binding = new Binding("TransactionKind"), Width = new DataGridLength(125) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "کد حساب", Binding = new Binding("AccountCode"), Width = new DataGridLength(72) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "نام حساب", Binding = new Binding("AccountName"), Width = new DataGridLength(140) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "شرح آرتیکل", Binding = new Binding("Description"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "بدهکار", Binding = new Binding("DebitText"), Width = new DataGridLength(108) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "بستانکار", Binding = new Binding("CreditText"), Width = new DataGridLength(108) });
        turnGrid.Columns.Add(new DataGridTextColumn { Header = "مانده لحظه‌ای", Binding = new Binding("RunningText"), Width = new DataGridLength(120) });
        turnGrid.ItemsSource = history.Turnover.Select(t => new
        {
            DateJalali = PartyDialogHelpers.FormatJalali(t.Date),
            DocNumber = PersianNumberHelper.ToPersianDigits(t.DocumentNumber.ToString()),
            t.TransactionKind,
            t.AccountCode,
            t.AccountName,
            t.Description,
            DebitText = t.Debit > 0m ? PersianNumberHelper.FormatMoney(t.Debit) : "—",
            CreditText = t.Credit > 0m ? PersianNumberHelper.FormatMoney(t.Credit) : "—",
            RunningText = PersianNumberHelper.FormatMoney(t.RunningBalance),
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  گردش حساب ({PersianNumberHelper.ToPersianDigits(history.Turnover.Count.ToString())})  ", Content = turnGrid });

        // Tab 2: Sales Invoices
        var salesGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "شماره فاکتور", Binding = new Binding("Number"), Width = new DataGridLength(95) });
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new Binding("DateJalali"), Width = new DataGridLength(95) });
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "مشتری", Binding = new Binding("CustomerName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "فروشنده", Binding = new Binding("SellerName"), Width = new DataGridLength(145) });
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "مبلغ کل (ریال)", Binding = new Binding("TotalText"), Width = new DataGridLength(130) });
        salesGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("StatusText"), Width = new DataGridLength(95) });
        salesGrid.ItemsSource = history.SalesInvoices.Select(i => new
        {
            Number = PersianNumberHelper.ToPersianDigits(i.InvoiceNumber.ToString()),
            DateJalali = PartyDialogHelpers.FormatJalali(i.Date),
            CustomerName = i.Customer?.Name ?? "—",
            SellerName = i.SellerParty?.DisplayName ?? "—",
            TotalText = PersianNumberHelper.FormatMoney(i.Total),
            StatusText = i.Status == InvoiceStatus.Confirmed ? "تاییدشده" : "لغوشده",
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  فاکتورهای فروش ({PersianNumberHelper.ToPersianDigits(history.SalesInvoices.Count.ToString())})  ", Content = salesGrid });

        // Tab 3: Purchase Invoices
        var purGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        purGrid.Columns.Add(new DataGridTextColumn { Header = "شماره فاکتور", Binding = new Binding("Number"), Width = new DataGridLength(95) });
        purGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new Binding("DateJalali"), Width = new DataGridLength(95) });
        purGrid.Columns.Add(new DataGridTextColumn { Header = "تأمین‌کننده", Binding = new Binding("SupplierName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        purGrid.Columns.Add(new DataGridTextColumn { Header = "مبلغ کل (ریال)", Binding = new Binding("TotalText"), Width = new DataGridLength(135) });
        purGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("StatusText"), Width = new DataGridLength(95) });
        purGrid.ItemsSource = history.PurchaseInvoices.Select(i => new
        {
            Number = PersianNumberHelper.ToPersianDigits(i.InvoiceNumber.ToString()),
            DateJalali = PartyDialogHelpers.FormatJalali(i.Date),
            SupplierName = i.Supplier?.Name ?? "—",
            TotalText = PersianNumberHelper.FormatMoney(i.Total),
            StatusText = i.Status == InvoiceStatus.Confirmed ? "تاییدشده" : "لغوشده",
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  فاکتورهای خرید ({PersianNumberHelper.ToPersianDigits(history.PurchaseInvoices.Count.ToString())})  ", Content = purGrid });

        // Tab 4: Sales Returns
        var salesRetGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "شماره برگشت", Binding = new Binding("Number"), Width = new DataGridLength(92) });
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new Binding("DateJalali"), Width = new DataGridLength(92) });
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "فاکتور مرجع", Binding = new Binding("RefInvoice"), Width = new DataGridLength(92) });
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "مبلغ کل (ریال)", Binding = new Binding("TotalText"), Width = new DataGridLength(128) });
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "دلیل برگشت", Binding = new Binding("Reason"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        salesRetGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("StatusText"), Width = new DataGridLength(110) });
        salesRetGrid.ItemsSource = history.SalesReturns.Select(r => new
        {
            Number = PersianNumberHelper.ToPersianDigits(r.ReturnNumber.ToString()),
            DateJalali = PartyDialogHelpers.FormatJalali(r.Date),
            RefInvoice = r.SalesInvoice is not null ? PersianNumberHelper.ToPersianDigits(r.SalesInvoice.InvoiceNumber.ToString()) : "—",
            TotalText = PersianNumberHelper.FormatMoney(r.Total),
            Reason = string.IsNullOrWhiteSpace(r.Reason) ? "—" : r.Reason,
            StatusText = ReturnHelper.StatusLabel(r.Status),
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  برگشت از فروش ({PersianNumberHelper.ToPersianDigits(history.SalesReturns.Count.ToString())})  ", Content = salesRetGrid });

        // Tab 5: Purchase Returns
        var purRetGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "شماره برگشت", Binding = new Binding("Number"), Width = new DataGridLength(92) });
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ", Binding = new Binding("DateJalali"), Width = new DataGridLength(92) });
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "فاکتور مرجع", Binding = new Binding("RefInvoice"), Width = new DataGridLength(92) });
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "مبلغ کل (ریال)", Binding = new Binding("TotalText"), Width = new DataGridLength(128) });
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "دلیل برگشت", Binding = new Binding("Reason"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        purRetGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت", Binding = new Binding("StatusText"), Width = new DataGridLength(110) });
        purRetGrid.ItemsSource = history.PurchaseReturns.Select(r => new
        {
            Number = PersianNumberHelper.ToPersianDigits(r.ReturnNumber.ToString()),
            DateJalali = PartyDialogHelpers.FormatJalali(r.Date),
            RefInvoice = r.PurchaseInvoice is not null ? PersianNumberHelper.ToPersianDigits(r.PurchaseInvoice.InvoiceNumber.ToString()) : "—",
            TotalText = PersianNumberHelper.FormatMoney(r.Total),
            Reason = string.IsNullOrWhiteSpace(r.Reason) ? "—" : r.Reason,
            StatusText = ReturnHelper.StatusLabel(r.Status),
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  برگشت از خرید ({PersianNumberHelper.ToPersianDigits(history.PurchaseReturns.Count.ToString())})  ", Content = purRetGrid });

        // Tab 6: Payments, Receipts & Checks
        var payGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        payGrid.Columns.Add(new DataGridTextColumn { Header = "تاریخ / سررسید", Binding = new Binding("DateJalali"), Width = new DataGridLength(105) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "نوع", Binding = new Binding("Kind"), Width = new DataGridLength(105) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "شماره", Binding = new Binding("Number"), Width = new DataGridLength(100) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "حساب / بانک", Binding = new Binding("AccountOrBank"), Width = new DataGridLength(135) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "مبلغ (ریال)", Binding = new Binding("AmountText"), Width = new DataGridLength(125) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "وضعیت / روش", Binding = new Binding("StatusLabel"), Width = new DataGridLength(125) });
        payGrid.Columns.Add(new DataGridTextColumn { Header = "شرح", Binding = new Binding("Description"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        payGrid.ItemsSource = history.PaymentsAndReceipts.Select(r => new
        {
            DateJalali = PartyDialogHelpers.FormatJalali(r.Date),
            r.Kind,
            r.Number,
            r.AccountOrBank,
            AmountText = PersianNumberHelper.FormatMoney(r.Amount),
            r.StatusLabel,
            r.Description,
        }).ToList();
        tabs.Items.Add(new TabItem { Header = $"  دریافت، پرداخت و چک ({PersianNumberHelper.ToPersianDigits(history.PaymentsAndReceipts.Count.ToString())})  ", Content = payGrid });

        Grid.SetRow(tabs, 2);
        root.Children.Add(tabs);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = PartyDialogHelpers.BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            Child = new Button
            {
                Content = "بستن",
                IsCancel = true,
                Style = PartyDialogHelpers.StyleRes("SecondaryButton"),
                HorizontalAlignment = HorizontalAlignment.Left,
                MinWidth = 100,
            },
        };
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
    }

    private static StackPanel MakeStat(string label, string value, int col, Brush valueBrush)
    {
        var sp = new StackPanel { Margin = new Thickness(6, 0, 6, 0) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush") });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = valueBrush, Margin = new Thickness(0, 2, 0, 0) });
        Grid.SetColumn(sp, col);
        return sp;
    }
}

public sealed class PartyGroupDialog : Window
{
    private readonly TextBox _codeBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _nameBox = new() { MinHeight = 32, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _descBox = new() { MinHeight = 64, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 6, 8, 6) };
    private readonly CheckBox _activeBox = new() { Content = "گروه فعال است", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Visibility = Visibility.Collapsed };

    public string GroupCode { get; private set; } = "";
    public string GroupName { get; private set; } = "";
    public string? GroupDescription { get; private set; }
    public bool GroupIsActive { get; private set; } = true;

    public PartyGroupDialog(string suggestedCode, PartyGroup? existing = null)
    {
        PartyDialogHelpers.InitWindow(
            this,
            existing is null ? "گروه طرف حساب جدید | NovinBin" : $"ویرایش گروه «{existing.Name}» | NovinBin",
            480, 380, 420, 340);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = PartyDialogHelpers.MakeHeader(
            existing is null ? "تعریف گروه طرف حساب جدید" : "ویرایش گروه طرف حساب",
            "دسته‌بندی نامحدود مشتریان، تأمین‌کنندگان و فروشندگان");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(16, 14, 16, 10) };
        var card = PartyDialogHelpers.MakeCard();
        var s = new StackPanel();
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(g, 0, "کد گروه *", _codeBox);
        PartyDialogHelpers.AddLabeled(g, 2, "نام گروه *", _nameBox);
        s.Children.Add(g);

        var dg = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        dg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        PartyDialogHelpers.AddLabeled(dg, 0, "توضیحات", _descBox);
        s.Children.Add(dg);
        s.Children.Add(_activeBox);
        card.Child = s;
        body.Children.Add(card);
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = PartyDialogHelpers.MakeFooter(existing is null ? "ایجاد گروه" : "ذخیره تغییرات", OnSave, "انصراف", _errText);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        if (existing is not null)
        {
            _codeBox.Text = existing.Code;
            _nameBox.Text = existing.Name;
            _descBox.Text = existing.Description ?? "";
            _activeBox.IsChecked = existing.IsActive;
        }
        else
        {
            _codeBox.Text = suggestedCode;
        }
    }

    private void OnSave()
    {
        var code = InputValidation.NormalizeDigits(_codeBox.Text).Trim();
        var name = _nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            _errText.Text = "کد گروه الزامی است.";
            _errText.Visibility = Visibility.Visible;
            return;
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            _errText.Text = "نام گروه الزامی است.";
            _errText.Visibility = Visibility.Visible;
            return;
        }
        GroupCode = code;
        GroupName = name;
        GroupDescription = string.IsNullOrWhiteSpace(_descBox.Text) ? null : _descBox.Text.Trim();
        GroupIsActive = _activeBox.IsChecked == true;
        DialogResult = true;
    }
}

public sealed class BulkMoveGroupDialog : Window
{
    private readonly ComboBox _groupBox = new() { MinHeight = 34, DisplayMemberPath = "Label" };
    public int? TargetGroupId { get; private set; }

    public BulkMoveGroupDialog(int selectedCount, List<PartyGroup> groups, int? excludeGroupId = null)
    {
        PartyDialogHelpers.InitWindow(this, "انتقال گروهی طرف حساب‌ها | NovinBin", 460, 265, 400, 240);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = PartyDialogHelpers.MakeHeader(
            "انتقال گروهی طرف حساب‌ها",
            $"تعداد موارد انتخاب‌شده: {PersianNumberHelper.ToPersianDigits(selectedCount.ToString())} طرف حساب");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(16, 14, 16, 10) };
        var opts = new List<PartyGroupOption> { new() { Id = null, Label = "— خارج کردن از گروه (بدون گروه) —" } };
        foreach (var g in groups.Where(x => !excludeGroupId.HasValue || x.Id != excludeGroupId.Value).OrderBy(x => x.Name))
            opts.Add(new PartyGroupOption { Id = g.Id, Label = $"{g.Code} — {g.Name}" });
        _groupBox.ItemsSource = opts;
        _groupBox.SelectedIndex = 0;

        body.Children.Add(new TextBlock
        {
            Text = "گروه مقصد را انتخاب کنید:",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
        });
        body.Children.Add(_groupBox);
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = PartyDialogHelpers.MakeFooter("انجام انتقال", () =>
        {
            TargetGroupId = (_groupBox.SelectedItem as PartyGroupOption)?.Id;
            DialogResult = true;
        }, "انصراف");
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }
}

public sealed class GroupMembersDialog : Window
{
    private readonly PartyGroup _group;
    private readonly List<PartyGroup> _allGroups;
    private readonly PartyGroupService _groupService;
    private readonly PartyService _partyService;

    private readonly ListBox _membersList = new() { SelectionMode = SelectionMode.Extended };
    private readonly ListBox _availableList = new() { SelectionMode = SelectionMode.Extended };
    private readonly TextBox _availableSearch = new() { MinHeight = 28, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBlock _memberCountText = new() { FontWeight = FontWeights.Bold, Foreground = PartyDialogHelpers.BrushRes("NavyBrush") };

    private List<Party> _currentMembers = new();
    private List<Party> _allParties = new();
    public bool HasChanges { get; private set; }

    public GroupMembersDialog(
        PartyGroup group,
        List<Party> currentMembers,
        List<Party> allParties,
        List<PartyGroup> allGroups,
        PartyGroupService groupService,
        PartyService partyService)
    {
        _group = group;
        _currentMembers = currentMembers;
        _allParties = allParties;
        _allGroups = allGroups;
        _groupService = groupService;
        _partyService = partyService;

        PartyDialogHelpers.InitWindow(this, $"اعضای گروه «{group.Name}» | NovinBin", 900, 580, 740, 480);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = PartyDialogHelpers.MakeHeader(
            $"مدیریت اعضای گروه: {group.Code} — {group.Name}",
            "افزودن، حذف و انتقال گروهی طرف حساب‌ها بین گروه‌ها (با نگه‌داشتن کلید Ctrl می‌توانید چند مورد را انتخاب کنید)");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(14, 12, 14, 8) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left pane: current members
        var leftCard = PartyDialogHelpers.MakeCard(new Thickness(0));
        var leftDock = new DockPanel();
        DockPanel.SetDock(_memberCountText, Dock.Top);
        _memberCountText.Margin = new Thickness(0, 0, 0, 8);
        leftDock.Children.Add(_memberCountText);

        var leftActions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var removeBtn = new Button { Content = "خروج از این گروه", Style = PartyDialogHelpers.StyleRes("DangerButton"), MinHeight = 30, Margin = new Thickness(0, 0, 8, 0) };
        removeBtn.Click += (_, _) => OnRemoveMembers();
        var moveBtn = new Button { Content = "انتقال انتخاب‌شده‌ها به گروه دیگر", Style = PartyDialogHelpers.StyleRes("NavyButton"), MinHeight = 30 };
        moveBtn.Click += (_, _) => OnMoveMembers();
        leftActions.Children.Add(removeBtn);
        leftActions.Children.Add(moveBtn);
        DockPanel.SetDock(leftActions, Dock.Bottom);
        leftDock.Children.Add(leftActions);

        _membersList.DisplayMemberPath = "Label";
        leftDock.Children.Add(_membersList);
        leftCard.Child = leftDock;
        Grid.SetColumn(leftCard, 0);
        body.Children.Add(leftCard);

        // Right pane: other parties to add
        var rightCard = PartyDialogHelpers.MakeCard(new Thickness(0));
        var rightDock = new DockPanel();
        var rightTitle = new TextBlock
        {
            Text = "سایر طرف حساب‌ها (افزودن به این گروه)",
            FontWeight = FontWeights.Bold,
            Foreground = PartyDialogHelpers.BrushRes("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 6),
        };
        DockPanel.SetDock(rightTitle, Dock.Top);
        rightDock.Children.Add(rightTitle);

        _availableSearch.TextChanged += (_, _) => RefreshLists();
        _availableSearch.ToolTip = "جست‌وجوی نام یا کد طرف حساب";
        DockPanel.SetDock(_availableSearch, Dock.Top);
        rightDock.Children.Add(_availableSearch);

        var addBtn = new Button { Content = "+ افزودن انتخاب‌شده‌ها به این گروه", MinHeight = 30, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        addBtn.Click += (_, _) => OnAddMembers();
        DockPanel.SetDock(addBtn, Dock.Bottom);
        rightDock.Children.Add(addBtn);

        _availableList.DisplayMemberPath = "Label";
        rightDock.Children.Add(_availableList);
        rightCard.Child = rightDock;
        Grid.SetColumn(rightCard, 2);
        body.Children.Add(rightCard);

        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = PartyDialogHelpers.BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            Child = new Button
            {
                Content = "بستن",
                IsCancel = true,
                Style = PartyDialogHelpers.StyleRes("SecondaryButton"),
                HorizontalAlignment = HorizontalAlignment.Left,
                MinWidth = 100,
            },
        };
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        RefreshLists();
    }

    private sealed record MemberItem(int Id, string Label);

    private void ReloadFromDb()
    {
        _currentMembers = _groupService.GetGroupMembers(_group.Id);
        _allParties = _partyService.GetParties().Select(r => r.Party).ToList();
        HasChanges = true;
        RefreshLists();
    }

    private void RefreshLists()
    {
        var memberIds = _currentMembers.Select(p => p.Id).ToHashSet();
        _memberCountText.Text = $"اعضای فعلی گروه ({PersianNumberHelper.ToPersianDigits(_currentMembers.Count.ToString())} نفر)";
        _membersList.ItemsSource = _currentMembers
            .Select(p => new MemberItem(p.Id, $"{p.Code} — {p.DisplayName} ({PartyService.BuildRolesLabel(p.IsCustomer, p.IsSupplier, p.IsSeller)})"))
            .ToList();

        var q = InputValidation.NormalizeDigits(_availableSearch.Text).Trim();
        var groupNames = _allGroups.ToDictionary(g => g.Id, g => g.Name);
        _availableList.ItemsSource = _allParties
            .Where(p => !memberIds.Contains(p.Id))
            .Where(p => string.IsNullOrEmpty(q)
                        || p.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(p =>
            {
                var curGroup = p.PartyGroupId.HasValue && groupNames.TryGetValue(p.PartyGroupId.Value, out var gn)
                    ? $"گروه فعلی: {gn}"
                    : "بدون گروه";
                return new MemberItem(p.Id, $"{p.Code} — {p.DisplayName} [{curGroup}]");
            })
            .ToList();
    }

    private void OnAddMembers()
    {
        var ids = _availableList.SelectedItems.Cast<MemberItem>().Select(x => x.Id).ToList();
        if (ids.Count == 0)
        {
            MessageBox.Show(this, "حداقل یک طرف حساب از لیست سمت چپ انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            _groupService.AddMembersToGroup(_group.Id, ids);
            ReloadFromDb();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnRemoveMembers()
    {
        var ids = _membersList.SelectedItems.Cast<MemberItem>().Select(x => x.Id).ToList();
        if (ids.Count == 0)
        {
            MessageBox.Show(this, "حداقل یک عضو را انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            _groupService.RemoveMembersFromGroup(ids);
            ReloadFromDb();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnMoveMembers()
    {
        var ids = _membersList.SelectedItems.Cast<MemberItem>().Select(x => x.Id).ToList();
        if (ids.Count == 0)
        {
            MessageBox.Show(this, "حداقل یک عضو را برای انتقال انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new BulkMoveGroupDialog(ids.Count, _allGroups, _group.Id) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _groupService.MovePartiesToGroup(ids, dlg.TargetGroupId);
            ReloadFromDb();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
