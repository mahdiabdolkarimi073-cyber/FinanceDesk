using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.Win32;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public static class AiReportPrintHelper
{
    private static readonly SolidColorBrush BrandBlue = new(Color.FromRgb(0x17, 0x6F, 0x9F));
    private static readonly SolidColorBrush BrandTeal = new(Color.FromRgb(0x0D, 0x94, 0x88));
    private static readonly SolidColorBrush BorderGray = new(Color.FromRgb(0xCB, 0xD5, 0xE1));
    private static readonly SolidColorBrush SoftBg = new(Color.FromRgb(0xF3, 0xF6, 0xFA));
    private static readonly SolidColorBrush Muted = new(Color.FromRgb(0x47, 0x55, 0x69));

    public static void ShowPrintPreview(Window owner, Company company, AiGeneratedReport report)
    {
        var doc = BuildFlowDocument(company, report);
        var win = new Window
        {
            Owner = owner,
            Title = $"پیش‌نمایش چاپ — {report.Snapshot.ReportTitle} | NovinBin",
            Width = 1040,
            Height = 760,
            MinWidth = 780,
            MinHeight = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = BankUiUtil.ResolveFont(),
            Background = SoftBg,
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Background = Brushes.White,
            BorderBrush = BorderGray,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var barGrid = new Grid();
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        barGrid.Children.Add(new TextBlock
        {
            Text = $"{report.Snapshot.ReportTitle} — {report.Snapshot.FiscalYearTitle} (نسخه {PersianNumberHelper.ToPersianDigits(report.Version.ToString())})",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = BrandBlue,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var printBtn = new Button { Content = "چاپ / خروجی PDF", MinWidth = 140, Margin = new Thickness(0, 0, 8, 0) };
        printBtn.Click += (_, _) =>
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return;
            var printDoc = BuildFlowDocument(company, report);
            printDoc.PageWidth = dlg.PrintableAreaWidth;
            printDoc.PageHeight = dlg.PrintableAreaHeight;
            printDoc.ColumnWidth = dlg.PrintableAreaWidth;
            printDoc.PagePadding = new Thickness(28);
            dlg.PrintDocument(((IDocumentPaginatorSource)printDoc).DocumentPaginator, report.Snapshot.ReportTitle);
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        actions.Children.Add(printBtn);
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        barGrid.Children.Add(actions);
        bar.Child = barGrid;
        Grid.SetRow(bar, 0);
        root.Children.Add(bar);

        var viewer = new FlowDocumentScrollViewer
        {
            Document = doc,
            Margin = new Thickness(18, 14, 18, 14),
            Background = Brushes.White,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Grid.SetRow(viewer, 1);
        root.Children.Add(viewer);

        win.Content = root;
        win.ShowDialog();
    }

    public static string? ExportJson(Window owner, AiGeneratedReport report)
    {
        var sfd = new SaveFileDialog
        {
            Title = "ذخیره خروجی JSON گزارش هوشمند",
            Filter = "JSON Files (*.json)|*.json",
            FileName = $"NovinAI_{report.Snapshot.ReportType}_FY{report.Snapshot.FiscalYearId}_v{report.Version}.json",
        };
        if (sfd.ShowDialog(owner) != true) return null;

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(sfd.FileName, json, Encoding.UTF8);
        return sfd.FileName;
    }

    public static string? ExportCsv(Window owner, AiGeneratedReport report)
    {
        var sfd = new SaveFileDialog
        {
            Title = "ذخیره خروجی CSV (سازگار با اکسل) گزارش هوشمند",
            Filter = "CSV Files (*.csv)|*.csv",
            FileName = $"NovinAI_{report.Snapshot.ReportType}_FY{report.Snapshot.FiscalYearId}_v{report.Version}.csv",
        };
        if (sfd.ShowDialog(owner) != true) return null;

        var sb = new StringBuilder();
        sb.AppendLine("شناسه شاخص,دسته,عنوان,مقدار,واحد,دارای داده,منبع");
        foreach (var f in report.Snapshot.Facts)
        {
            sb.AppendLine(string.Join(",",
                CsvCell(f.FactId),
                CsvCell(f.Category),
                CsvCell(f.Label),
                CsvCell(f.HasData ? f.NumericValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "" : ""),
                CsvCell(f.Unit),
                CsvCell(f.HasData ? "بله" : "ندارد"),
                CsvCell(f.SourceService)));
        }
        // UTF-8 with BOM so Microsoft Excel opens Persian characters correctly
        File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return sfd.FileName;
    }

    private static string CsvCell(string? v) =>
        "\"" + (v ?? "").Replace("\"", "\"\"") + "\"";

    private static FlowDocument BuildFlowDocument(Company company, AiGeneratedReport report)
    {
        var snap = report.Snapshot;
        var doc = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = BankUiUtil.ResolveFont(),
            FontSize = 11.2,
            PagePadding = new Thickness(32),
            ColumnWidth = 9999,
            Background = Brushes.White,
        };

        // Header banner
        var hdr = new Paragraph { Margin = new Thickness(0, 0, 0, 10), BorderBrush = BrandBlue, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(0, 0, 0, 8) };
        hdr.Inlines.Add(new Run($"{company.Name}\n") { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = BrandBlue });
        hdr.Inlines.Add(new Run($"{snap.ReportTitle}\n") { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = BrandTeal });
        hdr.Inlines.Add(new Run($"سال مالی: {snap.FiscalYearTitle}   |   بازه: {snap.PeriodLabelJalali}   |   وضعیت اطلاعات: {AiReportCatalog.GetCompletenessLabel(snap.DataCompleteness)}   |   نسخه: {PersianNumberHelper.ToPersianDigits(report.Version.ToString())}")
        {
            FontSize = 10,
            Foreground = Muted,
        });
        doc.Blocks.Add(hdr);

        AddSection(doc, "خلاصه مدیریتی", report.ExecutiveSummary);
        AddBulletSection(doc, "نکات کلیدی", report.KeyHighlights);
        AddBulletSection(doc, "نکات مثبت", report.PositivePoints);
        AddBulletSection(doc, "هشدارها", report.Warnings);
        AddBulletSection(doc, "موارد غیرعادی", report.UnusualActivities);
        AddBulletSection(doc, "اطلاعات ناقص / ناموجود", snap.MissingData.Select(m => $"{m.Category}: {m.Message}").ToList());
        AddBulletSection(doc, "پیشنهادهای مدیریتی", report.Recommendations);

        if (report.AnalyzerResults is { Count: > 0 })
        {
            AddBulletSection(doc, "تحلیل‌گرهای اجراشده", report.AnalyzerResults.Select(a =>
                $"[{AnalyzerRegistry.GetStatusLabel(a.Status)}] {a.AnalyzerTitle}: {a.Summary}").ToList());
        }

        // Facts Table
        doc.Blocks.Add(new Paragraph(new Run("شاخص‌های رسمی استخراج‌شده از پایگاه داده"))
        {
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = BrandBlue,
            Margin = new Thickness(0, 12, 0, 6),
        });

        var tbl = new Table { CellSpacing = 0, BorderBrush = BorderGray, BorderThickness = new Thickness(0.6) };
        tbl.Columns.Add(new TableColumn { Width = new GridLength(110) });
        tbl.Columns.Add(new TableColumn { Width = new GridLength(195) });
        tbl.Columns.Add(new TableColumn { Width = new GridLength(140) });
        tbl.Columns.Add(new TableColumn { Width = new GridLength(120) });

        var rg = new TableRowGroup();
        var headRow = new TableRow { Background = SoftBg };
        foreach (var h in new[] { "دسته", "شاخص", "مقدار", "منبع" })
            headRow.Cells.Add(MakeCell(h, true));
        rg.Rows.Add(headRow);

        foreach (var f in snap.Facts)
        {
            var r = new TableRow();
            r.Cells.Add(MakeCell(f.Category, false));
            r.Cells.Add(MakeCell(f.Label, false));
            r.Cells.Add(MakeCell(f.FormattedValue, false));
            r.Cells.Add(MakeCell(f.SourceService, false));
            rg.Rows.Add(r);
        }
        tbl.RowGroups.Add(rg);
        doc.Blocks.Add(tbl);

        // Audit Footer
        var (jy, jm, jd) = PersianCalendarHelper.ToJalali(snap.GeneratedAtUtc.ToLocalTime());
        var foot = new Paragraph
        {
            Margin = new Thickness(0, 14, 0, 0),
            BorderBrush = BorderGray,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 6, 0, 0),
            FontSize = 9.5,
            Foreground = Muted,
        };
        foot.Inlines.Add(new Run($"نوع تحلیل: {report.AnalysisModeLabel} ({report.ExecutionScope})\n"));
        foot.Inlines.Add(new Run($"موتور تحلیل: {report.EngineName} — نسخه {report.EngineVersion} (بدون مدل زبانی و بدون اینترنت)\n"));
        foot.Inlines.Add(new Run($"شناسه Snapshot: {snap.SnapshotId}   |   تاریخ تولید: {PersianNumberHelper.ToPersianDigits($"{jy:0000}/{jm:00}/{jd:00} {snap.GeneratedAtUtc.ToLocalTime():HH:mm}")}\n"));
        foot.Inlines.Add(new Run($"منابع استفاده‌شده: {string.Join("، ", snap.DataSourcesUsed)}"));
        doc.Blocks.Add(foot);

        return doc;
    }

    private static TableCell MakeCell(string text, bool isHeader) => new(new Paragraph(new Run(text))
    {
        Margin = new Thickness(5, 4, 5, 4),
        FontWeight = isHeader ? FontWeights.Bold : FontWeights.Normal,
        FontSize = isHeader ? 10.4 : 9.8,
        Foreground = isHeader ? BrandBlue : Brushes.Black,
    })
    {
        BorderBrush = BorderGray,
        BorderThickness = new Thickness(0.4),
    };

    private static void AddSection(FlowDocument doc, string title, string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return;
        doc.Blocks.Add(new Paragraph(new Run(title)) { FontSize = 11.8, FontWeight = FontWeights.Bold, Foreground = BrandBlue, Margin = new Thickness(0, 8, 0, 3) });
        doc.Blocks.Add(new Paragraph(new Run(content)) { LineHeight = 20, Margin = new Thickness(0, 0, 0, 6) });
    }

    private static void AddBulletSection(FlowDocument doc, string title, IReadOnlyList<string> items)
    {
        if (items.Count == 0) return;
        doc.Blocks.Add(new Paragraph(new Run(title)) { FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = BrandTeal, Margin = new Thickness(0, 8, 0, 3) });
        var list = new List { Margin = new Thickness(16, 0, 0, 4), MarkerStyle = TextMarkerStyle.Disc };
        foreach (var item in items)
            list.ListItems.Add(new ListItem(new Paragraph(new Run(item)) { Margin = new Thickness(0, 1, 0, 2) }));
        doc.Blocks.Add(list);
    }
}
