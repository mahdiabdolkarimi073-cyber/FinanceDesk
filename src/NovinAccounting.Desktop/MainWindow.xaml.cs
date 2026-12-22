using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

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

        Loaded += OnLoaded;
        foreach (var rb in new RadioButton[] { NavDashboard, NavDocuments, NavAccounts, NavCustomers, NavSuppliers, NavSales, NavPurchases, NavTreasury, NavChecks, NavInventory, NavExpenses, NavReports })
            rb.Checked += NavChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            EnsureCompanyConfigured();
            LoadFiscalYear();
            RefreshAll();
        }
        catch (Exception ex)
        {
            MessageBox.Show("خطا در بارگذاری: " + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EnsureCompanyConfigured()
    {
        var company = _companyService.GetCompany();
        if (company.IsConfigured) return;
        var dlg = new Dialogs.SetupWizard { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _companyService.SaveCompany(dlg.CompanyName, dlg.EconomicCode, dlg.NationalId, dlg.Address, dlg.Phone, dlg.Capital);
            var start = PersianCalendarHelper.ToGregorian(dlg.JYear, 1, 1);
            var end = PersianCalendarHelper.EndOfJalaliYear(dlg.JYear);
            _fiscalYear = _fiscalYearService.Create($"سال مالی {dlg.JYear}", start, end, true, dlg.OpeningCash);
        }
        else
        {
            _fiscalYear = _fiscalYearService.GetDefault();
        }
    }

    private void LoadFiscalYear()
    {
        _fiscalYear ??= _fiscalYearService.GetDefault();
        if (_fiscalYear is null)
        {
            var currentJYear = PersianCalendarHelper.ToJalali(DateTime.Today).Year;
            var start = PersianCalendarHelper.StartOfJalaliYear(currentJYear);
            var end = PersianCalendarHelper.EndOfJalaliYear(currentJYear);
            _fiscalYear = _fiscalYearService.Create($"سال مالی {currentJYear}", start, end, true, 0m);
        }
        var (y, m, d) = PersianCalendarHelper.ToJalali(_fiscalYear.StartDate);
        FiscalYearLabel.Text = $"سال مالی: {_fiscalYear.Title} ({y:0000}/{m:00}/{d:00})";
        _treasuryAccounts = _treasuryService.GetAccounts();
    }

    private void RefreshAll()
    {
        LoadDashboard();
        LoadDocuments();
        LoadAccounts();
        LoadCustomers();
        LoadSuppliers();
        LoadSales();
        LoadPurchases();
        LoadTreasury();
        LoadChecks();
        LoadProducts();
        LoadExpensesAndIncomes();
    }

    private void NavChanged(object sender, RoutedEventArgs e)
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
    }

    private void LoadDashboard()
    {
        if (_fiscalYear is null) return;
        var data = _dashboardService.Get(_fiscalYear.Id);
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
    }

    private void LoadDocuments()
    {
        if (_fiscalYear is null) return;
        var docs = _documentService.GetAll(_fiscalYear.Id);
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

    private void LoadAccounts()
    {
        if (_fiscalYear is null) return;
        var list = _accountService.GetAll(_fiscalYear.Id);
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

    private void LoadCustomers() => CustomersGrid.ItemsSource = _customerSupplierService.GetCustomers();
    private void LoadSuppliers() => SuppliersGrid.ItemsSource = _customerSupplierService.GetSuppliers();

    private void LoadSales()
    {
        if (_fiscalYear is null) return;
        SalesGrid.ItemsSource = _salesService.GetAll(_fiscalYear.Id).Select(s => new
        {
            s.Id, s.InvoiceNumber, s.Date, Customer = s.Customer.Name,
            Type = s.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
            Status = s.Status == InvoiceStatus.Confirmed ? "تایید شده" : "لغو شده",
            s.Total,
        }).ToList();
    }

    private void LoadPurchases()
    {
        if (_fiscalYear is null) return;
        PurchasesGrid.ItemsSource = _purchaseService.GetAll(_fiscalYear.Id).Select(p => new
        {
            p.InvoiceNumber, p.Date, Supplier = p.Supplier.Name,
            Type = p.Type == InvoiceType.Cash ? "نقدی" : "نسیه",
            p.Total,
        }).ToList();
    }

    private void LoadTreasury()
    {
        _treasuryAccounts = _treasuryService.GetAccounts();
        if (_fiscalYear is null) return;
        TreasuryGrid.ItemsSource = _treasuryService.GetAccountsWithBalances(_fiscalYear.Id).Select(x => new
        {
            x.Account.Name,
            Type = x.Account.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک",
            x.Account.OpeningBalance,
            CurrentBalance = x.Balance,
        }).ToList();
        ReceiptsGrid.ItemsSource = _treasuryService.GetReceipts(_fiscalYear.Id).Select(r => new
        {
            r.ReceiptNumber, r.Date, AccountName = r.TreasuryAccount.Name, r.Description, r.Amount,
        }).ToList();
        PaymentsGrid.ItemsSource = _treasuryService.GetPayments(_fiscalYear.Id).Select(p => new
        {
            p.PaymentNumber, p.Date, AccountName = p.TreasuryAccount.Name, p.Description, p.Amount,
        }).ToList();
    }

    private void LoadChecks()
    {
        if (_fiscalYear is null) return;
        ChecksGrid.ItemsSource = _checkService.GetAll(_fiscalYear.Id).Select(c => new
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

    private void LoadProducts()
    {
        ProductsGrid.ItemsSource = _inventoryService.GetProductsWithStock().Select(x => new
        {
            x.Product.Code, x.Product.Name, x.Product.UnitName, Stock = x.Stock,
            x.Product.SalesPrice, x.Product.AverageCost, x.Product.MinimumStock,
        }).ToList();
    }

    private void LoadExpensesAndIncomes()
    {
        if (_fiscalYear is null) return;
        ExpensesGrid.ItemsSource = _expenseIncomeService.GetExpenses(_fiscalYear.Id).Select(e => new
        {
            e.ExpenseNumber, e.Date, CategoryName = e.Category.Name, AccountName = e.TreasuryAccount.Name,
            e.Description, e.Amount,
        }).ToList();
        IncomesGrid.ItemsSource = _expenseIncomeService.GetIncomes(_fiscalYear.Id).Select(i => new
        {
            i.IncomeNumber, i.Date, CategoryName = i.Category.Name, AccountName = i.TreasuryAccount.Name,
            i.Description, i.Amount,
        }).ToList();
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);

    private void ShowInfo(string message) =>
        MessageBox.Show(this, message, "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);

    // --- Document handlers ---

    private void OnNewDocument(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.JournalEntryDialog(_accountService.GetAll(_fiscalYear.Id)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var lines = dlg.GetLines();
            _documentService.CreateManual(_fiscalYear.Id, dlg.DocumentDate, dlg.Description, lines);
            RefreshAll();
            ShowInfo("سند با موفقیت ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnReverseDocument(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (DocsGrid.SelectedItem is not { } row) { ShowInfo("یک سند را انتخاب کنید."); return; }
        var idProp = row.GetType().GetProperty("Id");
        var docId = (int)idProp!.GetValue(row)!;
        try
        {
            _documentService.Reverse(docId, DateTime.Today);
            RefreshAll();
            ShowInfo("سند برگشتی ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnTrialBalance(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var rows = _documentService.GetTrialBalance(_fiscalYear.Id);
        ReportTitle.Text = "تراز آزمایشی";
        ReportColA.Header = "کد حساب";
        ReportColB.Header = "نام حساب";
        ReportColC.Header = "مانده (بدهکار - بستانکار)";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.AccountCode, B = r.AccountName, C = PersianNumberHelper.FormatMoney(r.BalanceDebit - r.BalanceCredit) }).ToList();
        NavReports.IsChecked = true;
    }

    private void OnAddAccount(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.AccountDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _accountService.Add(new Account
            {
                Code = dlg.AccountCode, Name = dlg.AccountName, Type = dlg.AccountType,
                IsGroup = dlg.IsGroup, FiscalYearId = _fiscalYear.Id,
            });
            LoadAccounts();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnAddCustomer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.CustomerDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _customerSupplierService.AddCustomer(_fiscalYear.Id, dlg.Code, dlg.Name, dlg.Phone, dlg.Address, dlg.CreditLimit);
            LoadCustomers();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnAddSupplier(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.SupplierDialog { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _customerSupplierService.AddSupplier(_fiscalYear.Id, dlg.Code, dlg.Name, dlg.Phone, dlg.Address);
            LoadSuppliers();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var customers = _customerSupplierService.GetCustomers();
        var products = _inventoryService.GetProducts();
        if (customers.Count == 0) { ShowError("ابتدا یک مشتری ثبت کنید."); return; }
        if (products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        var dlg = new Dialogs.SalesInvoiceDialog(customers, products, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _salesService.Create(_fiscalYear.Id, dlg.InvoiceDate, dlg.CustomerId, dlg.InvoiceType,
                dlg.CashAccountId, dlg.GetItems(), dlg.Discount, dlg.TaxRate, dlg.Shipping);
            RefreshAll();
            ShowInfo("فاکتور فروش و سند حسابداری آن ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnCancelSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (SalesGrid.SelectedItem is not { } row) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var idProp = row.GetType().GetProperty("Id");
        var invoiceId = (int)idProp!.GetValue(row)!;
        if (MessageBox.Show(this, "آیا از لغو این فاکتور و ثبت سند برگشتی اطمینان دارید؟", "تایید لغو",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            _salesService.Cancel(invoiceId);
            RefreshAll();
            ShowInfo("فاکتور فروش لغو شد و سند برگشتی ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var suppliers = _customerSupplierService.GetSuppliers();
        var products = _inventoryService.GetProducts();
        if (suppliers.Count == 0) { ShowError("ابتدا یک تامین‌کننده ثبت کنید."); return; }
        if (products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        var dlg = new Dialogs.PurchaseInvoiceDialog(suppliers, products, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _purchaseService.Create(_fiscalYear.Id, dlg.InvoiceDate, dlg.SupplierId, dlg.InvoiceType,
                dlg.CashAccountId, dlg.GetItems(), dlg.Shipping);
            RefreshAll();
            ShowInfo("فاکتور خرید و سند حسابداری آن ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewReceipt(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.ReceiptDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _treasuryService.CreateGeneralReceipt(_fiscalYear.Id, dlg.Date, dlg.AccountId, dlg.Amount, ReceiptPaymentType.Cash, dlg.Description, null);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewPayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PaymentDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _treasuryService.CreateGeneralPayment(_fiscalYear.Id, dlg.Date, dlg.AccountId, dlg.Amount, ReceiptPaymentType.Cash, dlg.Description, null);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewTransfer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.TransferDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _treasuryService.Transfer(_fiscalYear.Id, dlg.Date, dlg.FromAccountId, dlg.ToAccountId, dlg.Amount, dlg.Description);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewReceivedCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var customers = _customerSupplierService.GetCustomers();
        if (customers.Count == 0) { ShowError("ابتدا یک مشتری ثبت کنید."); return; }
        var dlg = new Dialogs.ReceivedCheckDialog(customers) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _checkService.CreateReceived(_fiscalYear.Id, dlg.IssueDate, dlg.DueDate, dlg.CheckNumber, dlg.BankName, dlg.Amount, dlg.CustomerId, dlg.Description);
            LoadChecks();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewPayableCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var suppliers = _customerSupplierService.GetSuppliers();
        if (suppliers.Count == 0) { ShowError("ابتدا یک تامین‌کننده ثبت کنید."); return; }
        var dlg = new Dialogs.PayableCheckDialog(suppliers) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _checkService.CreatePayable(_fiscalYear.Id, dlg.IssueDate, dlg.DueDate, dlg.CheckNumber, dlg.BankName, dlg.Amount, dlg.SupplierId, dlg.Description);
            LoadChecks();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnDepositCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var checks = _checkService.GetAll(_fiscalYear.Id).Where(c => c.Type == CheckType.Received && c.Status == CheckStatus.InHand).ToList();
        if (checks.Count == 0) { ShowInfo("چک دریافتی در جریانی وجود ندارد."); return; }
        var dlg = new Dialogs.DepositCheckDialog(checks, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _checkService.Deposit(dlg.CheckId, dlg.AccountId);
            LoadChecks();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnClearCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var checks = _checkService.GetAll(_fiscalYear.Id).Where(c => c.Status is CheckStatus.Deposited or CheckStatus.InHand).ToList();
        if (checks.Count == 0) { ShowInfo("چکی برای وصول وجود ندارد."); return; }
        var dlg = new Dialogs.PickCheckDialog(checks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _checkService.MarkCleared(dlg.CheckId);
            LoadChecks();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnReturnCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var checks = _checkService.GetAll(_fiscalYear.Id).Where(c => c.Type == CheckType.Received && c.Status is CheckStatus.InHand or CheckStatus.Deposited).ToList();
        if (checks.Count == 0) { ShowInfo("چک دریافتی قابل برگشت وجود ندارد."); return; }
        var dlg = new Dialogs.PickCheckDialog(checks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _checkService.MarkReturned(dlg.CheckId);
            LoadChecks();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnAddProduct(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var categories = _inventoryService.GetCategories();
        var dlg = new Dialogs.ProductDialog(categories) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _inventoryService.AddProduct(_fiscalYear.Id, dlg.Code, dlg.Name, dlg.Barcode, dlg.CategoryId, dlg.UnitName, dlg.SalesPrice, dlg.MinimumStock);
            LoadProducts();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnAdjustStock(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var products = _inventoryService.GetProducts();
        if (products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        var dlg = new Dialogs.StockAdjustmentDialog(products) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _inventoryService.StockAdjustment(_fiscalYear.Id, dlg.Date, dlg.ProductId, dlg.Quantity, dlg.UnitCost, dlg.IsReceipt, dlg.Description);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewExpense(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var categories = _expenseIncomeService.GetExpenseCategories();
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.ExpenseCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            _expenseIncomeService.AddExpenseCategory(_fiscalYear.Id, dlgCat.Name);
            categories = _expenseIncomeService.GetExpenseCategories();
        }
        var dlg = new Dialogs.ExpenseDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _expenseIncomeService.CreateExpense(_fiscalYear.Id, dlg.Date, dlg.CategoryId, dlg.AccountId, dlg.Amount, dlg.Description);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnNewIncome(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var categories = _expenseIncomeService.GetIncomeCategories();
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.IncomeCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            _expenseIncomeService.AddIncomeCategory(_fiscalYear.Id, dlgCat.Name);
            categories = _expenseIncomeService.GetIncomeCategories();
        }
        var dlg = new Dialogs.IncomeDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _expenseIncomeService.CreateIncome(_fiscalYear.Id, dlg.Date, dlg.CategoryId, dlg.AccountId, dlg.Amount, dlg.Description);
            RefreshAll();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnGeneralLedger(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.AccountPickDialog(_accountService.GetAll(_fiscalYear.Id)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var rows = _reportService.GetGeneralLedger(_fiscalYear.Id, dlg.AccountId, null, null);
        var account = _accountService.GetAll(_fiscalYear.Id).First(a => a.Id == dlg.AccountId);
        ReportTitle.Text = $"دفتر کل - {account.Name}";
        ReportColA.Header = "شماره سند";
        ReportColB.Header = "شرح";
        ReportColC.Header = "مانده";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.DocNumber.ToString(), B = r.Description, C = PersianNumberHelper.FormatMoney(r.Balance) }).ToList();
        NavReports.IsChecked = true;
    }

    private void OnProfitLoss(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var rows = _reportService.GetProfitAndLoss(_fiscalYear.Id);
        ReportTitle.Text = "صورت سود و زیان";
        ReportColA.Header = "عنوان";
        ReportColB.Header = "توضیحات";
        ReportColC.Header = "مبلغ (ریال)";
        ReportGrid.ItemsSource = rows.Select(r => new { A = r.Label, B = "", C = PersianNumberHelper.FormatMoney(r.Amount) }).ToList();
        NavReports.IsChecked = true;
    }

    private void OnBalanceSheet(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var (assets, liabilities, equity, netProfit) = _reportService.GetBalanceSheet(_fiscalYear.Id);
        var list = new List<object>();
        list.Add(new { A = "دارایی‌ها", B = "", C = "" });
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
}
