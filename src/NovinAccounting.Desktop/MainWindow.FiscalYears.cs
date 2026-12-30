using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public sealed class FiscalYearHeaderOption
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public bool IsClosed { get; init; }
    public bool IsDefault { get; init; }
    public string Label { get; init; } = "";
}

public sealed class FiscalYearRowVm
{
    public required FiscalYearSummaryRow Row { get; init; }
    public int Id => Row.Id;
    public string Title => Row.Title;
    public string StartDateText => FormatJalali(Row.StartDate);
    public string EndDateText => FormatJalali(Row.EndDate);
    public string StatusLabel => Row.StatusLabel;
    public string DefaultLabel => Row.IsDefault ? "✓ جاری" : "—";
    public string DocumentCountText => PersianNumberHelper.ToPersianDigits(Row.DocumentCount.ToString());
    public string CarryForwardText => Row.CarryForwardCompleted
        ? $"انجام شده ({Row.SourceFiscalYearTitle ?? "—"})"
        : "—";
    public string TempClosedText => Row.TemporaryAccountsClosed ? "بسته شده" : "باز";
    public string LastActivityText => Row.LastActivityAt.HasValue
        ? FormatJalaliDateTime(Row.LastActivityAt.Value)
        : "—";

    public Brush StatusBg => Row.IsClosed
        ? new SolidColorBrush(Color.FromRgb(0xF7, 0xDF, 0xDF))
        : (Row.IsDefault
            ? new SolidColorBrush(Color.FromRgb(0xD9, 0xF1, 0xE8))
            : new SolidColorBrush(Color.FromRgb(0xDC, 0xEE, 0xF8)));

    public Brush StatusFg => Row.IsClosed
        ? new SolidColorBrush(Color.FromRgb(0x9E, 0x22, 0x22))
        : (Row.IsDefault
            ? new SolidColorBrush(Color.FromRgb(0x13, 0x6A, 0x43))
            : new SolidColorBrush(Color.FromRgb(0x12, 0x64, 0x8E)));

    public bool CanActivate => !Row.IsClosed && !Row.IsDefault;
    public bool CanClose => !Row.IsClosed;

    private static string FormatJalali(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    private static string FormatJalaliDateTime(DateTime dt)
    {
        var local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt;
        var (y, m, d) = PersianCalendarHelper.ToJalali(local);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00} {local:HH:mm}");
    }
}

public partial class MainWindow
{
    private FiscalYearManagementService? _fyMgmtService;
    private FiscalYearManagementService FyMgmtService => _fyMgmtService ??= new FiscalYearManagementService(App.DatabasePath);

    private bool _loadingHeaderFyCombo;
    private List<FiscalYearRowVm> _fiscalYearVms = new();

    private bool EnsureFiscalYearWritable(string actionName = "ثبت یا ویرایش اطلاعات")
    {
        if (_fiscalYear is null) return false;
        if (_fiscalYear.IsClosed)
        {
            ShowError($"سال مالی «{_fiscalYear.Title}» بسته و فقط‌خواندنی است.\nامکان {actionName} در این سال مالی وجود ندارد.");
            return false;
        }
        return true;
    }

    private void UpdateClosedFyBanner()
    {
        if (ClosedFyBanner is null || ClosedFyBannerText is null) return;
        if (_fiscalYear is not null && _fiscalYear.IsClosed)
        {
            ClosedFyBannerText.Text =
                $"حالت فقط‌خواندنی — شما در حال مشاهده سال مالی بسته «{_fiscalYear.Title}» هستید. امکان ثبت، ویرایش یا حذف اسناد و فاکتورها در این سال وجود ندارد.";
            ClosedFyBanner.Visibility = Visibility.Visible;
        }
        else
        {
            ClosedFyBanner.Visibility = Visibility.Collapsed;
        }
    }

    private void SyncHeaderFiscalYearCombo(List<FiscalYearSummaryRow> allYears)
    {
        if (HeaderFiscalYearCombo is null) return;
        _loadingHeaderFyCombo = true;
        try
        {
            var options = allYears.Select(y => new FiscalYearHeaderOption
            {
                Id = y.Id,
                Title = y.Title,
                IsClosed = y.IsClosed,
                IsDefault = y.IsDefault,
                Label = $"{y.Title} ({y.StatusLabel})",
            }).ToList();

            HeaderFiscalYearCombo.ItemsSource = options;
            if (_fiscalYear is not null)
            {
                var match = options.FirstOrDefault(o => o.Id == _fiscalYear.Id);
                if (match is not null)
                    HeaderFiscalYearCombo.SelectedItem = match;
            }
        }
        finally
        {
            _loadingHeaderFyCombo = false;
        }

        if (ReportFiscalYearCombo is not null)
        {
            var prevId = (ReportFiscalYearCombo.SelectedItem as FiscalYearHeaderOption)?.Id ?? _fiscalYear?.Id;
            var repOptions = allYears.Select(y => new FiscalYearHeaderOption
            {
                Id = y.Id,
                Title = y.Title,
                IsClosed = y.IsClosed,
                IsDefault = y.IsDefault,
                Label = $"{y.Title} ({y.StatusLabel})",
            }).ToList();
            ReportFiscalYearCombo.ItemsSource = repOptions;
            ReportFiscalYearCombo.SelectedItem = repOptions.FirstOrDefault(o => o.Id == prevId) ?? repOptions.FirstOrDefault();
        }
    }

    private async void OnHeaderFiscalYearSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingHeaderFyCombo || !_isInitialized) return;
        if (HeaderFiscalYearCombo.SelectedItem is not FiscalYearHeaderOption opt) return;
        if (_fiscalYear is not null && _fiscalYear.Id == opt.Id) return;

        var selected = await RunDbAsync(() => _fiscalYearService.GetAll().FirstOrDefault(f => f.Id == opt.Id));
        if (selected is null) return;

        _fiscalYear = selected;
        var (y, m, d) = PersianCalendarHelper.ToJalali(_fiscalYear.StartDate);
        var stateSuffix = _fiscalYear.IsClosed ? " [بسته - فقط‌خواندنی]" : (_fiscalYear.IsDefault ? " [جاری]" : " [باز]");
        FiscalYearLabel.Text = $"سال مالی: {_fiscalYear.Title} ({y:0000}/{m:00}/{d:00}){stateSuffix}";
        HeaderFiscalBadge.Text = _fiscalYear.Title;
        UpdateClosedFyBanner();

        if (ReportFiscalYearCombo?.ItemsSource is IEnumerable<FiscalYearHeaderOption> repOpts)
        {
            var match = repOpts.FirstOrDefault(o => o.Id == _fiscalYear.Id);
            if (match is not null) ReportFiscalYearCombo.SelectedItem = match;
        }

        await LoadActivePanelAsync();
    }

    private async void OnTopNavFiscalYearsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.FiscalYears, "مدیریت سال‌های مالی", PanelFiscalYears, LoadFiscalYearsPanelAsync);

    private async Task LoadFiscalYearsPanelAsync()
    {
        var summaries = await RunDbAsync(() => FyMgmtService.GetSummaries());
        if (summaries is null) return;

        _fiscalYearVms = summaries.Select(s => new FiscalYearRowVm { Row = s }).ToList();
        FiscalYearsGrid.ItemsSource = _fiscalYearVms;
        SyncHeaderFiscalYearCombo(summaries);

        var openCount = summaries.Count(s => !s.IsClosed);
        var closedCount = summaries.Count(s => s.IsClosed);
        var totalDocs = summaries.Sum(s => s.DocumentCount);
        var currentTitle = summaries.FirstOrDefault(s => s.IsDefault)?.Title ?? "—";

        FyTotalCountText.Text = PersianNumberHelper.ToPersianDigits(summaries.Count.ToString());
        FyOpenCountText.Text = PersianNumberHelper.ToPersianDigits(openCount.ToString());
        FyClosedCountText.Text = PersianNumberHelper.ToPersianDigits(closedCount.ToString());
        FyCurrentTitleText.Text = currentTitle;
        FyTotalDocsText.Text = PersianNumberHelper.ToPersianDigits(totalDocs.ToString());
    }

    private FiscalYearRowVm? GetSelectedFiscalYearVm(object? sender = null)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FiscalYearRowVm rowVm)
            return rowVm;
        return FiscalYearsGrid.SelectedItem as FiscalYearRowVm;
    }

    private async void OnFiscalYearCreateClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Dialogs.CreateFiscalYearWizardDialog(App.DatabasePath, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Result is null) return;

        var res = dlg.Result;
        if (res.FiscalYear.IsDefault)
            _fiscalYear = res.FiscalYear;

        await LoadFiscalYearAsync();
        await LoadFiscalYearsPanelAsync();
        ShowInfo($"{res.Message}\n\nمسیر پشتیبان تأییدشده:\n{res.BackupPath}");
    }

    private async void OnFiscalYearActivateClick(object sender, RoutedEventArgs e)
    {
        var vm = GetSelectedFiscalYearVm(sender);
        if (vm is null) { ShowInfo("لطفاً یک سال مالی را انتخاب کنید."); return; }
        if (vm.Row.IsClosed)
        {
            ShowError($"سال مالی «{vm.Title}» بسته است و نمی‌تواند فعال شود. ابتدا باید توسط مدیر سیستم بازگشایی گردد.");
            return;
        }
        if (MessageBox.Show(this,
                $"آیا سال مالی «{vm.Title}» به‌عنوان سال مالی جاری فعال شود؟\nاطلاعات سال‌های مالی قبلی دست‌نخورده باقی می‌ماند.",
                "تأیید فعال‌سازی سال مالی", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            var id = vm.Id;
            await Task.Run(() => FyMgmtService.ActivateFiscalYear(id, App.CurrentUsername));
            _fiscalYear = await Task.Run(() => _fiscalYearService.GetDefault());
            await LoadFiscalYearAsync();
            await LoadFiscalYearsPanelAsync();
            ShowInfo($"سال مالی «{vm.Title}» به‌عنوان سال مالی جاری فعال شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnFiscalYearCarryForwardClick(object sender, RoutedEventArgs e)
    {
        var vm = GetSelectedFiscalYearVm(sender);
        var targetId = vm?.Id ?? _fiscalYear?.Id;
        int? sourceId = null;
        if (targetId.HasValue)
        {
            sourceId = _fiscalYearVms
                .Where(y => y.Id != targetId.Value)
                .OrderByDescending(y => y.Row.EndDate)
                .Select(y => (int?)y.Id)
                .FirstOrDefault();
        }
        var dlg = new Dialogs.CarryForwardDialog(App.DatabasePath, App.CurrentUsername, sourceId, targetId) { Owner = this };
        dlg.ShowDialog();
        if (dlg.HasChanges)
        {
            await LoadFiscalYearAsync();
            await LoadFiscalYearsPanelAsync();
        }
    }

    private async void OnFiscalYearCloseClick(object sender, RoutedEventArgs e)
    {
        var vm = GetSelectedFiscalYearVm(sender);
        if (vm is null) { ShowInfo("لطفاً یک سال مالی را انتخاب کنید."); return; }
        if (vm.Row.IsClosed)
        {
            ShowInfo($"سال مالی «{vm.Title}» قبلاً بسته شده است.");
            return;
        }
        var isAdmin = await Task.Run(() => _initService.IsAdminUser(App.CurrentUsername));
        if (!isAdmin)
        {
            ShowError("فقط مدیر سیستم مجاز به بستن سال مالی است.");
            return;
        }

        var dlg = new Dialogs.CloseFiscalYearDialog(App.DatabasePath, vm.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.HasClosed)
        {
            if (_fiscalYear?.Id == vm.Id)
                _fiscalYear = await Task.Run(() => _fiscalYearService.GetAll().FirstOrDefault(f => f.Id == vm.Id));
            await LoadFiscalYearAsync();
            await LoadFiscalYearsPanelAsync();
        }
    }

    private async void OnFiscalYearDetailsClick(object sender, RoutedEventArgs e)
    {
        var vm = GetSelectedFiscalYearVm(sender);
        if (vm is null) { ShowInfo("لطفاً یک سال مالی را انتخاب کنید."); return; }
        var isAdmin = await Task.Run(() => _initService.IsAdminUser(App.CurrentUsername));
        var dlg = new Dialogs.FiscalYearDetailsDialog(App.DatabasePath, vm.Row, App.CurrentUsername, isAdmin) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.HasChanges)
        {
            await LoadFiscalYearAsync();
            await LoadFiscalYearsPanelAsync();
        }
    }

    private async void OnFiscalYearReportsClick(object sender, RoutedEventArgs e)
    {
        var vm = GetSelectedFiscalYearVm(sender);
        var targetId = vm?.Id ?? _fiscalYear?.Id;
        if (targetId is null) return;

        var selectedFy = await RunDbAsync(() => _fiscalYearService.GetAll().FirstOrDefault(f => f.Id == targetId.Value));
        if (selectedFy is not null)
        {
            _fiscalYear = selectedFy;
            UpdateClosedFyBanner();
            await LoadFiscalYearAsync();
        }

        ShowOnlyPage(PanelReports, $"گزارش‌ها — {_fiscalYear?.Title ?? ""}", NavReports);
        OnTrialBalance(sender, e);
    }

    private void OnFiscalYearCompareClick(object sender, RoutedEventArgs e)
    {
        new Dialogs.MultiYearCompareDialog(App.DatabasePath) { Owner = this }.ShowDialog();
    }

    private int GetActiveReportFiscalYearId()
    {
        if (ReportFiscalYearCombo?.SelectedItem is FiscalYearHeaderOption opt)
            return opt.Id;
        return _fiscalYear?.Id ?? 0;
    }

    private string GetActiveReportFiscalYearTitle()
    {
        if (ReportFiscalYearCombo?.SelectedItem is FiscalYearHeaderOption opt)
            return opt.Title;
        return _fiscalYear?.Title ?? "";
    }

    // =========================================================================
    //  Extended Reports (covering all 12 requested reports scoped by Fiscal Year)
    // =========================================================================

    private async void OnJournalReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetJournalReport(fyId));
        if (rows is null) return;

        var items = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                DocNo = PersianNumberHelper.ToPersianDigits(r.DocNumber.ToString()),
                r.AccountCode,
                r.AccountName,
                r.PartyLabel,
                r.Description,
                Debit = PersianNumberHelper.FormatMoney(r.Debit),
                Credit = PersianNumberHelper.FormatMoney(r.Credit),
                r.StatusLabel,
            };
        }).ToList();

        ReportTitle.Text = $"دفتر روزنامه — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("تاریخ", "Date", new DataGridLength(95)),
            ("سند", "DocNo", new DataGridLength(65)),
            ("کد", "AccountCode", new DataGridLength(72)),
            ("حساب", "AccountName", new DataGridLength(150)),
            ("طرف حساب", "PartyLabel", new DataGridLength(130)),
            ("شرح", "Description", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("بدهکار", "Debit", new DataGridLength(120)),
            ("بستانکار", "Credit", new DataGridLength(120)),
            ("وضعیت", "StatusLabel", new DataGridLength(75)));
        ReportGrid.ItemsSource = items;
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnSubsidiaryLedgerReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetSubsidiaryLedger(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"دفتر معین (تفصیلی) — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("تاریخ", "Date", new DataGridLength(95)),
            ("سند", "DocNo", new DataGridLength(65)),
            ("کد", "AccountCode", new DataGridLength(72)),
            ("نام حساب", "AccountName", new DataGridLength(145)),
            ("طرف حساب", "PartyLabel", new DataGridLength(140)),
            ("شرح", "Description", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("بدهکار", "Debit", new DataGridLength(120)),
            ("بستانکار", "Credit", new DataGridLength(120)),
            ("مانده", "Balance", new DataGridLength(125)));
        ReportGrid.ItemsSource = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                DocNo = PersianNumberHelper.ToPersianDigits(r.DocNumber.ToString()),
                r.AccountCode,
                r.AccountName,
                r.PartyLabel,
                r.Description,
                Debit = PersianNumberHelper.FormatMoney(r.Debit),
                Credit = PersianNumberHelper.FormatMoney(r.Credit),
                Balance = PersianNumberHelper.FormatMoney(r.Balance),
            };
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnPartyTurnoverReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetPartyTurnoverReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گردش حساب اشخاص — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("نوع", "Kind", new DataGridLength(105)),
            ("کد", "Code", new DataGridLength(90)),
            ("نام شخص", "Name", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("تعداد سند", "DocCount", new DataGridLength(90)),
            ("بدهکار", "Debit", new DataGridLength(140)),
            ("بستانکار", "Credit", new DataGridLength(140)),
            ("مانده خالص", "NetBalance", new DataGridLength(145)));
        ReportGrid.ItemsSource = rows.Select(r => new
        {
            r.Kind,
            r.Code,
            r.Name,
            DocCount = PersianNumberHelper.ToPersianDigits(r.DocumentCount.ToString()),
            Debit = PersianNumberHelper.FormatMoney(r.Debit),
            Credit = PersianNumberHelper.FormatMoney(r.Credit),
            NetBalance = PersianNumberHelper.FormatMoney(r.NetBalance),
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnSalesReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetSalesReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گزارش فروش — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("شماره فاکتور", "No", new DataGridLength(95)),
            ("تاریخ", "Date", new DataGridLength(100)),
            ("مشتری", "PartyName", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("وضعیت", "StatusLabel", new DataGridLength(85)),
            ("جمع ناخالص", "Gross", new DataGridLength(130)),
            ("تخفیف", "Discount", new DataGridLength(110)),
            ("مالیات", "Tax", new DataGridLength(110)),
            ("مبلغ نهایی", "FinalTotal", new DataGridLength(135)));
        ReportGrid.ItemsSource = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                No = PersianNumberHelper.ToPersianDigits(r.InvoiceNumber.ToString()),
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                r.PartyName,
                r.StatusLabel,
                Gross = PersianNumberHelper.FormatMoney(r.GrossTotal),
                Discount = PersianNumberHelper.FormatMoney(r.Discount),
                Tax = PersianNumberHelper.FormatMoney(r.Tax),
                FinalTotal = PersianNumberHelper.FormatMoney(r.FinalTotal),
            };
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnPurchaseReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetPurchaseReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گزارش خرید — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("شماره فاکتور", "No", new DataGridLength(95)),
            ("تاریخ", "Date", new DataGridLength(100)),
            ("تأمین‌کننده", "PartyName", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("وضعیت", "StatusLabel", new DataGridLength(85)),
            ("جمع ناخالص", "Gross", new DataGridLength(130)),
            ("تخفیف", "Discount", new DataGridLength(110)),
            ("مالیات", "Tax", new DataGridLength(110)),
            ("مبلغ نهایی", "FinalTotal", new DataGridLength(135)));
        ReportGrid.ItemsSource = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                No = PersianNumberHelper.ToPersianDigits(r.InvoiceNumber.ToString()),
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                r.PartyName,
                r.StatusLabel,
                Gross = PersianNumberHelper.FormatMoney(r.GrossTotal),
                Discount = PersianNumberHelper.FormatMoney(r.Discount),
                Tax = PersianNumberHelper.FormatMoney(r.Tax),
                FinalTotal = PersianNumberHelper.FormatMoney(r.FinalTotal),
            };
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnReceiptsPaymentsReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetReceiptsPaymentsReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گزارش دریافت و پرداخت — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("نوع", "Kind", new DataGridLength(80)),
            ("شماره", "No", new DataGridLength(75)),
            ("تاریخ", "Date", new DataGridLength(95)),
            ("حساب خزانه", "AccountName", new DataGridLength(145)),
            ("طرف حساب", "PartyName", new DataGridLength(145)),
            ("روش", "PaymentType", new DataGridLength(110)),
            ("مبلغ (ریال)", "Amount", new DataGridLength(130)),
            ("شرح", "Description", new DataGridLength(1, DataGridLengthUnitType.Star)));
        ReportGrid.ItemsSource = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                r.Kind,
                No = PersianNumberHelper.ToPersianDigits(r.Number.ToString()),
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                r.AccountName,
                r.PartyName,
                r.PaymentType,
                Amount = PersianNumberHelper.FormatMoney(r.Amount),
                r.Description,
            };
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnTreasuryReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetTreasuryReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گزارش بانک و صندوق — {GetActiveReportFiscalYearTitle()}";
        SetReportColumns(
            ("کد", "LedgerCode", new DataGridLength(85)),
            ("نام حساب", "AccountName", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("نوع", "AccountType", new DataGridLength(85)),
            ("اول دوره", "Opening", new DataGridLength(135)),
            ("گردش بدهکار", "Debit", new DataGridLength(135)),
            ("گردش بستانکار", "Credit", new DataGridLength(135)),
            ("مانده پایان", "Closing", new DataGridLength(140)));
        ReportGrid.ItemsSource = rows.Select(r => new
        {
            r.LedgerCode,
            r.AccountName,
            r.AccountType,
            Opening = PersianNumberHelper.FormatMoney(r.OpeningBalance),
            Debit = PersianNumberHelper.FormatMoney(r.TotalDebit),
            Credit = PersianNumberHelper.FormatMoney(r.TotalCredit),
            Closing = PersianNumberHelper.FormatMoney(r.ClosingBalance),
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }

    private async void OnInventoryReport(object sender, RoutedEventArgs e)
    {
        var fyId = GetActiveReportFiscalYearId();
        if (fyId <= 0) return;
        var rows = await RunDbAsync(() => FyMgmtService.GetInventoryReport(fyId));
        if (rows is null) return;

        ReportTitle.Text = $"گزارش موجودی کالا (تا پایان {GetActiveReportFiscalYearTitle()})";
        SetReportColumns(
            ("کد کالا", "Code", new DataGridLength(90)),
            ("نام کالا", "Name", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("واحد", "UnitName", new DataGridLength(75)),
            ("موجودی", "Qty", new DataGridLength(95)),
            ("بهای میانگین", "AvgCost", new DataGridLength(130)),
            ("ارزش موجودی (ریال)", "Value", new DataGridLength(150)));
        ReportGrid.ItemsSource = rows.Select(r => new
        {
            r.Code,
            r.Name,
            r.UnitName,
            Qty = PersianNumberHelper.ToPersianDigits(r.Quantity.ToString("N2")),
            AvgCost = PersianNumberHelper.FormatMoney(r.AverageCost),
            Value = PersianNumberHelper.FormatMoney(r.StockValue),
        }).ToList();
        ShowOnlyPage(PanelReports, ReportTitle.Text, NavReports);
    }
}
