using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class AiReportHistoryDialog : Window
{
    public AiGeneratedReport? SelectedReport { get; private set; }

    public AiReportHistoryDialog(AiReportHistoryStore store, int? fiscalYearId)
    {
        var items = store.ListReports(fiscalYearId);

        Title = "تاریخچه نسخه‌های گزارش هوشمند | NovinBin";
        Width = 900;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = FyUi.HeaderBar(
            "تاریخچه نسخه‌های گزارش هوشمند",
            "هر بار تولید گزارش، نسخه جدیدی ذخیره می‌شود و نسخه‌های قبلی بدون اجازه کاربر بازنویسی یا حذف نمی‌شوند.");
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            RowHeight = 32,
            Margin = new Thickness(14, 10, 14, 8),
        };
        grid.Columns.Add(BankUiUtil.Col("نسخه", "VersionText", 62, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("نوع گزارش", "ReportTitle", 165, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("سال مالی", "FiscalYearTitle", 115, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("بازه شمسی", "PeriodLabelJalali", 150, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("وضعیت داده", "CompletenessText", 105, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("نوع تحلیل", "AnalysisModeLabel", 180, isStar: true, readOnly: true));
        grid.Columns.Add(BankUiUtil.Col("زمان تولید", "GeneratedAtText", 130, readOnly: true));

        var rows = items.Select(r => new HistoryRow(
            r.FilePath,
            PersianNumberHelper.ToPersianDigits($"v{r.Version}"),
            r.ReportTitle,
            r.FiscalYearTitle,
            r.PeriodLabelJalali,
            AiReportCatalog.GetCompletenessLabel(r.DataCompleteness),
            r.AnalysisModeLabel,
            FyUi.JalaliDateTime(r.GeneratedAtUtc))).ToList();
        grid.ItemsSource = rows;
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 10, 14, 10),
        };
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var openBtn = new Button { Content = "باز کردن نسخه انتخاب‌شده", Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 0, 8, 0) };
        openBtn.Click += (_, _) =>
        {
            if (grid.SelectedItem is not HistoryRow row)
            {
                MessageBox.Show(this, "لطفاً یک نسخه از جدول را انتخاب کنید.", "توجه", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            SelectedReport = store.LoadReport(row.FilePath);
            if (SelectedReport is not null) DialogResult = true;
        };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, Padding = new Thickness(14, 6, 14, 6), Style = BankUiUtil.TryStyle("SecondaryButton") };
        btns.Children.Add(openBtn);
        btns.Children.Add(closeBtn);
        footer.Child = btns;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
    }

    private sealed record HistoryRow(
        string FilePath,
        string VersionText,
        string ReportTitle,
        string FiscalYearTitle,
        string PeriodLabelJalali,
        string CompletenessText,
        string AnalysisModeLabel,
        string GeneratedAtText);
}
