using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public partial class MainWindow : Window
{
    private readonly FiscalYearService _fiscalYearService;
    private readonly CompanyService _companyService;
    private readonly AccountService _accountService;
    private readonly AccountingDocumentService _documentService;
    private readonly DashboardService _dashboardService;
    private readonly CustomerSupplierService _customerSupplierService;
    private readonly SalesService _salesService;
    private readonly PurchaseService _purchaseService;
    private readonly TreasuryService _treasuryService;
    private readonly InventoryItemService _inventoryService;
    private readonly ExpenseIncomeService _expenseIncomeService;
    private readonly CheckService _checkService;
    private readonly ReportService _reportService;
    private readonly DatabaseInitializationService _initService;

    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private bool _isInitialized;
    private FiscalYear? _fiscalYear;
    private List<TreasuryAccount> _treasuryAccounts = new();

    public MainWindow()
    {
        InitializeComponent();
        _fiscalYearService = new FiscalYearService(App.DatabasePath);
        _companyService = new CompanyService(App.DatabasePath);
        _accountService = new AccountService(App.DatabasePath);
        _documentService = new AccountingDocumentService(App.DatabasePath);
        _dashboardService = new DashboardService(App.DatabasePath);
        _customerSupplierService = new CustomerSupplierService(App.DatabasePath);
        _salesService = new SalesService(App.DatabasePath);
        _purchaseService = new PurchaseService(App.DatabasePath);
        _treasuryService = new TreasuryService(App.DatabasePath);
        _inventoryService = new InventoryItemService(App.DatabasePath);
        _expenseIncomeService = new ExpenseIncomeService(App.DatabasePath);
        _checkService = new CheckService(App.DatabasePath);
        _reportService = new ReportService(App.DatabasePath);
        _initService = new DatabaseInitializationService(App.DatabasePath);

        CurrentUserLabel.Text = $"کاربر: {App.CurrentUsername}";
        SettingsDbPath.Text = App.DatabasePath;

        Loaded += OnLoaded;
        Closed += (_, _) => _loadGate.Dispose();
        foreach (var rb in AllNavButtons())
            rb.Checked += NavChanged;
    }

    private RadioButton[] AllNavButtons() => new[]
    {
        NavDashboard, NavDocuments, NavAccounts, NavCustomers, NavSuppliers,
        NavSales, NavPurchases, NavTreasury, NavChecks, NavInventory,
        NavExpenses, NavReports, NavSettings,
    };

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_isInitialized) return;
        _isInitialized = true;

        try
        {
            await EnsureCompanyConfiguredAsync();
            await LoadFiscalYearAsync();
            await LoadActivePanelAsync();
        }
        catch (Exception ex)
        {
            App.LogException("MainWindow.OnLoaded", ex);
            ShowError("خطا در بارگذاری اولیه: " + ex.Message);
        }
    }

    private async Task<T?> RunDbAsync<T>(Func<T> work, bool useGate = true)
    {
        if (useGate && !await _loadGate.WaitAsync(0))
            return default;

        SetBusy(true);
        try
        {
            return await Task.Run(work);
        }
        catch (Exception ex)
        {
            App.LogException("DatabaseOperation", ex);
            ShowError(ex.Message);
            return default;
        }
        finally
        {
            SetBusy(false);
            if (useGate)
                _loadGate.Release();
        }
    }

    private async Task<bool> RunDbAsync(Action work)
    {
        return await RunDbAsync(() => { work(); return true; }, useGate: false);
    }

    private void SetBusy(bool busy)
    {
        LoadingBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.IsEnabled = !busy;
    }

    private async Task EnsureCompanyConfiguredAsync()
    {
        var company = await Task.Run(() => _companyService.GetCompany());
        CompanyNameLabel.Text = company.Name;
        if (company.IsConfigured) return;

        var dlg = new Dialogs.SetupWizard { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            var existingFy = await Task.Run(() => _fiscalYearService.GetDefault());
            await Task.Run(() =>
            {
                _companyService.SaveCompany(dlg.CompanyName, dlg.EconomicCode, dlg.NationalId, dlg.Address, dlg.Phone, dlg.Capital);
                if (existingFy is null)
                {
                    var start = PersianCalendarHelper.ToGregorian(dlg.JYear, 1, 1);
                    var end = PersianCalendarHelper.EndOfJalaliYear(dlg.JYear);
                    _fiscalYear = _fiscalYearService.Create($"سال مالی {dlg.JYear}", start, end, true, dlg.OpeningCash);
                }
                else
                {
                    _fiscalYear = existingFy;
                }
            });
            CompanyNameLabel.Text = dlg.CompanyName;
        }
        else
        {
            _fiscalYear = await Task.Run(() => _fiscalYearService.GetDefault());
        }
    }

    private async Task LoadFiscalYearAsync()
    {
        var result = await Task.Run(() =>
        {
            var company = _companyService.GetCompany();
            var fy = _fiscalYear ?? _fiscalYearService.GetDefault();
            if (fy is null)
            {
                var currentJYear = PersianCalendarHelper.ToJalali(DateTime.Today).Year;
                var start = PersianCalendarHelper.StartOfJalaliYear(currentJYear);
                var end = PersianCalendarHelper.EndOfJalaliYear(currentJYear);
                fy = _fiscalYearService.Create($"سال مالی {currentJYear}", start, end, true, 0m);
            }
            var treasury = _treasuryService.GetAccounts();
            return (company, fy, treasury);
        });

        _fiscalYear = result.fy;
        _treasuryAccounts = result.treasury;
        CompanyNameLabel.Text = result.company.Name;

        var (y, m, d) = PersianCalendarHelper.ToJalali(_fiscalYear.StartDate);
        FiscalYearLabel.Text = $"سال مالی: {_fiscalYear.Title} ({y:0000}/{m:00}/{d:00})";
        HeaderFiscalBadge.Text = _fiscalYear.Title;
    }

    private async void NavChanged(object sender, RoutedEventArgs e)
    {
        if (PanelDashboard is null) return;
        PanelDashboard.Visibility = NavDashboard.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelDocuments.Visibility = NavDocuments.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelAccounts.Visibility = NavAccounts.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelCustomers.Visibility = NavCustomers.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSuppliers.Visibility = NavSuppliers.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSales.Visibility = NavSales.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelPurchases.Visibility = NavPurchases.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelTreasury.Visibility = NavTreasury.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelChecks.Visibility = NavChecks.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelInventory.Visibility = NavInventory.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelExpenses.Visibility = NavExpenses.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelReports.Visibility = NavReports.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSettings.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        PageTitleText.Text = sender is RadioButton rb ? rb.Content?.ToString() ?? "حسابداری نوین" : "حسابداری نوین";

        if (_isInitialized)
            await LoadActivePanelAsync();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadFiscalYearAsync();
            await LoadActivePanelAsync();
        }
        catch (Exception ex)
        {
            App.LogException("MainWindow.OnRefreshClick", ex);
            ShowError("خطا در بروزرسانی اطلاعات: " + ex.Message);
        }
    }

    private async Task LoadActivePanelAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;

        if (NavDashboard.IsChecked == true)
            await LoadDashboardAsync(fyId);
        else if (NavDocuments.IsChecked == true)
            await LoadDocumentsAsync(fyId);
        else if (NavAccounts.IsChecked == true)
            await LoadAccountsAsync(fyId);
        else if (NavCustomers.IsChecked == true)
            await LoadCustomersAsync();
        else if (NavSuppliers.IsChecked == true)
            await LoadSuppliersAsync();
        else if (NavSales.IsChecked == true)
            await LoadSalesAsync(fyId);
        else if (NavPurchases.IsChecked == true)
            await LoadPurchasesAsync(fyId);
        else if (NavTreasury.IsChecked == true)
            await LoadTreasuryAsync(fyId);
        else if (NavChecks.IsChecked == true)
            await LoadChecksAsync(fyId);
        else if (NavInventory.IsChecked == true)
            await LoadProductsAsync();
        else if (NavExpenses.IsChecked == true)
            await LoadExpensesAndIncomesAsync(fyId);
        else if (NavSettings.IsChecked == true)
            await LoadSettingsAsync();
    }

    private async Task LoadDashboardAsync(int fyId)
    {
        var data = await RunDbAsync(() => _dashboardService.Get(fyId));
        if (data is null) return;

        CardCash.Text = PersianNumberHelper.FormatMoneyRial(data.CashBalance);
        CardBank.Text = PersianNumberHelper.FormatMoneyRial(data.BankBalance);
        CardReceivable.Text = PersianNumberHelper.FormatMoneyRial(data.AccountsReceivable);
        CardPayable.Text = PersianNumberHelper.FormatMoneyRial(data.AccountsPayable);
        CardSales.Text = PersianNumberHelper.FormatMoneyRial(data.TotalSales);
        CardPurchases.Text = PersianNumberHelper.FormatMoneyRial(data.TotalPurchases);
        CardExpenses.Text = PersianNumberHelper.FormatMoneyRial(data.OperatingExpenses);
        CardProfit.Text = PersianNumberHelper.FormatMoneyRial(data.NetProfit);
        CardInventory.Text = PersianNumberHelper.FormatMoneyRial(data.InventoryValue);
        CardChecks.Text = data.OutstandingChecks.ToString("N0");
        RecentDocsGrid.ItemsSource = data.RecentDocuments;

        BuildBarChart(PerformanceChartHost, new[]
        {
            ("کل فروش", data.TotalSales, (Brush)FindResource("SuccessBrush")),
            ("بهای تمام‌شده", data.TotalPurchases, (Brush)FindResource("NavyBrush")),
            ("هزینه‌های عملیاتی", data.OperatingExpenses, (Brush)FindResource("DangerBrush")),
            ("سود خالص", data.NetProfit, (Brush)FindResource(data.NetProfit >= 0 ? "TurquoiseBrush" : "DangerBrush")),
        });

        BuildBarChart(LiquidityChartHost, new[]
        {
            ("موجودی صندوق", data.CashBalance, (Brush)FindResource("TurquoiseBrush")),
            ("موجودی بانک", data.BankBalance, (Brush)FindResource("InfoBrush")),
            ("مطالبات", data.AccountsReceivable, (Brush)FindResource("WarningBrush")),
            ("بدهی‌ها", data.AccountsPayable, (Brush)FindResource("DangerBrush")),
        });
    }

    private void BuildBarChart(StackPanel host, (string Label, decimal Value, Brush Color)[] items)
    {
        host.Children.Clear();
        var max = items.Select(i => Math.Abs(i.Value)).DefaultIfEmpty(0m).Max();
        if (max <= 0m) max = 1m;

        foreach (var (label, value, brush) in items)
        {
            var ratio = (double)Math.Min(1m, Math.Abs(value) / max);
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };

            var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lbl = new TextBlock { Text = label, FontSize = 12, Foreground = (Brush)FindResource("TextBrush") };
            var val = new TextBlock
            {
                Text = PersianNumberHelper.FormatMoneyRial(value),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("NavyBrush"),
            };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            header.Children.Add(lbl);
            header.Children.Add(val);

            var track = new Grid { Height = 10 };
            track.Children.Add(new Border
            {
                Background = (Brush)FindResource("SurfaceAltBrush"),
                CornerRadius = new CornerRadius(5),
            });

            if (ratio > 0.005)
            {
                var fillGrid = new Grid();
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ratio, GridUnitType.Star) });
                var bar = new Border { Background = brush, CornerRadius = new CornerRadius(5) };
                Grid.SetColumn(bar, 0);
                fillGrid.Children.Add(bar);
                track.Children.Add(fillGrid);
            }

            row.Children.Add(header);
            row.Children.Add(track);
            host.Children.Add(row);
        }
    }

    private async Task LoadDocumentsAsync(int fyId)
    {
        var docs = await RunDbAsync(() => _documentService.GetAll(fyId));
        if (docs is null) return;
        DocsGrid.ItemsSource = docs.Select(d => new
        {
            d.Id, d.DocumentNumber, d.Date, d.Description,
            Status = d.Status switch
            {
                DocumentStatus.Posted => "ثبت شده",
                DocumentStatus.Reversed => "برگشتی",
                _ => "پیش‌نویس",
            },
            d.TotalDebit, d.TotalCredit,
        }).ToList();
    }

    private async Task LoadAccountsAsync(int fyId)
    {
        var list = await RunDbAsync(() => _accountService.GetAll(fyId));
        if (list is null) return;
        AccountsGrid.ItemsSource = list.Select(a => new
        {
            a.Code, a.Name,
            Type = a.Type switch
            {
                AccountType.Asset => "دارایی",
                AccountType.Liability => "بدهی",
                AccountType.Equity => "حقوق صاحبان سهام",
                AccountType.Revenue => "درآمد",
                _ => "هزینه",
            },
            a.IsGroup,
        }).ToList();
    }

    private async Task LoadCustomersAsync()
    {
        var list = await RunDbAsync(() => _customerSupplierService.GetCustomers());
        if (list is not null) CustomersGrid.ItemsSource = list;
    }

    private async Task LoadSuppliersAsync()
    {
        var list = await RunDbAsync(() => _customerSupplierService.GetSuppliers());
        if (list is not null) SuppliersGrid.ItemsSource = list;
    }

    private async Task LoadSalesAsync(int fyId)
    {
        var list = await RunDbAsync(() => _salesService.GetAll(fyId));
        if (list is null) return;
        SalesGrid.ItemsSource = list.Select(s => new
        {
            s.Id, s.InvoiceNumber, s.Date, Customer = s.Customer.Name,
            Type = s.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
            Status = s.Status == InvoiceStatus.Confirmed ? "تایید شده" : "لغو شده",
            s.Total,
        }).ToList();
    }

    private async Task LoadPurchasesAsync(int fyId)
    {
        var list = await RunDbAsync(() => _purchaseService.GetAll(fyId));
        if (list is null) return;
        PurchasesGrid.ItemsSource = list.Select(p => new
        {
            p.InvoiceNumber, p.Date, Supplier = p.Supplier.Name,
            Type = p.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
            p.Total,
        }).ToList();
    }

    private async Task LoadTreasuryAsync(int fyId)
    {
        var data = await RunDbAsync(() =>
        {
            var accounts = _treasuryService.GetAccounts();
            var withBalances = _treasuryService.GetAccountsWithBalances(fyId);
            var receipts = _treasuryService.GetReceipts(fyId);
            var payments = _treasuryService.GetPayments(fyId);
            return (accounts, withBalances, receipts, payments);
        });
        if (data.accounts is null) return;

        _treasuryAccounts = data.accounts;
        TreasuryGrid.ItemsSource = data.withBalances.Select(x => new
        {
            x.Account.Name,
            Type = x.Account.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک",
            x.Account.OpeningBalance,
            CurrentBalance = x.Balance,
        }).ToList();
        ReceiptsGrid.ItemsSource = data.receipts.Select(r => new
        {
            r.ReceiptNumber, r.Date, AccountName = r.TreasuryAccount.Name, r.Description, r.Amount,
        }).ToList();
        PaymentsGrid.ItemsSource = data.payments.Select(p => new
        {
            p.PaymentNumber, p.Date, AccountName = p.TreasuryAccount.Name, p.Description, p.Amount,
        }).ToList();
    }

    private async Task LoadChecksAsync(int fyId)
    {
        var list = await RunDbAsync(() => _checkService.GetAll(fyId));
        if (list is null) return;
        ChecksGrid.ItemsSource = list.Select(c => new
        {
            c.CheckNumber, Bank = c.BankName ?? "-", c.Amount, c.DueDate,
            Type = c.Type == CheckType.Received ? "دریافتی" : "پرداختنی",
            Status = c.Status switch
            {
                CheckStatus.InHand => "در جریان",
                CheckStatus.Deposited => "واریز شده",
                CheckStatus.Cleared => "وصول شده",
                CheckStatus.Returned => "برگشتی",
                _ => "-",
            },
        }).ToList();
    }

    private async Task LoadProductsAsync()
    {
        var list = await RunDbAsync(() => _inventoryService.GetProductsWithStock());
        if (list is null) return;
        ProductsGrid.ItemsSource = list.Select(x => new
        {
            x.Product.Code, x.Product.Name, x.Product.UnitName, Stock = x.Stock,
            x.Product.SalesPrice, x.Product.AverageCost, x.Product.MinimumStock,
        }).ToList();
    }

    private async Task LoadExpensesAndIncomesAsync(int fyId)
    {
        var data = await RunDbAsync(() => (
            Expenses: _expenseIncomeService.GetExpenses(fyId),
            Incomes: _expenseIncomeService.GetIncomes(fyId)
        ));
        if (data.Expenses is null) return;

        ExpensesGrid.ItemsSource = data.Expenses.Select(e => new
        {
            e.ExpenseNumber, e.Date, CategoryName = e.Category.Name, e.Description, e.Amount,
        }).ToList();
        IncomesGrid.ItemsSource = data.Incomes.Select(i => new
        {
            i.IncomeNumber, i.Date, CategoryName = i.Category.Name, i.Description, i.Amount,
        }).ToList();
    }

    private async Task LoadSettingsAsync()
    {
        var company = await RunDbAsync(() => _companyService.GetCompany());
        if (company is null) return;
        SettingsCompanyName.Text = company.Name;
        SettingsEconomicCode.Text = company.EconomicCode ?? "";
        SettingsNationalId.Text = company.NationalId ?? "";
        SettingsPhone.Text = company.Phone ?? "";
        SettingsAddress.Text = company.Address ?? "";
        SettingsCapital.Text = company.Capital.ToString("0");
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);

    private void ShowInfo(string message) =>
        MessageBox.Show(this, message, "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);

    // --- Document handlers ---

    private async void OnNewDocument(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var accounts = await Task.Run(() => _accountService.GetAll(_fiscalYear.Id));
        var dlg = new Dialogs.JournalEntryDialog(accounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var lines = dlg.GetLines();
            var docDate = dlg.DocumentDate;
            var desc = dlg.Description;
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _documentService.CreateManual(fyId, docDate, desc, lines));
            await LoadActivePanelAsync();
            ShowInfo("سند با موفقیت ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnReverseDocument(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (DocsGrid.SelectedItem is not { } row) { ShowInfo("یک سند را انتخاب کنید."); return; }
        var idProp = row.GetType().GetProperty("Id");
        var docId = (int)idProp!.GetValue(row)!;
        try
        {
            await Task.Run(() => _documentService.Reverse(docId, DateTime.Today));
            await LoadActivePanelAsync();
            ShowInfo("سند برگشتی ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnTrialBalance(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await RunDbAsync(() => _documentService.GetTrialBalance(fyId));
        if (rows is null) return;
        ReportTitle.Text = "تراز آزمایشی";
        ReportColA.Header = "کد حساب";
        ReportColB.Header = "نام حساب";
        ReportColC.Header = "مانده (بدهکار - بستانکار)";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.AccountCode, B = r.AccountName, C = PersianNumberHelper.FormatMoney(r.BalanceDebit - r.BalanceCredit) }).ToList();
        NavReports.IsChecked = true;
    }

    private async void OnAddAccount(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.AccountDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var acc = new Account
            {
                Code = dlg.AccountCode, Name = dlg.AccountName, Type = dlg.AccountType,
                IsGroup = dlg.IsGroup, FiscalYearId = fyId,
            };
            await Task.Run(() => _accountService.Add(acc));
            await LoadAccountsAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAddCustomer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.CustomerDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var (code, name, phone, address, creditLimit) = (dlg.Code, dlg.Name, dlg.Phone, dlg.Address, dlg.CreditLimit);
            await Task.Run(() => _customerSupplierService.AddCustomer(fyId, code, name, phone, address, creditLimit));
            await LoadCustomersAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAddSupplier(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.SupplierDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var (code, name, phone, address) = (dlg.Code, dlg.Name, dlg.Phone, dlg.Address);
            await Task.Run(() => _customerSupplierService.AddSupplier(fyId, code, name, phone, address));
            await LoadSuppliersAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var data = await Task.Run(() => (
            Customers: _customerSupplierService.GetCustomers(),
            Products: _inventoryService.GetProducts(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Customers.Count == 0) { ShowError("ابتدا یک مشتری ثبت کنید."); return; }
        if (data.Products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        _treasuryAccounts = data.Treasury;
        var dlg = new Dialogs.SalesInvoiceDialog(data.Customers, data.Products, data.Treasury) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var items = dlg.GetItems();
            await Task.Run(() => _salesService.Create(fyId, dlg.InvoiceDate, dlg.CustomerId, dlg.InvoiceType,
                dlg.CashAccountId, items, dlg.Discount, dlg.TaxRate, dlg.Shipping));
            await LoadSalesAsync(fyId);
            ShowInfo("فاکتور فروش و سند حسابداری آن ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (SalesGrid.SelectedItem is not { } row) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var idProp = row.GetType().GetProperty("Id");
        var invoiceId = (int)idProp!.GetValue(row)!;
        if (MessageBox.Show(this, "آیا از لغو این فاکتور و ثبت سند برگشتی اطمینان دارید؟", "تایید لغو",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await Task.Run(() => _salesService.Cancel(invoiceId));
            await LoadSalesAsync(_fiscalYear.Id);
            ShowInfo("فاکتور فروش لغو شد و سند برگشتی ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var data = await Task.Run(() => (
            Suppliers: _customerSupplierService.GetSuppliers(),
            Products: _inventoryService.GetProducts(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Suppliers.Count == 0) { ShowError("ابتدا یک تامین‌کننده ثبت کنید."); return; }
        if (data.Products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        _treasuryAccounts = data.Treasury;
        var dlg = new Dialogs.PurchaseInvoiceDialog(data.Suppliers, data.Products, data.Treasury) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var items = dlg.GetItems();
            await Task.Run(() => _purchaseService.Create(fyId, dlg.InvoiceDate, dlg.SupplierId, dlg.InvoiceType,
                dlg.CashAccountId, items, dlg.Shipping));
            await LoadPurchasesAsync(fyId);
            ShowInfo("فاکتور خرید و سند حسابداری آن ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewReceipt(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.ReceiptDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _treasuryService.CreateGeneralReceipt(fyId, dlg.Date, dlg.AccountId, dlg.Amount, ReceiptPaymentType.Cash, dlg.Description, null));
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewPayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PaymentDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _treasuryService.CreateGeneralPayment(fyId, dlg.Date, dlg.AccountId, dlg.Amount, ReceiptPaymentType.Cash, dlg.Description, null));
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewTransfer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.TransferDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _treasuryService.Transfer(fyId, dlg.Date, dlg.FromAccountId, dlg.ToAccountId, dlg.Amount, dlg.Description));
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewReceivedCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var customers = await Task.Run(() => _customerSupplierService.GetCustomers());
        if (customers.Count == 0) { ShowError("ابتدا یک مشتری ثبت کنید."); return; }
        var dlg = new Dialogs.ReceivedCheckDialog(customers) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _checkService.CreateReceived(fyId, dlg.IssueDate, dlg.DueDate, dlg.CheckNumber, dlg.BankName, dlg.Amount, dlg.CustomerId, dlg.Description));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewPayableCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var suppliers = await Task.Run(() => _customerSupplierService.GetSuppliers());
        if (suppliers.Count == 0) { ShowError("ابتدا یک تامین‌کننده ثبت کنید."); return; }
        var dlg = new Dialogs.PayableCheckDialog(suppliers) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _checkService.CreatePayable(fyId, dlg.IssueDate, dlg.DueDate, dlg.CheckNumber, dlg.BankName, dlg.Amount, dlg.SupplierId, dlg.Description));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnDepositCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var checks = await Task.Run(() => _checkService.GetAll(fyId).Where(c => c.Type == CheckType.Received && c.Status == CheckStatus.InHand).ToList());
        if (checks.Count == 0) { ShowInfo("چک دریافتی در جریانی وجود ندارد."); return; }
        var dlg = new Dialogs.DepositCheckDialog(checks, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _checkService.Deposit(dlg.CheckId, dlg.AccountId));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnClearCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var checks = await Task.Run(() => _checkService.GetAll(fyId).Where(c => c.Status is CheckStatus.Deposited or CheckStatus.InHand).ToList());
        if (checks.Count == 0) { ShowInfo("چکی برای وصول وجود ندارد."); return; }
        var dlg = new Dialogs.PickCheckDialog(checks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _checkService.MarkCleared(dlg.CheckId));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnReturnCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var checks = await Task.Run(() => _checkService.GetAll(fyId).Where(c => c.Type == CheckType.Received && c.Status is CheckStatus.InHand or CheckStatus.Deposited).ToList());
        if (checks.Count == 0) { ShowInfo("چک دریافتی قابل برگشت وجود ندارد."); return; }
        var dlg = new Dialogs.PickCheckDialog(checks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _checkService.MarkReturned(dlg.CheckId));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAddProduct(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var categories = await Task.Run(() => _inventoryService.GetCategories());
        var dlg = new Dialogs.ProductDialog(categories) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _inventoryService.AddProduct(fyId, dlg.Code, dlg.Name, dlg.Barcode, dlg.CategoryId, dlg.UnitName, dlg.SalesPrice, dlg.MinimumStock));
            await LoadProductsAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAdjustStock(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var products = await Task.Run(() => _inventoryService.GetProducts());
        if (products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        var dlg = new Dialogs.StockAdjustmentDialog(products) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            await Task.Run(() => _inventoryService.StockAdjustment(fyId, dlg.Date, dlg.ProductId, dlg.Quantity, dlg.UnitCost, dlg.IsReceipt, dlg.Description));
            await LoadProductsAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewExpense(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var categories = await Task.Run(() => _expenseIncomeService.GetExpenseCategories());
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.ExpenseCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            await Task.Run(() => _expenseIncomeService.AddExpenseCategory(fyId, dlgCat.Name));
            categories = await Task.Run(() => _expenseIncomeService.GetExpenseCategories());
        }
        var dlg = new Dialogs.ExpenseDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _expenseIncomeService.CreateExpense(fyId, dlg.Date, dlg.CategoryId, dlg.AccountId, dlg.Amount, dlg.Description));
            await LoadExpensesAndIncomesAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewIncome(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var categories = await Task.Run(() => _expenseIncomeService.GetIncomeCategories());
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.IncomeCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            await Task.Run(() => _expenseIncomeService.AddIncomeCategory(fyId, dlgCat.Name));
            categories = await Task.Run(() => _expenseIncomeService.GetIncomeCategories());
        }
        var dlg = new Dialogs.IncomeDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _expenseIncomeService.CreateIncome(fyId, dlg.Date, dlg.CategoryId, dlg.AccountId, dlg.Amount, dlg.Description));
            await LoadExpensesAndIncomesAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnGeneralLedger(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var accounts = await Task.Run(() => _accountService.GetAll(fyId));
        var dlg = new Dialogs.AccountPickDialog(accounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var rows = await RunDbAsync(() => _reportService.GetGeneralLedger(fyId, dlg.AccountId, null, null));
        if (rows is null) return;
        var account = accounts.First(a => a.Id == dlg.AccountId);
        ReportTitle.Text = $"دفتر کل - {account.Name}";
        ReportColA.Header = "شماره سند";
        ReportColB.Header = "شرح";
        ReportColC.Header = "مانده (ریال)";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.DocNumber.ToString(), B = r.Description, C = PersianNumberHelper.FormatMoney(r.Balance) }).ToList();
        NavReports.IsChecked = true;
    }

    private async void OnProfitLoss(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await RunDbAsync(() => _reportService.GetProfitAndLoss(fyId));
        if (rows is null) return;
        ReportTitle.Text = "صورت سود و زیان";
        ReportColA.Header = "عنوان";
        ReportColB.Header = "توضیحات";
        ReportColC.Header = "مبلغ (ریال)";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.Label, B = "", C = PersianNumberHelper.FormatMoney(r.Amount) }).ToList();
        NavReports.IsChecked = true;
    }

    private async void OnBalanceSheet(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await RunDbAsync(() => _reportService.GetBalanceSheet(fyId));
        if (data.Assets is null) return;
        var (assets, liabilities, equity, netProfit) = data;
        var list = new List<object> { new { A = "دارایی‌ها", B = "", C = "" } };
        foreach (var a in assets) list.Add(new { A = a.Code, B = a.Name, C = PersianNumberHelper.FormatMoney(a.Amount) });
        list.Add(new { A = "بدهی‌ها", B = "", C = "" });
        foreach (var l in liabilities) list.Add(new { A = l.Code, B = l.Name, C = PersianNumberHelper.FormatMoney(l.Amount) });
        list.Add(new { A = "حقوق صاحبان سهام", B = "", C = "" });
        foreach (var eq in equity) list.Add(new { A = eq.Code, B = eq.Name, C = PersianNumberHelper.FormatMoney(eq.Amount) });
        list.Add(new { A = "سود خالص دوره", B = "", C = PersianNumberHelper.FormatMoney(netProfit) });

        ReportTitle.Text = "ترازنامه";
        ReportColA.Header = "کد / بخش";
        ReportColB.Header = "نام حساب";
        ReportColC.Header = "مبلغ (ریال)";
        ReportGrid.ItemsSource = list;
        NavReports.IsChecked = true;
    }

    private async void OnSaveCompanySettings(object sender, RoutedEventArgs e)
    {
        var name = SettingsCompanyName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) { ShowError("نام شرکت الزامی است."); return; }
        var normalizedCap = SettingsCapital.Text
            .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
            .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9')
            .Replace(",", "").Replace("،", "").Trim();
        decimal.TryParse(normalizedCap, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var capital);
        var econ = string.IsNullOrWhiteSpace(SettingsEconomicCode.Text) ? null : SettingsEconomicCode.Text.Trim();
        var nid = string.IsNullOrWhiteSpace(SettingsNationalId.Text) ? null : SettingsNationalId.Text.Trim();
        var addr = string.IsNullOrWhiteSpace(SettingsAddress.Text) ? null : SettingsAddress.Text.Trim();
        var phone = string.IsNullOrWhiteSpace(SettingsPhone.Text) ? null : SettingsPhone.Text.Trim();

        var ok = await RunDbAsync(() => _companyService.SaveCompany(name, econ, nid, addr, phone, capital));
        if (!ok) return;
        CompanyNameLabel.Text = name;
        ShowInfo("اطلاعات شرکت با موفقیت ذخیره شد.");
    }

    private async void OnChangePassword(object sender, RoutedEventArgs e)
    {
        var current = SettingsCurrentPass.Password;
        var next = SettingsNewPass.Password;
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(next))
        {
            ShowError("رمز عبور فعلی و جدید را وارد کنید.");
            return;
        }
        try
        {
            await Task.Run(() => _initService.ChangePassword(App.CurrentUsername, current, next));
            SettingsCurrentPass.Password = "";
            SettingsNewPass.Password = "";
            ShowInfo("رمز عبور با موفقیت تغییر یافت.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }
}
