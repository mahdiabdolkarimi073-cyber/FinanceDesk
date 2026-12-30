using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class EditProductPricesDialog : Window
{
    private readonly List<(int SaleTypeId, TextBox Box)> _saleTypeBoxes = new();
    private readonly TextBox _basePriceBox = new() { MinHeight = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };

    public decimal BaseSalesPrice { get; private set; }
    public List<(int SaleTypeId, decimal? Price)> SaleTypePrices { get; private set; } = new();

    public EditProductPricesDialog(ProductPriceRow row, List<SaleType> saleTypes)
    {
        Title = $"ویرایش قیمت‌های «{row.Name}» | NovinBin";
        Width = 640;
        Height = 560;
        MinWidth = 540;
        MinHeight = 460;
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
        hStack.Children.Add(new TextBlock { Text = $"{row.Code} — {row.Name}", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        var lastBuyText = row.HasPurchaseHistory
            ? PersianNumberHelper.FormatMoneyRial(row.LastInvoicePurchasePrice)
            : "فاقد سابقه خرید تاییدشده";
        hStack.Children.Add(new TextBlock
        {
            Text = $"قیمت خرید آخرین فاکتور (فقط خواندنی): {lastBuyText}",
            FontSize = 11.5,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("BrandOrangeBrush"),
            Margin = new Thickness(0, 3, 0, 0),
        });
        header.Child = hStack;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 16, 12) };
        var stack = new StackPanel();

        var baseCard = MakeCard();
        var baseGrid = new Grid();
        baseGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        baseGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        baseGrid.Children.Add(new TextBlock { Text = "قیمت اصلی فروش (ریال):", FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        _basePriceBox.Text = row.BaseSalesPrice.ToString("0");
        Grid.SetColumn(_basePriceBox, 1);
        baseGrid.Children.Add(_basePriceBox);
        baseCard.Child = baseGrid;
        stack.Children.Add(baseCard);

        var typesCard = MakeCard();
        var tStack = new StackPanel();
        tStack.Children.Add(new TextBlock
        {
            Text = "قیمت مستقل ۱۰ نوع فروش (خالی = استفاده از قیمت اصلی فروش)",
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });

        var pairsGrid = new Grid();
        pairsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pairsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        pairsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftPanel = new StackPanel();
        var rightPanel = new StackPanel();
        for (var i = 0; i < saleTypes.Count; i++)
        {
            var st = saleTypes[i];
            var box = new TextBox
            {
                MinHeight = 30,
                TextAlignment = TextAlignment.Center,
                Text = st.SlotNumber >= 1 && st.SlotNumber <= 10 && row.SaleTypePrices[st.SlotNumber - 1].HasValue
                    ? row.SaleTypePrices[st.SlotNumber - 1]!.Value.ToString("0")
                    : "",
            };
            _saleTypeBoxes.Add((st.Id, box));

            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            field.Children.Add(new TextBlock
            {
                Text = $"{PersianNumberHelper.ToPersianDigits(st.SlotNumber.ToString())}. {st.Name}",
                FontSize = 11.5,
                Foreground = st.IsActive ? Brushes.Black : Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 2),
            });
            field.Children.Add(box);
            if (i < 5) leftPanel.Children.Add(field);
            else rightPanel.Children.Add(field);
        }
        Grid.SetColumn(leftPanel, 0);
        Grid.SetColumn(rightPanel, 2);
        pairsGrid.Children.Add(leftPanel);
        pairsGrid.Children.Add(rightPanel);
        tStack.Children.Add(pairsGrid);
        tStack.Children.Add(_errText);
        typesCard.Child = tStack;
        stack.Children.Add(typesCard);

        scroll.Content = stack;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = MakeFooter(
            "ذخیره قیمت‌ها",
            OnSave,
            "انصراف");
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private void OnSave()
    {
        _errText.Visibility = Visibility.Collapsed;
        if (!InputValidation.TryParseNonNegativeDecimal(_basePriceBox.Text, false, out var basePrice))
        {
            ShowErr("قیمت اصلی فروش نامعتبر است.");
            return;
        }
        var results = new List<(int SaleTypeId, decimal? Price)>();
        foreach (var (stId, box) in _saleTypeBoxes)
        {
            var raw = box.Text.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                results.Add((stId, null));
                continue;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(raw, false, out var val))
            {
                ShowErr("یکی از قیمت‌های انواع فروش نامعتبر است.");
                return;
            }
            results.Add((stId, AccountingEngine.Round(val)));
        }
        BaseSalesPrice = AccountingEngine.Round(basePrice);
        SaleTypePrices = results;
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }

    private static Border MakeCard() => new()
    {
        Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel"),
        Padding = new Thickness(14, 12, 14, 12),
        Margin = new Thickness(0, 0, 0, 10),
    };

    private Border MakeFooter(string okLabel, Action onOk, string cancelLabel)
    {
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = okLabel, MinWidth = 135, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => onOk();
        var cancel = new Button { Content = cancelLabel, IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 90 };
        panel.Children.Add(ok);
        panel.Children.Add(cancel);
        footer.Child = panel;
        return footer;
    }
}

public sealed class BulkPriceChangeDialog : Window
{
    private readonly int _selectedCount;
    private readonly ComboBox _methodBox = new() { MinHeight = 32 };
    private readonly ComboBox _basisBox = new() { MinHeight = 32 };
    private readonly TextBox _valueBox = new() { MinHeight = 32, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly CheckBox _baseCheck = new() { Content = "قیمت اصلی فروش", IsChecked = false, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 3, 0, 3) };
    private readonly List<(SaleType Type, CheckBox Box)> _saleTypeChecks = new();
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };

    public BulkPriceChangeRequest? ResultRequest { get; private set; }
    private readonly IReadOnlyList<int> _productIds;

    public BulkPriceChangeDialog(IReadOnlyList<int> productIds, List<SaleType> saleTypes)
    {
        _productIds = productIds;
        _selectedCount = productIds.Count;

        Title = "تغییر گروهی قیمت کالاها | NovinBin";
        Width = 600;
        Height = 560;
        MinWidth = 520;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border { Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), Padding = new Thickness(18, 12, 18, 12) };
        var hs = new StackPanel();
        hs.Children.Add(new TextBlock { Text = "تغییر گروهی قیمت کالاهای انتخاب‌شده", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        hs.Children.Add(new TextBlock
        {
            Text = $"تعداد کالاهای انتخاب‌شده: {PersianNumberHelper.ToPersianDigits(_selectedCount.ToString())} کالا",
            FontSize = 11.5,
            Foreground = (Brush)System.Windows.Application.Current.FindResource("BrandOrangeBrush"),
            Margin = new Thickness(0, 3, 0, 0),
        });
        header.Child = hs;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        _methodBox.ItemsSource = new[]
        {
            "افزایش درصدی (٪)",
            "افزایش مبلغی (ریال)",
            "کاهش درصدی (٪)",
            "کاهش مبلغی (ریال)",
            "تعیین قیمت ثابت (ریال)",
        };
        _methodBox.SelectedIndex = 0;

        _basisBox.ItemsSource = new[]
        {
            "قیمت فعلی هر نوع فروش",
            "قیمت اصلی فروش کالا",
        };
        _basisBox.SelectedIndex = 0;

        var formCard = new Border { Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel"), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 10) };
        var fg = new Grid();
        fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel();
        left.Children.Add(new TextBlock { Text = "روش تغییر قیمت", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel"), Margin = new Thickness(0, 0, 0, 4) });
        left.Children.Add(_methodBox);
        left.Children.Add(new TextBlock { Text = "مبنای محاسبه تغییر", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel") });
        left.Children.Add(_basisBox);

        var right = new StackPanel();
        right.Children.Add(new TextBlock { Text = "مقدار (درصد یا مبلغ به ریال)", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel"), Margin = new Thickness(0, 0, 0, 4) });
        right.Children.Add(_valueBox);

        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        fg.Children.Add(left);
        fg.Children.Add(right);
        formCard.Child = fg;
        body.Children.Add(formCard);

        var targetCard = new Border { Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel"), Padding = new Thickness(14, 12, 14, 12) };
        var ts = new StackPanel();
        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.Children.Add(new TextBlock { Text = "انتخاب انواع فروش مشمول تغییر:", FontWeight = FontWeights.Bold, Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), VerticalAlignment = VerticalAlignment.Center });
        var selBtns = new StackPanel { Orientation = Orientation.Horizontal };
        var selAll = new Button { Content = "انتخاب همه", Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinHeight = 26, Padding = new Thickness(8, 2, 8, 2), FontSize = 11, Margin = new Thickness(0, 0, 4, 0) };
        selAll.Click += (_, _) => { _baseCheck.IsChecked = true; foreach (var x in _saleTypeChecks) x.Box.IsChecked = true; };
        var selNone = new Button { Content = "لغو همه", Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinHeight = 26, Padding = new Thickness(8, 2, 8, 2), FontSize = 11 };
        selNone.Click += (_, _) => { _baseCheck.IsChecked = false; foreach (var x in _saleTypeChecks) x.Box.IsChecked = false; };
        selBtns.Children.Add(selAll);
        selBtns.Children.Add(selNone);
        Grid.SetColumn(selBtns, 1);
        topRow.Children.Add(selBtns);
        ts.Children.Add(topRow);

        ts.Children.Add(_baseCheck);
        var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        foreach (var st in saleTypes)
        {
            var cb = new CheckBox
            {
                Content = $"{PersianNumberHelper.ToPersianDigits(st.SlotNumber.ToString())}. {st.Name}",
                Width = 170,
                Margin = new Thickness(0, 4, 8, 4),
                IsChecked = st.SlotNumber == 1,
            };
            _saleTypeChecks.Add((st, cb));
            wrap.Children.Add(cb);
        }
        ts.Children.Add(wrap);
        ts.Children.Add(_errText);
        targetCard.Child = ts;
        body.Children.Add(targetCard);

        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border { Background = Brushes.White, BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10, 16, 10) };
        var fp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = "تأیید و اعمال تغییر قیمت", MinWidth = 170, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => OnApply();
        var cancel = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 90 };
        fp.Children.Add(ok);
        fp.Children.Add(cancel);
        footer.Child = fp;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private void OnApply()
    {
        _errText.Visibility = Visibility.Collapsed;
        var method = (PriceChangeMethod)(_methodBox.SelectedIndex + 1);
        var basis = _basisBox.SelectedIndex == 1 ? PriceChangeBasis.BaseSalesPrice : PriceChangeBasis.CurrentPrice;

        if (!InputValidation.TryParseNonNegativeDecimal(_valueBox.Text, false, out var val))
        {
            ShowErr("مقدار واردشده نامعتبر است.");
            return;
        }
        if (method == PriceChangeMethod.DecreasePercent && val > 100m)
        {
            ShowErr("درصد کاهش نمی‌تواند بیشتر از ۱۰۰ باشد.");
            return;
        }
        if (method != PriceChangeMethod.FixedPrice && val == 0m)
        {
            ShowErr("مقدار افزایش یا کاهش باید بیشتر از صفر باشد.");
            return;
        }

        var applyBase = _baseCheck.IsChecked == true;
        var targetIds = _saleTypeChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Type.Id).ToList();
        if (!applyBase && targetIds.Count == 0)
        {
            ShowErr("حداقل یک نوع فروش (یا قیمت اصلی) را انتخاب کنید.");
            return;
        }

        var methodLabel = _methodBox.SelectedItem?.ToString() ?? "";
        var basisLabel = _basisBox.SelectedItem?.ToString() ?? "";
        var targetCount = targetIds.Count + (applyBase ? 1 : 0);
        var confirm = MessageBox.Show(
            this,
            $"آیا از اعمال «{methodLabel}» با مقدار {PersianNumberHelper.ToPersianDigits(val.ToString("0.##"))} بر مبنای «{basisLabel}» روی {PersianNumberHelper.ToPersianDigits(_selectedCount.ToString())} کالا و {PersianNumberHelper.ToPersianDigits(targetCount.ToString())} ستون قیمت اطمینان دارید؟",
            "تأیید نهایی تغییر گروهی قیمت",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        ResultRequest = new BulkPriceChangeRequest(_productIds, applyBase, targetIds, method, basis, val);
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }
}

public sealed class DiscountRuleDialog : Window
{
    private readonly DiscountRule? _existing;
    private readonly TextBox _codeBox = new() { MinHeight = 30 };
    private readonly TextBox _titleBox = new() { MinHeight = 30 };
    private readonly ComboBox _kindBox = new() { MinHeight = 30 };
    private readonly ComboBox _valueTypeBox = new() { MinHeight = 30, ItemsSource = new[] { "درصدی (٪)", "مبلغی (ریال)" }, SelectedIndex = 0 };
    private readonly TextBox _valueBox = new() { MinHeight = 30, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _priorityBox = new() { MinHeight = 30, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly CheckBox _activeCheck = new() { Content = "قانون تخفیف فعال است", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };

    private readonly TextBox _sYear = new() { Width = 50, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _sMonth = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _sDay = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eYear = new() { Width = 50, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eMonth = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eDay = new() { Width = 32, MinHeight = 28, TextAlignment = TextAlignment.Center };

    private readonly TextBox _minQtyBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _minLineAmtBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _minInvAmtBox = new() { MinHeight = 28, TextAlignment = TextAlignment.Center, Text = "0" };

    private readonly Border _standardValuePanel = new();
    private readonly Border _tieredPanel = new();
    private readonly ComboBox _tierBasisBox = new() { MinHeight = 28, ItemsSource = new[] { "بر اساس تعداد کالا", "بر اساس مبلغ ناخالص ردیف" }, SelectedIndex = 0 };
    private readonly TextBox _tierThresholdBox = new() { Width = 110, MinHeight = 28, TextAlignment = TextAlignment.Center, ToolTip = "حداقل تعداد یا مبلغ" };
    private readonly ComboBox _tierTypeBox = new() { Width = 96, MinHeight = 28, ItemsSource = new[] { "درصدی", "مبلغی" }, SelectedIndex = 0 };
    private readonly TextBox _tierValueBox = new() { Width = 100, MinHeight = 28, TextAlignment = TextAlignment.Center, ToolTip = "مقدار تخفیف" };
    private readonly ObservableCollection<DiscountTierInput> _tiers = new();
    private readonly StackPanel _tiersListHost = new();

    private readonly CheckBox _allSaleTypesCheck = new() { Content = "شامل همه انواع فروش", IsChecked = true, FontWeight = FontWeights.SemiBold };
    private readonly CheckBox _basePriceCheck = new() { Content = "قیمت اصلی فروش", IsChecked = true };
    private readonly List<(SaleType Type, CheckBox Box)> _saleTypeChecks = new();

    private readonly CheckBox _allCustomersCheck = new() { Content = "شامل همه مشتریان", IsChecked = true, FontWeight = FontWeights.SemiBold };
    private readonly List<(Customer Customer, CheckBox Box)> _customerChecks = new();
    private readonly TextBox _notesBox = new() { MinHeight = 48, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    public DiscountRuleInput? ResultInput { get; private set; }

    public DiscountRuleDialog(List<SaleType> saleTypes, List<Customer> customers, DiscountRule? existing = null)
    {
        _existing = existing;
        Title = existing is null ? "تعریف قانون تخفیف جدید (پیشرفته) | NovinBin" : $"ویرایش تخفیف «{existing.Title}» | NovinBin";
        Width = 820;
        Height = 720;
        MinWidth = 720;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border { Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), Padding = new Thickness(18, 12, 18, 12) };
        header.Child = new TextBlock
        {
            Text = existing is null ? "تعریف تخفیف جدید (عادی، پلکانی، شرطی و اختصاصی مشتریان)" : $"ویرایش قانون تخفیف: {existing.Code} — {existing.Title}",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        };
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 16, 12) };
        var body = new StackPanel();

        // Card 1: General info & dates
        var c1 = MakeCard();
        var s1 = new StackPanel();
        var g1 = new Grid();
        for (int i = 0; i < 3; i++) g1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 1 ? 1.6 : 1, GridUnitType.Star) });
        g1.ColumnDefinitions.Insert(1, new ColumnDefinition { Width = new GridLength(10) });
        g1.ColumnDefinitions.Insert(3, new ColumnDefinition { Width = new GridLength(10) });

        _kindBox.ItemsSource = new[] { "تخفیف عادی", "تخفیف پلکانی", "تخفیف شرطی", "اختصاصی مشتریان" };
        _kindBox.SelectedIndex = 0;
        _kindBox.SelectionChanged += (_, _) => UpdateKindVisibility();

        AddLabeled(g1, 0, "کد تخفیف *", _codeBox);
        AddLabeled(g1, 2, "عنوان تخفیف *", _titleBox);
        AddLabeled(g1, 4, "نوع قانون تخفیف", _kindBox);
        s1.Children.Add(g1);

        var g2 = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var startP = MakeDatePanel(_sYear, _sMonth, _sDay);
        var endP = MakeDatePanel(_eYear, _eMonth, _eDay);
        AddLabeled(g2, 0, "تاریخ شروع (شمسی)", startP);
        AddLabeled(g2, 2, "تاریخ پایان (شمسی)", endP);
        AddLabeled(g2, 4, "اولویت", _priorityBox);
        Grid.SetColumn(_activeCheck, 6);
        _activeCheck.Margin = new Thickness(0, 18, 0, 0);
        g2.Children.Add(_activeCheck);
        s1.Children.Add(g2);
        c1.Child = s1;
        body.Children.Add(c1);

        // Standard value panel
        _standardValuePanel.Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel");
        _standardValuePanel.Padding = new Thickness(14, 10, 14, 10);
        _standardValuePanel.Margin = new Thickness(0, 0, 0, 10);
        var vg = new Grid();
        vg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        vg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        vg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        vg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddLabeled(vg, 0, "نوع مقدار تخفیف", _valueTypeBox);
        AddLabeled(vg, 2, "مقدار تخفیف", _valueBox);
        var hint = new TextBlock
        {
            Text = "برای تخفیف درصدی مقدار بین ۰ تا ۱۰۰ و برای مبلغی مقدار به ریال وارد کنید.",
            FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 0, 6), TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetColumn(hint, 3);
        vg.Children.Add(hint);
        _standardValuePanel.Child = vg;
        body.Children.Add(_standardValuePanel);

        // Tiered panel
        _tieredPanel.Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel");
        _tieredPanel.Padding = new Thickness(14, 10, 14, 10);
        _tieredPanel.Margin = new Thickness(0, 0, 0, 10);
        var tierStack = new StackPanel();
        var tierHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        tierHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tierHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        tierHead.Children.Add(new TextBlock { Text = "پله‌های تخفیف (بالاترین پله واجد شرایط اعمال می‌شود)", FontWeight = FontWeights.Bold, Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), VerticalAlignment = VerticalAlignment.Center });
        _tierBasisBox.SelectionChanged += (_, _) => RefreshTiersList();
        Grid.SetColumn(_tierBasisBox, 1);
        tierHead.Children.Add(_tierBasisBox);
        tierStack.Children.Add(tierHead);

        var addTierRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        addTierRow.Children.Add(new TextBlock { Text = "حداقل:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        addTierRow.Children.Add(_tierThresholdBox);
        addTierRow.Children.Add(new TextBlock { Text = "نوع:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        addTierRow.Children.Add(_tierTypeBox);
        addTierRow.Children.Add(new TextBlock { Text = "مقدار:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
        addTierRow.Children.Add(_tierValueBox);
        var addTierBtn = new Button { Content = "+ افزودن پله", MinHeight = 28, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(10, 0, 0, 0) };
        addTierBtn.Click += (_, _) => OnAddTier();
        addTierRow.Children.Add(addTierBtn);
        tierStack.Children.Add(addTierRow);
        tierStack.Children.Add(_tiersListHost);
        _tieredPanel.Child = tierStack;
        body.Children.Add(_tieredPanel);

        // Conditions card
        var condCard = MakeCard();
        var cs = new StackPanel();
        cs.Children.Add(new TextBlock { Text = "شروط اعمال تخفیف (صفر = بدون شرط)", FontWeight = FontWeights.Bold, Foreground = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), Margin = new Thickness(0, 0, 0, 6) });
        var cg = new Grid();
        cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddLabeled(cg, 0, "حداقل تعداد کالا", _minQtyBox);
        AddLabeled(cg, 2, "حداقل مبلغ ردیف (ریال)", _minLineAmtBox);
        AddLabeled(cg, 4, "حداقل جمع کل فاکتور (ریال)", _minInvAmtBox);
        cs.Children.Add(cg);
        condCard.Child = cs;
        body.Children.Add(condCard);

        // SaleType scope card
        var stCard = MakeCard();
        var sts = new StackPanel();
        sts.Children.Add(_allSaleTypesCheck);
        var stWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        _basePriceCheck.Margin = new Thickness(0, 3, 12, 3);
        stWrap.Children.Add(_basePriceCheck);
        foreach (var st in saleTypes)
        {
            var cb = new CheckBox { Content = $"{PersianNumberHelper.ToPersianDigits(st.SlotNumber.ToString())}. {st.Name}", Width = 175, Margin = new Thickness(0, 3, 8, 3) };
            _saleTypeChecks.Add((st, cb));
            stWrap.Children.Add(cb);
        }
        _allSaleTypesCheck.Checked += (_, _) => stWrap.IsEnabled = false;
        _allSaleTypesCheck.Unchecked += (_, _) => stWrap.IsEnabled = true;
        stWrap.IsEnabled = false;
        sts.Children.Add(stWrap);
        stCard.Child = sts;
        body.Children.Add(stCard);

        // Customer scope card
        var cuCard = MakeCard();
        var cus = new StackPanel();
        cus.Children.Add(_allCustomersCheck);
        var custScroll = new ScrollViewer { MaxHeight = 110, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) };
        var custWrap = new WrapPanel();
        foreach (var c in customers)
        {
            var cb = new CheckBox { Content = $"{c.Code} — {c.Name}", Width = 220, Margin = new Thickness(0, 3, 8, 3) };
            _customerChecks.Add((c, cb));
            custWrap.Children.Add(cb);
        }
        custScroll.Content = custWrap;
        _allCustomersCheck.Checked += (_, _) => custScroll.IsEnabled = false;
        _allCustomersCheck.Unchecked += (_, _) => custScroll.IsEnabled = true;
        custScroll.IsEnabled = false;
        cus.Children.Add(custScroll);
        cuCard.Child = cus;
        body.Children.Add(cuCard);

        // Notes
        var nCard = MakeCard();
        var ns = new StackPanel();
        ns.Children.Add(new TextBlock { Text = "توضیحات / شرایط تکمیلی", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        ns.Children.Add(_notesBox);
        nCard.Child = ns;
        body.Children.Add(nCard);

        scroll.Content = body;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        // Footer
        var footer = new Border { Background = Brushes.White, BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10, 16, 10) };
        var fg2 = new Grid();
        fg2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fg2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        fg2.Children.Add(_errText);
        var fp = new StackPanel { Orientation = Orientation.Horizontal };
        var ok = new Button { Content = "ذخیره قانون تخفیف", MinWidth = 145, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => OnSave();
        var cancel = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 90 };
        fp.Children.Add(ok);
        fp.Children.Add(cancel);
        Grid.SetColumn(fp, 1);
        fg2.Children.Add(fp);
        footer.Child = fg2;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        if (existing is not null)
        {
            _codeBox.Text = existing.Code;
            _titleBox.Text = existing.Title;
            _kindBox.SelectedIndex = (int)existing.Kind - 1;
            _valueTypeBox.SelectedIndex = existing.ValueType == DiscountValueType.FixedAmount ? 1 : 0;
            _valueBox.Text = existing.Value.ToString("0.##");
            _priorityBox.Text = existing.Priority.ToString();
            _activeCheck.IsChecked = existing.IsActive;
            SetDate(existing.StartDate, _sYear, _sMonth, _sDay);
            SetDate(existing.EndDate, _eYear, _eMonth, _eDay);
            _minQtyBox.Text = existing.MinQuantity.ToString("0.####");
            _minLineAmtBox.Text = existing.MinLineAmount.ToString("0");
            _minInvAmtBox.Text = existing.MinInvoiceAmount.ToString("0");
            _tierBasisBox.SelectedIndex = existing.TierBasis == DiscountTierBasis.LineAmount ? 1 : 0;
            foreach (var t in existing.Tiers.OrderBy(x => x.MinThreshold))
                _tiers.Add(new DiscountTierInput(t.MinThreshold, t.ValueType, t.Value));
            _allSaleTypesCheck.IsChecked = existing.ApplyToAllSaleTypes;
            _basePriceCheck.IsChecked = existing.ApplyToBasePrice;
            var stSet = existing.SaleTypes.Select(x => x.SaleTypeId).ToHashSet();
            foreach (var (t, cb) in _saleTypeChecks) cb.IsChecked = stSet.Contains(t.Id);
            _allCustomersCheck.IsChecked = existing.ApplyToAllCustomers;
            var cuSet = existing.Customers.Select(x => x.CustomerId).ToHashSet();
            foreach (var (c, cb) in _customerChecks) cb.IsChecked = cuSet.Contains(c.Id);
            _notesBox.Text = existing.Notes ?? "";
        }
        else
        {
            SetDate(DateTime.Today, _sYear, _sMonth, _sDay);
            SetDate(DateTime.Today.AddDays(30), _eYear, _eMonth, _eDay);
        }
        RefreshTiersList();
        UpdateKindVisibility();
    }

    private void UpdateKindVisibility()
    {
        var kind = (DiscountRuleKind)(_kindBox.SelectedIndex + 1);
        _standardValuePanel.Visibility = kind == DiscountRuleKind.Tiered ? Visibility.Collapsed : Visibility.Visible;
        _tieredPanel.Visibility = kind == DiscountRuleKind.Tiered ? Visibility.Visible : Visibility.Collapsed;
        if (kind == DiscountRuleKind.CustomerSpecific)
        {
            _allCustomersCheck.IsChecked = false;
            _allCustomersCheck.IsEnabled = false;
        }
        else
        {
            _allCustomersCheck.IsEnabled = true;
        }
    }

    private void OnAddTier()
    {
        _errText.Visibility = Visibility.Collapsed;
        if (!InputValidation.TryParsePositiveDecimal(_tierThresholdBox.Text, out var threshold))
        {
            ShowErr("آستانه پله باید عدد مثبت باشد.");
            return;
        }
        if (!InputValidation.TryParsePositiveDecimal(_tierValueBox.Text, out var val))
        {
            ShowErr("مقدار تخفیف پله باید عدد مثبت باشد.");
            return;
        }
        var type = _tierTypeBox.SelectedIndex == 1 ? DiscountValueType.FixedAmount : DiscountValueType.Percent;
        if (type == DiscountValueType.Percent && val > 100m)
        {
            ShowErr("درصد تخفیف پله نمی‌تواند بیشتر از ۱۰۰ باشد.");
            return;
        }
        if (_tiers.Any(t => t.MinThreshold == threshold))
        {
            ShowErr("این آستانه قبلاً اضافه شده است.");
            return;
        }
        _tiers.Add(new DiscountTierInput(threshold, type, val));
        _tierThresholdBox.Clear();
        _tierValueBox.Clear();
        RefreshTiersList();
    }

    private void RefreshTiersList()
    {
        _tiersListHost.Children.Clear();
        foreach (var t in _tiers.OrderBy(x => x.MinThreshold).ToList())
        {
            var item = t;
            var unit = item.ValueType == DiscountValueType.Percent ? "٪" : " ریال";
            var basisWord = _tierBasisBox.SelectedIndex == 1 ? "ریال" : "عدد";
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = $"حداقل {PersianNumberHelper.FormatMoney(item.MinThreshold)} {basisWord}  ←  تخفیف {PersianNumberHelper.ToPersianDigits(item.Value.ToString("0.##"))}{unit}",
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
            });
            var rm = new Button { Content = "حذف", Style = (Style)System.Windows.Application.Current.FindResource("DangerButton"), MinHeight = 22, Padding = new Thickness(8, 1, 8, 1), FontSize = 11 };
            rm.Click += (_, _) => { _tiers.Remove(item); RefreshTiersList(); };
            Grid.SetColumn(rm, 1);
            row.Children.Add(rm);
            _tiersListHost.Children.Add(new Border
            {
                Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceAltBrush"),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 2, 0, 2),
                Child = row,
            });
        }
    }

    private void OnSave()
    {
        _errText.Visibility = Visibility.Collapsed;
        var code = _codeBox.Text.Trim();
        var title = _titleBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(code)) { ShowErr("کد تخفیف الزامی است."); return; }
        if (string.IsNullOrWhiteSpace(title)) { ShowErr("عنوان تخفیف الزامی است."); return; }
        if (!InputValidation.TryParseJalaliDate(_sYear.Text, _sMonth.Text, _sDay.Text, out var startDate))
        {
            ShowErr("تاریخ شروع شمسی نامعتبر است.");
            return;
        }
        if (!InputValidation.TryParseJalaliDate(_eYear.Text, _eMonth.Text, _eDay.Text, out var endDate))
        {
            ShowErr("تاریخ پایان شمسی نامعتبر است.");
            return;
        }
        if (endDate.Date < startDate.Date) { ShowErr("تاریخ پایان نمی‌تواند قبل از تاریخ شروع باشد."); return; }

        if (!int.TryParse(InputValidation.NormalizeDigits(_priorityBox.Text).Trim(), out var priority))
            priority = 0;

        var kind = (DiscountRuleKind)(_kindBox.SelectedIndex + 1);
        var valType = _valueTypeBox.SelectedIndex == 1 ? DiscountValueType.FixedAmount : DiscountValueType.Percent;
        decimal value = 0m;
        if (kind != DiscountRuleKind.Tiered)
        {
            if (!InputValidation.TryParsePositiveDecimal(_valueBox.Text, out value)) { ShowErr("مقدار تخفیف باید عدد مثبت باشد."); return; }
            if (valType == DiscountValueType.Percent && value > 100m) { ShowErr("درصد تخفیف نمی‌تواند بیشتر از ۱۰۰ باشد."); return; }
        }
        else if (_tiers.Count == 0)
        {
            ShowErr("برای تخفیف پلکانی حداقل یک پله اضافه کنید.");
            return;
        }

        if (!InputValidation.TryParseNonNegativeDecimal(_minQtyBox.Text, true, out var minQty)
            || !InputValidation.TryParseNonNegativeDecimal(_minLineAmtBox.Text, true, out var minLineAmt)
            || !InputValidation.TryParseNonNegativeDecimal(_minInvAmtBox.Text, true, out var minInvAmt))
        {
            ShowErr("مقادیر شروط تخفیف نامعتبر هستند.");
            return;
        }

        var allSaleTypes = _allSaleTypesCheck.IsChecked == true;
        var baseOk = allSaleTypes || _basePriceCheck.IsChecked == true;
        var stIds = allSaleTypes ? new List<int>() : _saleTypeChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Type.Id).ToList();
        if (!allSaleTypes && !baseOk && stIds.Count == 0)
        {
            ShowErr("حداقل یک نوع فروش (یا قیمت اصلی) را برای شمول تخفیف انتخاب کنید.");
            return;
        }

        var allCustomers = kind != DiscountRuleKind.CustomerSpecific && _allCustomersCheck.IsChecked == true;
        var custIds = allCustomers ? new List<int>() : _customerChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Customer.Id).ToList();
        if (kind == DiscountRuleKind.CustomerSpecific && custIds.Count == 0)
        {
            ShowErr("برای تخفیف اختصاصی مشتریان حداقل یک مشتری انتخاب کنید.");
            return;
        }

        ResultInput = new DiscountRuleInput(
            _existing?.Id, code, title, kind, valType, value,
            startDate, endDate, _activeCheck.IsChecked == true, priority,
            minQty, minLineAmt, minInvAmt,
            _tierBasisBox.SelectedIndex == 1 ? DiscountTierBasis.LineAmount : DiscountTierBasis.Quantity,
            baseOk, allSaleTypes, stIds, allCustomers, custIds, _tiers.ToList(),
            string.IsNullOrWhiteSpace(_notesBox.Text) ? null : _notesBox.Text.Trim());
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }

    private static Border MakeCard() => new()
    {
        Style = (Style)System.Windows.Application.Current.FindResource("SurfacePanel"),
        Padding = new Thickness(14, 10, 14, 10),
        Margin = new Thickness(0, 0, 0, 10),
    };

    private static void AddLabeled(Grid g, int col, string label, UIElement control)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(control);
        Grid.SetColumn(sp, col);
        g.Children.Add(sp);
    }

    private static StackPanel MakeDatePanel(TextBox y, TextBox m, TextBox d)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(y);
        sp.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) });
        sp.Children.Add(m);
        sp.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) });
        sp.Children.Add(d);
        return sp;
    }

    private static void SetDate(DateTime dt, TextBox y, TextBox m, TextBox d)
    {
        var (jy, jm, jd) = PersianCalendarHelper.ToJalali(dt);
        y.Text = jy.ToString();
        m.Text = jm.ToString();
        d.Text = jd.ToString();
    }
}

public sealed class AssignDiscountDialog : Window
{
    private readonly List<DiscountRule> _rules;
    private readonly ComboBox _ruleBox = new() { MinHeight = 32 };
    private readonly CheckBox _overrideDatesCheck = new() { Content = "تعیین بازه تاریخ سفارشی برای این کالاها (شمسی)", Margin = new Thickness(0, 8, 0, 4) };
    private readonly TextBox _sYear = new() { Width = 52, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _sMonth = new() { Width = 34, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _sDay = new() { Width = 34, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eYear = new() { Width = 52, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eMonth = new() { Width = 34, MinHeight = 28, TextAlignment = TextAlignment.Center };
    private readonly TextBox _eDay = new() { Width = 34, MinHeight = 28, TextAlignment = TextAlignment.Center };

    private readonly CheckBox _overrideTypesCheck = new() { Content = "محدودکردن انواع فروش مشمول برای این اختصاص", Margin = new Thickness(0, 8, 0, 4) };
    private readonly CheckBox _baseCheck = new() { Content = "قیمت اصلی فروش", IsChecked = true, Margin = new Thickness(0, 3, 12, 3) };
    private readonly List<(SaleType Type, CheckBox Box)> _saleTypeChecks = new();
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };

    public int RuleId { get; private set; }
    public DateTime? StartDateOverride { get; private set; }
    public DateTime? EndDateOverride { get; private set; }
    public string? AllowedSaleTypeIdsCsv { get; private set; }

    public AssignDiscountDialog(int productCount, List<DiscountRule> rules, List<SaleType> saleTypes, int? preselectedRuleId = null)
    {
        _rules = rules;
        Title = "اختصاص تخفیف به کالاهای انتخاب‌شده | NovinBin";
        Width = 600;
        Height = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border { Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), Padding = new Thickness(18, 12, 18, 12) };
        header.Child = new TextBlock
        {
            Text = $"اختصاص تخفیف به {PersianNumberHelper.ToPersianDigits(productCount.ToString())} کالای انتخاب‌شده",
            FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
        };
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        body.Children.Add(new TextBlock { Text = "انتخاب قانون تخفیف:", Style = (Style)System.Windows.Application.Current.FindResource("FormLabel"), Margin = new Thickness(0, 0, 0, 4) });
        _ruleBox.ItemsSource = rules.Select(r => $"{r.Code} — {r.Title} [{DiscountService.GetKindLabel(r.Kind)} | {DiscountService.FormatRuleSummary(r)}]").ToList();
        var preIdx = preselectedRuleId.HasValue ? rules.FindIndex(r => r.Id == preselectedRuleId.Value) : 0;
        _ruleBox.SelectedIndex = preIdx >= 0 ? preIdx : (rules.Count > 0 ? 0 : -1);
        body.Children.Add(_ruleBox);

        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        var end = PersianCalendarHelper.ToJalali(DateTime.Today.AddDays(30));
        _sYear.Text = today.Year.ToString(); _sMonth.Text = today.Month.ToString(); _sDay.Text = today.Day.ToString();
        _eYear.Text = end.Year.ToString(); _eMonth.Text = end.Month.ToString(); _eDay.Text = end.Day.ToString();

        var datesPanel = new StackPanel { Orientation = Orientation.Horizontal, IsEnabled = false, Margin = new Thickness(0, 4, 0, 0) };
        datesPanel.Children.Add(new TextBlock { Text = "از:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        datesPanel.Children.Add(_sYear); datesPanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
        datesPanel.Children.Add(_sMonth); datesPanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
        datesPanel.Children.Add(_sDay);
        datesPanel.Children.Add(new TextBlock { Text = "تا:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 4, 0) });
        datesPanel.Children.Add(_eYear); datesPanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
        datesPanel.Children.Add(_eMonth); datesPanel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
        datesPanel.Children.Add(_eDay);
        _overrideDatesCheck.Checked += (_, _) => datesPanel.IsEnabled = true;
        _overrideDatesCheck.Unchecked += (_, _) => datesPanel.IsEnabled = false;
        body.Children.Add(_overrideDatesCheck);
        body.Children.Add(datesPanel);

        var typesWrap = new WrapPanel { IsEnabled = false, Margin = new Thickness(0, 4, 0, 0) };
        typesWrap.Children.Add(_baseCheck);
        foreach (var st in saleTypes)
        {
            var cb = new CheckBox { Content = $"{PersianNumberHelper.ToPersianDigits(st.SlotNumber.ToString())}. {st.Name}", Width = 175, Margin = new Thickness(0, 3, 8, 3) };
            _saleTypeChecks.Add((st, cb));
            typesWrap.Children.Add(cb);
        }
        _overrideTypesCheck.Checked += (_, _) => typesWrap.IsEnabled = true;
        _overrideTypesCheck.Unchecked += (_, _) => typesWrap.IsEnabled = false;
        body.Children.Add(_overrideTypesCheck);
        body.Children.Add(typesWrap);
        body.Children.Add(_errText);

        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border { Background = Brushes.White, BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10, 16, 10) };
        var fp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = "تأیید و اختصاص تخفیف", MinWidth = 160, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => OnApply(productCount);
        var cancel = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 90 };
        fp.Children.Add(ok);
        fp.Children.Add(cancel);
        footer.Child = fp;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private void OnApply(int productCount)
    {
        _errText.Visibility = Visibility.Collapsed;
        if (_ruleBox.SelectedIndex < 0 || _ruleBox.SelectedIndex >= _rules.Count)
        {
            _errText.Text = "یک قانون تخفیف انتخاب کنید."; _errText.Visibility = Visibility.Visible; return;
        }
        var rule = _rules[_ruleBox.SelectedIndex];
        DateTime? sOv = null, eOv = null;
        if (_overrideDatesCheck.IsChecked == true)
        {
            if (!InputValidation.TryParseJalaliDate(_sYear.Text, _sMonth.Text, _sDay.Text, out var sd)
                || !InputValidation.TryParseJalaliDate(_eYear.Text, _eMonth.Text, _eDay.Text, out var ed))
            {
                _errText.Text = "بازه تاریخ شمسی نامعتبر است."; _errText.Visibility = Visibility.Visible; return;
            }
            if (ed.Date < sd.Date)
            {
                _errText.Text = "تاریخ پایان نمی‌تواند قبل از تاریخ شروع باشد."; _errText.Visibility = Visibility.Visible; return;
            }
            sOv = sd; eOv = ed;
        }
        string? csv = null;
        if (_overrideTypesCheck.IsChecked == true)
        {
            var ids = new List<string>();
            if (_baseCheck.IsChecked == true) ids.Add("0");
            ids.AddRange(_saleTypeChecks.Where(x => x.Box.IsChecked == true).Select(x => x.Type.Id.ToString()));
            if (ids.Count == 0)
            {
                _errText.Text = "حداقل یک نوع فروش انتخاب کنید."; _errText.Visibility = Visibility.Visible; return;
            }
            csv = string.Join(",", ids);
        }

        if (MessageBox.Show(
                this,
                $"آیا تخفیف «{rule.Title}» روی {PersianNumberHelper.ToPersianDigits(productCount.ToString())} کالای انتخاب‌شده اعمال شود؟",
                "تأیید اختصاص تخفیف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        RuleId = rule.Id;
        StartDateOverride = sOv;
        EndDateOverride = eOv;
        AllowedSaleTypeIdsCsv = csv;
        DialogResult = true;
    }
}

public sealed class RemoveDiscountDialog : Window
{
    private readonly List<DiscountRule> _rules;
    private readonly RadioButton _rbSpecific = new() { Content = "حذف یک تخفیف مشخص از کالاهای انتخاب‌شده", IsChecked = true, Margin = new Thickness(0, 6, 0, 4) };
    private readonly ComboBox _ruleBox = new() { MinHeight = 32, Margin = new Thickness(20, 0, 0, 8) };
    private readonly RadioButton _rbExpired = new() { Content = "حذف فقط تخفیف‌های منقضی‌شده", Margin = new Thickness(0, 6, 0, 6) };
    private readonly RadioButton _rbAll = new() { Content = "حذف تمام تخفیف‌های کالاهای انتخاب‌شده", Margin = new Thickness(0, 6, 0, 6) };

    public int? SelectedRuleId { get; private set; }
    public bool OnlyExpired { get; private set; }

    public RemoveDiscountDialog(int productCount, List<DiscountRule> attachedRules)
    {
        _rules = attachedRules;
        Title = "حذف تخفیف از کالاهای انتخاب‌شده | NovinBin";
        Width = 500;
        Height = 320;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("AppFontFamily");
        Background = (Brush)System.Windows.Application.Current.FindResource("SurfaceBrush");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border { Background = (Brush)System.Windows.Application.Current.FindResource("NavyBrush"), Padding = new Thickness(18, 12, 18, 12) };
        header.Child = new TextBlock
        {
            Text = $"حذف تخفیف از {PersianNumberHelper.ToPersianDigits(productCount.ToString())} کالای انتخاب‌شده",
            FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
        };
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(18, 14, 18, 12) };
        _ruleBox.ItemsSource = attachedRules.Select(r => $"{r.Code} — {r.Title} [{DiscountService.GetKindLabel(r.Kind)}]").ToList();
        _ruleBox.SelectedIndex = attachedRules.Count > 0 ? 0 : -1;
        _rbSpecific.IsEnabled = attachedRules.Count > 0;
        _ruleBox.IsEnabled = attachedRules.Count > 0;
        if (attachedRules.Count == 0) _rbAll.IsChecked = true;

        _rbSpecific.Checked += (_, _) => _ruleBox.IsEnabled = true;
        _rbSpecific.Unchecked += (_, _) => _ruleBox.IsEnabled = false;

        body.Children.Add(_rbSpecific);
        body.Children.Add(_ruleBox);
        body.Children.Add(_rbExpired);
        body.Children.Add(_rbAll);
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border { Background = Brushes.White, BorderBrush = (Brush)System.Windows.Application.Current.FindResource("BorderBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 10, 16, 10) };
        var fp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = "تأیید و حذف تخفیف", Style = (Style)System.Windows.Application.Current.FindResource("DangerButton"), MinWidth = 150, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) =>
        {
            if (_rbSpecific.IsChecked == true && _ruleBox.SelectedIndex >= 0)
            {
                SelectedRuleId = _rules[_ruleBox.SelectedIndex].Id;
                OnlyExpired = false;
            }
            else if (_rbExpired.IsChecked == true)
            {
                SelectedRuleId = null;
                OnlyExpired = true;
            }
            else
            {
                SelectedRuleId = null;
                OnlyExpired = false;
            }
            if (MessageBox.Show(this, "آیا از حذف تخفیف انتخاب‌شده از این کالاها اطمینان دارید؟", "تأیید حذف تخفیف", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            DialogResult = true;
        };
        var cancel = new Button { Content = "انصراف", IsCancel = true, Style = (Style)System.Windows.Application.Current.FindResource("SecondaryButton"), MinWidth = 85 };
        fp.Children.Add(ok);
        fp.Children.Add(cancel);
        footer.Child = fp;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }
}
