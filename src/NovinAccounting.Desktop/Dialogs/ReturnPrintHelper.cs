using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed record ReturnPrintLine(
    string Code,
    string Name,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal LineTotal,
    string ConditionLabel,
    string? Description);

public sealed record ReturnPrintSettlement(
    string MethodLabel,
    decimal Amount,
    string Detail);

public sealed record ReturnPrintModel(
    string DocumentTitle,
    int ReturnNumber,
    int ReferenceInvoiceNumber,
    DateTime Date,
    ReturnStatus Status,
    string WarehouseName,
    string Reason,
    string PartySectionLabel,
    string PartyName,
    string? PartyCode,
    string? PartyPhone,
    string? PartyAddress,
    IReadOnlyList<ReturnPrintLine> Lines,
    IReadOnlyList<ReturnPrintSettlement> Settlements,
    decimal GrossSubTotal,
    decimal LineDiscountsTotal,
    decimal InvoiceDiscountPercent,
    decimal InvoiceDiscount,
    decimal TaxRate,
    decimal TaxAmount,
    decimal ShippingRefund,
    decimal Total,
    string? Notes,
    string? CancelReason,
    Company Company);

public static class ReturnPrintHelper
{
    public static ReturnPrintModel FromSalesReturn(SalesReturn r, Company company) => new(
        DocumentTitle: "برگشت از فروش",
        ReturnNumber: r.ReturnNumber,
        ReferenceInvoiceNumber: r.SalesInvoice?.InvoiceNumber ?? 0,
        Date: r.Date,
        Status: r.Status,
        WarehouseName: r.Warehouse?.Name ?? "—",
        Reason: string.IsNullOrWhiteSpace(r.Reason) ? "—" : r.Reason,
        PartySectionLabel: "مشخصات مشتری",
        PartyName: r.Customer?.Name ?? "—",
        PartyCode: r.Customer?.Code,
        PartyPhone: r.Customer?.Phone,
        PartyAddress: r.Customer?.Address,
        Lines: r.Lines.Select(l => new ReturnPrintLine(
            l.Product?.Code ?? "—",
            l.Product?.Name ?? "—",
            l.Product?.UnitName ?? "عدد",
            l.Quantity,
            l.UnitPrice,
            l.DiscountPercent,
            l.DiscountAmount,
            l.LineTotal,
            ReturnHelper.ConditionLabel(l.Condition),
            l.Description)).ToList(),
        Settlements: r.Settlements.Select(s => new ReturnPrintSettlement(
            ReturnHelper.SettlementMethodLabel(s.Method),
            s.Amount,
            BuildSettlementDetail(s.Method, s.TreasuryAccount?.Name, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber))).ToList(),
        GrossSubTotal: r.GrossSubTotal,
        LineDiscountsTotal: r.LineDiscountsTotal,
        InvoiceDiscountPercent: r.DiscountPercent,
        InvoiceDiscount: r.Discount,
        TaxRate: r.TaxRate,
        TaxAmount: r.TaxAmount,
        ShippingRefund: r.ShippingRefund,
        Total: r.Total,
        Notes: r.Notes,
        CancelReason: r.CancelReason,
        Company: company);

    public static ReturnPrintModel FromPurchaseReturn(PurchaseReturn r, Company company) => new(
        DocumentTitle: "برگشت از خرید",
        ReturnNumber: r.ReturnNumber,
        ReferenceInvoiceNumber: r.PurchaseInvoice?.InvoiceNumber ?? 0,
        Date: r.Date,
        Status: r.Status,
        WarehouseName: r.Warehouse?.Name ?? "—",
        Reason: string.IsNullOrWhiteSpace(r.Reason) ? "—" : r.Reason,
        PartySectionLabel: "مشخصات تأمین‌کننده",
        PartyName: r.Supplier?.Name ?? "—",
        PartyCode: r.Supplier?.Code,
        PartyPhone: r.Supplier?.Phone,
        PartyAddress: r.Supplier?.Address,
        Lines: r.Lines.Select(l => new ReturnPrintLine(
            l.Product?.Code ?? "—",
            l.Product?.Name ?? "—",
            l.Product?.UnitName ?? "عدد",
            l.Quantity,
            l.UnitPrice,
            l.DiscountPercent,
            l.DiscountAmount,
            l.LineTotal,
            ReturnHelper.ConditionLabel(l.Condition),
            l.Description)).ToList(),
        Settlements: r.Settlements.Select(s => new ReturnPrintSettlement(
            ReturnHelper.SettlementMethodLabel(s.Method),
            s.Amount,
            BuildSettlementDetail(s.Method, s.TreasuryAccount?.Name, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber))).ToList(),
        GrossSubTotal: r.GrossSubTotal,
        LineDiscountsTotal: r.LineDiscountsTotal,
        InvoiceDiscountPercent: r.DiscountPercent,
        InvoiceDiscount: r.Discount,
        TaxRate: r.TaxRate,
        TaxAmount: r.TaxAmount,
        ShippingRefund: r.ShippingRefund,
        Total: r.Total,
        Notes: r.Notes,
        CancelReason: r.CancelReason,
        Company: company);

    private static string BuildSettlementDetail(
        ReturnSettlementMethod method,
        string? treasuryName,
        string? checkNumber,
        string? bankName,
        DateTime? checkDueDate,
        string? refNum)
    {
        if (method == ReturnSettlementMethod.Credit) return "اصلاح مانده حساب طرف حساب";
        if (method == ReturnSettlementMethod.Check)
        {
            var due = checkDueDate.HasValue ? $"سررسید {FormatJalali(checkDueDate.Value)}" : "";
            return string.Join(" | ", new[]
            {
                string.IsNullOrWhiteSpace(checkNumber) ? "" : $"شماره چک: {checkNumber}",
                string.IsNullOrWhiteSpace(bankName) ? "" : $"بانک: {bankName}",
                due,
            }.Where(x => !string.IsNullOrEmpty(x)));
        }
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(treasuryName)) parts.Add(treasuryName);
        if (!string.IsNullOrWhiteSpace(refNum)) parts.Add($"پیگیری: {refNum}");
        return parts.Count == 0 ? "—" : string.Join(" | ", parts);
    }

    public static void ShowPrintPreview(Window owner, ReturnPrintModel model)
    {
        var doc = BuildDocument(model);
        var win = new Window
        {
            Owner = owner,
            Title = $"پیش‌نمایش چاپ {model.DocumentTitle} شماره {PersianNumberHelper.ToPersianDigits(model.ReturnNumber.ToString())} | NovinBin",
            Width = 980,
            Height = 760,
            MinWidth = 760,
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
            Text = $"{model.DocumentTitle} شماره {PersianNumberHelper.ToPersianDigits(model.ReturnNumber.ToString())} — {model.PartyName}",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var printBtn = new Button
        {
            Content = "چاپ / خروجی PDF",
            MinWidth = 140,
            Margin = new Thickness(0, 0, 8, 0),
        };
        printBtn.Click += (_, _) => PrintDocumentDirect(win, model);
        var closeBtn = new Button
        {
            Content = "بستن",
            IsCancel = true,
            MinWidth = 90,
            Style = TryFindStyle("SecondaryButton"),
        };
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

    public static bool PrintDocumentDirect(Window owner, ReturnPrintModel model)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return false;

        var doc = BuildDocument(model);
        doc.PageWidth = dlg.PrintableAreaWidth;
        doc.PageHeight = dlg.PrintableAreaHeight;
        doc.ColumnWidth = dlg.PrintableAreaWidth;
        doc.PagePadding = new Thickness(28);
        var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        dlg.PrintDocument(paginator, $"{model.DocumentTitle} {model.ReturnNumber}");
        return true;
    }

    public static FlowDocument BuildDocument(ReturnPrintModel model)
    {
        var navy = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A));
        var blue = new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1));
        var orange = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        var borderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
        var softBg = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));
        var headerBg = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
        var muted = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
            PagePadding = new Thickness(32, 26, 32, 26),
            Background = Brushes.White,
            ColumnWidth = 760,
        };

        // Top Header with NovinBin Logo
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var logoImage = TryLoadLogo();
        if (logoImage is not null)
        {
            logoImage.Height = 56;
            logoImage.Stretch = Stretch.Uniform;
            logoImage.Margin = new Thickness(0, 0, 12, 0);
            RenderOptions.SetBitmapScalingMode(logoImage, BitmapScalingMode.HighQuality);
            Grid.SetColumn(logoImage, 0);
            headerGrid.Children.Add(logoImage);
        }

        var companyStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        companyStack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(model.Company.Name) ? "نوین حسابداری (NovinBin)" : model.Company.Name,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = navy,
        });
        var companyMeta = BuildCompanyMetaLine(model.Company);
        if (!string.IsNullOrEmpty(companyMeta))
        {
            companyStack.Children.Add(new TextBlock
            {
                Text = companyMeta,
                FontSize = 10,
                Foreground = muted,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        Grid.SetColumn(companyStack, 1);
        headerGrid.Children.Add(companyStack);

        var titleBox = new Border
        {
            Background = navy,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 10, 16, 10),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var titleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = model.DocumentTitle,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = $"شماره: {PersianNumberHelper.ToPersianDigits(model.ReturnNumber.ToString())}",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = orange,
            Margin = new Thickness(0, 2, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        titleBox.Child = titleStack;
        Grid.SetColumn(titleBox, 2);
        headerGrid.Children.Add(titleBox);
        doc.Blocks.Add(new BlockUIContainer(headerGrid));

        doc.Blocks.Add(new BlockUIContainer(new Border
        {
            Height = 2.5,
            Background = orange,
            Margin = new Thickness(0, 0, 0, 12),
        }));

        // Meta & Party Info
        var infoGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });

        var partyBox = new Border
        {
            Background = softBg,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
        };
        var partyStack = new StackPanel();
        partyStack.Children.Add(new TextBlock { Text = model.PartySectionLabel, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        partyStack.Children.Add(new TextBlock { Text = $"نام: {model.PartyName}" + (string.IsNullOrWhiteSpace(model.PartyCode) ? "" : $"   (کد: {model.PartyCode})"), FontSize = 11, Margin = new Thickness(0, 1, 0, 1) });
        if (!string.IsNullOrWhiteSpace(model.PartyPhone))
            partyStack.Children.Add(new TextBlock { Text = $"تلفن: {model.PartyPhone}", FontSize = 10.5, Foreground = muted, Margin = new Thickness(0, 1, 0, 1) });
        if (!string.IsNullOrWhiteSpace(model.PartyAddress))
            partyStack.Children.Add(new TextBlock { Text = $"نشانی: {model.PartyAddress}", FontSize = 10.5, Foreground = muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) });
        partyStack.Children.Add(new TextBlock { Text = $"دلیل برگشت: {model.Reason}", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = navy, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        partyBox.Child = partyStack;
        Grid.SetColumn(partyBox, 0);
        infoGrid.Children.Add(partyBox);

        var metaBox = new Border
        {
            Background = softBg,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
        };
        var metaStack = new StackPanel();
        metaStack.Children.Add(new TextBlock { Text = "اطلاعات سند برگشتی", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        metaStack.Children.Add(new TextBlock { Text = $"تاریخ برگشت: {FormatJalali(model.Date)}", FontSize = 11, Margin = new Thickness(0, 1, 0, 1) });
        metaStack.Children.Add(new TextBlock { Text = $"شماره فاکتور مرجع: {PersianNumberHelper.ToPersianDigits(model.ReferenceInvoiceNumber.ToString())}", FontSize = 11, Margin = new Thickness(0, 1, 0, 1) });
        metaStack.Children.Add(new TextBlock { Text = $"انبار: {model.WarehouseName}", FontSize = 10.5, Foreground = muted, Margin = new Thickness(0, 1, 0, 1) });
        metaStack.Children.Add(new TextBlock
        {
            Text = $"وضعیت: {ReturnHelper.StatusLabel(model.Status)}",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = model.Status == ReturnStatus.Cancelled ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : blue,
            Margin = new Thickness(0, 2, 0, 0),
        });
        metaBox.Child = metaStack;
        Grid.SetColumn(metaBox, 2);
        infoGrid.Children.Add(metaBox);
        doc.Blocks.Add(new BlockUIContainer(infoGrid));

        // Items Table
        var table = new Table
        {
            CellSpacing = 0,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 14),
        };
        var widths = new[] { 30.0, 58.0, 165.0, 45.0, 48.0, 78.0, 68.0, 88.0, 64.0, 96.0 };
        foreach (var w in widths)
            table.Columns.Add(new TableColumn { Width = new GridLength(w) });

        var headerRowGroup = new TableRowGroup();
        var headerRow = new TableRow { Background = headerBg };
        var headers = new[] { "ردیف", "کد کالا", "شرح کالا", "واحد", "تعداد", "قیمت واحد", "تخفیف", "جمع خالص (ریال)", "وضعیت کالا", "توضیحات" };
        foreach (var h in headers)
            headerRow.Cells.Add(CreateCell(h, borderBrush, isHeader: true, foreground: navy));
        headerRowGroup.Rows.Add(headerRow);
        table.RowGroups.Add(headerRowGroup);

        var bodyGroup = new TableRowGroup();
        for (var i = 0; i < model.Lines.Count; i++)
        {
            var l = model.Lines[i];
            var row = new TableRow { Background = i % 2 == 1 ? softBg : Brushes.White };
            var discText = l.DiscountAmount > 0m
                ? (l.DiscountPercent > 0m
                    ? $"{PersianNumberHelper.FormatMoney(l.DiscountAmount)} ({PersianNumberHelper.ToPersianDigits(l.DiscountPercent.ToString("0.##"))}٪)"
                    : PersianNumberHelper.FormatMoney(l.DiscountAmount))
                : "—";

            row.Cells.Add(CreateCell(PersianNumberHelper.ToPersianDigits((i + 1).ToString()), borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(l.Code, borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(l.Name, borderBrush, bold: true));
            row.Cells.Add(CreateCell(l.UnitName, borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(PersianNumberHelper.FormatMoney(l.Quantity), borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(PersianNumberHelper.FormatMoney(l.UnitPrice), borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(discText, borderBrush, align: TextAlignment.Center));
            row.Cells.Add(CreateCell(PersianNumberHelper.FormatMoney(l.LineTotal), borderBrush, align: TextAlignment.Center, bold: true));
            row.Cells.Add(CreateCell(l.ConditionLabel, borderBrush, align: TextAlignment.Center, fontSize: 10));
            row.Cells.Add(CreateCell(string.IsNullOrWhiteSpace(l.Description) ? "—" : l.Description, borderBrush, fontSize: 9.5));
            bodyGroup.Rows.Add(row);
        }
        table.RowGroups.Add(bodyGroup);
        doc.Blocks.Add(table);

        // Settlements & Totals
        var bottomGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftStack = new StackPanel();
        var setBox = new Border
        {
            Background = softBg,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 8),
        };
        var setStack = new StackPanel();
        setStack.Children.Add(new TextBlock { Text = "جزئیات تسویه و استرداد وجه:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        if (model.Settlements.Count == 0)
        {
            setStack.Children.Add(new TextBlock { Text = "—", FontSize = 10.5, Foreground = muted });
        }
        else
        {
            foreach (var s in model.Settlements)
            {
                var line = BuildRowGrid($"{s.MethodLabel} ({s.Detail}):", PersianNumberHelper.FormatMoneyRial(s.Amount), muted, Brushes.Black, false, 10.2);
                line.Margin = new Thickness(0, 1.5, 0, 1.5);
                setStack.Children.Add(line);
            }
        }
        setBox.Child = setStack;
        leftStack.Children.Add(setBox);

        var notesBox = new Border
        {
            Background = softBg,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
        };
        var notesStack = new StackPanel();
        notesStack.Children.Add(new TextBlock { Text = "توضیحات:", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 3) });
        notesStack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(model.Notes) ? "—" : model.Notes,
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 17,
        });
        if (!string.IsNullOrWhiteSpace(model.CancelReason))
        {
            notesStack.Children.Add(new TextBlock
            {
                Text = $"علت ابطال: {model.CancelReason}",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        notesBox.Child = notesStack;
        leftStack.Children.Add(notesBox);
        Grid.SetColumn(leftStack, 0);
        bottomGrid.Children.Add(leftStack);

        var totalsBox = new Border
        {
            Background = Brushes.White,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            VerticalAlignment = VerticalAlignment.Top,
        };
        var totalsStack = new StackPanel();
        AddSummaryRow(totalsStack, "جمع ناخالص اقلام:", PersianNumberHelper.FormatMoneyRial(model.GrossSubTotal), muted);
        AddSummaryRow(totalsStack, "تخفیف ردیف‌ها:", PersianNumberHelper.FormatMoneyRial(model.LineDiscountsTotal), muted);
        var invDiscLabel = model.InvoiceDiscountPercent > 0m
            ? $"تخفیف کلی ({PersianNumberHelper.ToPersianDigits(model.InvoiceDiscountPercent.ToString("0.##"))}٪):"
            : "تخفیف کلی:";
        AddSummaryRow(totalsStack, invDiscLabel, PersianNumberHelper.FormatMoneyRial(model.InvoiceDiscount), muted);
        var taxLabel = model.TaxRate > 0m
            ? $"مالیات ({PersianNumberHelper.ToPersianDigits(model.TaxRate.ToString("0.##"))}٪):"
            : "مالیات بر ارزش افزوده:";
        AddSummaryRow(totalsStack, taxLabel, PersianNumberHelper.FormatMoneyRial(model.TaxAmount), muted);
        AddSummaryRow(totalsStack, "برگشت هزینه حمل:", PersianNumberHelper.FormatMoneyRial(model.ShippingRefund), muted);
        totalsStack.Children.Add(new Border
        {
            Background = headerBg,
            BorderBrush = blue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 6, 0, 0),
            Child = BuildRowGrid("مبلغ نهایی برگشتی:", PersianNumberHelper.FormatMoneyRial(model.Total), navy, blue, bold: true, fontSize: 12.5),
        });
        totalsBox.Child = totalsStack;
        Grid.SetColumn(totalsBox, 2);
        bottomGrid.Children.Add(totalsBox);
        doc.Blocks.Add(new BlockUIContainer(bottomGrid));

        // Signature Strip
        var sigGrid = new Grid { Margin = new Thickness(0, 10, 0, 14) };
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sigGrid.Children.Add(CreateSignatureBox("مهر و امضای صادرکننده / انباردار", borderBrush, navy));
        var otherSig = CreateSignatureBox("مهر و امضای طرف حساب", borderBrush, navy);
        Grid.SetColumn(otherSig, 2);
        sigGrid.Children.Add(otherSig);
        doc.Blocks.Add(new BlockUIContainer(sigGrid));

        doc.Blocks.Add(new Paragraph(new Run(
            model.Status == ReturnStatus.Confirmed
                ? "این برگشت به‌صورت قطعی ثبت شده و اسناد حسابداری و گردش انبار مربوطه اعمال شده‌اند. — NovinBin"
                : model.Status == ReturnStatus.Cancelled
                    ? "این برگشت باطل شده و در صورت قطعی‌بودن قبلی، سند معکوس حسابداری آن صادر شده است. — NovinBin"
                    : "این برگشت در وضعیت پیش‌نویس/معلق بوده و هنوز اثر مالی یا انباری اعمال نشده است. — NovinBin"))
        {
            FontSize = 9.5,
            Foreground = muted,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0),
        });

        return doc;
    }

    private static string BuildCompanyMetaLine(Company c)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(c.EconomicCode)) parts.Add($"کد اقتصادی: {c.EconomicCode}");
        if (!string.IsNullOrWhiteSpace(c.NationalId)) parts.Add($"شناسه ملی: {c.NationalId}");
        if (!string.IsNullOrWhiteSpace(c.Phone)) parts.Add($"تلفن: {c.Phone}");
        if (!string.IsNullOrWhiteSpace(c.Address)) parts.Add($"نشانی: {c.Address}");
        return string.Join("  |  ", parts);
    }

    private static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    private static TableCell CreateCell(
        string text, Brush borderBrush, bool isHeader = false, bool bold = false,
        TextAlignment align = TextAlignment.Right, Brush? foreground = null, double fontSize = 10.2)
    {
        var p = new Paragraph(new Run(text))
        {
            Margin = new Thickness(0),
            TextAlignment = isHeader ? TextAlignment.Center : align,
            FontWeight = isHeader || bold ? FontWeights.Bold : FontWeights.Normal,
            FontSize = isHeader ? 10.2 : fontSize,
        };
        if (foreground is not null) p.Foreground = foreground;
        return new TableCell(p)
        {
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(0.5),
            Padding = new Thickness(4, isHeader ? 7 : 5, 4, isHeader ? 7 : 5),
        };
    }

    private static void AddSummaryRow(StackPanel host, string label, string value, Brush labelBrush)
    {
        var row = BuildRowGrid(label, value, labelBrush, Brushes.Black, bold: false, fontSize: 10.5);
        row.Margin = new Thickness(0, 2, 0, 2);
        host.Children.Add(row);
    }

    private static Grid BuildRowGrid(string label, string value, Brush labelBrush, Brush valueBrush, bool bold, double fontSize)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var l = new TextBlock { Text = label, FontSize = fontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = labelBrush, VerticalAlignment = VerticalAlignment.Center };
        var v = new TextBlock { Text = value, FontSize = fontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold, Foreground = valueBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(l, 0);
        Grid.SetColumn(v, 1);
        g.Children.Add(l);
        g.Children.Add(v);
        return g;
    }

    private static Border CreateSignatureBox(string label, Brush borderBrush, Brush textBrush) => new()
    {
        BorderBrush = borderBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(12, 10, 12, 34),
        Child = new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = textBrush, HorizontalAlignment = HorizontalAlignment.Center },
    };

    private static FontFamily ResolveFont()
    {
        var res = System.Windows.Application.Current?.TryFindResource("AppFontFamily") as FontFamily;
        return res ?? new FontFamily("Segoe UI");
    }

    private static Style? TryFindStyle(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Style;

    private static Image? TryLoadLogo()
    {
        try
        {
            var bmp = new BitmapImage(new Uri("pack://application:,,,/Assets/Images/novinbin-logo.png", UriKind.Absolute));
            return new Image { Source = bmp };
        }
        catch { return null; }
    }
}
