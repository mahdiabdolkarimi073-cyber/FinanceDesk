using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class PurchaseInvoiceDetailsDialog : Window
{
    public PurchaseInvoiceDetailsDialog(
        PurchaseInvoiceSummary summary,
        InvoiceHistoryResult? history = null,
        Action? onPrint = null,
        Action? onCreateReturn = null)
    {
        var inv = summary.Invoice;
        var jDate = FormatJalali(inv.Date);

        Title = $"جزئیات فاکتور خرید شماره {inv.InvoiceNumber} | NovinBin";
        Width = 1040;
        Height = 690;
        MinWidth = 820;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = ResolveFont();
        Background = ResBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header
        var header = new Border
        {
            Background = ResBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)),
            Padding = new Thickness(20, 14, 20, 14),
        };
        var headerStack = new StackPanel();
        headerStack.Children.Add(new TextBlock
        {
            Text = $"فاکتور خرید شماره {PersianNumberHelper.ToPersianDigits(inv.InvoiceNumber.ToString())} — {inv.Supplier.Name}",
            FontSize = 15.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        });
        var metaParts = new List<string>
        {
            $"تاریخ ثبت: {jDate}",
            $"وضعیت: {summary.StatusLabel}",
            $"تسویه: {summary.SettlementSummary}",
        };
        if (inv.Warehouse is not null) metaParts.Add($"انبار: {inv.Warehouse.Name}");
        if (!string.IsNullOrWhiteSpace(inv.SupplierInvoiceNumber)) metaParts.Add($"فاکتور تأمین‌کننده: {inv.SupplierInvoiceNumber}");
        if (inv.SupplierInvoiceDate.HasValue) metaParts.Add($"تاریخ فاکتور تأمین‌کننده: {FormatJalali(inv.SupplierInvoiceDate.Value)}");
        headerStack.Children.Add(new TextBlock
        {
            Text = string.Join(" | ", metaParts),
            FontSize = 11.8,
            Foreground = ResBrush("SidebarMutedBrush", Color.FromRgb(0xCB, 0xD5, 0xE1)),
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        });
        header.Child = headerStack;
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        // Tabs
        var tabs = new TabControl { Margin = new Thickness(14, 10, 14, 10) };

        var mainTab = new TabItem { Header = "اقلام و تسویه‌ها" };
        mainTab.Content = BuildMainTab(summary);
        tabs.Items.Add(mainTab);

        var docsTab = new TabItem
        {
            Header = $"اسناد و پرداخت‌ها ({PersianNumberHelper.ToPersianDigits(((history?.Documents.Count ?? 0) + (history?.Payments.Count ?? 0) + (history?.Checks.Count ?? 0)).ToString())})",
        };
        docsTab.Content = BuildFinanceHistoryTab(history);
        tabs.Items.Add(docsTab);

        var invTab = new TabItem
        {
            Header = $"رسیدهای انبار ({PersianNumberHelper.ToPersianDigits((history?.InventoryMovements.Count ?? 0).ToString())})",
        };
        invTab.Content = BuildInventoryTab(history);
        tabs.Items.Add(invTab);

        var retTab = new TabItem
        {
            Header = $"برگشت‌های از خرید ({PersianNumberHelper.ToPersianDigits((history?.PurchaseReturns.Count ?? 0).ToString())})",
        };
        retTab.Content = BuildReturnsTab(history);
        tabs.Items.Add(retTab);

        Grid.SetRow(tabs, 1);
        root.Children.Add(tabs);

        // Footer
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = ResBrush("BorderBrush", Color.FromRgb(0xE2, 0xE8, 0xF0)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 10, 18, 10),
        };
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftActions = new StackPanel { Orientation = Orientation.Horizontal };
        if (onPrint is not null)
        {
            var printBtn = new Button { Content = "چاپ (A4 / A5 / فیش)", MinWidth = 150, Margin = new Thickness(0, 0, 8, 0) };
            printBtn.Click += (_, _) => onPrint();
            leftActions.Children.Add(printBtn);
        }
        if (onCreateReturn is not null && inv.Status == InvoiceStatus.Confirmed)
        {
            var retBtn = new Button
            {
                Content = "صدور برگشت از خرید",
                MinWidth = 145,
                Style = TryStyle("SecondaryButton"),
                Margin = new Thickness(0, 0, 8, 0),
            };
            retBtn.Click += (_, _) =>
            {
                onCreateReturn();
                Close();
            };
            leftActions.Children.Add(retBtn);
        }
        Grid.SetColumn(leftActions, 0);
        footerGrid.Children.Add(leftActions);

        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 100, Style = TryStyle("SecondaryButton") };
        Grid.SetColumn(closeBtn, 1);
        footerGrid.Children.Add(closeBtn);
        footer.Child = footerGrid;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private UIElement BuildMainTab(PurchaseInvoiceSummary summary)
    {
        var inv = summary.Invoice;
        var body = new Grid { Margin = new Thickness(6) };
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var linesPanel = CreateCard();
        linesPanel.Margin = new Thickness(0, 0, 0, 8);
        var linesDock = new DockPanel();
        var linesTitle = CreateSectionTitle("اقلام فاکتور خرید");
        DockPanel.SetDock(linesTitle, Dock.Top);
        linesDock.Children.Add(linesTitle);

        var linesGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        linesGrid.Columns.Add(Col("کد", "Code", 84));
        linesGrid.Columns.Add(Col("نام کالا", "Name", 180, star: true));
        linesGrid.Columns.Add(Col("تعداد", "Qty", 76));
        linesGrid.Columns.Add(Col("واحد", "Unit", 66));
        linesGrid.Columns.Add(Col("قیمت خرید واحد", "UnitPrice", 118));
        linesGrid.Columns.Add(Col("تخفیف ٪", "DiscPct", 70));
        linesGrid.Columns.Add(Col("تخفیف (ریال)", "DiscAmt", 105));
        linesGrid.Columns.Add(Col("مبلغ نهایی", "LineTotal", 120));

        linesGrid.ItemsSource = inv.Lines.Select(l => new
        {
            Code = l.Product?.Code ?? "-",
            Name = l.Product?.Name ?? "-",
            Qty = PersianNumberHelper.FormatMoney(l.Quantity),
            Unit = l.Product?.UnitName ?? "عدد",
            UnitPrice = PersianNumberHelper.FormatMoney(l.UnitPrice),
            DiscPct = l.DiscountPercent > 0m ? PersianNumberHelper.ToPersianDigits(l.DiscountPercent.ToString("0.##")) + "٪" : "—",
            DiscAmt = PersianNumberHelper.FormatMoney(l.DiscountAmount),
            LineTotal = PersianNumberHelper.FormatMoney(l.LineTotal),
        }).ToList();

        linesDock.Children.Add(linesGrid);
        linesPanel.Child = linesDock;
        Grid.SetRow(linesPanel, 0);
        body.Children.Add(linesPanel);

        // Settlements
        var sPanel = CreateCard();
        sPanel.Margin = new Thickness(0, 0, 0, 8);
        var sDock = new DockPanel();
        var sTitle = CreateSectionTitle("روش‌های تسویه ثبت‌شده");
        DockPanel.SetDock(sTitle, Dock.Top);
        sDock.Children.Add(sTitle);

        var sGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 140 };
        sGrid.Columns.Add(Col("روش", "Method", 110));
        sGrid.Columns.Add(Col("مبلغ (ریال)", "Amount", 130));
        sGrid.Columns.Add(Col("حساب / بانک / چک", "Details", 220, star: true));
        sGrid.Columns.Add(Col("پیگیری / وضعیت", "Extra", 150));

        var sRows = inv.Settlements.Select(s =>
        {
            var details = s.Method == SettlementMethod.Check
                ? $"چک {s.CheckNumber} | بانک: {s.BankName ?? "-"}" +
                  (s.CheckDueDate.HasValue ? $" | سررسید: {FormatJalali(s.CheckDueDate.Value)}" : "")
                : s.TreasuryAccount?.Name ?? "حساب تأمین‌کننده";
            var extra = s.Method == SettlementMethod.Check && s.Check is not null
                ? BankHelper.CheckStatusLabel(s.Check.Status)
                : s.ReferenceNumber ?? "—";
            return new
            {
                Method = SalesInvoiceSummary.SettlementMethodLabel(s.Method),
                Amount = PersianNumberHelper.FormatMoney(s.Amount),
                Details = details,
                Extra = extra,
            };
        }).ToList();

        if (sRows.Count == 0 && inv.Total > 0m)
        {
            sRows.Add(new
            {
                Method = inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
                Amount = PersianNumberHelper.FormatMoney(inv.Total),
                Details = inv.Type == InvoiceType.Cash ? "ثبت قدیمی" : "حساب تأمین‌کننده",
                Extra = "—",
            });
        }
        sGrid.ItemsSource = sRows;
        sDock.Children.Add(sGrid);
        sPanel.Child = sDock;
        Grid.SetRow(sPanel, 1);
        body.Children.Add(sPanel);

        // Totals strip
        var totalsBorder = CreateCard();
        var stack = new StackPanel();
        var totalsGrid = new Grid();
        for (int i = 0; i < 5; i++)
            totalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var navy = ResBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F));
        AddMetric(totalsGrid, 0, "جمع کل فاکتور", PersianNumberHelper.FormatMoneyRial(inv.Total), navy);
        AddMetric(totalsGrid, 1, "مجموع تخفیف", PersianNumberHelper.FormatMoneyRial(inv.TotalDiscount), new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)));
        AddMetric(totalsGrid, 2, "مالیات و عوارض", PersianNumberHelper.FormatMoneyRial(inv.TaxAmount + inv.DutiesAmount), navy);
        AddMetric(totalsGrid, 3, "حمل و سایر هزینه‌ها (بهای تمام‌شده)", PersianNumberHelper.FormatMoneyRial(inv.ShippingCost + inv.OtherCharges), navy);
        AddMetric(totalsGrid, 4, "پرداختی / مانده", $"{PersianNumberHelper.FormatMoney(summary.PaidAmount)} / {PersianNumberHelper.FormatMoney(summary.RemainingAmount)}", summary.RemainingAmount > 0m ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)));
        stack.Children.Add(totalsGrid);

        if (!string.IsNullOrWhiteSpace(inv.Notes) || !string.IsNullOrWhiteSpace(inv.CancelReason))
        {
            var noteText = "";
            if (!string.IsNullOrWhiteSpace(inv.Notes)) noteText += $"توضیحات: {inv.Notes}";
            if (!string.IsNullOrWhiteSpace(inv.CancelReason))
                noteText += (noteText.Length > 0 ? "  |  " : "") + $"علت ابطال: {inv.CancelReason}";
            stack.Children.Add(new TextBlock
            {
                Text = noteText,
                FontSize = 11.5,
                Foreground = !string.IsNullOrWhiteSpace(inv.CancelReason) ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        totalsBorder.Child = stack;
        Grid.SetRow(totalsBorder, 2);
        body.Children.Add(totalsBorder);

        return body;
    }

    private UIElement BuildFinanceHistoryTab(InvoiceHistoryResult? history)
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var stack = new StackPanel { Margin = new Thickness(6) };

        if (history is null)
        {
            stack.Children.Add(EmptyNote("سوابق مالی برای این فاکتور خرید بارگذاری نشده است."));
            scroll.Content = stack;
            return scroll;
        }

        stack.Children.Add(CreateSectionTitle("اسناد حسابداری مرتبط"));
        var docGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 160, Margin = new Thickness(0, 0, 0, 10) };
        docGrid.Columns.Add(Col("شماره سند", "Number", 86));
        docGrid.Columns.Add(Col("تاریخ", "Date", 96));
        docGrid.Columns.Add(Col("نوع مرجع", "RefType", 145));
        docGrid.Columns.Add(Col("وضعیت", "Status", 95));
        docGrid.Columns.Add(Col("شرح", "Description", 240, star: true));
        docGrid.Columns.Add(Col("مبلغ سند", "Amount", 115));
        docGrid.ItemsSource = history.Documents.Select(d => new
        {
            Number = PersianNumberHelper.ToPersianDigits(d.DocumentNumber.ToString()),
            Date = FormatJalali(d.Date),
            RefType = RefTypeLabel(d.ReferenceType),
            Status = d.Status switch { DocumentStatus.Posted => "ثبت‌شده", DocumentStatus.Reversed => "معکوس‌شده", _ => "پیش‌نویس" },
            Description = d.Description,
            Amount = PersianNumberHelper.FormatMoney(d.TotalDebit),
        }).ToList();
        stack.Children.Add(docGrid);

        stack.Children.Add(CreateSectionTitle("پرداخت‌های ثبت‌شده"));
        var payGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 150, Margin = new Thickness(0, 0, 0, 10) };
        payGrid.Columns.Add(Col("شماره", "Number", 76));
        payGrid.Columns.Add(Col("تاریخ", "Date", 96));
        payGrid.Columns.Add(Col("نوع", "Type", 100));
        payGrid.Columns.Add(Col("حساب", "Account", 160));
        payGrid.Columns.Add(Col("پیگیری", "Ref", 115));
        payGrid.Columns.Add(Col("مبلغ", "Amount", 115));
        payGrid.Columns.Add(Col("وضعیت", "Status", 90));
        payGrid.ItemsSource = history.Payments.Select(p => new
        {
            Number = PersianNumberHelper.ToPersianDigits(p.PaymentNumber.ToString()),
            Date = FormatJalali(p.Date),
            Type = p.Type switch
            {
                ReceiptPaymentType.Cash => "نقدی",
                ReceiptPaymentType.BankTransfer => "حواله بانکی",
                ReceiptPaymentType.Check => "چک",
                ReceiptPaymentType.Pos => "کارتخوان",
                _ => "—",
            },
            Account = p.TreasuryAccount?.Name ?? "—",
            Ref = p.ReferenceNumber ?? "—",
            Amount = PersianNumberHelper.FormatMoney(p.Amount),
            Status = p.IsCancelled ? "باطل‌شده" : "فعال",
        }).ToList();
        stack.Children.Add(payGrid);

        stack.Children.Add(CreateSectionTitle("چک‌های پرداختنی مرتبط"));
        var chkGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 140 };
        chkGrid.Columns.Add(Col("شماره چک", "Number", 110));
        chkGrid.Columns.Add(Col("بانک", "Bank", 120));
        chkGrid.Columns.Add(Col("سررسید", "Due", 96));
        chkGrid.Columns.Add(Col("مبلغ", "Amount", 120));
        chkGrid.Columns.Add(Col("وضعیت", "Status", 130, star: true));
        chkGrid.ItemsSource = history.Checks.Select(c => new
        {
            Number = c.CheckNumber,
            Bank = c.BankName ?? "—",
            Due = FormatJalali(c.DueDate),
            Amount = PersianNumberHelper.FormatMoney(c.Amount),
            Status = BankHelper.CheckStatusLabel(c.Status),
        }).ToList();
        stack.Children.Add(chkGrid);

        scroll.Content = stack;
        return scroll;
    }

    private UIElement BuildInventoryTab(InvoiceHistoryResult? history)
    {
        var panel = new Grid { Margin = new Thickness(6) };
        if (history is null || history.InventoryMovements.Count == 0)
        {
            panel.Children.Add(EmptyNote("هنوز رسید انباری برای این فاکتور ثبت نشده است (پیش‌نویس/معلق اثری بر موجودی ندارد)."));
            return panel;
        }
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        grid.Columns.Add(Col("تاریخ", "Date", 96));
        grid.Columns.Add(Col("نوع", "Type", 96));
        grid.Columns.Add(Col("کد کالا", "Code", 84));
        grid.Columns.Add(Col("نام کالا", "Name", 180, star: true));
        grid.Columns.Add(Col("تعداد", "Qty", 80));
        grid.Columns.Add(Col("بهای تمام‌شده واحد", "UnitPrice", 118));
        grid.Columns.Add(Col("مرجع", "RefType", 130));
        grid.Columns.Add(Col("شرح", "Desc", 180));
        grid.ItemsSource = history.InventoryMovements.Select(m => new
        {
            Date = FormatJalali(m.Date),
            Type = m.Type == InventoryMovementType.Receipt ? "ورود (رسید)" : "خروج (ابطال)",
            Code = m.Product?.Code ?? "—",
            Name = m.Product?.Name ?? "—",
            Qty = PersianNumberHelper.FormatMoney(m.Quantity),
            UnitPrice = PersianNumberHelper.FormatMoney(m.UnitPrice),
            RefType = RefTypeLabel(m.ReferenceType),
            Desc = m.Description,
        }).ToList();
        panel.Children.Add(grid);
        return panel;
    }

    private UIElement BuildReturnsTab(InvoiceHistoryResult? history)
    {
        var panel = new Grid { Margin = new Thickness(6) };
        if (history is null || history.PurchaseReturns.Count == 0)
        {
            panel.Children.Add(EmptyNote("برگشت از خریدی برای این فاکتور ثبت نشده است."));
            return panel;
        }
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        grid.Columns.Add(Col("شماره برگشت", "Number", 96));
        grid.Columns.Add(Col("تاریخ", "Date", 96));
        grid.Columns.Add(Col("انبار", "Warehouse", 130));
        grid.Columns.Add(Col("وضعیت", "Status", 95));
        grid.Columns.Add(Col("تعداد اقلام", "LineCount", 82));
        grid.Columns.Add(Col("مبلغ کل (ریال)", "Total", 125));
        grid.Columns.Add(Col("علت برگشت", "Reason", 200, star: true));
        grid.ItemsSource = history.PurchaseReturns.Select(r => new
        {
            Number = PersianNumberHelper.ToPersianDigits(r.ReturnNumber.ToString()),
            Date = FormatJalali(r.Date),
            Warehouse = r.Warehouse?.Name ?? "—",
            Status = ReturnHelper.StatusLabel(r.Status),
            LineCount = PersianNumberHelper.ToPersianDigits(r.Lines.Count.ToString()),
            Total = PersianNumberHelper.FormatMoney(r.Total),
            Reason = string.IsNullOrWhiteSpace(r.Reason) ? "—" : r.Reason,
        }).ToList();
        panel.Children.Add(grid);
        return panel;
    }

    private static string RefTypeLabel(string? refType) => refType switch
    {
        "PurchaseInvoice" => "فاکتور خرید",
        "PurchaseInvoiceCancel" => "ابطال فاکتور خرید",
        "Payment" => "پرداخت",
        _ => refType ?? "—",
    };

    private static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    private static void AddMetric(Grid grid, int col, string label, string value, Brush color)
    {
        var sp = new StackPanel { Margin = new Thickness(4, 0, 4, 0) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = ResBrush("TextLightBrush", Color.FromRgb(0x64, 0x74, 0x8B)) });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 12.8, FontWeight = FontWeights.Bold, Foreground = color, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(sp, col);
        grid.Children.Add(sp);
    }

    private static Border CreateCard() => new() { Style = TryStyle("SurfacePanel"), Padding = new Thickness(10) };

    private static TextBlock CreateSectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.Bold,
        Foreground = ResBrush("NavyBrush", Color.FromRgb(0x17, 0x6F, 0x9F)),
        Margin = new Thickness(0, 0, 0, 6),
    };

    private static TextBlock EmptyNote(string text) => new()
    {
        Text = text,
        FontSize = 12.5,
        Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(20),
    };

    private static DataGridTextColumn Col(string header, string binding, double width, bool star = false) => new()
    {
        Header = header,
        Binding = new Binding(binding),
        Width = star ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width),
        MinWidth = star ? Math.Max(120, width) : 45,
    };

    private static FontFamily ResolveFont() =>
        System.Windows.Application.Current?.TryFindResource("AppFontFamily") as FontFamily ?? new FontFamily("Segoe UI");

    private static Style? TryStyle(string key) =>
        System.Windows.Application.Current?.TryFindResource(key) as Style;

    private static Brush ResBrush(string key, Color fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
}
