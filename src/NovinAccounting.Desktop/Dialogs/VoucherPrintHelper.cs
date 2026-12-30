using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public static class VoucherPrintHelper
{
    public static void ShowReceiptPreview(Window owner, Company company, ReceiptVoucherDetails details)
    {
        var doc = BuildReceiptDocument(company, details);
        ShowPreview(owner,
            $"چاپ رسید دریافت شماره {PersianNumberHelper.ToPersianDigits(details.Receipt.ReceiptNumber.ToString())} | NovinBin",
            $"رسید دریافت #{PersianNumberHelper.ToPersianDigits(details.Receipt.ReceiptNumber.ToString())}",
            doc,
            () => BuildReceiptDocument(company, details));
    }

    public static void ShowPaymentPreview(Window owner, Company company, PaymentVoucherDetails details)
    {
        var doc = BuildPaymentDocument(company, details);
        ShowPreview(owner,
            $"چاپ رسید پرداخت شماره {PersianNumberHelper.ToPersianDigits(details.Payment.PaymentNumber.ToString())} | NovinBin",
            $"رسید پرداخت #{PersianNumberHelper.ToPersianDigits(details.Payment.PaymentNumber.ToString())}",
            doc,
            () => BuildPaymentDocument(company, details));
    }

    private static void ShowPreview(Window owner, string winTitle, string header, FlowDocument doc, Func<FlowDocument> rebuild)
    {
        var win = new Window
        {
            Owner = owner,
            Title = winTitle,
            Width = 960,
            Height = 760,
            MinWidth = 760,
            MinHeight = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = BankUiUtil.ResolveFont(),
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
        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.Children.Add(new TextBlock
        {
            Text = header,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var printBtn = new Button { Content = "چاپ / خروجی PDF", MinWidth = 140, Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) =>
        {
            var pd = new PrintDialog();
            if (pd.ShowDialog() != true) return;
            var printDoc = rebuild();
            printDoc.PageWidth = pd.PrintableAreaWidth;
            printDoc.PageHeight = pd.PrintableAreaHeight;
            printDoc.ColumnWidth = pd.PrintableAreaWidth;
            printDoc.PagePadding = new Thickness(26);
            pd.PrintDocument(((IDocumentPaginatorSource)printDoc).DocumentPaginator, header);
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        actions.Children.Add(printBtn);
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        bar.Children.Add(actions);
        toolbar.Child = bar;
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

    private static FlowDocument BuildReceiptDocument(Company company, ReceiptVoucherDetails d)
    {
        var r = d.Receipt;
        var doc = CreateBaseDoc();
        doc.Blocks.Add(BuildHeader(company, "رسید دریافت وجه", r.ReceiptNumber, r.Date, d.DocumentNumber, r.IsCancelled, r.CancelReason));

        doc.Blocks.Add(BuildInfoTable(new (string, string)[]
        {
            ("نوع دریافت", d.OperationTypeTitle),
            ("طرف حساب", d.PartyName),
            ("حساب مقصد اصلی", d.AccountName),
            ("شماره مرجع / پیگیری", string.IsNullOrWhiteSpace(r.ReferenceNumber) ? "—" : r.ReferenceNumber!),
            ("کاربر ثبت‌کننده", string.IsNullOrWhiteSpace(r.CreatedBy) ? "—" : r.CreatedBy!),
            ("جمع کل دریافت (ریال)", PersianNumberHelper.FormatMoneyRial(r.Amount)),
            ("شرح", string.IsNullOrWhiteSpace(r.Description) ? "—" : r.Description),
        }));

        doc.Blocks.Add(SectionHeading("تفکیک روش‌های دریافت"));
        var methodRows = new List<string[]>();
        if (d.Lines.Count > 0)
        {
            int idx = 1;
            foreach (var l in d.Lines)
            {
                var detail = l.Method switch
                {
                    VoucherMethodKind.Cash => l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "صندوق") : d.AccountName,
                    VoucherMethodKind.Pos => $"POS: {(l.PosTerminalId.HasValue ? d.TerminalNames.GetValueOrDefault(l.PosTerminalId.Value, "—") : "—")} | مرجع: {l.ReferenceNumber ?? "—"}",
                    VoucherMethodKind.Check => $"چک {l.ReferenceNumber ?? "—"} | بانک: {l.BankName ?? "—"} | سررسید: {(l.DueDate.HasValue ? VoucherLabels.FormatJalali(l.DueDate.Value) : "—")}",
                    VoucherMethodKind.DepositSlip or VoucherMethodKind.BankTransfer => $"فیش/حواله: {l.SlipNumber ?? l.ReferenceNumber ?? "—"} | حساب: {(l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "—") : d.AccountName)}",
                    _ => l.Description ?? "—"
                };
                methodRows.Add(new[] { PersianNumberHelper.ToPersianDigits((idx++).ToString()), VoucherLabels.Method(l.Method), detail, PersianNumberHelper.FormatMoney(l.Amount) });
            }
        }
        else
        {
            methodRows.Add(new[] { "۱", VoucherLabels.LegacyType(r.Type), d.AccountName, PersianNumberHelper.FormatMoney(r.Amount) });
        }
        doc.Blocks.Add(BuildDataTable(new[] { "ردیف", "روش", "جزئیات", "مبلغ (ریال)" }, methodRows));

        if (d.Allocations.Count > 0)
        {
            doc.Blocks.Add(SectionHeading("فاکتورها و اسناد تسویه‌شده"));
            var aRows = d.Allocations.Select((a, i) => new[]
            {
                PersianNumberHelper.ToPersianDigits((i + 1).ToString()),
                a.TargetLabel,
                VoucherLabels.FormatJalali(a.DocumentDate),
                PersianNumberHelper.FormatMoney(a.AllocatedAmount)
            }).ToList();
            doc.Blocks.Add(BuildDataTable(new[] { "ردیف", "سند / فاکتور", "تاریخ", "مبلغ تخصیص‌یافته (ریال)" }, aRows));
        }

        doc.Blocks.Add(BuildSignatures("امضای تحویل‌دهنده", "امضای صندوقدار / دریافت‌کننده", "تأیید مدیریت مالی"));
        return doc;
    }

    private static FlowDocument BuildPaymentDocument(Company company, PaymentVoucherDetails d)
    {
        var p = d.Payment;
        var doc = CreateBaseDoc();
        var title = !string.IsNullOrWhiteSpace(p.TransferGroupId) ? "سند انتقال وجه بین حساب‌ها" : "رسید پرداخت وجه";
        doc.Blocks.Add(BuildHeader(company, title, p.PaymentNumber, p.Date, d.DocumentNumber, p.IsCancelled, p.CancelReason));

        var info = new List<(string, string)>
        {
            ("نوع عملیات", d.OperationTypeTitle),
            ("طرف حساب", d.PartyName),
            ("حساب مبدأ", d.AccountName),
        };
        if (!string.IsNullOrWhiteSpace(d.CounterpartyAccountName))
            info.Add(("حساب مقصد", d.CounterpartyAccountName!));
        info.Add(("شماره مرجع / پیگیری", string.IsNullOrWhiteSpace(p.ReferenceNumber) ? "—" : p.ReferenceNumber!));
        info.Add(("مبلغ خالص پرداخت (ریال)", PersianNumberHelper.FormatMoneyRial(p.Amount)));
        if (p.DiscountAmount > 0m)
            info.Add(("تخفیف دریافتی (ریال)", PersianNumberHelper.FormatMoneyRial(p.DiscountAmount)));
        if (p.BankFeeAmount > 0m)
            info.Add(("کارمزد بانکی (ریال)", PersianNumberHelper.FormatMoneyRial(p.BankFeeAmount)));
        info.Add(("کاربر ثبت‌کننده", string.IsNullOrWhiteSpace(p.CreatedBy) ? "—" : p.CreatedBy!));
        info.Add(("شرح", string.IsNullOrWhiteSpace(p.Description) ? "—" : p.Description));
        doc.Blocks.Add(BuildInfoTable(info));

        doc.Blocks.Add(SectionHeading("تفکیک روش‌های پرداخت"));
        var methodRows = new List<string[]>();
        if (d.Lines.Count > 0)
        {
            int idx = 1;
            foreach (var l in d.Lines)
            {
                var detail = l.Method switch
                {
                    VoucherMethodKind.Cash => l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "صندوق") : d.AccountName,
                    VoucherMethodKind.Check => $"{(l.IsEndorsedCheck ? "خرج چک" : "چک پرداختنی")} {l.ReferenceNumber ?? "—"} | بانک: {l.BankName ?? "—"} | سررسید: {(l.DueDate.HasValue ? VoucherLabels.FormatJalali(l.DueDate.Value) : "—")}",
                    VoucherMethodKind.BankTransfer => $"حواله بانکی | مرجع: {l.ReferenceNumber ?? "—"} | حساب: {(l.TreasuryAccountId.HasValue ? d.AccountNames.GetValueOrDefault(l.TreasuryAccountId.Value, "—") : d.AccountName)}",
                    VoucherMethodKind.Discount => "تخفیف دریافتی از طرف حساب",
                    _ => l.Description ?? "—"
                };
                methodRows.Add(new[] { PersianNumberHelper.ToPersianDigits((idx++).ToString()), VoucherLabels.Method(l.Method), detail, PersianNumberHelper.FormatMoney(l.Amount) });
            }
        }
        else
        {
            methodRows.Add(new[] { "۱", VoucherLabels.LegacyType(p.Type), d.AccountName, PersianNumberHelper.FormatMoney(p.Amount) });
        }
        doc.Blocks.Add(BuildDataTable(new[] { "ردیف", "روش", "جزئیات", "مبلغ (ریال)" }, methodRows));

        if (d.Allocations.Count > 0)
        {
            doc.Blocks.Add(SectionHeading("فاکتورها و اسناد تسویه‌شده"));
            var aRows = d.Allocations.Select((a, i) => new[]
            {
                PersianNumberHelper.ToPersianDigits((i + 1).ToString()),
                a.TargetLabel,
                VoucherLabels.FormatJalali(a.DocumentDate),
                PersianNumberHelper.FormatMoney(a.AllocatedAmount)
            }).ToList();
            doc.Blocks.Add(BuildDataTable(new[] { "ردیف", "سند / فاکتور", "تاریخ", "مبلغ تخصیص‌یافته (ریال)" }, aRows));
        }

        doc.Blocks.Add(BuildSignatures("امضای پرداخت‌کننده / صندوقدار", "امضای گیرنده وجه", "تأیید مدیریت مالی"));
        return doc;
    }

    private static FlowDocument CreateBaseDoc() => new()
    {
        FontFamily = BankUiUtil.ResolveFont(),
        FontSize = 11.5,
        FlowDirection = FlowDirection.RightToLeft,
        PagePadding = new Thickness(32),
        Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x25, 0x38)),
    };

    private static Block BuildHeader(Company company, string title, int number, DateTime date, int? docNo, bool isCancelled, string? cancelReason)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });

        FrameworkElement logoElement;
        try
        {
            logoElement = new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Images/novinbin-logo.png")),
                Height = 46,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
        }
        catch
        {
            logoElement = new TextBlock
            {
                Text = "NovinBin",
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
        }
        Grid.SetColumn(logoElement, 0);
        grid.Children.Add(logoElement);

        var titleStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        titleStack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(company.Name) ? "NovinBin" : company.Name,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 2),
        });
        titleStack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            TextAlignment = TextAlignment.Center,
        });
        if (isCancelled)
        {
            titleStack.Children.Add(new TextBlock
            {
                Text = $"[ ابطال‌شده{(string.IsNullOrWhiteSpace(cancelReason) ? "" : $" — {cancelReason}")} ]",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0),
            });
        }
        Grid.SetColumn(titleStack, 1);
        grid.Children.Add(titleStack);

        var metaText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            LineHeight = 19,
            FontSize = 10.5,
            Text = $"شماره رسید: {PersianNumberHelper.ToPersianDigits(number.ToString())}\n"
                 + $"تاریخ: {VoucherLabels.FormatJalali(date)}\n"
                 + $"شماره سند حسابداری: {(docNo.HasValue ? PersianNumberHelper.ToPersianDigits(docNo.Value.ToString()) : "—")}",
        };
        Grid.SetColumn(metaText, 2);
        grid.Children.Add(metaText);

        var border = new Border
        {
            Child = grid,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
            BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(0, 0, 0, 8),
            Margin = new Thickness(0, 0, 0, 12),
        };
        return new BlockUIContainer(border) { Margin = new Thickness(0, 0, 0, 14) };
    }

    private static Paragraph SectionHeading(string text) => new(new Run(text))
    {
        FontSize = 12,
        FontWeight = FontWeights.Bold,
        Foreground = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)),
        Margin = new Thickness(0, 12, 0, 6),
    };

    private static Table BuildInfoTable(IEnumerable<(string Key, string Value)> pairs)
    {
        var table = new Table { CellSpacing = 0, BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)), BorderThickness = new Thickness(1) };
        table.Columns.Add(new TableColumn { Width = new GridLength(175) });
        table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var rg = new TableRowGroup();
        foreach (var (k, v) in pairs)
        {
            var r = new TableRow();
            r.Cells.Add(new TableCell(new Paragraph(new Run(k)) { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0) })
            {
                Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA)),
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderThickness = new Thickness(0, 0, 1, 1),
            });
            r.Cells.Add(new TableCell(new Paragraph(new Run(v)) { Margin = new Thickness(0) })
            {
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderThickness = new Thickness(0, 0, 0, 1),
            });
            rg.Rows.Add(r);
        }
        table.RowGroups.Add(rg);
        return table;
    }

    private static Table BuildDataTable(IReadOnlyList<string> headers, IReadOnlyList<string[]> rows)
    {
        var table = new Table { CellSpacing = 0, BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)), BorderThickness = new Thickness(1) };
        for (int i = 0; i < headers.Count; i++)
            table.Columns.Add(new TableColumn { Width = i == 0 ? new GridLength(46) : i == 2 ? new GridLength(2, GridUnitType.Star) : new GridLength(1, GridUnitType.Star) });

        var rg = new TableRowGroup();
        var hr = new TableRow { Background = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x4A)) };
        foreach (var h in headers)
            hr.Cells.Add(new TableCell(new Paragraph(new Run(h)) { Foreground = Brushes.White, FontWeight = FontWeights.Bold, Margin = new Thickness(0), TextAlignment = TextAlignment.Center }) { Padding = new Thickness(6, 6, 6, 6) });
        rg.Rows.Add(hr);

        foreach (var rowData in rows)
        {
            var r = new TableRow();
            foreach (var cell in rowData)
                r.Cells.Add(new TableCell(new Paragraph(new Run(cell)) { Margin = new Thickness(0), FontSize = 10.5 })
                {
                    Padding = new Thickness(6, 5, 6, 5),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                    BorderThickness = new Thickness(0, 0, 1, 1),
                });
            rg.Rows.Add(r);
        }
        table.RowGroups.Add(rg);
        return table;
    }

    private static Table BuildSignatures(string s1, string s2, string s3)
    {
        var t = new Table { Margin = new Thickness(0, 34, 0, 0), CellSpacing = 0 };
        t.Columns.Add(new TableColumn()); t.Columns.Add(new TableColumn()); t.Columns.Add(new TableColumn());
        var rg = new TableRowGroup();
        var r = new TableRow();
        foreach (var s in new[] { s1, s2, s3 })
        {
            r.Cells.Add(new TableCell(new Paragraph(new Run($"{s}\n\n____________________")) { TextAlignment = TextAlignment.Center, FontSize = 11 }) { Padding = new Thickness(8) });
        }
        rg.Rows.Add(r);
        t.RowGroups.Add(rg);
        return t;
    }
}
