using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public enum InvoicePrintTemplate
{
    A4 = 0,
    A5 = 1,
    Receipt80mm = 2,
}

public sealed record InvoicePrintLine(
    string Code,
    string Name,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal LineTotal,
    string? Note = null);

public sealed record InvoicePrintSettlement(
    string MethodLabel,
    decimal Amount,
    string Detail);

public sealed record InvoicePrintModel(
    string DocumentTitle,
    int InvoiceNumber,
    DateTime Date,
    InvoiceStatus Status,
    bool IsReprint,
    string PartySectionLabel,
    string PartyName,
    string? PartyCode,
    string? PartyPhone,
    string? PartyAddress,
    string? PartyEconomicCode,
    string? WarehouseName,
    string? SellerName,
    string? SaleTypeName,
    string? SupplierInvoiceNumber,
    DateTime? SupplierInvoiceDate,
    IReadOnlyList<InvoicePrintLine> Lines,
    IReadOnlyList<InvoicePrintSettlement> Settlements,
    decimal GrossSubTotal,
    decimal LineDiscountsTotal,
    decimal InvoiceDiscountPercent,
    decimal InvoiceDiscount,
    decimal TaxRate,
    decimal TaxAmount,
    decimal DutiesRate,
    decimal DutiesAmount,
    decimal ShippingCost,
    decimal OtherCharges,
    decimal Total,
    decimal PaidAmount,
    decimal RemainingAmount,
    string? Notes,
    string? CancelReason,
    Company Company);

public static class InvoicePrintHelper
{
    public static void ShowSalesInvoicePreview(
        Window owner,
        SalesInvoiceSummary summary,
        Company company,
        bool isReprint = false)
    {
        var model = FromSalesInvoice(summary, company, isReprint);
        ShowPreviewWindow(owner, model);
    }

    public static void ShowPurchaseInvoicePreview(
        Window owner,
        PurchaseInvoiceSummary summary,
        Company company,
        bool isReprint = false)
    {
        var model = FromPurchaseInvoice(summary, company, isReprint);
        ShowPreviewWindow(owner, model);
    }

    public static InvoicePrintModel FromSalesInvoice(SalesInvoiceSummary summary, Company company, bool isReprint = false)
    {
        var inv = summary.Invoice;
        var settlements = inv.Settlements.Select(s => new InvoicePrintSettlement(
            SalesInvoiceSummary.SettlementMethodLabel(s.Method),
            s.Amount,
            BuildSettlementDetail(s.Method, s.TreasuryAccount?.Name, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber)))
            .ToList();

        if (settlements.Count == 0 && inv.Total > 0m)
        {
            settlements.Add(new InvoicePrintSettlement(
                inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
                inv.Total,
                inv.Type == InvoiceType.Cash ? "ثبت قدیمی" : "حساب مشتری"));
        }

        return new InvoicePrintModel(
            DocumentTitle: "فاکتور فروش",
            InvoiceNumber: inv.InvoiceNumber,
            Date: inv.Date,
            Status: inv.Status,
            IsReprint: isReprint,
            PartySectionLabel: "مشخصات خریدار (مشتری)",
            PartyName: inv.Customer?.Name ?? "—",
            PartyCode: inv.Customer?.Code,
            PartyPhone: inv.Customer?.Phone,
            PartyAddress: inv.Customer?.Address,
            PartyEconomicCode: inv.Customer?.EconomicCode,
            WarehouseName: inv.Warehouse?.Name,
            SellerName: inv.SellerParty?.DisplayName,
            SaleTypeName: inv.SaleType?.Name ?? "قیمت اصلی فروش",
            SupplierInvoiceNumber: null,
            SupplierInvoiceDate: null,
            Lines: inv.Lines.Select(l => new InvoicePrintLine(
                l.Product?.Code ?? "—",
                l.Product?.Name ?? "—",
                l.Product?.UnitName ?? "عدد",
                l.Quantity,
                l.UnitPrice,
                l.DiscountPercent,
                l.DiscountAmount,
                l.LineTotal,
                l.AppliedDiscountTitle)).ToList(),
            Settlements: settlements,
            GrossSubTotal: inv.GrossSubTotal,
            LineDiscountsTotal: inv.LineDiscountsTotal,
            InvoiceDiscountPercent: inv.DiscountPercent,
            InvoiceDiscount: inv.Discount,
            TaxRate: inv.TaxRate,
            TaxAmount: inv.TaxAmount,
            DutiesRate: inv.DutiesRate,
            DutiesAmount: inv.DutiesAmount,
            ShippingCost: inv.ShippingCost,
            OtherCharges: inv.OtherCharges,
            Total: inv.Total,
            PaidAmount: summary.PaidAmount,
            RemainingAmount: summary.RemainingAmount,
            Notes: inv.Notes,
            CancelReason: inv.CancelReason,
            Company: company);
    }

    public static InvoicePrintModel FromPurchaseInvoice(PurchaseInvoiceSummary summary, Company company, bool isReprint = false)
    {
        var inv = summary.Invoice;
        var settlements = inv.Settlements.Select(s => new InvoicePrintSettlement(
            SalesInvoiceSummary.SettlementMethodLabel(s.Method),
            s.Amount,
            BuildSettlementDetail(s.Method, s.TreasuryAccount?.Name, s.CheckNumber, s.BankName, s.CheckDueDate, s.ReferenceNumber)))
            .ToList();

        if (settlements.Count == 0 && inv.Total > 0m)
        {
            settlements.Add(new InvoicePrintSettlement(
                inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
                inv.Total,
                inv.Type == InvoiceType.Cash ? "ثبت قدیمی" : "حساب تأمین‌کننده"));
        }

        return new InvoicePrintModel(
            DocumentTitle: "فاکتور خرید",
            InvoiceNumber: inv.InvoiceNumber,
            Date: inv.Date,
            Status: inv.Status,
            IsReprint: isReprint,
            PartySectionLabel: "مشخصات فروشنده (تأمین‌کننده)",
            PartyName: inv.Supplier?.Name ?? "—",
            PartyCode: inv.Supplier?.Code,
            PartyPhone: inv.Supplier?.Phone,
            PartyAddress: inv.Supplier?.Address,
            PartyEconomicCode: inv.Supplier?.EconomicCode,
            WarehouseName: inv.Warehouse?.Name,
            SellerName: null,
            SaleTypeName: null,
            SupplierInvoiceNumber: inv.SupplierInvoiceNumber,
            SupplierInvoiceDate: inv.SupplierInvoiceDate,
            Lines: inv.Lines.Select(l => new InvoicePrintLine(
                l.Product?.Code ?? "—",
                l.Product?.Name ?? "—",
                l.Product?.UnitName ?? "عدد",
                l.Quantity,
                l.UnitPrice,
                l.DiscountPercent,
                l.DiscountAmount,
                l.LineTotal)).ToList(),
            Settlements: settlements,
            GrossSubTotal: inv.GrossSubTotal,
            LineDiscountsTotal: inv.LineDiscountsTotal,
            InvoiceDiscountPercent: inv.DiscountPercent,
            InvoiceDiscount: inv.Discount,
            TaxRate: inv.TaxRate,
            TaxAmount: inv.TaxAmount,
            DutiesRate: inv.DutiesRate,
            DutiesAmount: inv.DutiesAmount,
            ShippingCost: inv.ShippingCost,
            OtherCharges: inv.OtherCharges,
            Total: inv.Total,
            PaidAmount: summary.PaidAmount,
            RemainingAmount: summary.RemainingAmount,
            Notes: inv.Notes,
            CancelReason: inv.CancelReason,
            Company: company);
    }

    private static string BuildSettlementDetail(
        SettlementMethod method,
        string? treasuryName,
        string? checkNumber,
        string? bankName,
        DateTime? checkDueDate,
        string? refNum)
    {
        if (method == SettlementMethod.Credit) return "مانده حساب طرف حساب";
        if (method == SettlementMethod.Check)
        {
            var due = checkDueDate.HasValue ? $"سررسید: {FormatJalali(checkDueDate.Value)}" : "";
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

    private static void ShowPreviewWindow(Window owner, InvoicePrintModel model)
    {
        var currentTemplate = InvoicePrintTemplate.A4;
        var viewer = new FlowDocumentScrollViewer
        {
            Document = BuildDocument(model, currentTemplate),
            Margin = new Thickness(18, 14, 18, 14),
            Background = Brushes.White,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };

        var win = new Window
        {
            Owner = owner,
            Title = $"پیش‌نمایش چاپ {model.DocumentTitle} شماره {PersianNumberHelper.ToPersianDigits(model.InvoiceNumber.ToString())} | NovinBin",
            Width = 1000,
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

        var titleText = $"{model.DocumentTitle} #{PersianNumberHelper.ToPersianDigits(model.InvoiceNumber.ToString())} — {model.PartyName}";
        if (model.IsReprint) titleText += " (چاپ مجدد)";
        barGrid.Children.Add(new TextBlock
        {
            Text = titleText,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(new TextBlock
        {
            Text = "قالب چاپ:",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        });

        var templateCombo = new ComboBox { Width = 175, MinHeight = 32, Margin = new Thickness(0, 0, 10, 0) };
        templateCombo.Items.Add(new ComboBoxItem { Content = "A4 استاندارد (رسمی)", Tag = InvoicePrintTemplate.A4 });
        templateCombo.Items.Add(new ComboBoxItem { Content = "A5 نیم‌برگ (فشرده)", Tag = InvoicePrintTemplate.A5 });
        templateCombo.Items.Add(new ComboBoxItem { Content = "فیش فروشگاهی (۸۰ میلی‌متری)", Tag = InvoicePrintTemplate.Receipt80mm });
        templateCombo.SelectedIndex = 0;
        templateCombo.SelectionChanged += (_, _) =>
        {
            if ((templateCombo.SelectedItem as ComboBoxItem)?.Tag is InvoicePrintTemplate tpl)
            {
                currentTemplate = tpl;
                viewer.Document = BuildDocument(model, currentTemplate);
            }
        };
        actions.Children.Add(templateCombo);

        var printBtn = new Button { Content = "چاپ / خروجی PDF", MinWidth = 140, Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) =>
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return;
            var printDoc = BuildDocument(model, currentTemplate);
            if (currentTemplate == InvoicePrintTemplate.Receipt80mm)
            {
                var w = Math.Min(dlg.PrintableAreaWidth, 302);
                printDoc.PageWidth = w;
                printDoc.ColumnWidth = w;
                printDoc.PagePadding = new Thickness(8, 10, 8, 10);
            }
            else
            {
                printDoc.PageWidth = dlg.PrintableAreaWidth;
                printDoc.PageHeight = dlg.PrintableAreaHeight;
                printDoc.ColumnWidth = dlg.PrintableAreaWidth;
                printDoc.PagePadding = currentTemplate == InvoicePrintTemplate.A5
                    ? new Thickness(18)
                    : new Thickness(26);
            }
            dlg.PrintDocument(((IDocumentPaginatorSource)printDoc).DocumentPaginator, $"{model.DocumentTitle} {model.InvoiceNumber}");
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = TryFindStyle("SecondaryButton") };

        actions.Children.Add(printBtn);
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        barGrid.Children.Add(actions);
        toolbar.Child = barGrid;

        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);
        Grid.SetRow(viewer, 1);
        root.Children.Add(viewer);

        win.Content = root;
        win.ShowDialog();
    }

    public static FlowDocument BuildDocument(InvoicePrintModel model, InvoicePrintTemplate template)
    {
        return template == InvoicePrintTemplate.Receipt80mm
            ? BuildThermalReceiptDocument(model)
            : BuildSheetDocument(model, isA5: template == InvoicePrintTemplate.A5);
    }

    private static FlowDocument BuildSheetDocument(InvoicePrintModel model, bool isA5)
    {
        var navy = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A));
        var blue = new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1));
        var orange = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        var borderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
        var softBg = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));
        var headerBg = new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));
        var muted = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        var baseFont = isA5 ? 9.3 : 11.2;
        var colWidth = isA5 ? 520.0 : 760.0;
        var pad = isA5 ? new Thickness(20, 16, 20, 16) : new Thickness(32, 24, 32, 24);

        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            FontSize = baseFont,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
            PagePadding = pad,
            Background = Brushes.White,
            ColumnWidth = colWidth,
        };

        // Top Header with Logo
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, isA5 ? 8 : 12) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var logo = TryLoadLogo();
        if (logo is not null)
        {
            logo.Height = isA5 ? 40 : 54;
            logo.Stretch = Stretch.Uniform;
            logo.Margin = new Thickness(0, 0, 10, 0);
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            Grid.SetColumn(logo, 0);
            headerGrid.Children.Add(logo);
        }

        var compStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        compStack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(model.Company.Name) ? "نوین حسابداری (NovinBin)" : model.Company.Name,
            FontSize = isA5 ? 12.5 : 15,
            FontWeight = FontWeights.Bold,
            Foreground = navy,
        });
        var meta = BuildCompanyMetaLine(model.Company);
        if (!string.IsNullOrEmpty(meta))
        {
            compStack.Children.Add(new TextBlock
            {
                Text = meta,
                FontSize = isA5 ? 8.3 : 9.8,
                Foreground = muted,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        Grid.SetColumn(compStack, 1);
        headerGrid.Children.Add(compStack);

        var titleBox = new Border
        {
            Background = navy,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(isA5 ? 11 : 16, isA5 ? 7 : 10, isA5 ? 11 : 16, isA5 ? 7 : 10),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var titleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = model.DocumentTitle + (model.IsReprint ? " (المثنی)" : ""),
            FontSize = isA5 ? 11.5 : 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = $"شماره: {PersianNumberHelper.ToPersianDigits(model.InvoiceNumber.ToString())}",
            FontSize = isA5 ? 9.5 : 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
            Margin = new Thickness(0, 2, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        titleBox.Child = titleStack;
        Grid.SetColumn(titleBox, 2);
        headerGrid.Children.Add(titleBox);
        doc.Blocks.Add(new BlockUIContainer(headerGrid));

        doc.Blocks.Add(new BlockUIContainer(new Border { Height = 2.5, Background = orange, Margin = new Thickness(0, 0, 0, isA5 ? 8 : 12) }));

        // Status banner for non-confirmed or reprint
        if (model.Status != InvoiceStatus.Confirmed)
        {
            var bannerBg = model.Status == InvoiceStatus.Cancelled
                ? Color.FromRgb(0xFE, 0xE2, 0xE2)
                : Color.FromRgb(0xFE, 0xF3, 0xC7);
            var bannerFg = model.Status == InvoiceStatus.Cancelled ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
            var msg = $"وضعیت فاکتور: {SalesInvoiceSummary.InvoiceStatusLabel(model.Status)}";
            if (!string.IsNullOrWhiteSpace(model.CancelReason))
                msg += $" — علت ابطال: {model.CancelReason}";
            doc.Blocks.Add(new BlockUIContainer(new Border
            {
                Background = new SolidColorBrush(bannerBg),
                BorderBrush = bannerFg,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 0, 8),
                Child = new TextBlock { Text = msg, FontSize = baseFont, FontWeight = FontWeights.Bold, Foreground = bannerFg, HorizontalAlignment = HorizontalAlignment.Center },
            }));
        }

        // Info split: Party + Invoice Metadata
        var infoGrid = new Grid { Margin = new Thickness(0, 0, 0, isA5 ? 8 : 12) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var partyStack = new StackPanel();
        partyStack.Children.Add(new TextBlock { Text = model.PartySectionLabel, FontSize = baseFont, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        AddKv(partyStack, "نام:", model.PartyName, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.PartyCode))
            AddKv(partyStack, "کد:", model.PartyCode, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.PartyPhone))
            AddKv(partyStack, "تلفن:", model.PartyPhone, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.PartyEconomicCode))
            AddKv(partyStack, "کد اقتصادی:", model.PartyEconomicCode, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.PartyAddress))
            AddKv(partyStack, "نشانی:", model.PartyAddress, muted, navy, baseFont - 0.5);

        var partyCard = new Border { Background = softBg, BorderBrush = borderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Child = partyStack };
        Grid.SetColumn(partyCard, 0);
        infoGrid.Children.Add(partyCard);

        var metaStack = new StackPanel();
        metaStack.Children.Add(new TextBlock { Text = "اطلاعات فاکتور", FontSize = baseFont, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        AddKv(metaStack, "تاریخ ثبت:", FormatJalali(model.Date), muted, navy, baseFont - 0.5);
        AddKv(metaStack, "وضعیت:", SalesInvoiceSummary.InvoiceStatusLabel(model.Status), muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.WarehouseName))
            AddKv(metaStack, "انبار:", model.WarehouseName, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.SaleTypeName))
            AddKv(metaStack, "نوع فروش:", model.SaleTypeName, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.SellerName))
            AddKv(metaStack, "فروشنده:", model.SellerName, muted, navy, baseFont - 0.5);
        if (!string.IsNullOrWhiteSpace(model.SupplierInvoiceNumber))
            AddKv(metaStack, "شماره فاکتور تأمین‌کننده:", model.SupplierInvoiceNumber, muted, navy, baseFont - 0.5);
        if (model.SupplierInvoiceDate.HasValue)
            AddKv(metaStack, "تاریخ فاکتور تأمین‌کننده:", FormatJalali(model.SupplierInvoiceDate.Value), muted, navy, baseFont - 0.5);

        var metaCard = new Border { Background = softBg, BorderBrush = borderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Child = metaStack };
        Grid.SetColumn(metaCard, 2);
        infoGrid.Children.Add(metaCard);
        doc.Blocks.Add(new BlockUIContainer(infoGrid));

        // Lines Table
        var table = new Table { CellSpacing = 0, BorderBrush = borderBrush, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, isA5 ? 8 : 12) };
        double[] colFactors = isA5
            ? [0.45, 0.9, 2.3, 0.75, 1.15, 0.85, 1.25]
            : [0.45, 0.95, 2.6, 0.8, 1.2, 1.0, 1.35];
        foreach (var f in colFactors)
            table.Columns.Add(new TableColumn { Width = new GridLength(f, GridUnitType.Star) });

        var headerGroup = new TableRowGroup();
        var headerRow = new TableRow { Background = headerBg };
        string[] headers = ["ردیف", "کد", "شرح کالا", "تعداد", "قیمت واحد", "تخفیف", "مبلغ کل (ریال)"];
        foreach (var h in headers)
        {
            headerRow.Cells.Add(MakeCell(h, isHeader: true, borderBrush, baseFont - 0.5, navy));
        }
        headerGroup.Rows.Add(headerRow);
        table.RowGroups.Add(headerGroup);

        var bodyGroup = new TableRowGroup();
        for (int i = 0; i < model.Lines.Count; i++)
        {
            var l = model.Lines[i];
            var row = new TableRow { Background = i % 2 == 1 ? softBg : Brushes.White };
            var nameText = string.IsNullOrWhiteSpace(l.Note) ? l.Name : $"{l.Name} ({l.Note})";
            var discText = l.DiscountAmount > 0m
                ? (l.DiscountPercent > 0m
                    ? $"{PersianNumberHelper.ToPersianDigits(l.DiscountPercent.ToString("0.##"))}٪ ({PersianNumberHelper.FormatMoney(l.DiscountAmount)})"
                    : PersianNumberHelper.FormatMoney(l.DiscountAmount))
                : "—";
            row.Cells.Add(MakeCell(PersianNumberHelper.ToPersianDigits((i + 1).ToString()), false, borderBrush, baseFont - 0.6, null, TextAlignment.Center));
            row.Cells.Add(MakeCell(l.Code, false, borderBrush, baseFont - 0.6, null, TextAlignment.Center));
            row.Cells.Add(MakeCell(nameText, false, borderBrush, baseFont - 0.6));
            row.Cells.Add(MakeCell($"{PersianNumberHelper.FormatMoney(l.Quantity)} {l.UnitName}", false, borderBrush, baseFont - 0.6, null, TextAlignment.Center));
            row.Cells.Add(MakeCell(PersianNumberHelper.FormatMoney(l.UnitPrice), false, borderBrush, baseFont - 0.6, null, TextAlignment.Center));
            row.Cells.Add(MakeCell(discText, false, borderBrush, baseFont - 0.6, null, TextAlignment.Center));
            row.Cells.Add(MakeCell(PersianNumberHelper.FormatMoney(l.LineTotal), false, borderBrush, baseFont - 0.6, navy, TextAlignment.Center, bold: true));
            bodyGroup.Rows.Add(row);
        }
        table.RowGroups.Add(bodyGroup);
        doc.Blocks.Add(table);

        // Bottom split: Settlements + Totals
        var bottomGrid = new Grid { Margin = new Thickness(0, 0, 0, isA5 ? 10 : 14) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var settStack = new StackPanel();
        settStack.Children.Add(new TextBlock { Text = "شرح تسویه‌ها", FontSize = baseFont, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 0, 0, 4) });
        foreach (var s in model.Settlements)
        {
            var line = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            line.Children.Add(new TextBlock
            {
                Text = $"• {s.MethodLabel}: {PersianNumberHelper.FormatMoneyRial(s.Amount)}",
                FontSize = baseFont - 0.4,
                FontWeight = FontWeights.SemiBold,
                Foreground = navy,
            });
            if (!string.IsNullOrWhiteSpace(s.Detail))
                line.Children.Add(new TextBlock { Text = $"  {s.Detail}", FontSize = baseFont - 1.0, Foreground = muted, TextWrapping = TextWrapping.Wrap });
            settStack.Children.Add(line);
        }
        if (model.Status == InvoiceStatus.Confirmed)
        {
            settStack.Children.Add(new Border { Height = 1, Background = borderBrush, Margin = new Thickness(0, 6, 0, 5) });
            AddKv(settStack, "دریافتی / پرداختی:", PersianNumberHelper.FormatMoneyRial(model.PaidAmount), muted, new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)), baseFont - 0.4);
            AddKv(settStack, "مانده فاکتور:", PersianNumberHelper.FormatMoneyRial(model.RemainingAmount), muted, model.RemainingAmount > 0m ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)), baseFont - 0.4);
        }
        if (!string.IsNullOrWhiteSpace(model.Notes))
        {
            settStack.Children.Add(new Border { Height = 1, Background = borderBrush, Margin = new Thickness(0, 6, 0, 5) });
            settStack.Children.Add(new TextBlock { Text = $"توضیحات: {model.Notes}", FontSize = baseFont - 0.5, Foreground = muted, TextWrapping = TextWrapping.Wrap });
        }

        var settBox = new Border { Background = softBg, BorderBrush = borderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Child = settStack };
        Grid.SetColumn(settBox, 0);
        bottomGrid.Children.Add(settBox);

        var sumStack = new StackPanel();
        AddSummaryRow(sumStack, "جمع ناخالص اقلام:", PersianNumberHelper.FormatMoneyRial(model.GrossSubTotal), muted, navy, baseFont - 0.3);
        if (model.LineDiscountsTotal > 0m)
            AddSummaryRow(sumStack, "تخفیف ردیف‌ها:", PersianNumberHelper.FormatMoneyRial(model.LineDiscountsTotal), muted, new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)), baseFont - 0.3);
        if (model.InvoiceDiscount > 0m)
            AddSummaryRow(sumStack, $"تخفیف کل فاکتور{(model.InvoiceDiscountPercent > 0m ? $" ({PersianNumberHelper.ToPersianDigits(model.InvoiceDiscountPercent.ToString("0.##"))}٪)" : "")}:", PersianNumberHelper.FormatMoneyRial(model.InvoiceDiscount), muted, new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)), baseFont - 0.3);
        if (model.TaxAmount > 0m)
            AddSummaryRow(sumStack, $"مالیات بر ارزش افزوده ({PersianNumberHelper.ToPersianDigits(model.TaxRate.ToString("0.##"))}٪):", PersianNumberHelper.FormatMoneyRial(model.TaxAmount), muted, navy, baseFont - 0.3);
        if (model.DutiesAmount > 0m)
            AddSummaryRow(sumStack, $"عوارض ({PersianNumberHelper.ToPersianDigits(model.DutiesRate.ToString("0.##"))}٪):", PersianNumberHelper.FormatMoneyRial(model.DutiesAmount), muted, navy, baseFont - 0.3);
        if (model.ShippingCost > 0m)
            AddSummaryRow(sumStack, "هزینه حمل:", PersianNumberHelper.FormatMoneyRial(model.ShippingCost), muted, navy, baseFont - 0.3);
        if (model.OtherCharges > 0m)
            AddSummaryRow(sumStack, "سایر هزینه‌ها:", PersianNumberHelper.FormatMoneyRial(model.OtherCharges), muted, navy, baseFont - 0.3);

        sumStack.Children.Add(new Border { Height = 1.5, Background = blue, Margin = new Thickness(0, 5, 0, 5) });
        AddSummaryRow(sumStack, "مبلغ قابل پرداخت:", PersianNumberHelper.FormatMoneyRial(model.Total), navy, blue, baseFont + 1.0, bold: true);

        var sumBox = new Border { Background = headerBg, BorderBrush = blue, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 8, 10, 8), Child = sumStack };
        Grid.SetColumn(sumBox, 2);
        bottomGrid.Children.Add(sumBox);
        doc.Blocks.Add(new BlockUIContainer(bottomGrid));

        // Signatures
        var sigGrid = new Grid { Margin = new Thickness(0, isA5 ? 6 : 12, 0, 0) };
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var s1 = CreateSignatureBox("مهر و امضای فروشنده", borderBrush, muted, isA5);
        var s2 = CreateSignatureBox("مهر و امضای خریدار", borderBrush, muted, isA5);
        var s3 = CreateSignatureBox("تأیید انباردار / تحویل‌گیرنده", borderBrush, muted, isA5);
        Grid.SetColumn(s1, 0);
        Grid.SetColumn(s2, 2);
        Grid.SetColumn(s3, 4);
        sigGrid.Children.Add(s1);
        sigGrid.Children.Add(s2);
        sigGrid.Children.Add(s3);
        doc.Blocks.Add(new BlockUIContainer(sigGrid));

        return doc;
    }

    private static FlowDocument BuildThermalReceiptDocument(InvoicePrintModel model)
    {
        var dark = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38));
        var muted = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));
        var lineBrush = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));

        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = ResolveFont(),
            FontSize = 9.2,
            Foreground = dark,
            PagePadding = new Thickness(10, 12, 10, 12),
            Background = Brushes.White,
            ColumnWidth = 280,
            PageWidth = 302,
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(model.Company.Name) ? "NovinBin" : model.Company.Name,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        });
        if (!string.IsNullOrWhiteSpace(model.Company.Phone))
            stack.Children.Add(new TextBlock { Text = $"تلفن: {model.Company.Phone}", FontSize = 8.4, Foreground = muted, HorizontalAlignment = HorizontalAlignment.Center });

        stack.Children.Add(new TextBlock
        {
            Text = $"{model.DocumentTitle}{(model.IsReprint ? " (المثنی)" : "")} #{PersianNumberHelper.ToPersianDigits(model.InvoiceNumber.ToString())}",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 2),
        });
        if (model.Status != InvoiceStatus.Confirmed)
            stack.Children.Add(new TextBlock { Text = $"*** {SalesInvoiceSummary.InvoiceStatusLabel(model.Status)} ***", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), HorizontalAlignment = HorizontalAlignment.Center });

        stack.Children.Add(ReceiptDivider(lineBrush));
        AddSummaryRow(stack, "تاریخ:", FormatJalali(model.Date), muted, dark, 8.6);
        AddSummaryRow(stack, "طرف حساب:", model.PartyName, muted, dark, 8.6);
        if (!string.IsNullOrWhiteSpace(model.WarehouseName))
            AddSummaryRow(stack, "انبار:", model.WarehouseName, muted, dark, 8.6);
        if (!string.IsNullOrWhiteSpace(model.SellerName))
            AddSummaryRow(stack, "فروشنده:", model.SellerName, muted, dark, 8.6);
        if (!string.IsNullOrWhiteSpace(model.SupplierInvoiceNumber))
            AddSummaryRow(stack, "ش.ف تأمین‌کننده:", model.SupplierInvoiceNumber, muted, dark, 8.6);
        stack.Children.Add(ReceiptDivider(lineBrush));

        for (int i = 0; i < model.Lines.Count; i++)
        {
            var l = model.Lines[i];
            stack.Children.Add(new TextBlock
            {
                Text = $"{PersianNumberHelper.ToPersianDigits((i + 1).ToString())}. {l.Name}",
                FontSize = 8.8,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
            });
            var discNote = l.DiscountAmount > 0m ? $" (تخفیف: {PersianNumberHelper.FormatMoney(l.DiscountAmount)})" : "";
            AddSummaryRow(stack,
                $"{PersianNumberHelper.FormatMoney(l.Quantity)} × {PersianNumberHelper.FormatMoney(l.UnitPrice)}{discNote}",
                PersianNumberHelper.FormatMoney(l.LineTotal),
                muted, dark, 8.4, bold: false);
            stack.Children.Add(new Border { Height = 0.5, Background = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), Margin = new Thickness(0, 2, 0, 2) });
        }

        stack.Children.Add(ReceiptDivider(lineBrush));
        AddSummaryRow(stack, "جمع اقلام:", PersianNumberHelper.FormatMoneyRial(model.GrossSubTotal), muted, dark, 8.6);
        if (model.LineDiscountsTotal + model.InvoiceDiscount > 0m)
            AddSummaryRow(stack, "کل تخفیفات:", PersianNumberHelper.FormatMoneyRial(model.LineDiscountsTotal + model.InvoiceDiscount), muted, dark, 8.6);
        if (model.TaxAmount > 0m)
            AddSummaryRow(stack, "مالیات:", PersianNumberHelper.FormatMoneyRial(model.TaxAmount), muted, dark, 8.6);
        if (model.DutiesAmount > 0m)
            AddSummaryRow(stack, "عوارض:", PersianNumberHelper.FormatMoneyRial(model.DutiesAmount), muted, dark, 8.6);
        if (model.ShippingCost + model.OtherCharges > 0m)
            AddSummaryRow(stack, "حمل و سایر هزینه‌ها:", PersianNumberHelper.FormatMoneyRial(model.ShippingCost + model.OtherCharges), muted, dark, 8.6);

        stack.Children.Add(ReceiptDivider(dark));
        AddSummaryRow(stack, "مبلغ قابل پرداخت:", PersianNumberHelper.FormatMoneyRial(model.Total), dark, dark, 10.2, bold: true);
        stack.Children.Add(ReceiptDivider(lineBrush));

        foreach (var s in model.Settlements)
            AddSummaryRow(stack, s.MethodLabel + ":", PersianNumberHelper.FormatMoneyRial(s.Amount), muted, dark, 8.5);
        if (model.Status == InvoiceStatus.Confirmed && model.RemainingAmount > 0m)
            AddSummaryRow(stack, "مانده حساب:", PersianNumberHelper.FormatMoneyRial(model.RemainingAmount), dark, new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), 8.8, bold: true);

        if (!string.IsNullOrWhiteSpace(model.Notes))
        {
            stack.Children.Add(ReceiptDivider(lineBrush));
            stack.Children.Add(new TextBlock { Text = model.Notes, FontSize = 8.2, Foreground = muted, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center });
        }

        stack.Children.Add(new TextBlock
        {
            Text = "از خرید شما سپاسگزاریم",
            FontSize = 8.8,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 10, 0, 2),
        });
        stack.Children.Add(new TextBlock
        {
            Text = "نرم‌افزار حسابداری NovinBin",
            FontSize = 7.6,
            Foreground = muted,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        doc.Blocks.Add(new BlockUIContainer(stack));
        return doc;
    }

    private static Border ReceiptDivider(Brush brush) => new()
    {
        Height = 1,
        Background = brush,
        Margin = new Thickness(0, 5, 0, 5),
    };

    private static TableCell MakeCell(string text, bool isHeader, Brush borderBrush, double fontSize, Brush? foreground = null, TextAlignment alignment = TextAlignment.Right, bool bold = false)
    {
        var p = new Paragraph(new Run(text))
        {
            Margin = new Thickness(0),
            TextAlignment = isHeader ? TextAlignment.Center : alignment,
            FontWeight = isHeader || bold ? FontWeights.Bold : FontWeights.Normal,
            FontSize = fontSize,
            Foreground = foreground ?? new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
        };
        return new TableCell(p)
        {
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(0.5),
            Padding = new Thickness(5, 4, 5, 4),
        };
    }

    private static string BuildCompanyMetaLine(Company company)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(company.EconomicCode)) parts.Add($"کد اقتصادی: {company.EconomicCode}");
        if (!string.IsNullOrWhiteSpace(company.NationalId)) parts.Add($"شناسه ملی: {company.NationalId}");
        if (!string.IsNullOrWhiteSpace(company.Phone)) parts.Add($"تلفن: {company.Phone}");
        if (!string.IsNullOrWhiteSpace(company.Address)) parts.Add($"نشانی: {company.Address}");
        return string.Join("  |  ", parts);
    }

    private static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    private static void AddKv(StackPanel parent, string label, string value, Brush labelBrush, Brush valueBrush, double fontSize)
    {
        var tb = new TextBlock { FontSize = fontSize, Margin = new Thickness(0, 1.5, 0, 1.5), TextWrapping = TextWrapping.Wrap };
        tb.Inlines.Add(new Run(label + " ") { Foreground = labelBrush });
        tb.Inlines.Add(new Run(value) { Foreground = valueBrush, FontWeight = FontWeights.SemiBold });
        parent.Children.Add(tb);
    }

    private static void AddSummaryRow(StackPanel parent, string label, string value, Brush labelBrush, Brush valueBrush, double fontSize, bool bold = false)
    {
        var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var l = new TextBlock { Text = label, FontSize = fontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = labelBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var v = new TextBlock { Text = value, FontSize = fontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold, Foreground = valueBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(l, 0);
        Grid.SetColumn(v, 1);
        g.Children.Add(l);
        g.Children.Add(v);
        parent.Children.Add(g);
    }

    private static Border CreateSignatureBox(string label, Brush borderBrush, Brush textBrush, bool compact) => new()
    {
        BorderBrush = borderBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = compact ? new Thickness(8, 7, 8, 22) : new Thickness(12, 10, 12, 34),
        Child = new TextBlock { Text = label, FontSize = compact ? 8.8 : 10.5, FontWeight = FontWeights.SemiBold, Foreground = textBrush, HorizontalAlignment = HorizontalAlignment.Center },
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
