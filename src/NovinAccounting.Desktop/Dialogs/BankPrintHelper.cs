using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public static class BankPrintHelper
{
    public static void ShowTransactionReceiptPreview(
        Window owner,
        Company company,
        BankTransaction txn,
        string bankName,
        string accountName,
        string? counterpartyName,
        string? partyName,
        int? docNumber)
    {
        var doc = BuildTransactionReceiptDocument(company, txn, bankName, accountName, counterpartyName, partyName, docNumber);
        ShowPreviewWindow(
            owner,
            $"رسید عملیات بانکی شماره {PersianNumberHelper.ToPersianDigits(txn.TransactionNumber.ToString())} | NovinBin",
            $"رسید عملیات بانکی #{PersianNumberHelper.ToPersianDigits(txn.TransactionNumber.ToString())} — {accountName}",
            doc,
            () => BuildTransactionReceiptDocument(company, txn, bankName, accountName, counterpartyName, partyName, docNumber));
    }

    public static void ShowTableReportPreview(
        Window owner,
        Company company,
        string title,
        string subtitle,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows,
        string? footerSummary = null)
    {
        var doc = BuildTableReportDocument(company, title, subtitle, headers, rows, footerSummary);
        ShowPreviewWindow(
            owner,
            $"{title} | NovinBin",
            title,
            doc,
            () => BuildTableReportDocument(company, title, subtitle, headers, rows, footerSummary));
    }

    private static void ShowPreviewWindow(Window owner, string windowTitle, string headerTitle, FlowDocument doc, Func<FlowDocument> rebuild)
    {
        var win = new Window
        {
            Owner = owner,
            Title = windowTitle,
            Width = 1020,
            Height = 760,
            MinWidth = 780,
            MinHeight = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            Background = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var toolbar = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var barGrid = new Grid();
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        barGrid.Children.Add(new TextBlock
        {
            Text = headerTitle,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x17, 0x6F, 0x9F)),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var printBtn = new Button { Content = "چاپ / خروجی PDF", MinWidth = 140, Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) =>
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return;
            var printDoc = rebuild();
            printDoc.PageWidth = dlg.PrintableAreaWidth;
            printDoc.PageHeight = dlg.PrintableAreaHeight;
            printDoc.ColumnWidth = dlg.PrintableAreaWidth;
            printDoc.PagePadding = new Thickness(26);
            dlg.PrintDocument(((IDocumentPaginatorSource)printDoc).DocumentPaginator, headerTitle);
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = TryFindStyle("SecondaryButton") };
        actions.Children.Add(printBtn);
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        barGrid.Children.Add(actions);
        toolbar.Child = barGrid;
        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);

        var viewer = new FlowDocumentScrollViewer
        {
            Document = doc,
            Margin = new Thickness(20, 16, 20, 16),
            Background = Brushes.White,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Grid.SetRow(viewer, 1);
        root.Children.Add(viewer);

        win.Content = root;
        win.ShowDialog();
    }

    private static FlowDocument BuildTransactionReceiptDocument(
        Company company,
        BankTransaction txn,
        string bankName,
        string accountName,
        string? counterpartyName,
        string? partyName,
        int? docNumber)
    {
        var navy = new SolidColorBrush(Color.FromRgb(0x17, 0x6F, 0x9F));
        var blue = new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1));
        var orange = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        var border = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
        var softBg = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));
        var muted = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
            PagePadding = new Thickness(34, 28, 34, 28),
            Background = Brushes.White,
            ColumnWidth = 740,
        };

        doc.Blocks.Add(new BlockUIContainer(BuildHeader(company, "رسید عملیات بانکی",
            $"شماره: {PersianNumberHelper.ToPersianDigits(txn.TransactionNumber.ToString())}", navy, orange, muted)));
        doc.Blocks.Add(new BlockUIContainer(new Border { Height = 2.5, Background = orange, Margin = new Thickness(0, 0, 0, 14) }));

        var box = new Border
        {
            Background = softBg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 16),
        };
        var stack = new StackPanel();
        AddKv(stack, "نوع عملیات:", BankHelper.TransactionTypeLabel(txn.Type), muted, navy);
        AddKv(stack, "جهت تراکنش:", BankHelper.DirectionLabel(txn.Direction), muted, navy);
        AddKv(stack, "تاریخ:", BankHelper.FormatJalali(txn.Date), muted, navy);
        AddKv(stack, "بانک / حساب:", $"{bankName} — {accountName}", muted, navy);
        if (!string.IsNullOrWhiteSpace(counterpartyName))
            AddKv(stack, "حساب مقابل:", counterpartyName, muted, navy);
        if (!string.IsNullOrWhiteSpace(partyName))
            AddKv(stack, "طرف حساب:", partyName, muted, navy);
        AddKv(stack, "شماره پیگیری / ارجاع:", string.IsNullOrWhiteSpace(txn.ReferenceNumber) ? "—" : txn.ReferenceNumber, muted, navy);
        AddKv(stack, "شماره سند حسابداری:", docNumber.HasValue ? PersianNumberHelper.ToPersianDigits(docNumber.Value.ToString()) : "—", muted, navy);
        AddKv(stack, "شرح:", txn.Description, muted, navy);
        if (txn.IsCancelled)
            AddKv(stack, "وضعیت:", $"ابطال‌شده ({txn.CancelReason ?? "سند معکوس صادر شده"})", muted, new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)));
        box.Child = stack;
        doc.Blocks.Add(new BlockUIContainer(box));

        var amountBanner = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE)),
            BorderBrush = blue,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18, 12, 18, 12),
            Margin = new Thickness(0, 0, 0, 22),
            Child = BuildPair("مبلغ عملیات:", PersianNumberHelper.FormatMoneyRial(txn.Amount), navy, blue, 15, true),
        };
        doc.Blocks.Add(new BlockUIContainer(amountBanner));

        var sig = new Grid { Margin = new Thickness(0, 12, 0, 16) };
        sig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        sig.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sig.Children.Add(SigBox("تنظیم‌کننده / خزانه‌دار", border, navy));
        var s2 = SigBox("تأیید مدیریت مالی / طرف حساب", border, navy);
        Grid.SetColumn(s2, 2);
        sig.Children.Add(s2);
        doc.Blocks.Add(new BlockUIContainer(sig));

        doc.Blocks.Add(new Paragraph(new Run($"ثبت‌شده توسط: {txn.CreatedBy}  |  تاریخ چاپ: {BankHelper.FormatJalali(DateTime.Now)} — NovinBin"))
        {
            FontSize = 9.5,
            Foreground = muted,
            TextAlignment = TextAlignment.Center,
        });
        return doc;
    }

    private static FlowDocument BuildTableReportDocument(
        Company company,
        string title,
        string subtitle,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows,
        string? footerSummary)
    {
        var navy = new SolidColorBrush(Color.FromRgb(0x17, 0x6F, 0x9F));
        var orange = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        var border = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
        var headerBg = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
        var softBg = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));
        var muted = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
            PagePadding = new Thickness(26, 22, 26, 22),
            Background = Brushes.White,
            ColumnWidth = 820,
        };

        doc.Blocks.Add(new BlockUIContainer(BuildHeader(company, title, BankHelper.FormatJalali(DateTime.Now), navy, orange, muted)));
        doc.Blocks.Add(new BlockUIContainer(new Border { Height = 2, Background = orange, Margin = new Thickness(0, 0, 0, 8) }));

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            doc.Blocks.Add(new Paragraph(new Run(subtitle))
            {
                FontSize = 10.2,
                Foreground = muted,
                Margin = new Thickness(0, 0, 0, 10),
            });
        }

        var table = new Table { CellSpacing = 0, BorderBrush = border, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 12) };
        var colWidth = headers.Count > 0 ? Math.Max(55, 760.0 / headers.Count) : 100;
        for (var i = 0; i < headers.Count; i++)
            table.Columns.Add(new TableColumn { Width = new GridLength(colWidth, GridUnitType.Pixel) });

        var hGroup = new TableRowGroup();
        var hRow = new TableRow { Background = headerBg };
        foreach (var h in headers)
            hRow.Cells.Add(CreateCell(h, border, isHeader: true, foreground: navy));
        hGroup.Rows.Add(hRow);
        table.RowGroups.Add(hGroup);

        var bGroup = new TableRowGroup();
        for (var r = 0; r < rows.Count; r++)
        {
            var row = new TableRow { Background = r % 2 == 1 ? softBg : Brushes.White };
            foreach (var cell in rows[r])
                row.Cells.Add(CreateCell(cell ?? "—", border, isHeader: false, foreground: null));
            bGroup.Rows.Add(row);
        }
        table.RowGroups.Add(bGroup);
        doc.Blocks.Add(table);

        if (!string.IsNullOrWhiteSpace(footerSummary))
        {
            doc.Blocks.Add(new BlockUIContainer(new Border
            {
                Background = headerBg,
                BorderBrush = navy,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock { Text = footerSummary, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = navy },
            }));
        }

        doc.Blocks.Add(new Paragraph(new Run($"تعداد ردیف‌ها: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString("N0"))}  |  چاپ‌شده از نرم‌افزار NovinBin"))
        {
            FontSize = 9.5,
            Foreground = muted,
            TextAlignment = TextAlignment.Center,
        });
        return doc;
    }

    private static Grid BuildHeader(Company company, string title, string badge, Brush navy, Brush orange, Brush muted)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var logo = TryLoadLogo();
        if (logo is not null)
        {
            logo.Height = 48;
            logo.Stretch = Stretch.Uniform;
            logo.Margin = new Thickness(0, 0, 12, 0);
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            Grid.SetColumn(logo, 0);
            g.Children.Add(logo);
        }

        var cs = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        cs.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(company.Name) ? "نوین حسابداری (NovinBin)" : company.Name,
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Foreground = navy,
        });
        if (!string.IsNullOrWhiteSpace(company.Phone) || !string.IsNullOrWhiteSpace(company.Address))
        {
            cs.Children.Add(new TextBlock
            {
                Text = string.Join("  |  ", new[] { company.Phone, company.Address }.Where(x => !string.IsNullOrWhiteSpace(x))),
                FontSize = 9.5,
                Foreground = muted,
                Margin = new Thickness(0, 2, 0, 0),
            });
        }
        Grid.SetColumn(cs, 1);
        g.Children.Add(cs);

        var titleBox = new Border
        {
            Background = navy,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(14, 8, 14, 8),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = badge, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = orange, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) },
                },
            },
        };
        Grid.SetColumn(titleBox, 2);
        g.Children.Add(titleBox);
        return g;
    }

    private static void AddKv(StackPanel host, string label, string value, Brush labelBrush, Brush valueBrush)
    {
        var g = BuildPair(label, value, labelBrush, valueBrush, 11.2, false);
        g.Margin = new Thickness(0, 3, 0, 3);
        host.Children.Add(g);
    }

    private static Grid BuildPair(string label, string value, Brush labelBrush, Brush valueBrush, double size, bool bold)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = new TextBlock { Text = label, FontSize = size, Foreground = labelBrush, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold };
        var v = new TextBlock { Text = value, FontSize = size, Foreground = valueBrush, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(v, 1);
        g.Children.Add(l);
        g.Children.Add(v);
        return g;
    }

    private static TableCell CreateCell(string text, Brush border, bool isHeader, Brush? foreground)
    {
        var p = new Paragraph(new Run(text))
        {
            Margin = new Thickness(0),
            TextAlignment = isHeader ? TextAlignment.Center : TextAlignment.Right,
            FontWeight = isHeader ? FontWeights.Bold : FontWeights.Normal,
            FontSize = isHeader ? 9.8 : 9.4,
        };
        if (foreground is not null) p.Foreground = foreground;
        return new TableCell(p)
        {
            BorderBrush = border,
            BorderThickness = new Thickness(0.5),
            Padding = new Thickness(4, isHeader ? 6 : 4, 4, isHeader ? 6 : 4),
        };
    }

    private static Border SigBox(string label, Brush border, Brush textBrush) => new()
    {
        BorderBrush = border,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(10, 8, 10, 34),
        Child = new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = textBrush, HorizontalAlignment = HorizontalAlignment.Center },
    };

    private static FontFamily ResolveFont() =>
        System.Windows.Application.Current?.TryFindResource("AppFontFamily") as FontFamily ?? new FontFamily("Segoe UI");

    private static Style? TryFindStyle(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Style;

    private static Image? TryLoadLogo()
    {
        try
        {
            return new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Images/novinbin-logo.png", UriKind.Absolute)) };
        }
        catch { return null; }
    }
}
