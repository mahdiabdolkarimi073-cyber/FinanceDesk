using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;

namespace NovinAccounting.Desktop.Dialogs;

/// <summary>
/// Read-only status &amp; catalog dialog for the 22-analyzer Rule-Based Financial Engine.
/// Zero LLM, zero GGUF models, zero API keys, zero RAM/GPU settings, zero network access.
/// </summary>
public sealed class AiProviderSettingsDialog : Window
{
    private static readonly SolidColorBrush BrandBlue = new(Color.FromRgb(0x17, 0x6F, 0x9F));
    private static readonly SolidColorBrush BrandTeal = new(Color.FromRgb(0x0D, 0x94, 0x88));
    private static readonly SolidColorBrush BorderGray = new(Color.FromRgb(0xD5, 0xDF, 0xE8));
    private static readonly SolidColorBrush Muted = new(Color.FromRgb(0x47, 0x55, 0x69));

    public AiProviderSettingsDialog()
    {
        Title = "وضعیت موتور تحلیل قانون‌محور و کاتالوگ تحلیل‌گرها | NovinBin";
        Width = 860;
        Height = 640;
        MinWidth = 680;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            "موتور تحلیل هوشمند قانون‌محور داخلی (۲۲ تحلیل‌گر — کاملاً آفلاین)",
            $"{AiAnalysisRules.EngineName}  |  نسخه {AiAnalysisRules.EngineVersion}  |  بدون مدل زبانی، بدون API و بدون اینترنت");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 16, 12) };
        var body = new StackPanel();

        // ── Guarantee Banner ──
        var banner = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xEC, 0xFE, 0xFF)),
            BorderBrush = BrandTeal,
            BorderThickness = new Thickness(1, 1, 4, 1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 12),
        };
        var bsp = new StackPanel();
        bsp.Children.Add(new TextBlock
        {
            Text = "معماری قطعی، شفاف و بدون وابستگی به هوش مصنوعی زبانی",
            FontWeight = FontWeights.Bold,
            FontSize = 12.6,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x76, 0x6E)),
            Margin = new Thickness(0, 0, 0, 4),
        });
        bsp.Children.Add(new TextBlock
        {
            Text =
                "• این موتور از هیچ LLM، مدل GGUF، کتابخانه LLamaSharp، شبکه عصبی، RAG، Embedding یا API خارجی استفاده نمی‌کند.\n" +
                "• تمام ارقام مستقیماً و بدون سقف تعداد ردیف (AsNoTracking) از SQLite خوانده می‌شوند و هیچ تغییری در پایگاه داده ایجاد نمی‌شود.\n" +
                "• هر تحلیل‌گر بر اساس اسکیمای واقعی NovinAccounting وضعیت «کامل»، «جزئی»، «اطلاعات ناکافی» یا «غیرقابل استفاده» را شفاف گزارش می‌کند.",
            FontSize = 11.2,
            LineHeight = 19,
            TextWrapping = TextWrapping.Wrap,
        });
        banner.Child = bsp;
        body.Children.Add(banner);

        var fin = AnalyzerRegistry.All.Where(a => a.Kind == AnalyzerKind.Financial).ToList();
        var smart = AnalyzerRegistry.All.Where(a => a.Kind == AnalyzerKind.Smart).ToList();

        body.Children.Add(MakeSection($"۱۳ تحلیل‌گر مالی قطعی ({fin.Count} مورد)", fin, BrandBlue));
        body.Children.Add(MakeSection($"۹ تحلیل‌گر هوشمند قاعده‌محور ({smart.Count} مورد)", smart, BrandTeal));

        scroll.Content = body;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, IsDefault = true, Padding = new Thickness(20, 6, 20, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        btns.Children.Add(closeBtn);
        footer.Child = btns;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private static StackPanel MakeSection(string title, IReadOnlyList<AnalyzerCatalogEntry> items, SolidColorBrush accent)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        sp.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = accent,
            Margin = new Thickness(2, 0, 2, 6),
        });

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            RowHeight = double.NaN,
            MinRowHeight = 32,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            BorderBrush = BorderGray,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
        };
        grid.Columns.Add(BankUiUtil.Col("عنوان تحلیل‌گر", "Title", 185, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("پشتیبانی اسکیما", "SchemaSupportLevel", 100, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("توضیحات و منطق", "Description", 250, isStar: true, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("محدودیت / یادداشت", "SchemaNotes", 240, readOnly: true));
        grid.ItemsSource = items;
        sp.Children.Add(grid);
        return sp;
    }
}
