using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class SalesInvoiceDetailsDialog : Window
{
    public SalesInvoiceDetailsDialog(
        SalesInvoiceSummary summary,
        InvoiceHistoryResult? history = null,
        Action? onPrint = null,
        Action? onCreateReturn = null)
    {
        var inv = summary.Invoice;
        var jDate = FormatJalali(inv.Date);

        Title = $"جزئیات فاکتور فروش شماره {inv.InvoiceNumber} | NovinBin";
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
            Background = ResBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)),
            Padding = new Thickness(20, 14, 20, 14),
        };
        var headerStack = new StackPanel();
        headerStack.Children.Add(new TextBlock
        {
            Text = $"فاکتور فروش شماره {PersianNumberHelper.ToPersianDigits(inv.InvoiceNumber.ToString())} — {inv.Customer.Name}",
            FontSize = 15.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
        });
        var metaParts = new List<string>
        {
            $"تاریخ: {jDate}",
            $"وضعیت: {summary.StatusLabel}",
            $"نوع فروش: {(inv.SaleType is not null ? inv.SaleType.Name : "قیمت اصلی فروش")}",
            $"تسویه: {summary.SettlementSummary}",
        };
        if (inv.Warehouse is not null) metaParts.Add($"انبار: {inv.Warehouse.Name}");
        if (inv.SellerParty is not null) metaParts.Add($"فروشنده: {inv.SellerParty.DisplayName}");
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

        // Tab 1: Items & Settlements
        var mainTab = new TabItem { Header = "اقلام و تسویه‌ها" };
        mainTab.Content = BuildMainTab(summary);
        tabs.Items.Add(mainTab);

        // Tab 2: Accounting Docs, Receipts, Checks, POS
        var docsTab = new TabItem
        {
            Header = $"اسناد و گردش مالی ({PersianNumberHelper.ToPersianDigits(((history?.Documents.Count ?? 0) + (history?.Receipts.Count ?? 0) + (history?.Checks.Count ?? 0)).ToString())})",
        };
        docsTab.Content = BuildFinanceHistoryTab(history);
        tabs.Items.Add(docsTab);

        // Tab 3: Inventory Movements
        var invTab = new TabItem
        {
            Header = $"حواله‌های انبار ({PersianNumberHelper.ToPersianDigits((history?.InventoryMovements.Count ?? 0).ToString())})",
        };
        invTab.Content = BuildInventoryTab(history);
        tabs.Items.Add(invTab);

        // Tab 4: Sales Returns
        var retTab = new TabItem
        {
            Header = $"برگشت‌های از فروش ({PersianNumberHelper.ToPersianDigits((history?.SalesReturns.Count ?? 0).ToString())})",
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
                Content = "صدور برگشت از فروش",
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

    private UIElement BuildMainTab(SalesInvoiceSummary summary)
    {
        var inv = summary.Invoice;
        var body = new Grid { Margin = new Thickness(6) };
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Lines DataGrid
        var linesPanel = CreateCard();
        linesPanel.Margin = new Thickness(0, 0, 0, 8);
        var linesDock = new DockPanel();
        var linesTitle = CreateSectionTitle("اقلام فاکتور");
        DockPanel.SetDock(linesTitle, Dock.Top);
        linesDock.Children.Add(linesTitle);

        var linesGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        linesGrid.Columns.Add(Col("کد", "Code", 76));
        linesGrid.Columns.Add(Col("نام کالا", "Name", 160, star: true));
        linesGrid.Columns.Add(Col("تعداد", "Qty", 68));
        linesGrid.Columns.Add(Col("بهای تمام‌شده", "UnitCost", 98));
        linesGrid.Columns.Add(Col("قیمت فروش", "UnitPrice", 102));
        linesGrid.Columns.Add(Col("تخفیف ٪", "DiscPct", 66));
        linesGrid.Columns.Add(Col("تخفیف (ریال)", "DiscAmt", 96));
        linesGrid.Columns.Add(Col("قانون تخفیف", "DiscRule", 115));
        linesGrid.Columns.Add(Col("مبلغ نهایی", "LineTotal", 108));
        linesGrid.Columns.Add(Col("سود ردیف", "Profit", 96));

        linesGrid.ItemsSource = inv.Lines.Select(l =>
        {
            var effectiveCost = l.UnitCost > 0m ? l.UnitCost : (l.Product?.AverageCost ?? 0m);
            var profit = l.LineTotal - (l.Quantity * effectiveCost);
            return new
            {
                Code = l.Product?.Code ?? "-",
                Name = l.Product?.Name ?? "-",
                Qty = PersianNumberHelper.FormatMoney(l.Quantity),
                UnitCost = PersianNumberHelper.FormatMoney(effectiveCost),
                UnitPrice = PersianNumberHelper.FormatMoney(l.UnitPrice),
                DiscPct = l.DiscountPercent > 0m ? PersianNumberHelper.ToPersianDigits(l.DiscountPercent.ToString("0.##")) + "٪" : "—",
                DiscAmt = PersianNumberHelper.FormatMoney(l.DiscountAmount),
                DiscRule = string.IsNullOrWhiteSpace(l.AppliedDiscountTitle) ? "—" : l.AppliedDiscountTitle,
                LineTotal = PersianNumberHelper.FormatMoney(l.LineTotal),
                Profit = PersianNumberHelper.FormatMoney(profit),
            };
        }).ToList();

        linesDock.Children.Add(linesGrid);
        linesPanel.Child = linesDock;
        Grid.SetRow(linesPanel, 0);
        body.Children.Add(linesPanel);

        // Settlements DataGrid
        var settlementPanel = CreateCard();
        settlementPanel.Margin = new Thickness(0, 0, 0, 8);
        var sDock = new DockPanel();
        var sTitle = CreateSectionTitle("روش‌های تسویه ثبت‌شده");
        DockPanel.SetDock(sTitle, Dock.Top);
        sDock.Children.Add(sTitle);

        var sGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 140 };
        sGrid.Columns.Add(Col("روش", "Method", 110));
        sGrid.Columns.Add(Col("مبلغ (ریال)", "Amount", 130));
        sGrid.Columns.Add(Col("حساب / بانک / چک", "Details", 220, star: true));
        sGrid.Columns.Add(Col("پیگیری / وضعیت", "Extra", 150));

        var settlementRows = inv.Settlements.Select(s =>
        {
            var details = s.Method == SettlementMethod.Check
                ? $"چک {s.CheckNumber} | بانک: {s.BankName ?? "-"}" +
                  (s.CheckDueDate.HasValue ? $" | سررسید: {FormatJalali(s.CheckDueDate.Value)}" : "")
                : s.TreasuryAccount?.Name ?? "حساب مشتری";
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

        if (settlementRows.Count == 0 && inv.Total > 0m)
        {
            settlementRows.Add(new
            {
                Method = inv.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
                Amount = PersianNumberHelper.FormatMoney(inv.Total),
                Details = inv.Type == InvoiceType.Cash ? "ثبت قدیمی" : "حساب مشتری",
                Extra = "—",
            });
        }
        sGrid.ItemsSource = settlementRows;
        sDock.Children.Add(sGrid);
        settlementPanel.Child = sDock;
        Grid.SetRow(settlementPanel, 1);
        body.Children.Add(settlementPanel);

        // Totals & Notes
        var totalsBorder = CreateCard();
        var stack = new StackPanel();
        var totalsGrid = new Grid();
        for (int i = 0; i < 6; i++)
            totalsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var navy = ResBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A));
        AddMetric(totalsGrid, 0, "جمع کل فاکتور", PersianNumberHelper.FormatMoneyRial(inv.Total), navy);
        AddMetric(totalsGrid, 1, "مجموع تخفیف", PersianNumberHelper.FormatMoneyRial(inv.TotalDiscount), new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)));
        AddMetric(totalsGrid, 2, "مالیات و عوارض", PersianNumberHelper.FormatMoneyRial(inv.TaxAmount + inv.DutiesAmount), navy);
        AddMetric(totalsGrid, 3, "حمل و سایر هزینه‌ها", PersianNumberHelper.FormatMoneyRial(inv.ShippingCost + inv.OtherCharges), navy);
        AddMetric(totalsGrid, 4, "دریافتی / مانده", $"{PersianNumberHelper.FormatMoney(summary.PaidAmount)} / {PersianNumberHelper.FormatMoney(summary.RemainingAmount)}", summary.RemainingAmount > 0m ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)) : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)));
        AddMetric(totalsGrid, 5, "سود واقعی / تقریبی", PersianNumberHelper.FormatMoneyRial(summary.EstimatedProfit), summary.EstimatedProfit >= 0m ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)));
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
            stack.Children.Add(EmptyNote("سوابق مالی برای این فاکتور بارگذاری نشده است."));
            scroll.Content = stack;
            return scroll;
        }

        // Accounting Docs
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

        // Receipts
        stack.Children.Add(CreateSectionTitle("دریافت‌های ثبت‌شده"));
        var recGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 150, Margin = new Thickness(0, 0, 0, 10) };
        recGrid.Columns.Add(Col("شماره", "Number", 76));
        recGrid.Columns.Add(Col("تاریخ", "Date", 96));
        recGrid.Columns.Add(Col("نوع", "Type", 100));
        recGrid.Columns.Add(Col("حساب", "Account", 160));
        recGrid.Columns.Add(Col("پیگیری", "Ref", 115));
        recGrid.Columns.Add(Col("مبلغ", "Amount", 115));
        recGrid.Columns.Add(Col("وضعیت", "Status", 90));
        recGrid.ItemsSource = history.Receipts.Select(r => new
        {
            Number = PersianNumberHelper.ToPersianDigits(r.ReceiptNumber.ToString()),
            Date = FormatJalali(r.Date),
            Type = r.Type switch
            {
                ReceiptPaymentType.Cash => "نقدی",
                ReceiptPaymentType.Pos => "کارتخوان",
                ReceiptPaymentType.BankTransfer => "حواله بانکی",
                ReceiptPaymentType.Check => "چک",
                _ => "—",
            },
            Account = r.TreasuryAccount?.Name ?? "—",
            Ref = r.ReferenceNumber ?? "—",
            Amount = PersianNumberHelper.FormatMoney(r.Amount),
            Status = r.IsCancelled ? "باطل‌شده" : "فعال",
        }).ToList();
        stack.Children.Add(recGrid);

        // Checks
        stack.Children.Add(CreateSectionTitle("چک‌های دریافتی مرتبط"));
        var chkGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 140, Margin = new Thickness(0, 0, 0, 10) };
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

        // POS Transactions
        if (history.PosTransactions.Count > 0)
        {
            stack.Children.Add(CreateSectionTitle("تراکنش‌های دستگاه کارتخوان (POS)"));
            var posGrid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, MaxHeight = 140 };
            posGrid.Columns.Add(Col("دستگاه", "Terminal", 140));
            posGrid.Columns.Add(Col("شماره کارت", "Card", 130));
            posGrid.Columns.Add(Col("پیگیری", "Trace", 110));
            posGrid.Columns.Add(Col("مرجع", "Ref", 120));
            posGrid.Columns.Add(Col("مبلغ", "Amount", 115));
            posGrid.Columns.Add(Col("وضعیت", "Status", 100));
            posGrid.ItemsSource = history.PosTransactions.Select(t => new
            {
                Terminal = t.TerminalNameSnapshot,
                Card = t.MaskedCardNumber ?? "—",
                Trace = t.TraceNumber ?? "—",
                Ref = t.ReferenceNumber ?? "—",
                Amount = PersianNumberHelper.FormatMoney(t.Amount),
                Status = PosHelper.TransactionStatusLabel(t.Status),
            }).ToList();
            stack.Children.Add(posGrid);
        }

        scroll.Content = stack;
        return scroll;
    }

    private UIElement BuildInventoryTab(InvoiceHistoryResult? history)
    {
        var panel = new Grid { Margin = new Thickness(6) };
        if (history is null || history.InventoryMovements.Count == 0)
        {
            panel.Children.Add(EmptyNote("هنوز گردش انباری برای این فاکتور ثبت نشده است (برای پیش‌نویس/معلق گردش انبار صفر است)."));
            return panel;
        }
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true };
        grid.Columns.Add(Col("تاریخ", "Date", 96));
        grid.Columns.Add(Col("نوع", "Type", 90));
        grid.Columns.Add(Col("کد کالا", "Code", 84));
        grid.Columns.Add(Col("نام کالا", "Name", 180, star: true));
        grid.Columns.Add(Col("تعداد", "Qty", 80));
        grid.Columns.Add(Col("بهای واحد", "UnitPrice", 105));
        grid.Columns.Add(Col("مرجع", "RefType", 130));
        grid.Columns.Add(Col("شرح", "Desc", 180));
        grid.ItemsSource = history.InventoryMovements.Select(m => new
        {
            Date = FormatJalali(m.Date),
            Type = m.Type == InventoryMovementType.Issue ? "خروج (حواله)" : "ورود (رسید)",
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
        if (history is null || history.SalesReturns.Count == 0)
        {
            panel.Children.Add(EmptyNote("برگشت از فروشی برای این فاکتور ثبت نشده است."));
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
        grid.ItemsSource = history.SalesReturns.Select(r => new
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
        "SalesInvoice" => "فاکتور فروش",
        "SalesInvoiceCancel" => "ابطال فاکتور فروش",
        "Receipt" => "دریافت",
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

    private static Border CreateCard() => new()
    {
        Style = TryStyle("SurfacePanel"),
        Padding = new Thickness(10),
    };

    private static TextBlock CreateSectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.Bold,
        Foreground = ResBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)),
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
