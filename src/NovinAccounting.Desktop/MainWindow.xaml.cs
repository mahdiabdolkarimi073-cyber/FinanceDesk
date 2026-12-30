using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public sealed class PriceListRowVm : INotifyPropertyChanged
{
    private bool _isSelected;
    public required ProductPriceRow Row { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public int ProductId => Row.ProductId;
    public string Code => Row.Code;
    public string Name => Row.Name;
    public string LastPurchaseDisplay => Row.HasPurchaseHistory ? PersianNumberHelper.FormatMoney(Row.LastInvoicePurchasePrice) : "—";
    public string BasePriceDisplay => PersianNumberHelper.FormatMoney(Row.BaseSalesPrice);
    public string Price0 => FormatSlot(0);
    public string Price1 => FormatSlot(1);
    public string Price2 => FormatSlot(2);
    public string Price3 => FormatSlot(3);
    public string Price4 => FormatSlot(4);
    public string Price5 => FormatSlot(5);
    public string Price6 => FormatSlot(6);
    public string Price7 => FormatSlot(7);
    public string Price8 => FormatSlot(8);
    public string Price9 => FormatSlot(9);

    public string DiscountBadgeText => Row.DiscountBadgeText;
    public Visibility DiscountBadgeVisibility => Row.HasAnyDiscount ? Visibility.Visible : Visibility.Collapsed;
    public string DiscountTooltip => Row.HasAnyDiscount
        ? string.Join("\n", Row.Discounts.Select(d =>
            $"{d.Code} — {d.Title} ({d.Summary}) [{(d.IsCurrentlyValid ? "فعال" : "خارج از بازه/غیرفعال")}]"))
        : "";

    public Brush DiscountBadgeBg => Row.HasActiveDiscount
        ? new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7))
        : new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
    public Brush DiscountBadgeBorder => Row.HasActiveDiscount
        ? new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC))
        : new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
    public Brush DiscountBadgeFg => Row.HasActiveDiscount
        ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D))
        : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));

    private string FormatSlot(int idx) =>
        Row.SaleTypePrices[idx].HasValue ? PersianNumberHelper.FormatMoney(Row.SaleTypePrices[idx]!.Value) : "—";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class SaleTypeSettingVm
{
    public int Id { get; init; }
    public int SlotNumber { get; init; }
    public string SlotLabel => $"{PersianNumberHelper.ToPersianDigits(SlotNumber.ToString())}.";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class PartyFilterOption
{
    public int? Id { get; init; }
    public string Label { get; init; } = "";
}

public sealed class PartyListRowVm : INotifyPropertyChanged
{
    private bool _isSelected;
    public required PartyListRow Row { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public int PartyId => Row.Party.Id;
    public string Code => Row.Party.Code;
    public string DisplayName => Row.Party.DisplayName;
    public string PrimaryPhone => Row.PrimaryPhone;
    public string RolesLabel => Row.RolesLabel;
    public string GroupName => Row.GroupName;
    public string DebitText => Row.DebitBalance > 0m ? PersianNumberHelper.FormatMoney(Row.DebitBalance) : "—";
    public string CreditText => Row.CreditBalance > 0m ? PersianNumberHelper.FormatMoney(Row.CreditBalance) : "—";
    public string BalanceText => Row.BalanceText;
    public Brush BalanceBrush => Row.NetBalance > 0m
        ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C))
        : Row.NetBalance < 0m
            ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D))
            : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Party.IsActive
        ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D))
        : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class PartyGroupRowVm
{
    public required PartyGroupRow Row { get; init; }
    public int Id => Row.Id;
    public string Code => Row.Code;
    public string Name => Row.Name;
    public string Description => string.IsNullOrWhiteSpace(Row.Description) ? "—" : Row.Description;
    public int MemberCount => Row.MemberCount;
    public string MemberCountText => $"{PersianNumberHelper.ToPersianDigits(Row.MemberCount.ToString())} نفر";
    public bool IsActive => Row.IsActive;
    public string StatusLabel => Row.IsActive ? "فعال" : "غیرفعال";
}

public sealed class SalesReturnSummaryRowVm
{
    public required SalesReturnSummaryRow Row { get; init; }
    public int ReturnId => Row.ReturnId;
    public int ReturnNumber => Row.ReturnNumber;
    public string ReturnNumberText => PersianNumberHelper.ToPersianDigits(Row.ReturnNumber.ToString());
    public string DateText
    {
        get
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(Row.Date);
            return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
        }
    }
    public string InvoiceNumberText => PersianNumberHelper.ToPersianDigits(Row.InvoiceNumber.ToString());
    public string CustomerName => Row.CustomerName;
    public string WarehouseName => Row.WarehouseName;
    public string SettlementSummary => Row.SettlementSummary;
    public string TotalText => PersianNumberHelper.FormatMoney(Row.Total);
    public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public ReturnStatus Status => Row.Status;
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Status switch
    {
        ReturnStatus.Confirmed => new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
        ReturnStatus.Suspended => new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
        ReturnStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
        _ => new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1)),
    };
    public string Reason => string.IsNullOrWhiteSpace(Row.Reason) ? "—" : Row.Reason;
}

public sealed class PurchaseReturnSummaryRowVm
{
    public required PurchaseReturnSummaryRow Row { get; init; }
    public int ReturnId => Row.ReturnId;
    public int ReturnNumber => Row.ReturnNumber;
    public string ReturnNumberText => PersianNumberHelper.ToPersianDigits(Row.ReturnNumber.ToString());
    public string DateText
    {
        get
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(Row.Date);
            return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
        }
    }
    public string InvoiceNumberText => PersianNumberHelper.ToPersianDigits(Row.InvoiceNumber.ToString());
    public string SupplierName => Row.SupplierName;
    public string WarehouseName => Row.WarehouseName;
    public string SettlementSummary => Row.SettlementSummary;
    public string TotalText => PersianNumberHelper.FormatMoney(Row.Total);
    public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public ReturnStatus Status => Row.Status;
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Status switch
    {
        ReturnStatus.Confirmed => new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
        ReturnStatus.Suspended => new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
        ReturnStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
        _ => new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1)),
    };
    public string Reason => string.IsNullOrWhiteSpace(Row.Reason) ? "—" : Row.Reason;
}

public sealed class BankAccountRowVm
{
    public required BankAccountSummaryRow Row { get; init; }
    public int AccountId => Row.Account.Id;
    public string BankName => Row.Bank?.Name ?? Row.Account.BankName ?? "—";
    public string Title => Row.Account.Name;
    public string AccountNumber => string.IsNullOrWhiteSpace(Row.Account.AccountNumber) ? "—" : Row.Account.AccountNumber;
    public string Iban => string.IsNullOrWhiteSpace(Row.Account.Iban) ? "—" : Row.Account.Iban;
    public string DefaultsText
    {
        get
        {
            if (Row.Account.IsDefaultReceipt && Row.Account.IsDefaultPayment) return "دریافت و پرداخت";
            if (Row.Account.IsDefaultReceipt) return "دریافت";
            if (Row.Account.IsDefaultPayment) return "پرداخت";
            return "—";
        }
    }
    public string OpeningBalanceText => PersianNumberHelper.FormatMoney(Row.OpeningBalance);
    public string CurrentBalanceText => PersianNumberHelper.FormatMoney(Row.CurrentBalance);
    public string PendingChecksText => Row.PendingPayableChecks > 0m ? PersianNumberHelper.FormatMoney(Row.PendingPayableChecks) : "—";
    public string AvailableBalanceText => PersianNumberHelper.FormatMoney(Row.AvailableBalance);
    public string StatusLabel => Row.Account.IsActive ? "فعال" : "غیرفعال";
    public Brush StatusBrush => Row.Account.IsActive ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
}

public sealed class BankTxnRowVm
{
    public required BankTransactionListRow Row { get; init; }
    public int Id => Row.Transaction.Id;
    public string TransactionNumberText => PersianNumberHelper.ToPersianDigits(Row.Transaction.TransactionNumber.ToString());
    public string DateText => BankHelper.FormatJalali(Row.Transaction.Date);
    public string BankName => Row.BankName;
    public string AccountName => Row.AccountName;
    public string TypeLabel => Row.TypeLabel;
    public string PartyOrCounterparty => Row.PartyName ?? Row.CounterpartyAccountName ?? "—";
    public string ReferenceNumber => string.IsNullOrWhiteSpace(Row.Transaction.ReferenceNumber) ? "—" : Row.Transaction.ReferenceNumber;
    public string AmountText => PersianNumberHelper.FormatMoney(Row.Transaction.Amount);
    public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public bool IsCancelled => Row.Transaction.IsCancelled;
    public string StatusLabel => Row.Transaction.IsCancelled ? "ابطال‌شده" : "ثبت‌شده";
    public Brush StatusBrush => Row.Transaction.IsCancelled
        ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C))
        : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
    public string Description => Row.Transaction.Description;
}

public sealed class PaymentTypeRowVm
{
    public required PaymentOperationTypeRow Row { get; init; }
    public int Id => Row.Entity.Id;
    public string Code => Row.Entity.Code;
    public string Title => Row.Entity.Title;
    public string CategoryLabel => Row.CategoryLabel;
    public string NatureLabel => Row.NatureLabel;
    public string LedgerAccountLabel => Row.LedgerAccountLabel;
    public string DetailPartyLabel => Row.DetailPartyLabel;
    public string UsageCountText => PersianNumberHelper.ToPersianDigits(Row.UsageCount.ToString());
    public string OriginLabel => Row.Entity.IsSystem ? "سیستمی" : "سفارشی";
    public bool IsActive => Row.Entity.IsActive;
    public string StatusLabel => Row.Entity.IsActive ? "فعال" : "غیرفعال";
    public Brush StatusBrush => Row.Entity.IsActive
        ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D))
        : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
}

public sealed class ReceiptVoucherRowVm
{
    public required ReceiptVoucherListRow Row { get; init; }
    public int Id => Row.Receipt.Id;
    public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Receipt.ReceiptNumber.ToString());
    public string DateText => VoucherLabels.FormatJalali(Row.Receipt.Date);
    public string OperationTypeTitle => Row.OperationTypeTitle;
    public string PartyName => string.IsNullOrWhiteSpace(Row.PartyName) ? "—" : Row.PartyName;
    public string AccountName => Row.AccountName;
    public string MethodsSummary => Row.MethodsSummary;
    public string AmountText => PersianNumberHelper.FormatMoney(Row.Receipt.Amount);
    public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public string AllocationText => Row.AllocationCount > 0 ? $"{PersianNumberHelper.ToPersianDigits(Row.AllocationCount.ToString())} مورد" : "—";
    public bool IsCancelled => Row.Receipt.IsCancelled;
    public bool IsTransferLinked => Row.IsTransferLinked;
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Receipt.IsCancelled
        ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C))
        : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
    public string Description => Row.Receipt.Description;
}

public sealed class PaymentVoucherRowVm
{
    public required PaymentVoucherListRow Row { get; init; }
    public int Id => Row.Payment.Id;
    public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Payment.PaymentNumber.ToString());
    public string DateText => VoucherLabels.FormatJalali(Row.Payment.Date);
    public string OperationTypeTitle => Row.OperationTypeTitle;
    public string PartyName => string.IsNullOrWhiteSpace(Row.PartyName) ? "—" : Row.PartyName;
    public string AccountName => Row.AccountName;
    public string MethodsSummary => Row.MethodsSummary;
    public string AmountText => PersianNumberHelper.FormatMoney(Row.Payment.Amount);
    public string DiscountText => Row.Payment.DiscountAmount > 0m ? PersianNumberHelper.FormatMoney(Row.Payment.DiscountAmount) : "—";
    public string FeeText => Row.Payment.BankFeeAmount > 0m ? PersianNumberHelper.FormatMoney(Row.Payment.BankFeeAmount) : "—";
    public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public bool IsCancelled => Row.Payment.IsCancelled;
    public bool IsTransferLinked => Row.IsTransferLinked;
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Payment.IsCancelled
        ? new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C))
        : new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
    public string Description => Row.Payment.Description;
}

public sealed class VoucherMethodFilterOption
{
    public VoucherMethodKind? Value { get; init; }
    public string Label { get; init; } = "";
}

internal enum TopNavSection
{
    None = 0,
    PriceList = 1,
    Parties = 2,
    PartyGroups = 3,
    SalesReturns = 4,
    PurchaseReturns = 5,
    Banks = 6,
    PaymentTypes = 7,
    ReceiptVouchers = 8,
    PaymentVouchers = 9,
    ExpenseSheet = 10,
    CounterpartySettlement = 11,
    AccountOffsets = 12,
    CashierAccounts = 13,
    CashierClose = 14,
    CheckOperations = 15,
    OpeningChecks = 16,
    FixedAssetEntry = 17,
    FixedAssetExit = 18,
}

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
    private readonly SalesProformaService _salesProformaService;
    private readonly PurchaseProformaService _purchaseProformaService;
    private readonly TreasuryService _treasuryService;
    private readonly InventoryItemService _inventoryService;
    private readonly ExpenseIncomeService _expenseIncomeService;
    private readonly CheckService _checkService;
    private readonly ReportService _reportService;
    private readonly PriceListService _priceListService;
    private readonly DiscountService _discountService;
    private readonly PartyService _partyService;
    private readonly PartyGroupService _partyGroupService;
    private readonly WarehouseService _warehouseService;
    private readonly SalesReturnService _salesReturnService;
    private readonly PurchaseReturnService _purchaseReturnService;
    private readonly BankService _bankService;
    private readonly BankOperationService _bankOpService;
    private readonly BankReconciliationService _bankReconService;
    private readonly BankReportService _bankReportService;
    private readonly PosTerminalService _posTerminalService;
    private readonly PaymentOperationTypeService _paymentOpTypeService;
    private readonly ReceiptVoucherService _receiptVoucherService;
    private readonly PaymentVoucherService _paymentVoucherService;
    private readonly DatabaseInitializationService _initService;

    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private bool _isInitialized;
    private bool _switchingToTopNav;
    private TopNavSection _activeTopNav = TopNavSection.None;
    private bool _loadingPriceFilters;
    private bool _loadingPartyFilters;
    private bool _loadingSalesFilters;
    private bool _loadingPurchaseFilters;
    private bool _loadingSalesReturnFilters;
    private bool _loadingPurchaseReturnFilters;
    private bool _loadingBankFilters;
    private bool _loadingPayTypeFilters;
    private bool _loadingReceiptVoucherFilters;
    private bool _loadingPaymentVoucherFilters;
    private FiscalYear? _fiscalYear;
    private List<TreasuryAccount> _treasuryAccounts = new();
    private List<SalesInvoiceSummary> _salesSummaries = new();
    private List<PurchaseInvoiceSummary> _purchaseSummaries = new();
    private List<SalesInvoiceSummary> _lastFilteredSales = new();
    private List<PurchaseInvoiceSummary> _lastFilteredPurchases = new();
    private List<SalesReturnSummaryRowVm> _lastFilteredSalesReturns = new();
    private List<PurchaseReturnSummaryRowVm> _lastFilteredPurchaseReturns = new();
    private List<SalesProforma> _salesProformas = new();
    private List<PurchaseProforma> _purchaseProformas = new();
    private List<SaleType> _saleTypes = new();
    private List<SaleTypeSettingVm> _saleTypeSettingsVms = new();
    private List<PriceListRowVm> _priceListVms = new();
    private List<DiscountRule> _discountRules = new();
    private List<PartyGroup> _partyGroupsCache = new();
    private List<PartyListRowVm> _partyVms = new();
    private List<PartyGroupRowVm> _partyGroupVms = new();
    private List<SalesReturnSummaryRowVm> _salesReturnVms = new();
    private List<PurchaseReturnSummaryRowVm> _purchaseReturnVms = new();
    private List<BankAccountRowVm> _bankAccountVms = new();
    private List<BankTxnRowVm> _bankTxnVms = new();
    private List<PaymentTypeRowVm> _paymentTypeVms = new();
    private List<ReceiptVoucherRowVm> _receiptVoucherVms = new();
    private List<PaymentVoucherRowVm> _paymentVoucherVms = new();
    private List<Check> _checksCache = new();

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
        _salesProformaService = new SalesProformaService(App.DatabasePath);
        _purchaseProformaService = new PurchaseProformaService(App.DatabasePath);
        _treasuryService = new TreasuryService(App.DatabasePath);
        _inventoryService = new InventoryItemService(App.DatabasePath);
        _expenseIncomeService = new ExpenseIncomeService(App.DatabasePath);
        _checkService = new CheckService(App.DatabasePath);
        _reportService = new ReportService(App.DatabasePath);
        _priceListService = new PriceListService(App.DatabasePath);
        _discountService = new DiscountService(App.DatabasePath);
        _partyService = new PartyService(App.DatabasePath);
        _partyGroupService = new PartyGroupService(App.DatabasePath);
        _warehouseService = new WarehouseService(App.DatabasePath);
        _salesReturnService = new SalesReturnService(App.DatabasePath);
        _purchaseReturnService = new PurchaseReturnService(App.DatabasePath);
        _bankService = new BankService(App.DatabasePath);
        _bankOpService = new BankOperationService(App.DatabasePath);
        _bankReconService = new BankReconciliationService(App.DatabasePath);
        _bankReportService = new BankReportService(App.DatabasePath);
        _posTerminalService = new PosTerminalService(App.DatabasePath);
        _paymentOpTypeService = new PaymentOperationTypeService(App.DatabasePath);
        _receiptVoucherService = new ReceiptVoucherService(App.DatabasePath);
        _paymentVoucherService = new PaymentVoucherService(App.DatabasePath);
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
        NavSalesProformas, NavSales, NavPurchaseProformas, NavPurchases,
        NavTreasury, NavChecks, NavInventory, NavExpenses, NavReports, NavSettings,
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
        if (useGate)
            await _loadGate.WaitAsync();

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
            var companyName = dlg.CompanyName;
            var economicCode = dlg.EconomicCode;
            var nationalId = dlg.NationalId;
            var address = dlg.Address;
            var phone = dlg.Phone;
            var capital = dlg.Capital;
            var jYear = dlg.JYear;
            var openingCash = dlg.OpeningCash;

            var existingFy = await Task.Run(() => _fiscalYearService.GetDefault());
            await Task.Run(() =>
            {
                _companyService.SaveCompany(companyName, economicCode, nationalId, address, phone, capital);
                if (existingFy is null)
                {
                    var start = PersianCalendarHelper.ToGregorian(jYear, 1, 1);
                    var end = PersianCalendarHelper.EndOfJalaliYear(jYear);
                    _fiscalYear = _fiscalYearService.Create($"سال مالی {jYear}", start, end, true, openingCash);
                }
                else
                {
                    _fiscalYear = existingFy;
                }
            });
            CompanyNameLabel.Text = companyName;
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

    private System.Windows.Controls.Primitives.ToggleButton[] AllMenuToggles() => new[]
    {
        MenuDashAccToggle, MenuSalesBuyToggle, MenuPartiesToggle, MenuTreasuryToggle,
    };

    private void CloseTopMenus()
    {
        foreach (var t in AllMenuToggles())
            if (t is not null && t.IsChecked == true)
                t.IsChecked = false;
    }

    private void OnMenuToggleChecked(object sender, RoutedEventArgs e)
    {
        foreach (var t in AllMenuToggles())
            if (!ReferenceEquals(t, sender) && t is not null && t.IsChecked == true)
                t.IsChecked = false;
    }

    private void UpdateTopNavHighlight(TopNavSection section)
    {
        _activeTopNav = section;
        var activeBg = (Brush)FindResource("AccentTealBrush");
        var inactiveFg = (Brush)FindResource("TextPrimaryBrush");

        void StyleBtn(Button? btn, bool active)
        {
            if (btn is null) return;
            btn.Background = active ? activeBg : Brushes.Transparent;
            btn.Foreground = active ? Brushes.White : inactiveFg;
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.Medium;
        }

        StyleBtn(TopNavPriceList, section == TopNavSection.PriceList);
        StyleBtn(TopNavParties, section == TopNavSection.Parties);
        StyleBtn(TopNavPartyGroups, section == TopNavSection.PartyGroups);
        StyleBtn(TopNavSalesReturns, section == TopNavSection.SalesReturns);
        StyleBtn(TopNavPurchaseReturns, section == TopNavSection.PurchaseReturns);
        StyleBtn(TopNavBanks, section == TopNavSection.Banks);
        StyleBtn(TopNavPaymentTypes, section == TopNavSection.PaymentTypes);
        StyleBtn(TopNavReceiptVouchers, section == TopNavSection.ReceiptVouchers);
        StyleBtn(TopNavPaymentVouchers, section == TopNavSection.PaymentVouchers);
        StyleBtn(TopNavExpenseSheet, section == TopNavSection.ExpenseSheet);
        StyleBtn(TopNavCounterpartySettlement, section == TopNavSection.CounterpartySettlement);
        StyleBtn(TopNavAccountOffsets, section == TopNavSection.AccountOffsets);
        StyleBtn(TopNavCashierAccounts, section == TopNavSection.CashierAccounts);
        StyleBtn(TopNavCashierClose, section == TopNavSection.CashierClose);
        StyleBtn(TopNavCheckOperations, section == TopNavSection.CheckOperations);
        StyleBtn(TopNavOpeningChecks, section == TopNavSection.OpeningChecks);
        StyleBtn(TopNavFixedAssetEntry, section == TopNavSection.FixedAssetEntry);
        StyleBtn(TopNavFixedAssetExit, section == TopNavSection.FixedAssetExit);
    }

    private async Task SwitchToTopNavAsync(TopNavSection section, string title, FrameworkElement panel, Func<Task> loadAction)
    {
        CloseTopMenus();
        _switchingToTopNav = true;
        try
        {
            foreach (var rb in AllNavButtons())
                rb.IsChecked = false;
        }
        finally
        {
            _switchingToTopNav = false;
        }

        HideAllPanels();
        panel.Visibility = Visibility.Visible;
        UpdateTopNavHighlight(section);
        PageTitleText.Text = title;

        if (_isInitialized)
            await loadAction();
    }

    private async void OnTopNavPriceListClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.PriceList, "لیست قیمت و تخفیفات", PanelPriceList, LoadPriceListAsync);

    private async void OnTopNavPartiesClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.Parties, "طرف حساب", PanelParties, LoadPartiesAsync);

    private async void OnTopNavPartyGroupsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.PartyGroups, "گروه طرف حساب", PanelPartyGroups, LoadPartyGroupsAsync);

    private async void OnTopNavSalesReturnsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.SalesReturns, "برگشت از فروش", PanelSalesReturns, LoadSalesReturnsAsync);

    private async void OnTopNavPurchaseReturnsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.PurchaseReturns, "برگشت از خرید", PanelPurchaseReturns, LoadPurchaseReturnsAsync);

    private async void OnTopNavBanksClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.Banks, "بانک و حساب‌های بانکی", PanelBanks, LoadBanksAsync);

    private async void OnTopNavPaymentTypesClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.PaymentTypes, "نوع پرداخت", PanelPaymentTypes, LoadPaymentTypesAsync);

    private async void OnTopNavReceiptVouchersClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.ReceiptVouchers, "رسید دریافت", PanelReceiptVouchers, LoadReceiptVouchersAsync);

    private async void OnTopNavPaymentVouchersClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.PaymentVouchers, "رسید پرداخت", PanelPaymentVouchers, LoadPaymentVouchersAsync);

    private async void OnTopNavExpenseSheetClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.ExpenseSheet, "صورت هزینه", PanelExpenseSheet, LoadExpenseSheetAsync);

    private async void OnTopNavCounterpartySettlementClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.CounterpartySettlement, "تسویه طرف حساب", PanelCounterpartySettlement, LoadCounterpartySettlementAsync);

    private async void OnTopNavAccountOffsetsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.AccountOffsets, "تهاتر حساب‌ها", PanelAccountOffsets, LoadAccountOffsetsAsync);

    private async void OnTopNavCashierAccountsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.CashierAccounts, "حساب صندوق‌دار", PanelCashierAccounts, LoadCashierAccountsAsync);

    private async void OnTopNavCashierCloseClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.CashierClose, "بستن حساب صندوق‌دار", PanelCashierClose, LoadCashierCloseAsync);

    private async void OnTopNavCheckOperationsClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.CheckOperations, "عملیات چک", PanelCheckOperations, LoadCheckOperationsAsync);

    private async void OnTopNavOpeningChecksClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.OpeningChecks, "چک‌های استقرار", PanelOpeningChecks, LoadOpeningChecksAsync);

    private async void OnTopNavFixedAssetEntryClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.FixedAssetEntry, "ورود دارایی", PanelFixedAssetEntry, LoadFixedAssetEntryAsync);

    private async void OnTopNavFixedAssetExitClick(object sender, RoutedEventArgs e) =>
        await SwitchToTopNavAsync(TopNavSection.FixedAssetExit, "خروج دارایی", PanelFixedAssetExit, LoadFixedAssetExitAsync);

    private void HideAllPanels()
    {
        PanelDashboard.Visibility = Visibility.Collapsed;
        PanelDocuments.Visibility = Visibility.Collapsed;
        PanelAccounts.Visibility = Visibility.Collapsed;
        PanelCustomers.Visibility = Visibility.Collapsed;
        PanelSuppliers.Visibility = Visibility.Collapsed;
        PanelSalesProformas.Visibility = Visibility.Collapsed;
        PanelSales.Visibility = Visibility.Collapsed;
        PanelPurchaseProformas.Visibility = Visibility.Collapsed;
        PanelPurchases.Visibility = Visibility.Collapsed;
        PanelTreasury.Visibility = Visibility.Collapsed;
        PanelChecks.Visibility = Visibility.Collapsed;
        PanelInventory.Visibility = Visibility.Collapsed;
        PanelExpenses.Visibility = Visibility.Collapsed;
        PanelReports.Visibility = Visibility.Collapsed;
        PanelPriceList.Visibility = Visibility.Collapsed;
        PanelParties.Visibility = Visibility.Collapsed;
        PanelPartyGroups.Visibility = Visibility.Collapsed;
        PanelSalesReturns.Visibility = Visibility.Collapsed;
        PanelPurchaseReturns.Visibility = Visibility.Collapsed;
        PanelBanks.Visibility = Visibility.Collapsed;
        PanelPaymentTypes.Visibility = Visibility.Collapsed;
        PanelReceiptVouchers.Visibility = Visibility.Collapsed;
        PanelPaymentVouchers.Visibility = Visibility.Collapsed;
        PanelExpenseSheet.Visibility = Visibility.Collapsed;
        PanelCounterpartySettlement.Visibility = Visibility.Collapsed;
        PanelAccountOffsets.Visibility = Visibility.Collapsed;
        PanelCashierAccounts.Visibility = Visibility.Collapsed;
        PanelCashierClose.Visibility = Visibility.Collapsed;
        PanelCheckOperations.Visibility = Visibility.Collapsed;
        PanelOpeningChecks.Visibility = Visibility.Collapsed;
        PanelFixedAssetEntry.Visibility = Visibility.Collapsed;
        PanelFixedAssetExit.Visibility = Visibility.Collapsed;
        PanelSettings.Visibility = Visibility.Collapsed;
    }

    private async void NavChanged(object sender, RoutedEventArgs e)
    {
        if (PanelDashboard is null || _switchingToTopNav) return;
        CloseTopMenus();
        UpdateTopNavHighlight(TopNavSection.None);
        PanelDashboard.Visibility = NavDashboard.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelDocuments.Visibility = NavDocuments.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelAccounts.Visibility = NavAccounts.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelCustomers.Visibility = NavCustomers.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSuppliers.Visibility = NavSuppliers.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSalesProformas.Visibility = NavSalesProformas.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSales.Visibility = NavSales.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelPurchaseProformas.Visibility = NavPurchaseProformas.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelPurchases.Visibility = NavPurchases.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelTreasury.Visibility = NavTreasury.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelChecks.Visibility = NavChecks.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelInventory.Visibility = NavInventory.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelExpenses.Visibility = NavExpenses.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelReports.Visibility = NavReports.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelPriceList.Visibility = Visibility.Collapsed;
        PanelParties.Visibility = Visibility.Collapsed;
        PanelPartyGroups.Visibility = Visibility.Collapsed;
        PanelSalesReturns.Visibility = Visibility.Collapsed;
        PanelPurchaseReturns.Visibility = Visibility.Collapsed;
        PanelBanks.Visibility = Visibility.Collapsed;
        PanelPaymentTypes.Visibility = Visibility.Collapsed;
        PanelReceiptVouchers.Visibility = Visibility.Collapsed;
        PanelPaymentVouchers.Visibility = Visibility.Collapsed;
        PanelExpenseSheet.Visibility = Visibility.Collapsed;
        PanelCounterpartySettlement.Visibility = Visibility.Collapsed;
        PanelAccountOffsets.Visibility = Visibility.Collapsed;
        PanelCashierAccounts.Visibility = Visibility.Collapsed;
        PanelCashierClose.Visibility = Visibility.Collapsed;
        PanelCheckOperations.Visibility = Visibility.Collapsed;
        PanelOpeningChecks.Visibility = Visibility.Collapsed;
        PanelFixedAssetEntry.Visibility = Visibility.Collapsed;
        PanelFixedAssetExit.Visibility = Visibility.Collapsed;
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

        if (_activeTopNav == TopNavSection.PriceList)
            await LoadPriceListAsync();
        else if (_activeTopNav == TopNavSection.Parties)
            await LoadPartiesAsync();
        else if (_activeTopNav == TopNavSection.PartyGroups)
            await LoadPartyGroupsAsync();
        else if (_activeTopNav == TopNavSection.SalesReturns)
            await LoadSalesReturnsAsync();
        else if (_activeTopNav == TopNavSection.PurchaseReturns)
            await LoadPurchaseReturnsAsync();
        else if (_activeTopNav == TopNavSection.Banks)
            await LoadBanksAsync();
        else if (_activeTopNav == TopNavSection.PaymentTypes)
            await LoadPaymentTypesAsync();
        else if (_activeTopNav == TopNavSection.ReceiptVouchers)
            await LoadReceiptVouchersAsync();
        else if (_activeTopNav == TopNavSection.PaymentVouchers)
            await LoadPaymentVouchersAsync();
        else if (_activeTopNav == TopNavSection.ExpenseSheet)
            await LoadExpenseSheetAsync();
        else if (_activeTopNav == TopNavSection.CounterpartySettlement)
            await LoadCounterpartySettlementAsync();
        else if (_activeTopNav == TopNavSection.AccountOffsets)
            await LoadAccountOffsetsAsync();
        else if (_activeTopNav == TopNavSection.CashierAccounts)
            await LoadCashierAccountsAsync();
        else if (_activeTopNav == TopNavSection.CashierClose)
            await LoadCashierCloseAsync();
        else if (_activeTopNav == TopNavSection.CheckOperations)
            await LoadCheckOperationsAsync();
        else if (_activeTopNav == TopNavSection.OpeningChecks)
            await LoadOpeningChecksAsync();
        else if (_activeTopNav == TopNavSection.FixedAssetEntry)
            await LoadFixedAssetEntryAsync();
        else if (_activeTopNav == TopNavSection.FixedAssetExit)
            await LoadFixedAssetExitAsync();
        else if (NavDashboard.IsChecked == true)
            await LoadDashboardAsync(fyId);
        else if (NavDocuments.IsChecked == true)
            await LoadDocumentsAsync(fyId);
        else if (NavAccounts.IsChecked == true)
            await LoadAccountsAsync(fyId);
        else if (NavCustomers.IsChecked == true)
            await LoadCustomersAsync();
        else if (NavSuppliers.IsChecked == true)
            await LoadSuppliersAsync();
        else if (NavSalesProformas.IsChecked == true)
            await LoadSalesProformasAsync(fyId);
        else if (NavSales.IsChecked == true)
            await LoadSalesAsync(fyId);
        else if (NavPurchaseProformas.IsChecked == true)
            await LoadPurchaseProformasAsync(fyId);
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
        else if (NavReports.IsChecked == true)
        {
            // Keep the currently displayed report intact when switching back to the Reports tab.
        }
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
        CardChecks.Text = PersianNumberHelper.ToPersianDigits(data.OutstandingChecks.ToString("N0"));
        RecentDocsGrid.ItemsSource = data.RecentDocuments;

        BuildBarChart(PerformanceChartHost, new[]
        {
            ("کل فروش", data.TotalSales, (Brush)FindResource("SuccessBrush")),
            ("بهای تمام‌شده", data.TotalPurchases, (Brush)FindResource("PrimaryNavyBrush")),
            ("هزینه‌های عملیاتی", data.OperatingExpenses, (Brush)FindResource("ErrorBrush")),
            ("سود خالص", data.NetProfit, (Brush)FindResource(data.NetProfit >= 0 ? "AccentTealBrush" : "ErrorBrush")),
        });

        BuildBarChart(LiquidityChartHost, new[]
        {
            ("موجودی صندوق", data.CashBalance, (Brush)FindResource("AccentTealBrush")),
            ("موجودی بانک", data.BankBalance, (Brush)FindResource("InfoBrush")),
            ("مطالبات", data.AccountsReceivable, (Brush)FindResource("WarningBrush")),
            ("بدهی‌ها", data.AccountsPayable, (Brush)FindResource("ErrorBrush")),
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
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };

            var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lbl = new TextBlock { Text = label, FontSize = 11.5, Foreground = (Brush)FindResource("TextLabelBrush") };
            var val = new TextBlock
            {
                Text = PersianNumberHelper.FormatMoneyRial(value),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("TextPrimaryBrush"),
            };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            header.Children.Add(lbl);
            header.Children.Add(val);

            var track = new Grid { Height = 9 };
            track.Children.Add(new Border
            {
                Background = (Brush)FindResource("DividerBrush"),
                CornerRadius = new CornerRadius(3),
            });

            if (ratio > 0.005)
            {
                var fillGrid = new Grid();
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ratio, GridUnitType.Star) });
                var bar = new Border { Background = brush, CornerRadius = new CornerRadius(3) };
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

        DocsCountText.Text = PersianNumberHelper.ToPersianDigits(docs.Count.ToString("N0"));
        DocsDebitSumText.Text = PersianNumberHelper.FormatMoneyRial(docs.Sum(d => d.TotalDebit));
        DocsCreditSumText.Text = PersianNumberHelper.FormatMoneyRial(docs.Sum(d => d.TotalCredit));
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

    private static void PopulateWarehouseFilter(ComboBox combo, List<Warehouse>? warehouses)
    {
        var prevId = (combo.SelectedItem as PartyFilterOption)?.Id;
        var opts = new List<PartyFilterOption> { new() { Id = null, Label = "همه انبارها" } };
        if (warehouses is not null)
        {
            foreach (var w in warehouses
                         .OrderByDescending(x => !x.IsScrapWarehouse && x.Code == "WH-01")
                         .ThenBy(x => x.IsScrapWarehouse)
                         .ThenBy(x => x.Code)
                         .ThenBy(x => x.Name))
                opts.Add(new PartyFilterOption { Id = w.Id, Label = w.Name });
        }
        combo.ItemsSource = opts;
        combo.SelectedItem = (prevId.HasValue ? opts.FirstOrDefault(o => o.Id == prevId.Value) : null) ?? opts[0];
    }

    private void ExportTableWithDialog(string defaultBaseName, string sheetTitle, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows)
    {
        if (rows.Count == 0)
        {
            ShowInfo("رکوردی برای خروجی گرفتن وجود ندارد.");
            return;
        }
        var sfd = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"{defaultBaseName}_{FormatJalaliAscii(DateTime.Today).Replace("/", "-")}",
            Filter = "فایل اکسل (*.xls)|*.xls|فایل CSV (*.csv)|*.csv",
            DefaultExt = ".xls",
            Title = "ذخیره خروجی گزارش",
        };
        if (sfd.ShowDialog(this) != true) return;
        try
        {
            var ext = System.IO.Path.GetExtension(sfd.FileName).ToLowerInvariant();
            if (ext == ".csv")
                BankExcelExporter.ExportToCsv(sfd.FileName, headers, rows);
            else
                BankExcelExporter.ExportToExcelXml(sfd.FileName, sheetTitle, headers, rows);
            ShowInfo("خروجی با موفقیت ذخیره شد.");
        }
        catch (Exception ex) { ShowError($"خطا در ذخیره فایل خروجی: {ex.Message}"); }
    }

    private static bool MatchesSalesSettlementFilter(SalesInvoiceSummary s, int idx) => idx switch
    {
        1 => s.CashAmount > 0m,
        2 => s.PosAmount > 0m,
        3 => s.BankTransferAmount > 0m,
        4 => s.CheckAmount > 0m,
        5 => s.CreditAmount > 0m,
        _ => true,
    };

    private static bool MatchesPurchaseSettlementFilter(PurchaseInvoiceSummary s, int idx) => idx switch
    {
        1 => s.CashAmount > 0m,
        2 => s.BankTransferAmount > 0m,
        3 => s.CheckAmount > 0m,
        4 => s.CreditAmount > 0m,
        _ => true,
    };

    private static bool MatchesReturnSettlementFilter(IEnumerable<ReturnSettlementMethod> methods, int idx, bool isSales)
    {
        if (idx <= 0) return true;
        ReturnSettlementMethod? target = isSales
            ? idx switch
            {
                1 => ReturnSettlementMethod.Credit,
                2 => ReturnSettlementMethod.Cash,
                3 => ReturnSettlementMethod.Pos,
                4 => ReturnSettlementMethod.BankTransfer,
                5 => ReturnSettlementMethod.Check,
                _ => null,
            }
            : idx switch
            {
                1 => ReturnSettlementMethod.Credit,
                2 => ReturnSettlementMethod.Cash,
                3 => ReturnSettlementMethod.BankTransfer,
                4 => ReturnSettlementMethod.Check,
                _ => null,
            };
        return !target.HasValue || methods.Contains(target.Value);
    }

    private async Task LoadSalesAsync(int fyId)
    {
        var data = await RunDbAsync(() => (
            Summaries: _salesService.GetSummaries(fyId),
            Warehouses: _warehouseService.GetWarehouses()
        ));
        if (data.Summaries is null) return;
        _salesSummaries = data.Summaries;

        _loadingSalesFilters = true;
        try
        {
            if (SalesWarehouseFilter is not null)
                PopulateWarehouseFilter(SalesWarehouseFilter, data.Warehouses);
        }
        finally { _loadingSalesFilters = false; }

        var confirmed = data.Summaries.Where(s => s.Invoice.Status == InvoiceStatus.Confirmed).ToList();
        SalesTotalCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.Invoice.Total));
        SalesPaidCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.PaidAmount));
        SalesRemainingCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.RemainingAmount));
        var profitSum = confirmed.Sum(s => s.EstimatedProfit);
        SalesProfitCard.Text = PersianNumberHelper.FormatMoneyRial(profitSum);
        SalesProfitCard.Foreground = profitSum >= 0m
            ? (Brush)FindResource("SuccessBrush")
            : (Brush)FindResource("DangerBrush");

        ApplySalesFilter();
    }

    private void ApplySalesFilter()
    {
        if (SalesGrid is null) return;
        var q = InputValidation.NormalizeDigits(SalesSearchBox?.Text).Trim();
        var fromDt = TryParseOptionalFilterJalali(SalesFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(SalesToDateBox?.Text);
        var statusIdx = SalesStatusFilter?.SelectedIndex ?? 0;
        var warehouseId = (SalesWarehouseFilter?.SelectedItem as PartyFilterOption)?.Id;
        var settlementIdx = SalesSettlementFilter?.SelectedIndex ?? 0;

        var filtered = _salesSummaries.Where(s =>
        {
            if (fromDt.HasValue && s.Invoice.Date.Date < fromDt.Value.Date) return false;
            if (toDt.HasValue && s.Invoice.Date.Date > toDt.Value.Date) return false;
            if (statusIdx == 1 && s.Invoice.Status != InvoiceStatus.Draft) return false;
            if (statusIdx == 2 && s.Invoice.Status != InvoiceStatus.Suspended) return false;
            if (statusIdx == 3 && s.Invoice.Status != InvoiceStatus.Confirmed) return false;
            if (statusIdx == 4 && s.Invoice.Status != InvoiceStatus.Cancelled) return false;
            if (warehouseId.HasValue && s.Invoice.WarehouseId != warehouseId.Value) return false;
            if (!MatchesSalesSettlementFilter(s, settlementIdx)) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return s.Invoice.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Invoice.Customer.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || InputValidation.NormalizeDigits(s.Invoice.Customer.Code).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (s.Invoice.Warehouse?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || s.SettlementSummary.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.StatusLabel.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        _lastFilteredSales = filtered;
        if (SalesFilterSummaryText is not null)
        {
            SalesFilterSummaryText.Text =
                $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString("N0"))} فاکتور  |  جمع: {PersianNumberHelper.FormatMoneyRial(filtered.Sum(x => x.Invoice.Total))}";
        }

        SalesGrid.ItemsSource = filtered.Select(s => new
        {
            s.Invoice.Id,
            s.Invoice.InvoiceNumber,
            s.Invoice.Date,
            Customer = s.Invoice.Customer.Name,
            Warehouse = s.Invoice.Warehouse?.Name ?? "—",
            s.SettlementSummary,
            TotalDiscount = s.Invoice.TotalDiscount,
            Total = s.Invoice.Total,
            s.PaidAmount,
            s.RemainingAmount,
            s.EstimatedProfit,
            Status = s.StatusLabel,
        }).ToList();
    }

    private void OnSalesFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingSalesFilters) return;
        ApplySalesFilter();
    }

    private void OnClearSalesFilters(object sender, RoutedEventArgs e)
    {
        _loadingSalesFilters = true;
        try
        {
            SalesSearchBox.Clear();
            SalesFromDateBox.Clear();
            SalesToDateBox.Clear();
            SalesStatusFilter.SelectedIndex = 0;
            if (SalesWarehouseFilter.Items.Count > 0) SalesWarehouseFilter.SelectedIndex = 0;
            SalesSettlementFilter.SelectedIndex = 0;
        }
        finally { _loadingSalesFilters = false; }
        ApplySalesFilter();
    }

    private async Task LoadPurchasesAsync(int fyId)
    {
        var data = await RunDbAsync(() => (
            Summaries: _purchaseService.GetSummaries(fyId),
            Warehouses: _warehouseService.GetWarehouses()
        ));
        if (data.Summaries is null) return;
        _purchaseSummaries = data.Summaries;

        _loadingPurchaseFilters = true;
        try
        {
            if (PurchaseWarehouseFilter is not null)
                PopulateWarehouseFilter(PurchaseWarehouseFilter, data.Warehouses);
        }
        finally { _loadingPurchaseFilters = false; }

        var confirmed = data.Summaries.Where(s => s.Invoice.Status == InvoiceStatus.Confirmed).ToList();
        PurchaseTotalCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.Invoice.Total));
        PurchasePaidCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.PaidAmount));
        PurchaseRemainingCard.Text = PersianNumberHelper.FormatMoneyRial(confirmed.Sum(s => s.RemainingAmount));
        var draftOrSusp = data.Summaries.Count(s => s.Invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Suspended);
        PurchaseDraftCountCard.Text = PersianNumberHelper.ToPersianDigits(draftOrSusp.ToString("N0"));

        ApplyPurchasesFilter();
    }

    private void ApplyPurchasesFilter()
    {
        if (PurchasesGrid is null) return;
        var q = InputValidation.NormalizeDigits(PurchaseSearchBox?.Text).Trim();
        var fromDt = TryParseOptionalFilterJalali(PurchaseFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(PurchaseToDateBox?.Text);
        var statusIdx = PurchaseStatusFilter?.SelectedIndex ?? 0;
        var warehouseId = (PurchaseWarehouseFilter?.SelectedItem as PartyFilterOption)?.Id;
        var settlementIdx = PurchaseSettlementFilter?.SelectedIndex ?? 0;

        var filtered = _purchaseSummaries.Where(s =>
        {
            if (fromDt.HasValue && s.Invoice.Date.Date < fromDt.Value.Date) return false;
            if (toDt.HasValue && s.Invoice.Date.Date > toDt.Value.Date) return false;
            if (statusIdx == 1 && s.Invoice.Status != InvoiceStatus.Draft) return false;
            if (statusIdx == 2 && s.Invoice.Status != InvoiceStatus.Suspended) return false;
            if (statusIdx == 3 && s.Invoice.Status != InvoiceStatus.Confirmed) return false;
            if (statusIdx == 4 && s.Invoice.Status != InvoiceStatus.Cancelled) return false;
            if (warehouseId.HasValue && s.Invoice.WarehouseId != warehouseId.Value) return false;
            if (!MatchesPurchaseSettlementFilter(s, settlementIdx)) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return s.Invoice.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || (s.Invoice.SupplierInvoiceNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || s.Invoice.Supplier.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || InputValidation.NormalizeDigits(s.Invoice.Supplier.Code).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (s.Invoice.Warehouse?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || s.SettlementSummary.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.StatusLabel.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        _lastFilteredPurchases = filtered;
        if (PurchaseFilterSummaryText is not null)
        {
            PurchaseFilterSummaryText.Text =
                $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString("N0"))} فاکتور  |  جمع: {PersianNumberHelper.FormatMoneyRial(filtered.Sum(x => x.Invoice.Total))}";
        }

        PurchasesGrid.ItemsSource = filtered.Select(s => new
        {
            s.Invoice.Id,
            s.Invoice.InvoiceNumber,
            SupplierInvoiceNumber = string.IsNullOrWhiteSpace(s.Invoice.SupplierInvoiceNumber) ? "—" : s.Invoice.SupplierInvoiceNumber,
            s.Invoice.Date,
            Supplier = s.Invoice.Supplier.Name,
            Warehouse = s.Invoice.Warehouse?.Name ?? "—",
            s.SettlementSummary,
            TotalDiscount = s.Invoice.TotalDiscount,
            Total = s.Invoice.Total,
            s.PaidAmount,
            s.RemainingAmount,
            Status = s.StatusLabel,
        }).ToList();
    }

    private void OnPurchaseFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingPurchaseFilters) return;
        ApplyPurchasesFilter();
    }

    private void OnClearPurchaseFilters(object sender, RoutedEventArgs e)
    {
        _loadingPurchaseFilters = true;
        try
        {
            PurchaseSearchBox.Clear();
            PurchaseFromDateBox.Clear();
            PurchaseToDateBox.Clear();
            PurchaseStatusFilter.SelectedIndex = 0;
            if (PurchaseWarehouseFilter.Items.Count > 0) PurchaseWarehouseFilter.SelectedIndex = 0;
            PurchaseSettlementFilter.SelectedIndex = 0;
        }
        finally { _loadingPurchaseFilters = false; }
        ApplyPurchasesFilter();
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
        _checksCache = list;
        ChecksGrid.ItemsSource = list.Select(c => new
        {
            c.Id,
            c.CheckNumber, Bank = c.BankName ?? "-", c.Amount, c.DueDate,
            Type = c.Type == CheckType.Received ? "دریافتی" : "پرداختنی",
            Status = BankHelper.CheckStatusLabel(c.Status),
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
        var data = await RunDbAsync(() => (
            Company: _companyService.GetCompany(),
            SaleTypes: _priceListService.GetSaleTypes()
        ));
        if (data.Company is null) return;
        SettingsCompanyName.Text = data.Company.Name;
        SettingsEconomicCode.Text = data.Company.EconomicCode ?? "";
        SettingsNationalId.Text = data.Company.NationalId ?? "";
        SettingsPhone.Text = data.Company.Phone ?? "";
        SettingsAddress.Text = data.Company.Address ?? "";
        SettingsCapital.Text = data.Company.Capital.ToString("0");

        _saleTypes = data.SaleTypes;
        _saleTypeSettingsVms = data.SaleTypes
            .OrderBy(t => t.SlotNumber)
            .Select(t => new SaleTypeSettingVm { Id = t.Id, SlotNumber = t.SlotNumber, Name = t.Name, IsActive = t.IsActive })
            .ToList();
        SaleTypesSettingsList.ItemsSource = _saleTypeSettingsVms;
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);

    private void ShowInfo(string message) =>
        MessageBox.Show(this, message, "اطلاع", MessageBoxButton.OK, MessageBoxImage.Information);

    // --- Document handlers ---

    private async void OnNewDocument(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var accounts = await Task.Run(() => _accountService.GetAll(_fiscalYear.Id).Where(a => !a.IsGroup).ToList());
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

    private void SetReportColumns(params (string Header, string BindingPath, DataGridLength Width)[] columns)
    {
        ReportGrid.Columns.Clear();
        foreach (var (header, path, width) in columns)
        {
            ReportGrid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path),
                Width = width,
            });
        }
    }

    private async void OnTrialBalance(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await RunDbAsync(() => _documentService.GetTrialBalance(fyId));
        if (rows is null) return;

        var items = rows.Select(r => new
        {
            Code = r.AccountCode,
            Name = r.AccountName,
            TotalDebit = PersianNumberHelper.FormatMoney(r.TotalDebit),
            TotalCredit = PersianNumberHelper.FormatMoney(r.TotalCredit),
            BalanceDebit = PersianNumberHelper.FormatMoney(r.BalanceDebit),
            BalanceCredit = PersianNumberHelper.FormatMoney(r.BalanceCredit),
        }).ToList();

        items.Add(new
        {
            Code = "",
            Name = "جمع کل",
            TotalDebit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.TotalDebit)),
            TotalCredit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.TotalCredit)),
            BalanceDebit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.BalanceDebit)),
            BalanceCredit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.BalanceCredit)),
        });

        ReportTitle.Text = "تراز آزمایشی (۴ ستونی)";
        SetReportColumns(
            ("کد حساب", "Code", new DataGridLength(100)),
            ("نام حساب", "Name", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("جمع بدهکار", "TotalDebit", new DataGridLength(145)),
            ("جمع بستانکار", "TotalCredit", new DataGridLength(145)),
            ("مانده بدهکار", "BalanceDebit", new DataGridLength(145)),
            ("مانده بستانکار", "BalanceCredit", new DataGridLength(145)));
        ReportGrid.ItemsSource = items;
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
        var data = await Task.Run(() =>
        {
            var customers = _customerSupplierService.GetCustomers().Where(c => c.IsActive).ToList();
            var sellers = _partyService.GetActiveSellers();
            var warehouses = _warehouseService.GetWarehouses(activeOnly: true);
            var productsWithStock = _inventoryService.GetProductsWithStock();
            var treasury = _treasuryService.GetAccounts();
            var balances = _customerSupplierService.GetCustomerBalances();
            var saleTypes = _priceListService.GetSaleTypes();
            var priceMaps = saleTypes.ToDictionary(st => st.Id, st => _priceListService.GetSaleTypePriceMap(st.Id));
            var rules = _discountService.GetAllRules();
            var posTerminals = _posTerminalService.GetTerminals(includeInactive: false);
            return (
                Customers: customers,
                Sellers: sellers,
                Warehouses: warehouses,
                Products: productsWithStock.Select(x => x.Product).ToList(),
                StockMap: productsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
                Treasury: treasury,
                CustomerBalances: balances,
                SaleTypes: saleTypes,
                SaleTypePrices: priceMaps,
                DiscountRules: rules,
                PosTerminals: posTerminals
            );
        });
        if (data.Customers.Count == 0) { ShowError("مشتری فعالی وجود ندارد. ابتدا یک مشتری فعال ثبت کنید."); return; }
        if (data.Products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        _treasuryAccounts = data.Treasury;
        var dlg = new Dialogs.SalesInvoiceDialog(
            data.Customers, data.Products, data.Treasury, data.StockMap, data.CustomerBalances,
            data.SaleTypes, data.SaleTypePrices, data.DiscountRules,
            data.Sellers, (cid, amt) => _partyService.CheckCustomerCreditStatus(cid, amt),
            data.PosTerminals, App.DatabasePath, _fiscalYear.Id, App.CurrentUsername,
            warehouses: data.Warehouses)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var confirmImmediately = !dlg.SaveAsDraft && !dlg.SaveAsSuspended;
            await Task.Run(() => _salesService.CreateAdvanced(
                fyId, dlg.InvoiceDate, dlg.CustomerId, dlg.CashAccountId, dlg.Items,
                dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Settlements, null, dlg.SelectedSaleTypeId,
                dlg.SelectedSellerPartyId, allowCreditLimitWarning: true,
                warehouseId: dlg.SelectedWarehouseId, dutiesRate: dlg.DutiesRate, otherCharges: dlg.OtherCharges,
                notes: dlg.Notes, confirmImmediately: confirmImmediately, saveAsSuspended: dlg.SaveAsSuspended));
            await LoadSalesAsync(fyId);
            ShowInfo(confirmImmediately
                ? "فاکتور فروش، تسویه‌ها، موجودی انبار و سند حسابداری آن ثبت شد."
                : dlg.SaveAsSuspended
                    ? "فاکتور فروش به‌صورت معلق ذخیره شد (بدون اثر مالی یا انبار)."
                    : "فاکتور فروش به‌صورت پیش‌نویس ذخیره شد (بدون اثر مالی یا انبار).");
        }
        catch (Exception ex)
        {
            if (dlg.VerifiedPosTransaction is not null)
            {
                ShowError($"پرداخت کارتخوان (پیگیری: {dlg.VerifiedPosTransaction.TraceNumber ?? dlg.VerifiedPosTransaction.ReferenceNumber ?? "—"}) با موفقیت انجام شده، اما ثبت فاکتور با خطا مواجه شد.\n\nتراکنش در بخش «بانک‌ها ← بازیابی تراکنش کارتخوان» ذخیره شده است تا بتوانید بدون کسر مجدد آن را بازیابی کنید.\n\nعلت خطا: {ex.Message}");
            }
            else
            {
                ShowError(ex.Message);
            }
        }
    }

    private int? GetSelectedSalesInvoiceId()
    {
        if (SalesGrid.SelectedItem is not { } row) return null;
        var idProp = row.GetType().GetProperty("Id");
        return idProp?.GetValue(row) as int?;
    }

    private async void OnViewSalesInvoiceDetails(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Summary: _salesService.GetSummaryById(invoiceId.Value),
            History: _salesService.GetInvoiceHistory(invoiceId.Value),
            Company: _companyService.GetCompany()
        ));
        if (data.Summary is null) { ShowError("فاکتور انتخاب‌شده یافت نشد."); return; }
        Dialogs.SalesInvoiceDetailsDialog? details = null;
        details = new Dialogs.SalesInvoiceDetailsDialog(
            data.Summary,
            data.History,
            onPrint: () => Dialogs.InvoicePrintHelper.ShowSalesInvoicePreview(details!, data.Summary, data.Company, isReprint: true),
            onCreateReturn: () =>
            {
                details?.Close();
                OpenNewSalesReturnForInvoice(data.Summary.Invoice.CustomerId, data.Summary.Invoice.Id);
            })
        { Owner = this };
        details.ShowDialog();
    }

    private void OnSalesGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedSalesInvoiceId().HasValue)
            OnViewSalesInvoiceDetails(sender, e);
    }

    private async void OnEditSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var data = await Task.Run(() =>
        {
            var summary = _salesService.GetSummaryById(invoiceId.Value);
            var customers = _customerSupplierService.GetCustomers();
            var sellers = _partyService.GetActiveSellers();
            var warehouses = _warehouseService.GetWarehouses();
            var productsWithStock = _inventoryService.GetProductsWithStock();
            var treasury = _treasuryService.GetAccounts();
            var balances = _customerSupplierService.GetCustomerBalances();
            var saleTypes = _priceListService.GetSaleTypes();
            var priceMaps = saleTypes.ToDictionary(st => st.Id, st => _priceListService.GetSaleTypePriceMap(st.Id));
            var rules = _discountService.GetAllRules();
            var posTerminals = _posTerminalService.GetTerminals(includeInactive: false);
            return (summary, customers, sellers, warehouses, productsWithStock, treasury, balances, saleTypes, priceMaps, rules, posTerminals);
        });
        if (data.summary is null) { ShowError("فاکتور فروش یافت نشد."); return; }
        if (data.summary.Invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
        {
            ShowError("فقط فاکتورهای پیش‌نویس یا معلق قابل ویرایش هستند.");
            return;
        }
        var dlg = new Dialogs.SalesInvoiceDialog(
            data.customers,
            data.productsWithStock.Select(x => x.Product).ToList(),
            data.treasury,
            data.productsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.balances,
            data.saleTypes,
            data.priceMaps,
            data.rules,
            data.sellers,
            (cid, amt) => _partyService.CheckCustomerCreditStatus(cid, amt),
            data.posTerminals,
            App.DatabasePath,
            data.summary.Invoice.FiscalYearId,
            App.CurrentUsername,
            warehouses: data.warehouses,
            existingDraft: data.summary.Invoice)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var confirmNow = !dlg.SaveAsDraft && !dlg.SaveAsSuspended;
            await Task.Run(() =>
            {
                _salesService.UpdateDraft(
                    invoiceId.Value, dlg.InvoiceDate, dlg.CustomerId, dlg.CashAccountId, dlg.Items,
                    dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Settlements, null,
                    dlg.SelectedSaleTypeId, dlg.SelectedSellerPartyId, dlg.SelectedWarehouseId,
                    dlg.DutiesRate, dlg.OtherCharges, dlg.Notes, dlg.SaveAsSuspended);
                if (confirmNow)
                    _salesService.Confirm(invoiceId.Value, allowCreditLimitWarning: true);
            });
            await LoadSalesAsync(_fiscalYear.Id);
            ShowInfo(confirmNow
                ? "فاکتور فروش ویرایش و به‌صورت قطعی تأیید شد."
                : dlg.SaveAsSuspended
                    ? "فاکتور فروش به‌روزرسانی و معلق شد."
                    : "پیش‌نویس فاکتور فروش به‌روزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConfirmSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var summary = await Task.Run(() => _salesService.GetSummaryById(invoiceId.Value));
        if (summary is null) { ShowError("فاکتور فروش یافت نشد."); return; }
        if (summary.Invoice.Status == InvoiceStatus.Confirmed) { ShowInfo("این فاکتور قبلاً تأیید قطعی شده است."); return; }
        if (summary.Invoice.Status == InvoiceStatus.Cancelled) { ShowError("فاکتور باطل‌شده قابل تأیید نیست."); return; }
        if (MessageBox.Show(this,
                $"آیا فاکتور فروش شماره {PersianNumberHelper.ToPersianDigits(summary.Invoice.InvoiceNumber.ToString())} به‌صورت قطعی تأیید و سند حسابداری/انبار آن ثبت شود؟",
                "تأیید قطعی فاکتور فروش", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await Task.Run(() => _salesService.Confirm(invoiceId.Value, allowCreditLimitWarning: true));
            await LoadSalesAsync(_fiscalYear.Id);
            ShowInfo("فاکتور فروش تأیید قطعی شد و سند حسابداری، موجودی انبار و تسویه‌ها اعمال شدند.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnToggleSuspendSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var summary = await Task.Run(() => _salesService.GetSummaryById(invoiceId.Value));
        if (summary is null) { ShowError("فاکتور فروش یافت نشد."); return; }
        try
        {
            if (summary.Invoice.Status == InvoiceStatus.Draft)
            {
                await Task.Run(() => _salesService.Suspend(invoiceId.Value));
                await LoadSalesAsync(_fiscalYear.Id);
                ShowInfo("فاکتور فروش معلق شد.");
            }
            else if (summary.Invoice.Status == InvoiceStatus.Suspended)
            {
                await Task.Run(() => _salesService.ResumeToDraft(invoiceId.Value));
                await LoadSalesAsync(_fiscalYear.Id);
                ShowInfo("فاکتور فروش به حالت پیش‌نویس بازگردانده شد.");
            }
            else
            {
                ShowError("فقط فاکتورهای پیش‌نویس یا معلق قابل تعلیق یا بازگردانی هستند.");
            }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnPrintSalesInvoice(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Summary: _salesService.GetSummaryById(invoiceId.Value),
            Company: _companyService.GetCompany()
        ));
        if (data.Summary is null) { ShowError("فاکتور فروش یافت نشد."); return; }
        Dialogs.InvoicePrintHelper.ShowSalesInvoicePreview(this, data.Summary, data.Company, isReprint: true);
    }

    private void OnExportSales(object sender, RoutedEventArgs e)
    {
        var headers = new[] { "شماره", "تاریخ", "کد مشتری", "مشتری", "انبار", "فروشنده", "نوع فروش", "روش تسویه", "تخفیف کل", "مالیات", "عوارض", "حمل", "سایر هزینه‌ها", "جمع کل", "دریافتی", "مانده", "سود تقریبی", "وضعیت" };
        var rows = _lastFilteredSales.Select(s => (IReadOnlyList<object?>)new object?[]
        {
            s.Invoice.InvoiceNumber,
            FormatJalaliAscii(s.Invoice.Date),
            s.Invoice.Customer.Code,
            s.Invoice.Customer.Name,
            s.Invoice.Warehouse?.Name ?? "—",
            s.Invoice.SellerParty?.DisplayName ?? "—",
            s.Invoice.SaleType?.Name ?? "قیمت اصلی فروش",
            s.SettlementSummary,
            s.Invoice.TotalDiscount,
            s.Invoice.TaxAmount,
            s.Invoice.DutiesAmount,
            s.Invoice.ShippingCost,
            s.Invoice.OtherCharges,
            s.Invoice.Total,
            s.PaidAmount,
            s.RemainingAmount,
            s.EstimatedProfit,
            s.StatusLabel,
        }).ToList();
        ExportTableWithDialog("SalesInvoices", "فاکتورهای فروش", headers, rows);
    }

    private void OnCreateReturnFromSalesInvoice(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش تأییدشده را انتخاب کنید."); return; }
        var summary = _salesSummaries.FirstOrDefault(s => s.Invoice.Id == invoiceId.Value);
        if (summary is null) { ShowError("فاکتور فروش یافت نشد."); return; }
        if (summary.Invoice.Status != InvoiceStatus.Confirmed)
        {
            ShowError("صدور برگشت از فروش فقط برای فاکتورهای تأییدشده مجاز است.");
            return;
        }
        OpenNewSalesReturnForInvoice(summary.Invoice.CustomerId, summary.Invoice.Id);
    }

    private async void OnAddSalesInvoicePayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Summary: _salesService.GetSummaryById(invoiceId.Value),
            Treasury: _treasuryService.GetAccounts(),
            PosTerminals: _posTerminalService.GetTerminals(includeInactive: false)
        ));
        if (data.Summary is null) { ShowError("فاکتور انتخاب‌شده یافت نشد."); return; }
        if (data.Summary.Invoice.Status != InvoiceStatus.Confirmed)
        {
            ShowError("ثبت دریافت فقط برای فاکتورهای تأییدشده مجاز است (نه پیش‌نویس، معلق یا باطل‌شده).");
            return;
        }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        _treasuryAccounts = data.Treasury;

        var dlg = new Dialogs.ReceiptDialog(
            data.Treasury,
            new List<Customer> { data.Summary.Invoice.Customer },
            new List<SalesInvoice> { data.Summary.Invoice },
            data.PosTerminals)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        PosTransaction? posTxn = null;
        try
        {
            var date = dlg.Date;
            var accountId = dlg.AccountId;
            var amount = dlg.Amount;
            var description = string.IsNullOrWhiteSpace(dlg.Description)
                ? $"تسویه فاکتور فروش {data.Summary.Invoice.InvoiceNumber}"
                : dlg.Description;
            var payType = dlg.PaymentType;
            string? refNum = null;
            int? posTermId = null;

            if (dlg.SelectedPosTerminal is not null)
            {
                var posDlg = new Dialogs.PosPaymentProgressDialog(
                    App.DatabasePath, fyId, dlg.SelectedPosTerminal, amount, App.CurrentUsername,
                    data.Summary.Invoice.InvoiceNumber.ToString())
                { Owner = this };
                if (posDlg.ShowDialog() != true || posDlg.SucceededTransaction is null)
                {
                    ShowError("پرداخت از طریق کارتخوان تکمیل نشد.");
                    return;
                }
                posTxn = posDlg.SucceededTransaction;
                posTermId = posTxn.PosTerminalId;
                refNum = posTxn.ReferenceNumber ?? posTxn.TraceNumber;
            }

            await Task.Run(() => _salesService.AddPayment(
                invoiceId.Value, date, accountId, amount, payType, description,
                refNum, posTermId, posTxn?.Id));
            await LoadSalesAsync(fyId);
            ShowInfo("دریافت جدید برای فاکتور فروش ثبت شد.");
        }
        catch (Exception ex)
        {
            if (posTxn is not null)
                ShowError($"پرداخت کارتخوان موفق بود اما ثبت رسید فاکتور خطا داد. برای بازیابی به «بانک‌ها ← بازیابی تراکنش کارتخوان» مراجعه کنید.\n{ex.Message}");
            else
                ShowError(ex.Message);
        }
    }

    private async void OnCancelSalesInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedSalesInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور فروش را انتخاب کنید."); return; }
        var reason = PromptCancelReason("ابطال فاکتور فروش");
        if (reason is null) return;
        try
        {
            await Task.Run(() => _salesService.Cancel(invoiceId.Value, reason));
            await LoadSalesAsync(_fiscalYear.Id);
            ShowInfo("فاکتور فروش باطل شد و سند معکوس حسابداری (در صورت قطعی‌بودن) ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private int? GetSelectedPurchaseInvoiceId()
    {
        if (PurchasesGrid.SelectedItem is not { } row) return null;
        var idProp = row.GetType().GetProperty("Id");
        return idProp?.GetValue(row) as int?;
    }

    private void OnPurchasesGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedPurchaseInvoiceId().HasValue)
            OnViewPurchaseInvoiceDetails(sender, e);
    }

    private async void OnNewPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var data = await Task.Run(() =>
        {
            var suppliers = _customerSupplierService.GetSuppliers().Where(s => s.IsActive).ToList();
            var productsWithStock = _inventoryService.GetProductsWithStock();
            var treasury = _treasuryService.GetAccounts();
            var supplierBalances = _customerSupplierService.GetSupplierBalances();
            var warehouses = _warehouseService.GetWarehouses(activeOnly: true);
            return (
                Suppliers: suppliers,
                Products: productsWithStock.Select(x => x.Product).ToList(),
                StockMap: productsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
                Treasury: treasury,
                SupplierBalances: supplierBalances,
                Warehouses: warehouses
            );
        });
        if (data.Suppliers.Count == 0) { ShowError("تامین‌کننده فعالی وجود ندارد. ابتدا یک تامین‌کننده فعال ثبت کنید."); return; }
        if (data.Products.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        _treasuryAccounts = data.Treasury;
        var dlg = new Dialogs.PurchaseInvoiceDialog(
            data.Suppliers, data.Products, data.Treasury, data.StockMap, data.SupplierBalances, data.Warehouses)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var confirmImmediately = !dlg.SaveAsDraft && !dlg.SaveAsSuspended;
            await Task.Run(() => _purchaseService.CreateAdvanced(
                fyId, dlg.InvoiceDate, dlg.SupplierId, dlg.InvoiceType, dlg.CashAccountId, dlg.Items,
                dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping,
                warehouseId: dlg.SelectedWarehouseId,
                supplierInvoiceNumber: dlg.SupplierInvoiceNumber,
                supplierInvoiceDate: dlg.SupplierInvoiceDate,
                dutiesRate: dlg.DutiesRate,
                otherCharges: dlg.OtherCharges,
                notes: dlg.Notes,
                settlements: dlg.Settlements,
                confirmImmediately: confirmImmediately,
                saveAsSuspended: dlg.SaveAsSuspended));
            await LoadPurchasesAsync(fyId);
            ShowInfo(confirmImmediately
                ? "فاکتور خرید، افزایش موجودی انبار، بهای تمام‌شده و سند حسابداری آن ثبت شد."
                : dlg.SaveAsSuspended
                    ? "فاکتور خرید به‌صورت معلق ذخیره شد (بدون اثر مالی یا انبار)."
                    : "فاکتور خرید به‌صورت پیش‌نویس ذخیره شد (بدون اثر مالی یا انبار).");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnViewPurchaseInvoiceDetails(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Summary: _purchaseService.GetSummaryById(invoiceId.Value),
            History: _purchaseService.GetInvoiceHistory(invoiceId.Value),
            Company: _companyService.GetCompany()
        ));
        if (data.Summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        Dialogs.PurchaseInvoiceDetailsDialog? details = null;
        details = new Dialogs.PurchaseInvoiceDetailsDialog(
            data.Summary,
            data.History,
            onPrint: () => Dialogs.InvoicePrintHelper.ShowPurchaseInvoicePreview(details!, data.Summary, data.Company, isReprint: true),
            onCreateReturn: () =>
            {
                details?.Close();
                OpenNewPurchaseReturnForInvoice(data.Summary.Invoice.SupplierId, data.Summary.Invoice.Id);
            })
        { Owner = this };
        details.ShowDialog();
    }

    private async void OnEditPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var data = await Task.Run(() =>
        {
            var summary = _purchaseService.GetSummaryById(invoiceId.Value);
            var suppliers = _customerSupplierService.GetSuppliers();
            var productsWithStock = _inventoryService.GetProductsWithStock();
            var treasury = _treasuryService.GetAccounts();
            var supplierBalances = _customerSupplierService.GetSupplierBalances();
            var warehouses = _warehouseService.GetWarehouses();
            return (summary, suppliers, productsWithStock, treasury, supplierBalances, warehouses);
        });
        if (data.summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        if (data.summary.Invoice.Status is not (InvoiceStatus.Draft or InvoiceStatus.Suspended))
        {
            ShowError("فقط فاکتورهای خرید پیش‌نویس یا معلق قابل ویرایش هستند.");
            return;
        }
        var dlg = new Dialogs.PurchaseInvoiceDialog(
            data.suppliers,
            data.productsWithStock.Select(x => x.Product).ToList(),
            data.treasury,
            data.productsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.supplierBalances,
            data.warehouses,
            existingDraft: data.summary.Invoice)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var confirmNow = !dlg.SaveAsDraft && !dlg.SaveAsSuspended;
            await Task.Run(() =>
            {
                _purchaseService.UpdateDraft(
                    invoiceId.Value, dlg.InvoiceDate, dlg.SupplierId, dlg.InvoiceType, dlg.CashAccountId, dlg.Items,
                    dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping,
                    dlg.SelectedWarehouseId, dlg.SupplierInvoiceNumber, dlg.SupplierInvoiceDate,
                    dlg.DutiesRate, dlg.OtherCharges, dlg.Notes, dlg.Settlements, dlg.SaveAsSuspended);
                if (confirmNow)
                    _purchaseService.Confirm(invoiceId.Value);
            });
            await LoadPurchasesAsync(_fiscalYear.Id);
            ShowInfo(confirmNow
                ? "فاکتور خرید ویرایش و به‌صورت قطعی تأیید شد."
                : dlg.SaveAsSuspended
                    ? "فاکتور خرید به‌روزرسانی و معلق شد."
                    : "پیش‌نویس فاکتور خرید به‌روزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConfirmPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var summary = await Task.Run(() => _purchaseService.GetSummaryById(invoiceId.Value));
        if (summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        if (summary.Invoice.Status == InvoiceStatus.Confirmed) { ShowInfo("این فاکتور قبلاً تأیید قطعی شده است."); return; }
        if (summary.Invoice.Status == InvoiceStatus.Cancelled) { ShowError("فاکتور باطل‌شده قابل تأیید نیست."); return; }
        if (MessageBox.Show(this,
                $"آیا فاکتور خرید شماره {PersianNumberHelper.ToPersianDigits(summary.Invoice.InvoiceNumber.ToString())} به‌صورت قطعی تأیید و سند حسابداری/ورود انبار آن ثبت شود؟",
                "تأیید قطعی فاکتور خرید", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await Task.Run(() => _purchaseService.Confirm(invoiceId.Value));
            await LoadPurchasesAsync(_fiscalYear.Id);
            ShowInfo("فاکتور خرید تأیید قطعی شد و سند حسابداری، موجودی انبار و بهای تمام‌شده اعمال شدند.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnToggleSuspendPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var summary = await Task.Run(() => _purchaseService.GetSummaryById(invoiceId.Value));
        if (summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        try
        {
            if (summary.Invoice.Status == InvoiceStatus.Draft)
            {
                await Task.Run(() => _purchaseService.Suspend(invoiceId.Value));
                await LoadPurchasesAsync(_fiscalYear.Id);
                ShowInfo("فاکتور خرید معلق شد.");
            }
            else if (summary.Invoice.Status == InvoiceStatus.Suspended)
            {
                await Task.Run(() => _purchaseService.ResumeToDraft(invoiceId.Value));
                await LoadPurchasesAsync(_fiscalYear.Id);
                ShowInfo("فاکتور خرید به حالت پیش‌نویس بازگردانده شد.");
            }
            else
            {
                ShowError("فقط فاکتورهای پیش‌نویس یا معلق قابل تعلیق یا بازگردانی هستند.");
            }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAddPurchaseInvoicePayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Summary: _purchaseService.GetSummaryById(invoiceId.Value),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        if (data.Summary.Invoice.Status != InvoiceStatus.Confirmed)
        {
            ShowError("ثبت پرداخت فقط برای فاکتورهای خرید تأییدشده مجاز است (نه پیش‌نویس، معلق یا باطل‌شده).");
            return;
        }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        _treasuryAccounts = data.Treasury;

        var dlg = new Dialogs.PaymentDialog(
            data.Treasury,
            new List<Supplier> { data.Summary.Invoice.Supplier },
            new List<PurchaseInvoice> { data.Summary.Invoice })
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var selectedTreasury = data.Treasury.FirstOrDefault(t => t.Id == dlg.AccountId);
            var payType = selectedTreasury?.Type == TreasuryAccountType.Bank
                ? ReceiptPaymentType.BankTransfer
                : ReceiptPaymentType.Cash;
            var description = string.IsNullOrWhiteSpace(dlg.Description)
                ? $"پرداخت بابت فاکتور خرید {data.Summary.Invoice.InvoiceNumber}"
                : dlg.Description;
            await Task.Run(() => _purchaseService.AddPayment(invoiceId.Value, dlg.Date, dlg.AccountId, dlg.Amount, payType, description));
            await LoadPurchasesAsync(fyId);
            ShowInfo("پرداخت جدید برای فاکتور خرید ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnPrintPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Summary: _purchaseService.GetSummaryById(invoiceId.Value),
            Company: _companyService.GetCompany()
        ));
        if (data.Summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        Dialogs.InvoicePrintHelper.ShowPurchaseInvoicePreview(this, data.Summary, data.Company, isReprint: true);
    }

    private void OnExportPurchases(object sender, RoutedEventArgs e)
    {
        var headers = new[] { "شماره", "ش.ف تأمین‌کننده", "تاریخ", "کد تأمین‌کننده", "تأمین‌کننده", "انبار", "روش تسویه", "تخفیف کل", "مالیات", "عوارض", "حمل", "سایر هزینه‌ها", "جمع کل", "پرداختی", "مانده", "وضعیت" };
        var rows = _lastFilteredPurchases.Select(s => (IReadOnlyList<object?>)new object?[]
        {
            s.Invoice.InvoiceNumber,
            s.Invoice.SupplierInvoiceNumber ?? "—",
            FormatJalaliAscii(s.Invoice.Date),
            s.Invoice.Supplier.Code,
            s.Invoice.Supplier.Name,
            s.Invoice.Warehouse?.Name ?? "—",
            s.SettlementSummary,
            s.Invoice.TotalDiscount,
            s.Invoice.TaxAmount,
            s.Invoice.DutiesAmount,
            s.Invoice.ShippingCost,
            s.Invoice.OtherCharges,
            s.Invoice.Total,
            s.PaidAmount,
            s.RemainingAmount,
            s.StatusLabel,
        }).ToList();
        ExportTableWithDialog("PurchaseInvoices", "فاکتورهای خرید", headers, rows);
    }

    private void OnCreateReturnFromPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید تأییدشده را انتخاب کنید."); return; }
        var summary = _purchaseSummaries.FirstOrDefault(s => s.Invoice.Id == invoiceId.Value);
        if (summary is null) { ShowError("فاکتور خرید یافت نشد."); return; }
        if (summary.Invoice.Status != InvoiceStatus.Confirmed)
        {
            ShowError("صدور برگشت از خرید فقط برای فاکتورهای تأییدشده مجاز است.");
            return;
        }
        OpenNewPurchaseReturnForInvoice(summary.Invoice.SupplierId, summary.Invoice.Id);
    }

    private async void OnCancelPurchaseInvoice(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var invoiceId = GetSelectedPurchaseInvoiceId();
        if (!invoiceId.HasValue) { ShowInfo("یک فاکتور خرید را انتخاب کنید."); return; }
        var reason = PromptCancelReason("ابطال فاکتور خرید");
        if (reason is null) return;
        try
        {
            await Task.Run(() => _purchaseService.Cancel(invoiceId.Value, reason));
            await LoadPurchasesAsync(_fiscalYear.Id);
            ShowInfo("فاکتور خرید باطل شد و سند معکوس حسابداری (در صورت قطعی‌بودن) ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    // --- Sales Proforma handlers ---

    private static string FormatJalaliCompact(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    private static string FormatJalaliAscii(DateTime dt)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(dt);
        return $"{y:0000}/{m:00}/{d:00}";
    }

    private static ProformaStatus? MapStatusFilterIndex(int idx) => idx switch
    {
        1 => ProformaStatus.Draft,
        2 => ProformaStatus.Registered,
        3 => ProformaStatus.Expired,
        4 => ProformaStatus.Converted,
        5 => ProformaStatus.Cancelled,
        _ => null,
    };

    private async Task LoadSalesProformasAsync(int fyId)
    {
        var list = await RunDbAsync(() => _salesProformaService.GetAll(fyId));
        if (list is null) return;
        _salesProformas = list;

        SpCountCard.Text = PersianNumberHelper.ToPersianDigits(list.Count.ToString("N0"));
        SpActiveCard.Text = PersianNumberHelper.ToPersianDigits(
            list.Count(p => ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil) is ProformaStatus.Registered or ProformaStatus.Draft).ToString("N0"));
        SpConvertedCard.Text = PersianNumberHelper.ToPersianDigits(
            list.Count(p => p.Status == ProformaStatus.Converted).ToString("N0"));
        SpTotalCard.Text = PersianNumberHelper.FormatMoneyRial(
            list.Where(p => p.Status != ProformaStatus.Cancelled).Sum(p => p.Total));

        ApplySalesProformaFilter();
    }

    private void ApplySalesProformaFilter()
    {
        var q = InputValidation.NormalizeDigits(SalesProformaSearchBox?.Text).Trim();
        var statusFilter = MapStatusFilterIndex(SalesProformaStatusFilter?.SelectedIndex ?? 0);

        var filtered = _salesProformas.Where(p =>
        {
            var eff = ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil);
            if (statusFilter.HasValue && eff != statusFilter.Value) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return p.ProformaNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.Customer?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || FormatJalaliAscii(p.IssueDate).Contains(q, StringComparison.OrdinalIgnoreCase)
                || FormatJalaliAscii(p.ValidUntil).Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        SalesProformasGrid.ItemsSource = filtered.Select(p =>
        {
            var eff = ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil);
            return new
            {
                p.Id,
                p.ProformaNumber,
                IssueDateJalali = FormatJalaliCompact(p.IssueDate),
                ValidUntilJalali = FormatJalaliCompact(p.ValidUntil),
                CustomerName = p.Customer?.Name ?? "—",
                p.TotalDiscount,
                p.Total,
                StatusText = ProformaHelper.StatusLabel(eff),
                ConvertedInvoiceText = p.ConvertedSalesInvoice is not null
                    ? $"فاکتور {PersianNumberHelper.ToPersianDigits(p.ConvertedSalesInvoice.InvoiceNumber.ToString())}"
                    : "—",
            };
        }).ToList();
    }

    private void OnSalesProformaFilterChanged(object sender, EventArgs e)
    {
        if (_isInitialized && SalesProformasGrid is not null)
            ApplySalesProformaFilter();
    }

    private int? GetSelectedSalesProformaId()
    {
        if (SalesProformasGrid.SelectedItem is not { } row) return null;
        return row.GetType().GetProperty("Id")?.GetValue(row) as int?;
    }

    private async void OnNewSalesProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Customers: _customerSupplierService.GetCustomers().Where(c => c.IsActive).ToList(),
            ProductsWithStock: _inventoryService.GetProductsWithStock(),
            Balances: _customerSupplierService.GetCustomerBalances(),
            Company: _companyService.GetCompany()
        ));
        if (data.Customers.Count == 0) { ShowError("مشتری فعالی وجود ندارد. ابتدا یک مشتری فعال ثبت کنید."); return; }
        if (data.ProductsWithStock.Count == 0) { ShowError("ابتدا یک کالا ثبت کنید."); return; }

        var dlg = new Dialogs.SalesProformaDialog(
            data.Customers,
            data.ProductsWithStock.Select(x => x.Product).ToList(),
            data.ProductsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.Balances,
            data.Company)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (issue, valid, custId, items, dPct, disc, tax, ship, notes, status) =
                (dlg.IssueDate, dlg.ValidUntil, dlg.CustomerId, dlg.Items, dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Notes, dlg.SelectedStatus);
            await Task.Run(() => _salesProformaService.Create(fyId, issue, valid, custId, items, dPct, disc, tax, ship, notes, status));
            await LoadSalesProformasAsync(fyId);
            ShowInfo("پیش‌فاکتور فروش با موفقیت ثبت شد (بدون اثر مالی یا انبار).");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnViewEditSalesProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedSalesProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور فروش انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Proforma: _salesProformaService.GetById(id.Value),
            Customers: _customerSupplierService.GetCustomers(),
            ProductsWithStock: _inventoryService.GetProductsWithStock(),
            Balances: _customerSupplierService.GetCustomerBalances(),
            Company: _companyService.GetCompany()
        ));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }

        var dlg = new Dialogs.SalesProformaDialog(
            data.Customers,
            data.ProductsWithStock.Select(x => x.Product).ToList(),
            data.ProductsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.Balances,
            data.Company,
            data.Proforma)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (issue, valid, custId, items, dPct, disc, tax, ship, notes, status) =
                (dlg.IssueDate, dlg.ValidUntil, dlg.CustomerId, dlg.Items, dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Notes, dlg.SelectedStatus);
            await Task.Run(() => _salesProformaService.Update(id.Value, issue, valid, custId, items, dPct, disc, tax, ship, notes, status));
            await LoadSalesProformasAsync(fyId);
            ShowInfo("پیش‌فاکتور فروش بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnSalesProformasGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedSalesProformaId().HasValue) OnViewEditSalesProforma(sender, e);
    }

    private async void OnPrintSalesProforma(object sender, RoutedEventArgs e)
    {
        var id = GetSelectedSalesProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور فروش انتخاب کنید."); return; }
        var data = await Task.Run(() => (Proforma: _salesProformaService.GetById(id.Value), Company: _companyService.GetCompany()));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }
        Dialogs.ProformaPrintHelper.ShowPrintPreview(this, Dialogs.ProformaPrintHelper.FromSalesProforma(data.Proforma, data.Company));
    }

    private async void OnCancelSalesProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedSalesProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور فروش انتخاب کنید."); return; }
        if (MessageBox.Show(this, "آیا از ابطال این پیش‌فاکتور فروش اطمینان دارید؟", "تایید ابطال",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await Task.Run(() => _salesProformaService.Cancel(id.Value));
            await LoadSalesProformasAsync(_fiscalYear.Id);
            ShowInfo("پیش‌فاکتور فروش باطل شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConvertSalesProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedSalesProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور فروش انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Proforma: _salesProformaService.GetById(id.Value),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var eff = ProformaHelper.EffectiveStatus(data.Proforma.Status, data.Proforma.ValidUntil);
        if (eff == ProformaStatus.Converted) { ShowError("این پیش‌فاکتور قبلاً به فاکتور فروش تبدیل شده است."); return; }
        if (eff == ProformaStatus.Cancelled) { ShowError("پیش‌فاکتور باطل‌شده قابل تبدیل به فاکتور نیست."); return; }
        if (eff == ProformaStatus.Draft) { ShowError("پیش‌فاکتور پیش‌نویس ابتدا باید به وضعیت «ثبت‌شده» تغییر یابد."); return; }
        if (eff == ProformaStatus.Expired) { ShowError("تاریخ اعتبار این پیش‌فاکتور منقضی شده است. ابتدا تاریخ اعتبار را تمدید کنید."); return; }

        var dlg = new Dialogs.ConvertSalesProformaDialog(data.Proforma, data.Treasury) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (invDate, cashAccId, settlements) = (dlg.InvoiceDate, dlg.DefaultCashAccountId, dlg.Settlements);
            var inv = await Task.Run(() => _salesProformaService.ConvertToSalesInvoice(id.Value, invDate, cashAccId, settlements));
            await LoadSalesProformasAsync(fyId);
            ShowInfo($"پیش‌فاکتور با موفقیت به فاکتور فروش قطعی شماره {PersianNumberHelper.ToPersianDigits(inv.InvoiceNumber.ToString())} تبدیل شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    // --- Purchase Proforma handlers ---

    private async Task LoadPurchaseProformasAsync(int fyId)
    {
        var list = await RunDbAsync(() => _purchaseProformaService.GetAll(fyId));
        if (list is null) return;
        _purchaseProformas = list;

        PpCountCard.Text = PersianNumberHelper.ToPersianDigits(list.Count.ToString("N0"));
        PpActiveCard.Text = PersianNumberHelper.ToPersianDigits(
            list.Count(p => ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil) is ProformaStatus.Registered or ProformaStatus.Draft).ToString("N0"));
        PpConvertedCard.Text = PersianNumberHelper.ToPersianDigits(
            list.Count(p => p.Status == ProformaStatus.Converted).ToString("N0"));
        PpTotalCard.Text = PersianNumberHelper.FormatMoneyRial(
            list.Where(p => p.Status != ProformaStatus.Cancelled).Sum(p => p.Total));

        ApplyPurchaseProformaFilter();
    }

    private void ApplyPurchaseProformaFilter()
    {
        var q = InputValidation.NormalizeDigits(PurchaseProformaSearchBox?.Text).Trim();
        var statusFilter = MapStatusFilterIndex(PurchaseProformaStatusFilter?.SelectedIndex ?? 0);

        var filtered = _purchaseProformas.Where(p =>
        {
            var eff = ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil);
            if (statusFilter.HasValue && eff != statusFilter.Value) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return p.ProformaNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.Supplier?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || FormatJalaliAscii(p.IssueDate).Contains(q, StringComparison.OrdinalIgnoreCase)
                || FormatJalaliAscii(p.ValidUntil).Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        PurchaseProformasGrid.ItemsSource = filtered.Select(p =>
        {
            var eff = ProformaHelper.EffectiveStatus(p.Status, p.ValidUntil);
            return new
            {
                p.Id,
                p.ProformaNumber,
                IssueDateJalali = FormatJalaliCompact(p.IssueDate),
                ValidUntilJalali = FormatJalaliCompact(p.ValidUntil),
                SupplierName = p.Supplier?.Name ?? "—",
                p.TotalDiscount,
                p.Total,
                StatusText = ProformaHelper.StatusLabel(eff),
                ConvertedInvoiceText = p.ConvertedPurchaseInvoice is not null
                    ? $"فاکتور {PersianNumberHelper.ToPersianDigits(p.ConvertedPurchaseInvoice.InvoiceNumber.ToString())}"
                    : "—",
            };
        }).ToList();
    }

    private void OnPurchaseProformaFilterChanged(object sender, EventArgs e)
    {
        if (_isInitialized && PurchaseProformasGrid is not null)
            ApplyPurchaseProformaFilter();
    }

    private int? GetSelectedPurchaseProformaId()
    {
        if (PurchaseProformasGrid.SelectedItem is not { } row) return null;
        return row.GetType().GetProperty("Id")?.GetValue(row) as int?;
    }

    private async void OnNewPurchaseProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Suppliers: _customerSupplierService.GetSuppliers().Where(s => s.IsActive).ToList(),
            ProductsWithStock: _inventoryService.GetProductsWithStock(),
            Categories: _inventoryService.GetCategories(),
            Company: _companyService.GetCompany()
        ));
        if (data.Suppliers.Count == 0) { ShowError("تأمین‌کننده فعالی وجود ندارد. ابتدا یک تأمین‌کننده فعال ثبت کنید."); return; }

        var dlg = new Dialogs.PurchaseProformaDialog(
            data.Suppliers,
            data.ProductsWithStock.Select(x => x.Product).ToList(),
            data.ProductsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.Categories,
            req => _inventoryService.AddProduct(fyId, req.Code, req.Name, req.Barcode, req.CategoryId, req.UnitName, req.SalesPrice, req.MinimumStock),
            data.Company)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (issue, valid, supId, items, dPct, disc, tax, ship, notes, status) =
                (dlg.IssueDate, dlg.ValidUntil, dlg.SupplierId, dlg.Items, dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Notes, dlg.SelectedStatus);
            await Task.Run(() => _purchaseProformaService.Create(fyId, issue, valid, supId, items, dPct, disc, tax, ship, notes, status));
            await LoadPurchaseProformasAsync(fyId);
            ShowInfo("پیش‌فاکتور خرید با موفقیت ثبت شد (بدون اثر مالی یا افزایش موجودی انبار).");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnViewEditPurchaseProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedPurchaseProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور خرید انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Proforma: _purchaseProformaService.GetById(id.Value),
            Suppliers: _customerSupplierService.GetSuppliers(),
            ProductsWithStock: _inventoryService.GetProductsWithStock(),
            Categories: _inventoryService.GetCategories(),
            Company: _companyService.GetCompany()
        ));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }

        var dlg = new Dialogs.PurchaseProformaDialog(
            data.Suppliers,
            data.ProductsWithStock.Select(x => x.Product).ToList(),
            data.ProductsWithStock.ToDictionary(x => x.Product.Id, x => x.Stock),
            data.Categories,
            req => _inventoryService.AddProduct(fyId, req.Code, req.Name, req.Barcode, req.CategoryId, req.UnitName, req.SalesPrice, req.MinimumStock),
            data.Company,
            data.Proforma)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (issue, valid, supId, items, dPct, disc, tax, ship, notes, status) =
                (dlg.IssueDate, dlg.ValidUntil, dlg.SupplierId, dlg.Items, dlg.DiscountPercent, dlg.Discount, dlg.TaxRate, dlg.Shipping, dlg.Notes, dlg.SelectedStatus);
            await Task.Run(() => _purchaseProformaService.Update(id.Value, issue, valid, supId, items, dPct, disc, tax, ship, notes, status));
            await LoadPurchaseProformasAsync(fyId);
            ShowInfo("پیش‌فاکتور خرید بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPurchaseProformasGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedPurchaseProformaId().HasValue) OnViewEditPurchaseProforma(sender, e);
    }

    private async void OnPrintPurchaseProforma(object sender, RoutedEventArgs e)
    {
        var id = GetSelectedPurchaseProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور خرید انتخاب کنید."); return; }
        var data = await Task.Run(() => (Proforma: _purchaseProformaService.GetById(id.Value), Company: _companyService.GetCompany()));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }
        Dialogs.ProformaPrintHelper.ShowPrintPreview(this, Dialogs.ProformaPrintHelper.FromPurchaseProforma(data.Proforma, data.Company));
    }

    private async void OnCancelPurchaseProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedPurchaseProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور خرید انتخاب کنید."); return; }
        if (MessageBox.Show(this, "آیا از ابطال این پیش‌فاکتور خرید اطمینان دارید؟", "تایید ابطال",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await Task.Run(() => _purchaseProformaService.Cancel(id.Value));
            await LoadPurchaseProformasAsync(_fiscalYear.Id);
            ShowInfo("پیش‌فاکتور خرید باطل شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConvertPurchaseProforma(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var id = GetSelectedPurchaseProformaId();
        if (!id.HasValue) { ShowInfo("یک پیش‌فاکتور خرید انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Proforma: _purchaseProformaService.GetById(id.Value),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Proforma is null) { ShowError("پیش‌فاکتور انتخاب‌شده یافت نشد."); return; }
        if (data.Treasury.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var eff = ProformaHelper.EffectiveStatus(data.Proforma.Status, data.Proforma.ValidUntil);
        if (eff == ProformaStatus.Converted) { ShowError("این پیش‌فاکتور قبلاً به فاکتور خرید تبدیل شده است."); return; }
        if (eff == ProformaStatus.Cancelled) { ShowError("پیش‌فاکتور باطل‌شده قابل تبدیل به فاکتور نیست."); return; }
        if (eff == ProformaStatus.Draft) { ShowError("پیش‌فاکتور پیش‌نویس ابتدا باید به وضعیت «ثبت‌شده» تغییر یابد."); return; }
        if (eff == ProformaStatus.Expired) { ShowError("تاریخ اعتبار این پیش‌فاکتور منقضی شده است. ابتدا تاریخ اعتبار را تمدید کنید."); return; }

        var dlg = new Dialogs.ConvertPurchaseProformaDialog(data.Proforma, data.Treasury) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (invDate, invType, cashAccId) = (dlg.InvoiceDate, dlg.InvoiceType, dlg.CashAccountId);
            var inv = await Task.Run(() => _purchaseProformaService.ConvertToPurchaseInvoice(id.Value, invDate, invType, cashAccId));
            await LoadPurchaseProformasAsync(fyId);
            ShowInfo($"پیش‌فاکتور با موفقیت به فاکتور خرید قطعی شماره {PersianNumberHelper.ToPersianDigits(inv.InvoiceNumber.ToString())} تبدیل شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewReceipt(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (_treasuryAccounts.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Customers: _customerSupplierService.GetCustomers(),
            Invoices: _salesService.GetAll(fyId).Where(i => i.Status == InvoiceStatus.Confirmed).ToList(),
            PosTerminals: _posTerminalService.GetTerminals(includeInactive: false)
        ));
        var dlg = new Dialogs.ReceiptDialog(_treasuryAccounts, data.Customers, data.Invoices, data.PosTerminals) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        PosTransaction? posTxn = null;
        try
        {
            var date = dlg.Date;
            var accountId = dlg.AccountId;
            var amount = dlg.Amount;
            var description = dlg.Description;
            var customerId = dlg.CustomerId;
            var salesInvoiceId = dlg.SalesInvoiceId;
            var payType = dlg.PaymentType;
            string? refNum = null;
            int? posTermId = null;

            if (dlg.SelectedPosTerminal is not null)
            {
                var posDlg = new Dialogs.PosPaymentProgressDialog(
                    App.DatabasePath, fyId, dlg.SelectedPosTerminal, amount, App.CurrentUsername,
                    salesInvoiceId?.ToString())
                { Owner = this };
                if (posDlg.ShowDialog() != true || posDlg.SucceededTransaction is null)
                {
                    ShowError("پرداخت از طریق کارتخوان تکمیل نشد.");
                    return;
                }
                posTxn = posDlg.SucceededTransaction;
                posTermId = posTxn.PosTerminalId;
                refNum = posTxn.ReferenceNumber ?? posTxn.TraceNumber;
            }

            await Task.Run(() =>
            {
                if (salesInvoiceId.HasValue)
                    _salesService.AddPayment(salesInvoiceId.Value, date, accountId, amount, payType, description, refNum, posTermId, posTxn?.Id);
                else
                    _treasuryService.CreateGeneralReceipt(fyId, date, accountId, amount, payType, description, customerId, refNum, posTermId, posTxn?.Id);
            });
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex)
        {
            if (posTxn is not null)
                ShowError($"پرداخت کارتخوان موفق بود اما ثبت رسید خطا داد. برای بازیابی به «بانک‌ها ← بازیابی تراکنش کارتخوان» مراجعه کنید.\n{ex.Message}");
            else
                ShowError(ex.Message);
        }
    }

    private async void OnNewPayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (_treasuryAccounts.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Suppliers: _customerSupplierService.GetSuppliers(),
            Invoices: _purchaseService.GetAll(fyId).Where(i => i.Status == InvoiceStatus.Confirmed).ToList()
        ));
        var dlg = new Dialogs.PaymentDialog(_treasuryAccounts, data.Suppliers, data.Invoices) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var date = dlg.Date;
            var accountId = dlg.AccountId;
            var amount = dlg.Amount;
            var description = dlg.Description;
            var supplierId = dlg.SupplierId;
            var purchaseInvoiceId = dlg.PurchaseInvoiceId;
            await Task.Run(() =>
            {
                if (purchaseInvoiceId.HasValue)
                    _purchaseService.AddPayment(purchaseInvoiceId.Value, date, accountId, amount, ReceiptPaymentType.Cash, description);
                else
                    _treasuryService.CreateGeneralPayment(fyId, date, accountId, amount, ReceiptPaymentType.Cash, description, supplierId);
            });
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewTransfer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (_treasuryAccounts.Count < 2) { ShowError("برای انتقال وجه حداقل دو حساب صندوق یا بانک لازم است."); return; }
        var dlg = new Dialogs.TransferDialog(_treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var date = dlg.Date;
            var fromAccountId = dlg.FromAccountId;
            var toAccountId = dlg.ToAccountId;
            var amount = dlg.Amount;
            var description = dlg.Description;
            await Task.Run(() => _treasuryService.Transfer(fyId, date, fromAccountId, toAccountId, amount, description));
            await LoadTreasuryAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewReceivedCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var customers = await Task.Run(() => _customerSupplierService.GetCustomers().Where(c => c.IsActive).ToList());
        if (customers.Count == 0) { ShowError("مشتری فعالی وجود ندارد. ابتدا یک مشتری فعال ثبت کنید."); return; }
        var dlg = new Dialogs.ReceivedCheckDialog(customers) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var issueDate = dlg.IssueDate;
            var dueDate = dlg.DueDate;
            var checkNumber = dlg.CheckNumber;
            var bankName = dlg.BankName;
            var amount = dlg.Amount;
            var customerId = dlg.CustomerId;
            var description = dlg.Description;
            await Task.Run(() => _checkService.CreateReceived(fyId, issueDate, dueDate, checkNumber, bankName, amount, customerId, description));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewPayableCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var data = await Task.Run(() => (
            Suppliers: _customerSupplierService.GetSuppliers().Where(s => s.IsActive).ToList(),
            Banks: _bankService.GetBankAccounts(includeInactive: false)
        ));
        if (data.Suppliers.Count == 0) { ShowError("تامین‌کننده فعالی وجود ندارد. ابتدا یک تامین‌کننده فعال ثبت کنید."); return; }
        var dlg = new Dialogs.PayableCheckDialog(data.Suppliers, data.Banks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var fyId = _fiscalYear.Id;
            var issueDate = dlg.IssueDate;
            var dueDate = dlg.DueDate;
            var checkNumber = dlg.CheckNumber;
            var bankName = dlg.BankName;
            var amount = dlg.Amount;
            var supplierId = dlg.SupplierId;
            var description = dlg.Description;
            var bankAccountId = dlg.TreasuryAccountId;
            var username = App.CurrentUsername;
            await Task.Run(() => _checkService.CreatePayable(fyId, issueDate, dueDate, checkNumber, bankName, amount, supplierId, description, bankAccountId, username));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnDepositCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Checks: _checkService.GetAll(fyId).Where(c => c.Type == CheckType.Received && c.Status == CheckStatus.InHand).ToList(),
            Banks: _bankService.GetBankAccounts(includeInactive: false)
        ));
        if (data.Checks.Count == 0) { ShowInfo("چک دریافتی در جریانی وجود ندارد."); return; }
        var targets = data.Banks.Count > 0 ? data.Banks : _treasuryAccounts.Where(t => t.IsActive).ToList();
        if (targets.Count == 0) { ShowError("ابتدا یک حساب بانکی فعال تعریف کنید."); return; }
        var dlg = new Dialogs.DepositCheckDialog(data.Checks, targets) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var checkId = dlg.CheckId;
            var accountId = dlg.AccountId;
            var username = App.CurrentUsername;
            await Task.Run(() => _checkService.Deposit(checkId, accountId, username));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnClearCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Checks: _checkService.GetAll(fyId).Where(c => c.Status is CheckStatus.Deposited or CheckStatus.InHand).ToList(),
            Banks: _bankService.GetBankAccounts(includeInactive: false)
        ));
        if (data.Checks.Count == 0) { ShowInfo("چکی برای وصول وجود ندارد."); return; }
        var dlg = new Dialogs.PickCheckDialog(data.Checks) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var checkId = dlg.CheckId;
            var selected = data.Checks.First(c => c.Id == checkId);
            int? bankAccountId = selected.TreasuryAccountId;
            if (!bankAccountId.HasValue)
            {
                var bankOptions = data.Banks.Count > 0 ? data.Banks : _treasuryAccounts.Where(t => t.IsActive).ToList();
                if (bankOptions.Count == 0) { ShowError("ابتدا یک حساب بانکی فعال تعریف کنید."); return; }
                var bankDlg = new Dialogs.DepositCheckDialog(new List<Check> { selected }, bankOptions, "انتخاب بانک برای وصول چک") { Owner = this };
                if (bankDlg.ShowDialog() != true) return;
                bankAccountId = bankDlg.AccountId;
            }
            var username = App.CurrentUsername;
            await Task.Run(() => _checkService.MarkCleared(checkId, bankAccountId, username));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCashCollectCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Checks: _checkService.GetAll(fyId).Where(c => c.Type == CheckType.Received && c.Status is CheckStatus.InHand or CheckStatus.Deposited).ToList(),
            Accounts: _treasuryService.GetAccounts().Where(t => t.IsActive).ToList()
        ));
        if (data.Checks.Count == 0) { ShowInfo("چک دریافتی قابل نقدکردن وجود ندارد."); return; }
        if (data.Accounts.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک فعال تعریف کنید."); return; }
        var dlg = new Dialogs.DepositCheckDialog(data.Checks, data.Accounts, "وصول نقدی چک (صندوق / بانک)") { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (checkId, accId, username) = (dlg.CheckId, dlg.AccountId, App.CurrentUsername);
            await Task.Run(() => _checkService.CashCollect(checkId, accId, null, username));
            await LoadChecksAsync(fyId);
            ShowInfo("وصول نقدی چک و سند حسابداری آن ثبت شد.");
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
            var checkId = dlg.CheckId;
            var username = App.CurrentUsername;
            await Task.Run(() => _checkService.MarkReturned(checkId, null, username));
            await LoadChecksAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnShowCheckHistory(object sender, RoutedEventArgs e)
    {
        int? checkId = ChecksGrid.SelectedItem?.GetType().GetProperty("Id")?.GetValue(ChecksGrid.SelectedItem) as int?;
        if (!checkId.HasValue) { ShowInfo("یک چک را از جدول انتخاب کنید."); return; }
        var check = _checksCache.FirstOrDefault(c => c.Id == checkId.Value);
        if (check is null) return;
        var history = await Task.Run(() => _checkService.GetStatusHistory(check.Id));
        new Dialogs.CheckStatusHistoryDialog(check, history) { Owner = this }.ShowDialog();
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
            var code = dlg.Code;
            var name = dlg.Name;
            var barcode = dlg.Barcode;
            var categoryId = dlg.CategoryId;
            var unitName = dlg.UnitName;
            var salesPrice = dlg.SalesPrice;
            var minimumStock = dlg.MinimumStock;
            await Task.Run(() => _inventoryService.AddProduct(fyId, code, name, barcode, categoryId, unitName, salesPrice, minimumStock));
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
            var date = dlg.Date;
            var productId = dlg.ProductId;
            var quantity = dlg.Quantity;
            var unitCost = dlg.UnitCost;
            var isReceipt = dlg.IsReceipt;
            var description = dlg.Description;
            await Task.Run(() => _inventoryService.StockAdjustment(fyId, date, productId, quantity, unitCost, isReceipt, description));
            await LoadProductsAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewExpense(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (_treasuryAccounts.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var fyId = _fiscalYear.Id;
        var categories = await Task.Run(() => _expenseIncomeService.GetExpenseCategories());
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.ExpenseCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            var categoryName = dlgCat.Name;
            await Task.Run(() => _expenseIncomeService.AddExpenseCategory(fyId, categoryName));
            categories = await Task.Run(() => _expenseIncomeService.GetExpenseCategories());
        }
        var dlg = new Dialogs.ExpenseDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var date = dlg.Date;
            var categoryId = dlg.CategoryId;
            var accountId = dlg.AccountId;
            var amount = dlg.Amount;
            var description = dlg.Description;
            await Task.Run(() => _expenseIncomeService.CreateExpense(fyId, date, categoryId, accountId, amount, description));
            await LoadExpensesAndIncomesAsync(fyId);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewIncome(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (_treasuryAccounts.Count == 0) { ShowError("ابتدا یک حساب صندوق یا بانک تعریف کنید."); return; }
        var fyId = _fiscalYear.Id;
        var categories = await Task.Run(() => _expenseIncomeService.GetIncomeCategories());
        if (categories.Count == 0)
        {
            var dlgCat = new Dialogs.IncomeCategoryDialog { Owner = this };
            if (dlgCat.ShowDialog() != true) return;
            var categoryName = dlgCat.Name;
            await Task.Run(() => _expenseIncomeService.AddIncomeCategory(fyId, categoryName));
            categories = await Task.Run(() => _expenseIncomeService.GetIncomeCategories());
        }
        var dlg = new Dialogs.IncomeDialog(categories, _treasuryAccounts) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var date = dlg.Date;
            var categoryId = dlg.CategoryId;
            var accountId = dlg.AccountId;
            var amount = dlg.Amount;
            var description = dlg.Description;
            await Task.Run(() => _expenseIncomeService.CreateIncome(fyId, date, categoryId, accountId, amount, description));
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

        var items = rows.Select(r =>
        {
            var (y, m, d) = PersianCalendarHelper.ToJalali(r.Date);
            return new
            {
                Date = PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}"),
                DocNo = r.DocNumber > 0 ? PersianNumberHelper.ToPersianDigits(r.DocNumber.ToString()) : "-",
                Description = r.Description,
                Debit = PersianNumberHelper.FormatMoney(r.Debit),
                Credit = PersianNumberHelper.FormatMoney(r.Credit),
                Balance = PersianNumberHelper.FormatMoney(r.Balance),
            };
        }).ToList();

        items.Add(new
        {
            Date = "",
            DocNo = "",
            Description = "جمع کل گردش و مانده نهایی",
            Debit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.Debit)),
            Credit = PersianNumberHelper.FormatMoney(rows.Sum(r => r.Credit)),
            Balance = rows.Count > 0 ? PersianNumberHelper.FormatMoney(rows.Last().Balance) : PersianNumberHelper.FormatMoney(0m),
        });

        ReportTitle.Text = $"دفتر کل - {account.Code} {account.Name}";
        SetReportColumns(
            ("تاریخ", "Date", new DataGridLength(105)),
            ("شماره سند", "DocNo", new DataGridLength(90)),
            ("شرح", "Description", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("بدهکار", "Debit", new DataGridLength(140)),
            ("بستانکار", "Credit", new DataGridLength(140)),
            ("مانده (ریال)", "Balance", new DataGridLength(150)));
        ReportGrid.ItemsSource = items;
        NavReports.IsChecked = true;
    }

    private async void OnProfitLoss(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await RunDbAsync(() => _reportService.GetProfitAndLoss(fyId));
        if (rows is null) return;
        ReportTitle.Text = "صورت سود و زیان";
        SetReportColumns(
            ("عنوان", "Label", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("مبلغ (ریال)", "Amount", new DataGridLength(200)));
        ReportGrid.ItemsSource = rows.Select(r => new
        {
            Label = r.Label,
            Amount = PersianNumberHelper.FormatMoney(r.Amount),
        }).ToList();
        NavReports.IsChecked = true;
    }

    private async void OnBalanceSheet(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await RunDbAsync(() => _reportService.GetBalanceSheet(fyId));
        if (data.Assets is null) return;
        var (assets, liabilities, equity, netProfit) = data;

        var assetsTotal = assets.Sum(a => a.Amount);
        var liabilitiesTotal = liabilities.Sum(l => l.Amount);
        var equityTotal = equity.Sum(eq => eq.Amount);
        var liabAndEquityTotal = liabilitiesTotal + equityTotal + netProfit;

        var list = new List<object> { new { Section = "دارایی‌ها", Code = "", Name = "", Amount = "" } };
        foreach (var a in assets) list.Add(new { Section = "دارایی", Code = a.Code, Name = a.Name, Amount = PersianNumberHelper.FormatMoney(a.Amount) });
        list.Add(new { Section = "جمع دارایی‌ها", Code = "", Name = "", Amount = PersianNumberHelper.FormatMoney(assetsTotal) });

        list.Add(new { Section = "بدهی‌ها", Code = "", Name = "", Amount = "" });
        foreach (var l in liabilities) list.Add(new { Section = "بدهی", Code = l.Code, Name = l.Name, Amount = PersianNumberHelper.FormatMoney(l.Amount) });
        list.Add(new { Section = "جمع بدهی‌ها", Code = "", Name = "", Amount = PersianNumberHelper.FormatMoney(liabilitiesTotal) });

        list.Add(new { Section = "حقوق صاحبان سهام", Code = "", Name = "", Amount = "" });
        foreach (var eq in equity) list.Add(new { Section = "سرمایه / حقوق", Code = eq.Code, Name = eq.Name, Amount = PersianNumberHelper.FormatMoney(eq.Amount) });
        list.Add(new { Section = "سود (زیان) خالص دوره", Code = "", Name = "", Amount = PersianNumberHelper.FormatMoney(netProfit) });
        list.Add(new { Section = "جمع بدهی‌ها و حقوق صاحبان سهام", Code = "", Name = "", Amount = PersianNumberHelper.FormatMoney(liabAndEquityTotal) });

        ReportTitle.Text = "ترازنامه";
        SetReportColumns(
            ("بخش", "Section", new DataGridLength(210)),
            ("کد", "Code", new DataGridLength(90)),
            ("نام حساب", "Name", new DataGridLength(1, DataGridLengthUnitType.Star)),
            ("مبلغ (ریال)", "Amount", new DataGridLength(180)));
        ReportGrid.ItemsSource = list;
        NavReports.IsChecked = true;
    }

    // --- Price List & Discounts module handlers ---

    private async Task LoadPriceListAsync()
    {
        var previouslySelectedIds = _priceListVms.Where(v => v.IsSelected).Select(v => v.ProductId).ToHashSet();
        var data = await RunDbAsync(() => (
            SaleTypes: _priceListService.GetSaleTypes(),
            Rows: _priceListService.GetProductPriceRows(DateTime.Today),
            Categories: _inventoryService.GetCategories(),
            Rules: _discountService.GetAllRules()
        ));
        if (data.SaleTypes is null) return;

        _saleTypes = data.SaleTypes;
        _discountRules = data.Rules;

        var cols = new[] { PriceCol0, PriceCol1, PriceCol2, PriceCol3, PriceCol4, PriceCol5, PriceCol6, PriceCol7, PriceCol8, PriceCol9 };
        foreach (var st in _saleTypes)
        {
            if (st.SlotNumber >= 1 && st.SlotNumber <= 10)
            {
                var col = cols[st.SlotNumber - 1];
                col.Header = st.IsActive ? st.Name : $"{st.Name} (غیرفعال)";
            }
        }

        _loadingPriceFilters = true;
        try
        {
            var prevCatId = (PriceCategoryFilter.SelectedItem as ProductCategory)?.Id;
            var catItems = new List<ProductCategory> { new() { Id = 0, Name = "همه دسته‌ها" } };
            catItems.AddRange(data.Categories);
            PriceCategoryFilter.ItemsSource = catItems;
            var selIdx = prevCatId.HasValue ? catItems.FindIndex(c => c.Id == prevCatId.Value) : 0;
            PriceCategoryFilter.SelectedIndex = selIdx >= 0 ? selIdx : 0;
        }
        finally
        {
            _loadingPriceFilters = false;
        }

        _priceListVms = data.Rows
            .Select(r => new PriceListRowVm { Row = r, IsSelected = previouslySelectedIds.Contains(r.ProductId) })
            .ToList();

        ApplyPriceListFilter();
        BindDiscountRulesGrid();
    }

    private void ApplyPriceListFilter()
    {
        var q = InputValidation.NormalizeDigits(PriceSearchBox?.Text).Trim();
        var catId = (PriceCategoryFilter?.SelectedItem as ProductCategory)?.Id ?? 0;
        var discIdx = PriceDiscountFilter?.SelectedIndex ?? 0;

        var filtered = _priceListVms.Where(vm =>
        {
            if (catId > 0 && vm.Row.CategoryId != catId) return false;
            if (discIdx == 1 && !vm.Row.HasActiveDiscount) return false;
            if (discIdx == 2 && !vm.Row.HasAnyDiscount) return false;
            if (discIdx == 3 && vm.Row.HasAnyDiscount) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return vm.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(vm.Row.Barcode) && InputValidation.NormalizeDigits(vm.Row.Barcode).Contains(q, StringComparison.OrdinalIgnoreCase));
        }).ToList();

        PriceListGrid.ItemsSource = filtered;
        UpdatePriceSelectedCount();
    }

    private void BindDiscountRulesGrid()
    {
        DiscountRulesGrid.ItemsSource = _discountRules.Select(r => new
        {
            r.Id,
            r.Code,
            r.Title,
            KindLabel = DiscountService.GetKindLabel(r.Kind),
            Summary = DiscountService.FormatRuleSummary(r),
            StartJalali = FormatJalaliCompact(r.StartDate),
            EndJalali = FormatJalaliCompact(r.EndDate),
            Priority = PersianNumberHelper.ToPersianDigits(r.Priority.ToString()),
            CustomerScope = r.ApplyToAllCustomers && r.Kind != DiscountRuleKind.CustomerSpecific
                ? "همه مشتریان"
                : $"{PersianNumberHelper.ToPersianDigits(r.Customers.Count.ToString())} مشتری",
            SaleTypeScope = r.ApplyToAllSaleTypes
                ? "همه انواع"
                : $"{PersianNumberHelper.ToPersianDigits((r.SaleTypes.Count + (r.ApplyToBasePrice ? 1 : 0)).ToString())} نوع فروش",
            ProductCount = PersianNumberHelper.ToPersianDigits(r.Products.Count.ToString()),
            StatusText = r.IsActive
                ? (r.EndDate.Date < DateTime.Today ? "منقضی‌شده" : "فعال")
                : "غیرفعال",
        }).ToList();
    }

    private void UpdatePriceSelectedCount()
    {
        var count = _priceListVms.Count(v => v.IsSelected);
        PriceSelectedCountText.Text = $"{PersianNumberHelper.ToPersianDigits(count.ToString())} کالای انتخاب‌شده";
    }

    private void OnPriceListFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingPriceFilters || PriceListGrid is null) return;
        ApplyPriceListFilter();
    }

    private void OnPriceRowCheckChanged(object sender, RoutedEventArgs e) => UpdatePriceSelectedCount();

    private void OnPriceSelectAll(object sender, RoutedEventArgs e)
    {
        if (PriceListGrid.ItemsSource is IEnumerable<PriceListRowVm> visible)
        {
            foreach (var vm in visible) vm.IsSelected = true;
            UpdatePriceSelectedCount();
        }
    }

    private void OnPriceClearSelection(object sender, RoutedEventArgs e)
    {
        foreach (var vm in _priceListVms) vm.IsSelected = false;
        UpdatePriceSelectedCount();
    }

    private List<int> GetTargetProductIdsForPriceAction()
    {
        var checkedIds = _priceListVms.Where(v => v.IsSelected).Select(v => v.ProductId).ToList();
        if (checkedIds.Count > 0) return checkedIds;
        if (PriceListGrid.SelectedItem is PriceListRowVm selected) return new List<int> { selected.ProductId };
        return new List<int>();
    }

    private async void OnEditProductPrices(object sender, RoutedEventArgs e)
    {
        if (PriceListGrid.SelectedItem is not PriceListRowVm vm)
        {
            ShowInfo("ابتدا یک کالا از لیست قیمت انتخاب کنید.");
            return;
        }
        var dlg = new Dialogs.EditProductPricesDialog(vm.Row, _saleTypes) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var productId = vm.ProductId;
            var basePrice = dlg.BaseSalesPrice;
            var prices = dlg.SaleTypePrices;
            await Task.Run(() =>
            {
                _priceListService.SetProductPrice(productId, null, basePrice);
                foreach (var (stId, p) in prices)
                    _priceListService.SetProductPrice(productId, stId, p);
            });
            await LoadPriceListAsync();
            ShowInfo("قیمت‌های کالا با موفقیت ذخیره شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPriceListGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (PriceListGrid.SelectedItem is PriceListRowVm)
            OnEditProductPrices(sender, e);
    }

    private async void OnBulkPriceChange(object sender, RoutedEventArgs e)
    {
        var productIds = GetTargetProductIdsForPriceAction();
        if (productIds.Count == 0)
        {
            ShowInfo("ابتدا یک یا چند کالا را با تیک یا انتخاب ردیف مشخص کنید.");
            return;
        }
        var dlg = new Dialogs.BulkPriceChangeDialog(productIds, _saleTypes) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ResultRequest is null) return;
        try
        {
            var req = dlg.ResultRequest;
            var updated = await Task.Run(() => _priceListService.ApplyBulkPriceChange(req));
            await LoadPriceListAsync();
            ShowInfo($"تغییر گروهی قیمت با موفقیت انجام شد ({PersianNumberHelper.ToPersianDigits(updated.ToString())} مقدار بروزرسانی شد).");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAssignDiscountToSelected(object sender, RoutedEventArgs e)
    {
        var productIds = GetTargetProductIdsForPriceAction();
        if (productIds.Count == 0)
        {
            ShowInfo("ابتدا یک یا چند کالا را انتخاب کنید.");
            return;
        }
        if (_discountRules.Count == 0)
        {
            ShowInfo("هنوز هیچ قانون تخفیفی تعریف نشده است. از تب «قوانین تخفیف پیشرفته (دشت)» یک تخفیف جدید بسازید.");
            PriceListTabs.SelectedIndex = 1;
            return;
        }
        var dlg = new Dialogs.AssignDiscountDialog(productIds.Count, _discountRules, _saleTypes) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (ruleId, sOv, eOv, csv) = (dlg.RuleId, dlg.StartDateOverride, dlg.EndDateOverride, dlg.AllowedSaleTypeIdsCsv);
            var count = await Task.Run(() => _discountService.AssignRuleToProducts(ruleId, productIds, sOv, eOv, csv));
            await LoadPriceListAsync();
            ShowInfo($"تخفیف انتخاب‌شده روی {PersianNumberHelper.ToPersianDigits(count.ToString())} کالا اعمال شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnRemoveDiscountFromSelected(object sender, RoutedEventArgs e)
    {
        var productIds = GetTargetProductIdsForPriceAction();
        if (productIds.Count == 0)
        {
            ShowInfo("ابتدا یک یا چند کالا را انتخاب کنید.");
            return;
        }
        var attachedRuleIds = _priceListVms
            .Where(v => productIds.Contains(v.ProductId))
            .SelectMany(v => v.Row.Discounts)
            .Select(d => d.RuleId)
            .ToHashSet();
        var attachedRules = _discountRules.Where(r => attachedRuleIds.Contains(r.Id)).ToList();
        if (attachedRules.Count == 0)
        {
            ShowInfo("کالاهای انتخاب‌شده هیچ تخفیف منتسبی ندارند.");
            return;
        }
        var dlg = new Dialogs.RemoveDiscountDialog(productIds.Count, attachedRules) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (ruleId, onlyExpired) = (dlg.SelectedRuleId, dlg.OnlyExpired);
            var removed = await Task.Run(() => _discountService.RemoveDiscountsFromProducts(productIds, ruleId, onlyExpired, DateTime.Today));
            await LoadPriceListAsync();
            ShowInfo($"{PersianNumberHelper.ToPersianDigits(removed.ToString())} انتساب تخفیف حذف شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private int? GetSelectedDiscountRuleId()
    {
        if (DiscountRulesGrid.SelectedItem is not { } row) return null;
        return row.GetType().GetProperty("Id")?.GetValue(row) as int?;
    }

    private async void OnNewDiscountRule(object sender, RoutedEventArgs e)
    {
        var customers = await Task.Run(() => _customerSupplierService.GetCustomers());
        var dlg = new Dialogs.DiscountRuleDialog(_saleTypes, customers) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ResultInput is null) return;
        try
        {
            var input = dlg.ResultInput;
            await Task.Run(() => _discountService.SaveRule(input));
            await LoadPriceListAsync();
            ShowInfo("قانون تخفیف جدید با موفقیت ذخیره شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnEditDiscountRule(object sender, RoutedEventArgs e)
    {
        var id = GetSelectedDiscountRuleId();
        if (!id.HasValue) { ShowInfo("یک قانون تخفیف را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Rule: _discountService.GetRuleById(id.Value),
            Customers: _customerSupplierService.GetCustomers()
        ));
        if (data.Rule is null) { ShowError("قانون تخفیف یافت نشد."); return; }
        var dlg = new Dialogs.DiscountRuleDialog(_saleTypes, data.Customers, data.Rule) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ResultInput is null) return;
        try
        {
            var input = dlg.ResultInput;
            await Task.Run(() => _discountService.SaveRule(input));
            await LoadPriceListAsync();
            ShowInfo("قانون تخفیف با موفقیت بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnDiscountRulesGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedDiscountRuleId().HasValue) OnEditDiscountRule(sender, e);
    }

    private async void OnToggleDiscountRule(object sender, RoutedEventArgs e)
    {
        var id = GetSelectedDiscountRuleId();
        if (!id.HasValue) { ShowInfo("یک قانون تخفیف را انتخاب کنید."); return; }
        var rule = _discountRules.FirstOrDefault(r => r.Id == id.Value);
        if (rule is null) return;
        var nextState = !rule.IsActive;
        try
        {
            await Task.Run(() => _discountService.ToggleRuleActive(id.Value, nextState));
            await LoadPriceListAsync();
            ShowInfo(nextState ? "قانون تخفیف فعال شد." : "قانون تخفیف غیرفعال شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnAssignDiscountFromRuleTab(object sender, RoutedEventArgs e)
    {
        var ruleId = GetSelectedDiscountRuleId();
        if (!ruleId.HasValue) { ShowInfo("یک قانون تخفیف را انتخاب کنید."); return; }
        var productIds = _priceListVms.Where(v => v.IsSelected).Select(v => v.ProductId).ToList();
        if (productIds.Count == 0)
        {
            ShowInfo("ابتدا در تب «لیست قیمت کالاها» کالاهای موردنظر را تیک بزنید.");
            PriceListTabs.SelectedIndex = 0;
            return;
        }
        var dlg = new Dialogs.AssignDiscountDialog(productIds.Count, _discountRules, _saleTypes, ruleId.Value) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (selRuleId, sOv, eOv, csv) = (dlg.RuleId, dlg.StartDateOverride, dlg.EndDateOverride, dlg.AllowedSaleTypeIdsCsv);
            var count = await Task.Run(() => _discountService.AssignRuleToProducts(selRuleId, productIds, sOv, eOv, csv));
            await LoadPriceListAsync();
            ShowInfo($"تخفیف انتخاب‌شده روی {PersianNumberHelper.ToPersianDigits(count.ToString())} کالا اعمال شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnDeleteDiscountRule(object sender, RoutedEventArgs e)
    {
        var id = GetSelectedDiscountRuleId();
        if (!id.HasValue) { ShowInfo("یک قانون تخفیف را انتخاب کنید."); return; }
        if (MessageBox.Show(this, "آیا از حذف کامل این قانون تخفیف و تمام انتساب‌های آن اطمینان دارید؟",
                "تأیید حذف قانون", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _discountService.DeleteRule(id.Value));
            await LoadPriceListAsync();
            ShowInfo("قانون تخفیف حذف شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnOpenSaleTypeSettings(object sender, RoutedEventArgs e)
    {
        NavSettings.IsChecked = true;
    }

    private async void OnSaveSaleTypes(object sender, RoutedEventArgs e)
    {
        if (_saleTypeSettingsVms.Count == 0) return;
        var updates = _saleTypeSettingsVms
            .Select(vm => new SaleTypeUpdateInput(vm.Id, vm.Name?.Trim() ?? "", vm.IsActive))
            .ToList();
        try
        {
            await Task.Run(() => _priceListService.UpdateSaleTypes(updates));
            _saleTypes = await Task.Run(() => _priceListService.GetSaleTypes());
            ShowInfo("نام و وضعیت ۱۰ نوع فروش با موفقیت ذخیره شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnSaveCompanySettings(object sender, RoutedEventArgs e)
    {
        var name = SettingsCompanyName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) { ShowError("نام شرکت الزامی است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(SettingsCapital.Text, allowEmptyAsZero: true, out var capital))
        {
            ShowError("مبلغ سرمایه نامعتبر است.");
            return;
        }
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
    // --- Parties & Party Groups handlers ---

    private async Task LoadPartiesAsync()
    {
        var data = await RunDbAsync(() => (
            Groups: _partyGroupService.GetGroups(),
            Rows: _partyService.GetParties()
        ));
        if (data.Rows is null) return;

        _partyGroupsCache = data.Groups;
        _partyVms = data.Rows.Select(r => new PartyListRowVm { Row = r }).ToList();

        _loadingPartyFilters = true;
        try
        {
            var prevGroupId = (PartyGroupFilter.SelectedItem as PartyFilterOption)?.Id;
            var groupOptions = new List<PartyFilterOption>
            {
                new() { Id = null, Label = "همه گروه‌ها" },
                new() { Id = -1, Label = "بدون گروه" },
            };
            foreach (var g in _partyGroupsCache.OrderBy(x => x.Name))
                groupOptions.Add(new PartyFilterOption { Id = g.Id, Label = $"{g.Code} — {g.Name}" });

            PartyGroupFilter.ItemsSource = groupOptions;
            var restore = prevGroupId.HasValue ? groupOptions.FirstOrDefault(o => o.Id == prevGroupId.Value) : null;
            PartyGroupFilter.SelectedItem = restore ?? groupOptions[0];
        }
        finally
        {
            _loadingPartyFilters = false;
        }

        ApplyPartiesFilter();
    }

    private void ApplyPartiesFilter()
    {
        if (PartiesGrid is null) return;
        var q = InputValidation.NormalizeDigits(PartySearchBox?.Text).Trim();
        var roleIdx = PartyRoleFilter?.SelectedIndex ?? 0;
        var groupOptId = (PartyGroupFilter?.SelectedItem as PartyFilterOption)?.Id;
        var statusIdx = PartyStatusFilter?.SelectedIndex ?? 0;

        var filtered = _partyVms.Where(vm =>
        {
            var p = vm.Row.Party;
            if (roleIdx == 1 && !p.IsCustomer) return false;
            if (roleIdx == 2 && !p.IsSupplier) return false;
            if (roleIdx == 3 && !p.IsSeller) return false;

            if (groupOptId == -1 && p.PartyGroupId != null) return false;
            if (groupOptId.HasValue && groupOptId.Value > 0 && p.PartyGroupId != groupOptId.Value) return false;

            if (statusIdx == 1 && !p.IsActive) return false;
            if (statusIdx == 2 && p.IsActive) return false;

            if (string.IsNullOrEmpty(q)) return true;
            return p.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.NationalId?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || p.Phones.Any(ph => InputValidation.NormalizeDigits(ph.Number).Contains(q, StringComparison.OrdinalIgnoreCase));
        }).ToList();

        PartiesGrid.ItemsSource = filtered;
        UpdatePartySelectionCount();
    }

    private void UpdatePartySelectionCount()
    {
        if (PartySelectedCountText is null) return;
        var count = _partyVms.Count(v => v.IsSelected);
        PartySelectedCountText.Text = $"{PersianNumberHelper.ToPersianDigits(count.ToString())} انتخاب‌شده";
    }

    private void OnPartyFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingPartyFilters) return;
        ApplyPartiesFilter();
    }

    private void OnPartyRowCheckChanged(object sender, RoutedEventArgs e) => UpdatePartySelectionCount();

    private void OnPartySelectAll(object sender, RoutedEventArgs e)
    {
        if (PartiesGrid.ItemsSource is IEnumerable<PartyListRowVm> visible)
        {
            foreach (var vm in visible) vm.IsSelected = true;
        }
        UpdatePartySelectionCount();
    }

    private void OnPartyClearSelection(object sender, RoutedEventArgs e)
    {
        foreach (var vm in _partyVms) vm.IsSelected = false;
        UpdatePartySelectionCount();
    }

    private PartyListRowVm? GetSelectedPartyVm() => PartiesGrid.SelectedItem as PartyListRowVm;

    private async void OnNewParty(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Groups: _partyGroupService.GetGroups(),
            SuggestedCode: _partyService.GenerateNextCode()
        ));
        var dlg = new Dialogs.PartyEditorDialog(data.Groups, data.SuggestedCode) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ResultInput is null) return;
        try
        {
            var input = dlg.ResultInput;
            await Task.Run(() => _partyService.SaveParty(fyId, input));
            await LoadPartiesAsync();
            ShowInfo("طرف حساب جدید با موفقیت ثبت شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnEditParty(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var sel = GetSelectedPartyVm();
        if (sel is null) { ShowInfo("یک طرف حساب را از لیست انتخاب کنید."); return; }
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Party: _partyService.GetById(sel.PartyId),
            Groups: _partyGroupService.GetGroups(),
            SuggestedCode: _partyService.GenerateNextCode()
        ));
        if (data.Party is null) { ShowError("طرف حساب انتخاب‌شده یافت نشد."); return; }
        var dlg = new Dialogs.PartyEditorDialog(data.Groups, data.SuggestedCode, data.Party) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.ResultInput is null) return;
        try
        {
            var input = dlg.ResultInput;
            await Task.Run(() => _partyService.SaveParty(fyId, input));
            await LoadPartiesAsync();
            ShowInfo("اطلاعات طرف حساب با موفقیت بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPartiesGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedPartyVm() is not null)
            OnViewPartyDetails(sender, e);
    }

    private async void OnViewPartyDetails(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyVm();
        if (sel is null) { ShowInfo("یک طرف حساب را انتخاب کنید."); return; }
        var history = await RunDbAsync(() => _partyService.GetPartyHistory(sel.PartyId));
        if (history is null) return;
        new Dialogs.PartyDetailsDialog(history) { Owner = this }.ShowDialog();
    }

    private async void OnBulkMovePartiesToGroup(object sender, RoutedEventArgs e)
    {
        var ids = _partyVms.Where(v => v.IsSelected).Select(v => v.PartyId).ToList();
        if (ids.Count == 0 && GetSelectedPartyVm() is { } cur)
            ids.Add(cur.PartyId);
        if (ids.Count == 0)
        {
            ShowInfo("حداقل یک طرف حساب را تیک بزنید یا انتخاب کنید.");
            return;
        }
        var groups = await Task.Run(() => _partyGroupService.GetGroups());
        var dlg = new Dialogs.BulkMoveGroupDialog(ids.Count, groups) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var targetId = dlg.TargetGroupId;
            var moved = await Task.Run(() => _partyGroupService.MovePartiesToGroup(ids, targetId));
            await LoadPartiesAsync();
            ShowInfo($"{PersianNumberHelper.ToPersianDigits(moved.ToString())} طرف حساب منتقل شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnTogglePartyActive(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyVm();
        if (sel is null) { ShowInfo("یک طرف حساب را انتخاب کنید."); return; }
        var nextState = !sel.Row.Party.IsActive;
        var label = nextState ? "فعال" : "غیرفعال";
        if (MessageBox.Show(this,
                $"آیا می‌خواهید وضعیت «{sel.DisplayName}» را به «{label}» تغییر دهید؟",
                "تغییر وضعیت طرف حساب", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _partyService.SetActive(sel.PartyId, nextState));
            await LoadPartiesAsync();
            ShowInfo($"وضعیت طرف حساب به «{label}» تغییر یافت.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnDeleteParty(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyVm();
        if (sel is null) { ShowInfo("یک طرف حساب را انتخاب کنید."); return; }
        if (MessageBox.Show(this,
                $"آیا از حذف کامل طرف حساب «{sel.DisplayName}» اطمینان دارید؟ (تنها طرف حساب‌های بدون گردش مالی قابل حذف هستند.)",
                "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _partyService.DeleteParty(sel.PartyId));
            await LoadPartiesAsync();
            ShowInfo("طرف حساب با موفقیت حذف شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task LoadPartyGroupsAsync()
    {
        var rows = await RunDbAsync(() => _partyGroupService.GetGroupsWithCounts());
        if (rows is null) return;
        _partyGroupVms = rows.Select(r => new PartyGroupRowVm { Row = r }).ToList();
        ApplyPartyGroupsFilter();
    }

    private void ApplyPartyGroupsFilter()
    {
        if (PartyGroupsGrid is null) return;
        var q = InputValidation.NormalizeDigits(PartyGroupSearchBox?.Text).Trim();
        var statusIdx = PartyGroupStatusFilter?.SelectedIndex ?? 0;

        PartyGroupsGrid.ItemsSource = _partyGroupVms.Where(vm =>
        {
            if (statusIdx == 1 && !vm.IsActive) return false;
            if (statusIdx == 2 && vm.IsActive) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return vm.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Description.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();
    }

    private void OnPartyGroupFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized) return;
        ApplyPartyGroupsFilter();
    }

    private PartyGroupRowVm? GetSelectedPartyGroupVm() => PartyGroupsGrid.SelectedItem as PartyGroupRowVm;

    private async void OnNewPartyGroup(object sender, RoutedEventArgs e)
    {
        var suggested = await Task.Run(() => _partyGroupService.GenerateNextCode());
        var dlg = new Dialogs.PartyGroupDialog(suggested) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (code, name, desc, active) = (dlg.GroupCode, dlg.GroupName, dlg.GroupDescription, dlg.GroupIsActive);
            await Task.Run(() => _partyGroupService.SaveGroup(null, code, name, desc, active));
            await LoadPartyGroupsAsync();
            ShowInfo("گروه طرف حساب جدید با موفقیت ایجاد شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnEditPartyGroup(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyGroupVm();
        if (sel is null) { ShowInfo("یک گروه طرف حساب را انتخاب کنید."); return; }
        var groupEntity = await Task.Run(() => _partyGroupService.GetGroups().FirstOrDefault(g => g.Id == sel.Id));
        if (groupEntity is null) { ShowError("گروه انتخاب‌شده یافت نشد."); return; }
        var dlg = new Dialogs.PartyGroupDialog(groupEntity.Code, groupEntity) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var (code, name, desc, active) = (dlg.GroupCode, dlg.GroupName, dlg.GroupDescription, dlg.GroupIsActive);
            await Task.Run(() => _partyGroupService.SaveGroup(sel.Id, code, name, desc, active));
            await LoadPartyGroupsAsync();
            ShowInfo("گروه طرف حساب با موفقیت بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPartyGroupsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedPartyGroupVm() is not null)
            OnManagePartyGroupMembers(sender, e);
    }

    private async void OnManagePartyGroupMembers(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyGroupVm();
        if (sel is null) { ShowInfo("یک گروه طرف حساب را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Groups: _partyGroupService.GetGroups(),
            Members: _partyGroupService.GetGroupMembers(sel.Id),
            AllParties: _partyService.GetParties().Select(r => r.Party).ToList()
        ));
        var group = data.Groups.FirstOrDefault(g => g.Id == sel.Id);
        if (group is null) { ShowError("گروه انتخاب‌شده یافت نشد."); return; }

        var dlg = new Dialogs.GroupMembersDialog(group, data.Members, data.AllParties, data.Groups, _partyGroupService, _partyService)
        {
            Owner = this,
        };
        dlg.ShowDialog();
        if (dlg.HasChanges)
            await LoadPartyGroupsAsync();
    }

    private async void OnDeletePartyGroup(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPartyGroupVm();
        if (sel is null) { ShowInfo("یک گروه طرف حساب را انتخاب کنید."); return; }
        if (MessageBox.Show(this,
                $"آیا از حذف گروه «{sel.Name}» اطمینان دارید؟ (گروه‌های دارای عضو قابل حذف نیستند.)",
                "تأیید حذف گروه", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _partyGroupService.DeleteGroup(sel.Id));
            await LoadPartyGroupsAsync();
            ShowInfo("گروه طرف حساب با موفقیت حذف شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    // --- Sales Returns & Purchase Returns handlers ---

    private static DateTime? TryParseOptionalFilterJalali(string? text)
    {
        var normalized = InputValidation.NormalizeDigits(text).Trim();
        if (string.IsNullOrEmpty(normalized)) return null;
        var parts = normalized.Split('/', '-', '.');
        if (parts.Length != 3) return null;
        return InputValidation.TryParseJalaliDate(parts[0], parts[1], parts[2], out var dt) ? dt : null;
    }

    private string? PromptCancelReason(string title)
    {
        var win = new Window
        {
            Owner = this,
            Title = title,
            Width = 440,
            Height = 225,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = (FontFamily)FindResource("AppFontFamily"),
            Background = (Brush)FindResource("SurfaceBrush"),
            ResizeMode = ResizeMode.NoResize,
        };
        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = "دلیل ابطال را وارد کنید (سند حسابداری معکوس صادر شده و سوابق حفظ می‌شوند):",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
        });
        var box = new TextBox { MinHeight = 56, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 4, 8, 4) };
        root.Children.Add(box);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "تأیید ابطال", Style = (Style)FindResource("DangerButton"), MinWidth = 108, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => win.DialogResult = true;
        var cancel = new Button { Content = "انصراف", IsCancel = true, Style = (Style)FindResource("SecondaryButton"), MinWidth = 84 };
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        root.Children.Add(btns);
        win.Content = root;
        return win.ShowDialog() == true ? box.Text.Trim() : null;
    }

    private async Task LoadSalesReturnsAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await RunDbAsync(() => (
            Customers: _customerSupplierService.GetCustomers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Rows: _salesReturnService.GetAll(fyId)
        ));
        if (data.Rows is null) return;

        _loadingSalesReturnFilters = true;
        try
        {
            var prevCustomerId = (SalesReturnCustomerFilter.SelectedItem as PartyFilterOption)?.Id;
            var opts = new List<PartyFilterOption> { new() { Id = null, Label = "همه مشتریان" } };
            foreach (var c in data.Customers.OrderBy(x => x.Name))
                opts.Add(new PartyFilterOption { Id = c.Id, Label = $"{c.Code} — {c.Name}" });
            SalesReturnCustomerFilter.ItemsSource = opts;
            SalesReturnCustomerFilter.SelectedItem = (prevCustomerId.HasValue ? opts.FirstOrDefault(o => o.Id == prevCustomerId.Value) : null) ?? opts[0];
            if (SalesReturnWarehouseFilter is not null)
                PopulateWarehouseFilter(SalesReturnWarehouseFilter, data.Warehouses);
        }
        finally { _loadingSalesReturnFilters = false; }

        _salesReturnVms = data.Rows.Select(r => new SalesReturnSummaryRowVm { Row = r }).ToList();
        ApplySalesReturnsFilter();
    }

    private void ApplySalesReturnsFilter()
    {
        if (SalesReturnsGrid is null) return;
        var q = InputValidation.NormalizeDigits(SalesReturnSearchBox?.Text).Trim();
        var customerId = (SalesReturnCustomerFilter?.SelectedItem as PartyFilterOption)?.Id;
        var hasInvNum = InputValidation.TryParseInt(SalesReturnInvoiceNumFilter?.Text, out var invNum);
        var fromDt = TryParseOptionalFilterJalali(SalesReturnFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(SalesReturnToDateBox?.Text);
        var statusIdx = SalesReturnStatusFilter?.SelectedIndex ?? 0;
        var warehouseId = (SalesReturnWarehouseFilter?.SelectedItem as PartyFilterOption)?.Id;
        var settlementIdx = SalesReturnSettlementFilter?.SelectedIndex ?? 0;

        var filtered = _salesReturnVms.Where(vm =>
        {
            if (customerId.HasValue && vm.Row.Return.CustomerId != customerId.Value) return false;
            if (hasInvNum && vm.Row.InvoiceNumber != invNum) return false;
            if (fromDt.HasValue && vm.Row.Date.Date < fromDt.Value.Date) return false;
            if (toDt.HasValue && vm.Row.Date.Date > toDt.Value.Date) return false;
            if (statusIdx == 1 && vm.Status != ReturnStatus.Draft) return false;
            if (statusIdx == 2 && vm.Status != ReturnStatus.Suspended) return false;
            if (statusIdx == 3 && vm.Status != ReturnStatus.Confirmed) return false;
            if (statusIdx == 4 && vm.Status != ReturnStatus.Cancelled) return false;
            if (warehouseId.HasValue && vm.Row.Return.WarehouseId != warehouseId.Value) return false;
            if (!MatchesReturnSettlementFilter(vm.Row.Return.Settlements.Select(s => s.Method), settlementIdx, isSales: true)) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return vm.ReturnNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Row.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.WarehouseName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.SettlementSummary.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Reason.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        _lastFilteredSalesReturns = filtered;
        if (SalesReturnSummaryText is not null)
        {
            SalesReturnSummaryText.Text =
                $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString("N0"))} برگشت  |  جمع: {PersianNumberHelper.FormatMoneyRial(filtered.Sum(x => x.Row.Total))}";
        }
        SalesReturnsGrid.ItemsSource = filtered;
    }

    private void OnSalesReturnFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingSalesReturnFilters) return;
        ApplySalesReturnsFilter();
    }

    private void OnClearSalesReturnFilters(object sender, RoutedEventArgs e)
    {
        _loadingSalesReturnFilters = true;
        try
        {
            SalesReturnSearchBox.Clear();
            SalesReturnInvoiceNumFilter.Clear();
            SalesReturnFromDateBox.Clear();
            SalesReturnToDateBox.Clear();
            if (SalesReturnCustomerFilter.Items.Count > 0) SalesReturnCustomerFilter.SelectedIndex = 0;
            SalesReturnStatusFilter.SelectedIndex = 0;
            if (SalesReturnWarehouseFilter.Items.Count > 0) SalesReturnWarehouseFilter.SelectedIndex = 0;
            SalesReturnSettlementFilter.SelectedIndex = 0;
        }
        finally { _loadingSalesReturnFilters = false; }
        ApplySalesReturnsFilter();
    }

    private void OnExportSalesReturns(object sender, RoutedEventArgs e)
    {
        var headers = new[] { "شماره برگشت", "تاریخ", "فاکتور مرجع", "مشتری", "انبار مقصد", "روش تسویه", "مبلغ کل", "شماره سند", "وضعیت", "دلیل برگشت" };
        var rows = _lastFilteredSalesReturns.Select(vm => (IReadOnlyList<object?>)new object?[]
        {
            vm.ReturnNumber,
            FormatJalaliAscii(vm.Row.Date),
            vm.Row.InvoiceNumber,
            vm.CustomerName,
            vm.WarehouseName,
            vm.SettlementSummary,
            vm.Row.Total,
            vm.Row.DocumentNumber?.ToString() ?? "—",
            vm.StatusLabel,
            vm.Reason,
        }).ToList();
        ExportTableWithDialog("SalesReturns", "برگشت از فروش", headers, rows);
    }

    private SalesReturnSummaryRowVm? GetSelectedSalesReturnVm() => SalesReturnsGrid.SelectedItem as SalesReturnSummaryRowVm;

    private void OnNewSalesReturn(object sender, RoutedEventArgs e) => OpenNewSalesReturnForInvoice(null, null);

    private async void OpenNewSalesReturnForInvoice(int? initialCustomerId, int? initialSalesInvoiceId)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Customers: _customerSupplierService.GetCustomers().Where(c => c.IsActive).ToList(),
            Warehouses: _warehouseService.GetWarehouses(activeOnly: true),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Customers.Count == 0) { ShowError("مشتری فعالی یافت نشد."); return; }

        var dlg = new Dialogs.SalesReturnDialog(
            data.Customers,
            data.Warehouses,
            data.Treasury,
            cid => _salesReturnService.GetConfirmedInvoicesForCustomer(fyId, cid),
            (invId, excludeId) => _salesReturnService.GetInvoiceReturnContext(invId, excludeId),
            existing: null,
            readOnly: false,
            initialCustomerId: initialCustomerId,
            initialSalesInvoiceId: initialSalesInvoiceId)
        { Owner = this };

        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _salesReturnService.Create(
                fyId, dlg.ReturnDate, dlg.CustomerId, dlg.SalesInvoiceId, dlg.WarehouseId,
                dlg.Reason, dlg.Notes, dlg.Items, dlg.InvoiceDiscountPercent, dlg.InvoiceDiscountAmount,
                dlg.TaxRate, dlg.ShippingRefund, dlg.Settlements, dlg.ConfirmImmediately));
            await LoadSalesReturnsAsync();
            ShowInfo(dlg.ConfirmImmediately
                ? "برگشت از فروش به‌صورت قطعی ثبت شد و سند حسابداری، موجودی انبار و تسویه‌ها اعمال شدند."
                : "برگشت از فروش به‌صورت پیش‌نویس ذخیره شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnSalesReturnsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedSalesReturnVm() is not null)
            OnViewSalesReturn(sender, e);
    }

    private async void OnViewSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Entity: _salesReturnService.GetById(sel.ReturnId),
            Customers: _customerSupplierService.GetCustomers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Entity is null) { ShowError("برگشت از فروش یافت نشد."); return; }
        new Dialogs.SalesReturnDialog(
            data.Customers, data.Warehouses, data.Treasury,
            cid => _salesReturnService.GetConfirmedInvoicesForCustomer(data.Entity.FiscalYearId, cid),
            (invId, excludeId) => _salesReturnService.GetInvoiceReturnContext(invId, excludeId),
            data.Entity, readOnly: true)
        { Owner = this }.ShowDialog();
    }

    private async void OnEditSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        if (sel.Status is ReturnStatus.Confirmed or ReturnStatus.Cancelled)
        {
            ShowError("فقط برگشت‌های پیش‌نویس یا معلق قابل ویرایش هستند. برای اسناد قطعی از ابطال با سند معکوس استفاده کنید.");
            return;
        }
        var data = await Task.Run(() => (
            Entity: _salesReturnService.GetById(sel.ReturnId),
            Customers: _customerSupplierService.GetCustomers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Entity is null) { ShowError("برگشت از فروش یافت نشد."); return; }
        var dlg = new Dialogs.SalesReturnDialog(
            data.Customers, data.Warehouses, data.Treasury,
            cid => _salesReturnService.GetConfirmedInvoicesForCustomer(data.Entity.FiscalYearId, cid),
            (invId, excludeId) => _salesReturnService.GetInvoiceReturnContext(invId, excludeId),
            data.Entity, readOnly: false)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() =>
            {
                _salesReturnService.UpdateDraft(
                    data.Entity.Id, dlg.ReturnDate, dlg.WarehouseId, dlg.Reason, dlg.Notes,
                    dlg.Items, dlg.InvoiceDiscountPercent, dlg.InvoiceDiscountAmount,
                    dlg.TaxRate, dlg.ShippingRefund, dlg.Settlements);
                if (dlg.ConfirmImmediately)
                    _salesReturnService.Confirm(data.Entity.Id);
            });
            await LoadSalesReturnsAsync();
            ShowInfo(dlg.ConfirmImmediately
                ? "برگشت از فروش بروزرسانی و به‌صورت قطعی تأیید شد."
                : "پیش‌نویس برگشت از فروش بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConfirmSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        if (sel.Status == ReturnStatus.Confirmed) { ShowInfo("این برگشت قبلاً تأیید شده است."); return; }
        if (sel.Status == ReturnStatus.Cancelled) { ShowError("برگشت باطل‌شده قابل تأیید نیست."); return; }
        if (MessageBox.Show(this,
                $"آیا برگشت از فروش شماره {sel.ReturnNumberText} به‌صورت قطعی تأیید شود؟",
                "تأیید قطعی", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _salesReturnService.Confirm(sel.ReturnId));
            await LoadSalesReturnsAsync();
            ShowInfo("برگشت از فروش تأیید قطعی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnToggleSuspendSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        try
        {
            if (sel.Status == ReturnStatus.Draft)
            {
                await Task.Run(() => _salesReturnService.Suspend(sel.ReturnId));
                await LoadSalesReturnsAsync();
                ShowInfo("برگشت از فروش معلق شد.");
            }
            else if (sel.Status == ReturnStatus.Suspended)
            {
                await Task.Run(() => _salesReturnService.ResumeToDraft(sel.ReturnId));
                await LoadSalesReturnsAsync();
                ShowInfo("برگشت از فروش به حالت پیش‌نویس بازگردانده شد.");
            }
            else
            {
                ShowError("فقط برگشت‌های پیش‌نویس یا معلق قابل تعلیق یا بازگردانی هستند.");
            }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        if (sel.Status == ReturnStatus.Cancelled) { ShowInfo("این برگشت قبلاً باطل شده است."); return; }
        var reason = PromptCancelReason($"ابطال برگشت از فروش #{sel.ReturnNumberText}");
        if (reason is null) return;
        try
        {
            await Task.Run(() => _salesReturnService.Cancel(sel.ReturnId, reason));
            await LoadSalesReturnsAsync();
            ShowInfo("برگشت از فروش باطل شد و سند معکوس حسابداری (در صورت قطعی‌بودن) ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnPrintSalesReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedSalesReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از فروش را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Entity: _salesReturnService.GetById(sel.ReturnId),
            Company: _companyService.GetCompany()
        ));
        if (data.Entity is null) { ShowError("برگشت از فروش یافت نشد."); return; }
        Dialogs.ReturnPrintHelper.ShowPrintPreview(this, Dialogs.ReturnPrintHelper.FromSalesReturn(data.Entity, data.Company));
    }

    private async Task LoadPurchaseReturnsAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await RunDbAsync(() => (
            Suppliers: _customerSupplierService.GetSuppliers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Rows: _purchaseReturnService.GetAll(fyId)
        ));
        if (data.Rows is null) return;

        _loadingPurchaseReturnFilters = true;
        try
        {
            var prevSupplierId = (PurchaseReturnSupplierFilter.SelectedItem as PartyFilterOption)?.Id;
            var opts = new List<PartyFilterOption> { new() { Id = null, Label = "همه تأمین‌کنندگان" } };
            foreach (var s in data.Suppliers.OrderBy(x => x.Name))
                opts.Add(new PartyFilterOption { Id = s.Id, Label = $"{s.Code} — {s.Name}" });
            PurchaseReturnSupplierFilter.ItemsSource = opts;
            PurchaseReturnSupplierFilter.SelectedItem = (prevSupplierId.HasValue ? opts.FirstOrDefault(o => o.Id == prevSupplierId.Value) : null) ?? opts[0];
            if (PurchaseReturnWarehouseFilter is not null)
                PopulateWarehouseFilter(PurchaseReturnWarehouseFilter, data.Warehouses);
        }
        finally { _loadingPurchaseReturnFilters = false; }

        _purchaseReturnVms = data.Rows.Select(r => new PurchaseReturnSummaryRowVm { Row = r }).ToList();
        ApplyPurchaseReturnsFilter();
    }

    private void ApplyPurchaseReturnsFilter()
    {
        if (PurchaseReturnsGrid is null) return;
        var q = InputValidation.NormalizeDigits(PurchaseReturnSearchBox?.Text).Trim();
        var supplierId = (PurchaseReturnSupplierFilter?.SelectedItem as PartyFilterOption)?.Id;
        var hasInvNum = InputValidation.TryParseInt(PurchaseReturnInvoiceNumFilter?.Text, out var invNum);
        var fromDt = TryParseOptionalFilterJalali(PurchaseReturnFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(PurchaseReturnToDateBox?.Text);
        var statusIdx = PurchaseReturnStatusFilter?.SelectedIndex ?? 0;
        var warehouseId = (PurchaseReturnWarehouseFilter?.SelectedItem as PartyFilterOption)?.Id;
        var settlementIdx = PurchaseReturnSettlementFilter?.SelectedIndex ?? 0;

        var filtered = _purchaseReturnVms.Where(vm =>
        {
            if (supplierId.HasValue && vm.Row.Return.SupplierId != supplierId.Value) return false;
            if (hasInvNum && vm.Row.InvoiceNumber != invNum) return false;
            if (fromDt.HasValue && vm.Row.Date.Date < fromDt.Value.Date) return false;
            if (toDt.HasValue && vm.Row.Date.Date > toDt.Value.Date) return false;
            if (statusIdx == 1 && vm.Status != ReturnStatus.Draft) return false;
            if (statusIdx == 2 && vm.Status != ReturnStatus.Suspended) return false;
            if (statusIdx == 3 && vm.Status != ReturnStatus.Confirmed) return false;
            if (statusIdx == 4 && vm.Status != ReturnStatus.Cancelled) return false;
            if (warehouseId.HasValue && vm.Row.Return.WarehouseId != warehouseId.Value) return false;
            if (!MatchesReturnSettlementFilter(vm.Row.Return.Settlements.Select(s => s.Method), settlementIdx, isSales: false)) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return vm.ReturnNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Row.InvoiceNumber.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.SupplierName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.WarehouseName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.SettlementSummary.Contains(q, StringComparison.OrdinalIgnoreCase)
                || vm.Reason.Contains(q, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        _lastFilteredPurchaseReturns = filtered;
        if (PurchaseReturnSummaryText is not null)
        {
            PurchaseReturnSummaryText.Text =
                $"{PersianNumberHelper.ToPersianDigits(filtered.Count.ToString("N0"))} برگشت  |  جمع: {PersianNumberHelper.FormatMoneyRial(filtered.Sum(x => x.Row.Total))}";
        }
        PurchaseReturnsGrid.ItemsSource = filtered;
    }

    private void OnPurchaseReturnFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingPurchaseReturnFilters) return;
        ApplyPurchaseReturnsFilter();
    }

    private void OnClearPurchaseReturnFilters(object sender, RoutedEventArgs e)
    {
        _loadingPurchaseReturnFilters = true;
        try
        {
            PurchaseReturnSearchBox.Clear();
            PurchaseReturnInvoiceNumFilter.Clear();
            PurchaseReturnFromDateBox.Clear();
            PurchaseReturnToDateBox.Clear();
            if (PurchaseReturnSupplierFilter.Items.Count > 0) PurchaseReturnSupplierFilter.SelectedIndex = 0;
            PurchaseReturnStatusFilter.SelectedIndex = 0;
            if (PurchaseReturnWarehouseFilter.Items.Count > 0) PurchaseReturnWarehouseFilter.SelectedIndex = 0;
            PurchaseReturnSettlementFilter.SelectedIndex = 0;
        }
        finally { _loadingPurchaseReturnFilters = false; }
        ApplyPurchaseReturnsFilter();
    }

    private void OnExportPurchaseReturns(object sender, RoutedEventArgs e)
    {
        var headers = new[] { "شماره برگشت", "تاریخ", "فاکتور مرجع", "تأمین‌کننده", "انبار مبدأ", "روش تسویه", "مبلغ کل", "شماره سند", "وضعیت", "دلیل برگشت" };
        var rows = _lastFilteredPurchaseReturns.Select(vm => (IReadOnlyList<object?>)new object?[]
        {
            vm.ReturnNumber,
            FormatJalaliAscii(vm.Row.Date),
            vm.Row.InvoiceNumber,
            vm.SupplierName,
            vm.WarehouseName,
            vm.SettlementSummary,
            vm.Row.Total,
            vm.Row.DocumentNumber?.ToString() ?? "—",
            vm.StatusLabel,
            vm.Reason,
        }).ToList();
        ExportTableWithDialog("PurchaseReturns", "برگشت از خرید", headers, rows);
    }

    private PurchaseReturnSummaryRowVm? GetSelectedPurchaseReturnVm() => PurchaseReturnsGrid.SelectedItem as PurchaseReturnSummaryRowVm;

    private void OnNewPurchaseReturn(object sender, RoutedEventArgs e) => OpenNewPurchaseReturnForInvoice(null, null);

    private async void OpenNewPurchaseReturnForInvoice(int? initialSupplierId, int? initialPurchaseInvoiceId)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await Task.Run(() => (
            Suppliers: _customerSupplierService.GetSuppliers().Where(s => s.IsActive).ToList(),
            Warehouses: _warehouseService.GetWarehouses(activeOnly: true),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Suppliers.Count == 0) { ShowError("تأمین‌کننده فعالی یافت نشد."); return; }

        var dlg = new Dialogs.PurchaseReturnDialog(
            data.Suppliers,
            data.Warehouses,
            data.Treasury,
            sid => _purchaseReturnService.GetConfirmedInvoicesForSupplier(fyId, sid),
            (invId, excludeId) => _purchaseReturnService.GetInvoiceReturnContext(invId, excludeId),
            existing: null,
            readOnly: false,
            initialSupplierId: initialSupplierId,
            initialPurchaseInvoiceId: initialPurchaseInvoiceId)
        { Owner = this };

        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() => _purchaseReturnService.Create(
                fyId, dlg.ReturnDate, dlg.SupplierId, dlg.PurchaseInvoiceId, dlg.WarehouseId,
                dlg.Reason, dlg.Notes, dlg.Items, dlg.InvoiceDiscountPercent, dlg.InvoiceDiscountAmount,
                dlg.TaxRate, dlg.ShippingRefund, dlg.Settlements, dlg.ConfirmImmediately));
            await LoadPurchaseReturnsAsync();
            ShowInfo(dlg.ConfirmImmediately
                ? "برگشت از خرید به‌صورت قطعی ثبت شد و سند حسابداری، موجودی انبار و تسویه‌ها اعمال شدند."
                : "برگشت از خرید به‌صورت پیش‌نویس ذخیره شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPurchaseReturnsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedPurchaseReturnVm() is not null)
            OnViewPurchaseReturn(sender, e);
    }

    private async void OnViewPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Entity: _purchaseReturnService.GetById(sel.ReturnId),
            Suppliers: _customerSupplierService.GetSuppliers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Entity is null) { ShowError("برگشت از خرید یافت نشد."); return; }
        new Dialogs.PurchaseReturnDialog(
            data.Suppliers, data.Warehouses, data.Treasury,
            sid => _purchaseReturnService.GetConfirmedInvoicesForSupplier(data.Entity.FiscalYearId, sid),
            (invId, excludeId) => _purchaseReturnService.GetInvoiceReturnContext(invId, excludeId),
            data.Entity, readOnly: true)
        { Owner = this }.ShowDialog();
    }

    private async void OnEditPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        if (sel.Status is ReturnStatus.Confirmed or ReturnStatus.Cancelled)
        {
            ShowError("فقط برگشت‌های پیش‌نویس یا معلق قابل ویرایش هستند. برای اسناد قطعی از ابطال با سند معکوس استفاده کنید.");
            return;
        }
        var data = await Task.Run(() => (
            Entity: _purchaseReturnService.GetById(sel.ReturnId),
            Suppliers: _customerSupplierService.GetSuppliers(),
            Warehouses: _warehouseService.GetWarehouses(),
            Treasury: _treasuryService.GetAccounts()
        ));
        if (data.Entity is null) { ShowError("برگشت از خرید یافت نشد."); return; }
        var dlg = new Dialogs.PurchaseReturnDialog(
            data.Suppliers, data.Warehouses, data.Treasury,
            sid => _purchaseReturnService.GetConfirmedInvoicesForSupplier(data.Entity.FiscalYearId, sid),
            (invId, excludeId) => _purchaseReturnService.GetInvoiceReturnContext(invId, excludeId),
            data.Entity, readOnly: false)
        { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await Task.Run(() =>
            {
                _purchaseReturnService.UpdateDraft(
                    data.Entity.Id, dlg.ReturnDate, dlg.WarehouseId, dlg.Reason, dlg.Notes,
                    dlg.Items, dlg.InvoiceDiscountPercent, dlg.InvoiceDiscountAmount,
                    dlg.TaxRate, dlg.ShippingRefund, dlg.Settlements);
                if (dlg.ConfirmImmediately)
                    _purchaseReturnService.Confirm(data.Entity.Id);
            });
            await LoadPurchaseReturnsAsync();
            ShowInfo(dlg.ConfirmImmediately
                ? "برگشت از خرید بروزرسانی و به‌صورت قطعی تأیید شد."
                : "پیش‌نویس برگشت از خرید بروزرسانی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnConfirmPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        if (sel.Status == ReturnStatus.Confirmed) { ShowInfo("این برگشت قبلاً تأیید شده است."); return; }
        if (sel.Status == ReturnStatus.Cancelled) { ShowError("برگشت باطل‌شده قابل تأیید نیست."); return; }
        if (MessageBox.Show(this,
                $"آیا برگشت از خرید شماره {sel.ReturnNumberText} به‌صورت قطعی تأیید شود؟",
                "تأیید قطعی", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            await Task.Run(() => _purchaseReturnService.Confirm(sel.ReturnId));
            await LoadPurchaseReturnsAsync();
            ShowInfo("برگشت از خرید تأیید قطعی شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnToggleSuspendPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        try
        {
            if (sel.Status == ReturnStatus.Draft)
            {
                await Task.Run(() => _purchaseReturnService.Suspend(sel.ReturnId));
                await LoadPurchaseReturnsAsync();
                ShowInfo("برگشت از خرید معلق شد.");
            }
            else if (sel.Status == ReturnStatus.Suspended)
            {
                await Task.Run(() => _purchaseReturnService.ResumeToDraft(sel.ReturnId));
                await LoadPurchaseReturnsAsync();
                ShowInfo("برگشت از خرید به حالت پیش‌نویس بازگردانده شد.");
            }
            else
            {
                ShowError("فقط برگشت‌های پیش‌نویس یا معلق قابل تعلیق یا بازگردانی هستند.");
            }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        if (sel.Status == ReturnStatus.Cancelled) { ShowInfo("این برگشت قبلاً باطل شده است."); return; }
        var reason = PromptCancelReason($"ابطال برگشت از خرید #{sel.ReturnNumberText}");
        if (reason is null) return;
        try
        {
            await Task.Run(() => _purchaseReturnService.Cancel(sel.ReturnId, reason));
            await LoadPurchaseReturnsAsync();
            ShowInfo("برگشت از خرید باطل شد و سند معکوس حسابداری (در صورت قطعی‌بودن) ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnPrintPurchaseReturn(object sender, RoutedEventArgs e)
    {
        var sel = GetSelectedPurchaseReturnVm();
        if (sel is null) { ShowInfo("یک برگشت از خرید را انتخاب کنید."); return; }
        var data = await Task.Run(() => (
            Entity: _purchaseReturnService.GetById(sel.ReturnId),
            Company: _companyService.GetCompany()
        ));
        if (data.Entity is null) { ShowError("برگشت از خرید یافت نشد."); return; }
        Dialogs.ReturnPrintHelper.ShowPrintPreview(this, Dialogs.ReturnPrintHelper.FromPurchaseReturn(data.Entity, data.Company));
    }

    // --- Banks & Bank Accounts module handlers ---

    private async Task LoadBanksAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var data = await RunDbAsync(() => (
            Kpi: _bankService.GetDashboardSummary(fyId),
            Banks: _bankService.GetBanks(includeInactive: true),
            Summaries: _bankService.GetBankAccountsWithSummary(fyId, includeInactive: true),
            Txns: _bankOpService.GetTransactions(fyId, includeCancelled: true),
            AllTreasury: _treasuryService.GetAccounts()
        ));
        if (data.Summaries is null) return;

        _treasuryAccounts = data.AllTreasury;
        BankKpiTotalBalance.Text = PersianNumberHelper.FormatMoneyRial(data.Kpi.TotalBankBalance);
        BankKpiActiveCounts.Text = $"{PersianNumberHelper.ToPersianDigits(data.Kpi.ActiveBanksCount.ToString())} بانک / {PersianNumberHelper.ToPersianDigits(data.Kpi.ActiveAccountsCount.ToString())} حساب";
        BankKpiTodayReceipts.Text = PersianNumberHelper.FormatMoneyRial(data.Kpi.TodayReceipts);
        BankKpiTodayPayments.Text = PersianNumberHelper.FormatMoneyRial(data.Kpi.TodayPayments);

        _bankAccountVms = data.Summaries.Select(s => new BankAccountRowVm { Row = s }).ToList();
        BankAccountsGrid.ItemsSource = _bankAccountVms;

        _bankTxnVms = data.Txns.Select(t => new BankTxnRowVm { Row = t }).ToList();

        _loadingBankFilters = true;
        try
        {
            var prevBankId = (BankTxnBankFilter.SelectedItem as PartyFilterOption)?.Id;
            var bankOptions = new List<PartyFilterOption> { new() { Id = null, Label = "همه بانک‌ها" } };
            bankOptions.AddRange(data.Banks.Select(b => new PartyFilterOption { Id = b.Id, Label = b.Name }));
            BankTxnBankFilter.ItemsSource = bankOptions;
            BankTxnBankFilter.SelectedItem = bankOptions.FirstOrDefault(o => o.Id == prevBankId) ?? bankOptions[0];

            var prevAccId = (BankTxnAccountFilter.SelectedItem as PartyFilterOption)?.Id;
            var accOptions = new List<PartyFilterOption> { new() { Id = null, Label = "همه حساب‌ها" } };
            accOptions.AddRange(data.Summaries.Select(s => new PartyFilterOption { Id = s.Account.Id, Label = s.Account.Name }));
            BankTxnAccountFilter.ItemsSource = accOptions;
            BankTxnAccountFilter.SelectedItem = accOptions.FirstOrDefault(o => o.Id == prevAccId) ?? accOptions[0];

            if (BankTxnTypeFilter.Items.Count == 0)
            {
                BankTxnTypeFilter.Items.Add(new ComboBoxItem { Content = "همه عملیات", Tag = null });
                foreach (BankTransactionType t in Enum.GetValues(typeof(BankTransactionType)))
                    BankTxnTypeFilter.Items.Add(new ComboBoxItem { Content = BankHelper.TransactionTypeLabel(t), Tag = t });
                BankTxnTypeFilter.SelectedIndex = 0;
            }
        }
        finally
        {
            _loadingBankFilters = false;
        }

        ApplyBankTxnFilters();
    }

    private void ApplyBankTxnFilters()
    {
        if (BankTxnsGrid is null) return;
        var search = BankHelper.NormalizeDigits(BankTxnSearchBox?.Text).Trim();
        var bankId = (BankTxnBankFilter?.SelectedItem as PartyFilterOption)?.Id;
        var accId = (BankTxnAccountFilter?.SelectedItem as PartyFilterOption)?.Id;
        var typeFilter = (BankTxnTypeFilter?.SelectedItem as ComboBoxItem)?.Tag as BankTransactionType?;
        var fromDate = Dialogs.BankUiUtil.ParseJalaliDate(BankTxnFromDateBox?.Text);
        var toDate = Dialogs.BankUiUtil.ParseJalaliDate(BankTxnToDateBox?.Text);

        var filtered = _bankTxnVms.Where(v =>
        {
            var t = v.Row.Transaction;
            if (bankId.HasValue && t.TreasuryAccount?.BankId != bankId.Value) return false;
            if (accId.HasValue && t.TreasuryAccountId != accId.Value) return false;
            if (typeFilter.HasValue && t.Type != typeFilter.Value) return false;
            if (fromDate.HasValue && t.Date.Date < fromDate.Value.Date) return false;
            if (toDate.HasValue && t.Date.Date > toDate.Value.Date) return false;
            if (!string.IsNullOrEmpty(search))
            {
                var hit = v.TransactionNumberText.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || t.TransactionNumber.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.BankName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.AccountName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.PartyOrCounterparty.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.ReferenceNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.Description.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || v.TypeLabel.Contains(search, StringComparison.OrdinalIgnoreCase);
                if (!hit) return false;
            }
            return true;
        }).ToList();

        BankTxnsGrid.ItemsSource = filtered;
    }

    private void OnBankTxnFilterChanged(object sender, EventArgs e)
    {
        if (!_isInitialized || _loadingBankFilters) return;
        ApplyBankTxnFilters();
    }

    private void OnClearBankTxnFilters(object sender, RoutedEventArgs e)
    {
        _loadingBankFilters = true;
        try
        {
            BankTxnSearchBox.Text = "";
            if (BankTxnBankFilter.Items.Count > 0) BankTxnBankFilter.SelectedIndex = 0;
            if (BankTxnAccountFilter.Items.Count > 0) BankTxnAccountFilter.SelectedIndex = 0;
            if (BankTxnTypeFilter.Items.Count > 0) BankTxnTypeFilter.SelectedIndex = 0;
            BankTxnFromDateBox.Text = "";
            BankTxnToDateBox.Text = "";
        }
        finally
        {
            _loadingBankFilters = false;
        }
        ApplyBankTxnFilters();
    }

    private async Task OpenBankOperationAsync(BankTransactionType initialType)
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var selectedAccId = (BankAccountsGrid.SelectedItem as BankAccountRowVm)?.AccountId;
        var data = await Task.Run(() => (
            Banks: _bankService.GetBankAccounts(includeInactive: false),
            Cash: _treasuryService.GetAccounts().Where(t => t.Type == TreasuryAccountType.Cash && t.IsActive).ToList(),
            Parties: _partyService.GetParties(isActive: true).Select(r => r.Party).ToList(),
            Expenses: _expenseIncomeService.GetExpenseCategories()
        ));
        if (data.Banks.Count == 0)
        {
            ShowError("هیچ حساب بانکی فعالی تعریف نشده است. ابتدا از بخش «مدیریت بانک‌ها و حساب‌ها» یک حساب بانکی ایجاد کنید.");
            return;
        }

        var dlg = new Dialogs.BankOperationDialog(
            fyId, App.CurrentUsername, data.Banks, data.Cash, data.Parties, data.Expenses, initialType, selectedAccId)
        { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Request is null) return;
        try
        {
            var req = dlg.Request;
            var txn = await Task.Run(() => _bankOpService.Execute(req));
            await LoadBanksAsync();
            ShowInfo($"عملیات بانکی شماره {PersianNumberHelper.ToPersianDigits(txn.TransactionNumber.ToString())} با موفقیت ثبت و سند حسابداری آن صادر شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewBankReceipt(object sender, RoutedEventArgs e) =>
        await OpenBankOperationAsync(BankTransactionType.Receipt);

    private async void OnNewBankPayment(object sender, RoutedEventArgs e) =>
        await OpenBankOperationAsync(BankTransactionType.Payment);

    private async void OnNewBankTransfer(object sender, RoutedEventArgs e) =>
        await OpenBankOperationAsync(BankTransactionType.TransferOut);

    private async void OnNewBankCashMove(object sender, RoutedEventArgs e) =>
        await OpenBankOperationAsync(BankTransactionType.CashDeposit);

    private async void OnManageBanks(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        new Dialogs.BankManageDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this }.ShowDialog();
        await LoadBanksAsync();
    }

    private async void OnOpenBankReconciliation(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var selectedAccId = (BankAccountsGrid.SelectedItem as BankAccountRowVm)?.AccountId;
        new Dialogs.BankReconciliationDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, selectedAccId) { Owner = this }.ShowDialog();
        await LoadBanksAsync();
    }

    private void OnOpenBankReports(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var selectedAccId = (BankAccountsGrid.SelectedItem as BankAccountRowVm)?.AccountId;
        new Dialogs.BankReportsDialog(App.DatabasePath, _fiscalYear.Id, selectedAccId) { Owner = this }.ShowDialog();
    }

    private async void OnBankAccountDetails(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (BankAccountsGrid.SelectedItem is not BankAccountRowVm vm)
        {
            ShowInfo("ابتدا یک حساب بانکی را از جدول بالا انتخاب کنید.");
            return;
        }
        new Dialogs.BankAccountDetailsDialog(App.DatabasePath, _fiscalYear.Id, vm.AccountId) { Owner = this }.ShowDialog();
        await LoadBanksAsync();
    }

    private void OnBankAccountsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (BankAccountsGrid.SelectedItem is BankAccountRowVm)
            OnBankAccountDetails(sender, e);
    }

    private void OnBankTxnsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (BankTxnsGrid.SelectedItem is BankTxnRowVm)
            OnPrintBankTxnReceipt(sender, e);
    }

    private async void OnPrintBankTxnReceipt(object sender, RoutedEventArgs e)
    {
        if (BankTxnsGrid.SelectedItem is not BankTxnRowVm vm)
        {
            ShowInfo("یک تراکنش بانکی را انتخاب کنید.");
            return;
        }
        var company = await Task.Run(() => _companyService.GetCompany());
        Dialogs.BankPrintHelper.ShowTransactionReceiptPreview(
            this, company, vm.Row.Transaction, vm.BankName, vm.AccountName,
            vm.Row.CounterpartyAccountName, vm.Row.PartyName, vm.Row.DocumentNumber);
    }

    private async void OnCancelBankTxn(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (BankTxnsGrid.SelectedItem is not BankTxnRowVm vm)
        {
            ShowInfo("یک تراکنش بانکی را انتخاب کنید.");
            return;
        }
        if (vm.IsCancelled)
        {
            ShowInfo("این تراکنش قبلاً ابطال شده است.");
            return;
        }
        var reason = PromptCancelReason($"ابطال عملیات بانکی #{vm.TransactionNumberText}");
        if (reason is null) return;
        try
        {
            var username = App.CurrentUsername;
            await Task.Run(() => _bankOpService.Cancel(vm.Id, DateTime.Today, reason, username));
            await LoadBanksAsync();
            ShowInfo("تراکنش بانکی باطل شد و سند معکوس حسابداری آن ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnManagePosTerminals(object sender, RoutedEventArgs e)
    {
        new Dialogs.PosTerminalsManageDialog(App.DatabasePath) { Owner = this }.ShowDialog();
        await LoadBanksAsync();
    }

    private async void OnOpenPosRecovery(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PosUnlinkedRecoveryDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        dlg.ShowDialog();
        if (dlg.HasChanges)
            await LoadBanksAsync();
    }

    private void OnOpenPosReports(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        new Dialogs.PosReportsDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this }.ShowDialog();
    }

    // --- Payment Operation Types (نوع پرداخت) module handlers ---

    private async Task LoadPaymentTypesAsync()
    {
        _loadingPayTypeFilters = true;
        try
        {
            PaymentOperationCategory? cat = PayTypeCategoryFilter?.SelectedIndex switch
            {
                1 => PaymentOperationCategory.Payment,
                2 => PaymentOperationCategory.Receipt,
                3 => PaymentOperationCategory.Transfer,
                _ => null,
            };
            var activeOnly = PayTypeActiveOnlyCheck?.IsChecked == true;
            var search = PayTypeSearchBox?.Text;

            var data = await RunDbAsync(() => (
                All: _paymentOpTypeService.GetAll(category: null, includeInactive: true, search: null),
                Filtered: _paymentOpTypeService.GetAll(cat, includeInactive: !activeOnly, search)
            ));
            if (data.All is null || data.Filtered is null) return;

            PayTypeKpiTotal.Text = PersianNumberHelper.ToPersianDigits(data.All.Count.ToString());
            PayTypeKpiPaymentTransfer.Text = PersianNumberHelper.ToPersianDigits(
                data.All.Count(x => x.Entity.Category == PaymentOperationCategory.Payment || x.Entity.Category == PaymentOperationCategory.Transfer).ToString());
            PayTypeKpiReceipt.Text = PersianNumberHelper.ToPersianDigits(
                data.All.Count(x => x.Entity.Category == PaymentOperationCategory.Receipt).ToString());
            PayTypeKpiActive.Text = PersianNumberHelper.ToPersianDigits(
                data.All.Count(x => x.Entity.IsActive).ToString());

            _paymentTypeVms = data.Filtered.Select(r => new PaymentTypeRowVm { Row = r }).ToList();
            PaymentTypesGrid.ItemsSource = _paymentTypeVms;
        }
        finally
        {
            _loadingPayTypeFilters = false;
        }
    }

    private async void OnPayTypeFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized || _loadingPayTypeFilters) return;
        await LoadPaymentTypesAsync();
    }

    private async void OnClearPayTypeFilters(object sender, RoutedEventArgs e)
    {
        _loadingPayTypeFilters = true;
        try
        {
            PayTypeSearchBox.Text = "";
            PayTypeCategoryFilter.SelectedIndex = 0;
            PayTypeActiveOnlyCheck.IsChecked = false;
        }
        finally
        {
            _loadingPayTypeFilters = false;
        }
        await LoadPaymentTypesAsync();
    }

    private async void OnNewPaymentType(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PaymentTypeDialog(App.DatabasePath, _fiscalYear.Id) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadPaymentTypesAsync();
    }

    private async void OnEditPaymentType(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (PaymentTypesGrid.SelectedItem is not PaymentTypeRowVm vm)
        {
            ShowInfo("ابتدا یک نوع عملیات را انتخاب کنید.");
            return;
        }
        var dlg = new Dialogs.PaymentTypeDialog(App.DatabasePath, _fiscalYear.Id, vm.Row.Entity) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadPaymentTypesAsync();
    }

    private void OnPaymentTypesGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (PaymentTypesGrid.SelectedItem is PaymentTypeRowVm)
            OnEditPaymentType(sender, e);
    }

    private async void OnTogglePaymentTypeActive(object sender, RoutedEventArgs e)
    {
        if (PaymentTypesGrid.SelectedItem is not PaymentTypeRowVm vm)
        {
            ShowInfo("ابتدا یک نوع عملیات را انتخاب کنید.");
            return;
        }
        try
        {
            var nextState = !vm.IsActive;
            await Task.Run(() => _paymentOpTypeService.ToggleActive(vm.Id, nextState));
            await LoadPaymentTypesAsync();
            ShowInfo(nextState ? $"نوع عملیات «{vm.Title}» فعال شد." : $"نوع عملیات «{vm.Title}» غیرفعال شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnDeletePaymentType(object sender, RoutedEventArgs e)
    {
        if (PaymentTypesGrid.SelectedItem is not PaymentTypeRowVm vm)
        {
            ShowInfo("ابتدا یک نوع عملیات را انتخاب کنید.");
            return;
        }
        var confirm = MessageBox.Show(
            this,
            $"آیا از حذف نوع عملیات «{vm.Title}» اطمینان دارید؟",
            "تأیید حذف",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await Task.Run(() => _paymentOpTypeService.Delete(vm.Id));
            await LoadPaymentTypesAsync();
            ShowInfo("نوع عملیات حذف شد.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    // --- Receipt Vouchers (رسید دریافت) module handlers ---

    private async Task LoadReceiptVouchersAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;

        var setup = await RunDbAsync(() => (
            OpTypes: _paymentOpTypeService.GetForReceipt(activeOnly: false),
            Accounts: _treasuryService.GetAccounts()
        ));
        if (setup.OpTypes is null || setup.Accounts is null) return;

        _loadingReceiptVoucherFilters = true;
        try
        {
            var selOpId = (RecOpTypeFilter.SelectedItem as PartyFilterOption)?.Id;
            var selAccId = (RecAccountFilter.SelectedItem as PartyFilterOption)?.Id;
            var selMethod = (RecMethodFilter.SelectedItem as VoucherMethodFilterOption)?.Value;

            var opItems = new List<PartyFilterOption> { new() { Id = null, Label = "همه انواع" } };
            opItems.AddRange(setup.OpTypes.Select(t => new PartyFilterOption { Id = t.Id, Label = t.Title }));
            RecOpTypeFilter.ItemsSource = opItems;
            RecOpTypeFilter.SelectedItem = opItems.FirstOrDefault(x => x.Id == selOpId) ?? opItems[0];

            var accItems = new List<PartyFilterOption> { new() { Id = null, Label = "همه حساب‌ها" } };
            accItems.AddRange(setup.Accounts.OrderBy(a => a.Type).ThenBy(a => a.Name)
                .Select(a => new PartyFilterOption { Id = a.Id, Label = $"{a.Name} ({(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")})" }));
            RecAccountFilter.ItemsSource = accItems;
            RecAccountFilter.SelectedItem = accItems.FirstOrDefault(x => x.Id == selAccId) ?? accItems[0];

            if (RecMethodFilter.ItemsSource is null)
            {
                var methods = new List<VoucherMethodFilterOption>
                {
                    new() { Value = null, Label = "همه روش‌ها" },
                    new() { Value = VoucherMethodKind.Cash, Label = "نقد" },
                    new() { Value = VoucherMethodKind.Check, Label = "چک" },
                    new() { Value = VoucherMethodKind.Pos, Label = "کارتخوان (POS)" },
                    new() { Value = VoucherMethodKind.DepositSlip, Label = "فیش واریزی" },
                    new() { Value = VoucherMethodKind.BankTransfer, Label = "حواله بانکی" },
                };
                RecMethodFilter.ItemsSource = methods;
                RecMethodFilter.SelectedItem = methods.FirstOrDefault(x => x.Value == selMethod) ?? methods[0];
            }
        }
        finally
        {
            _loadingReceiptVoucherFilters = false;
        }

        await RefreshReceiptVouchersGridAsync(fyId);
    }

    private async Task RefreshReceiptVouchersGridAsync(int fyId)
    {
        var fromDt = TryParseOptionalFilterJalali(RecFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(RecToDateBox?.Text);
        var opId = (RecOpTypeFilter?.SelectedItem as PartyFilterOption)?.Id;
        var accId = (RecAccountFilter?.SelectedItem as PartyFilterOption)?.Id;
        var method = (RecMethodFilter?.SelectedItem as VoucherMethodFilterOption)?.Value;
        bool? isCancelled = RecStatusFilter?.SelectedIndex switch
        {
            1 => false,
            2 => true,
            _ => null,
        };
        var search = RecSearchBox?.Text;

        var filter = new VoucherFilter(search, fromDt, toDt, opId, method, accId, isCancelled);
        var data = await RunDbAsync(() => (
            All: _receiptVoucherService.GetAll(fyId, null),
            Filtered: _receiptVoucherService.GetAll(fyId, filter)
        ));
        if (data.All is null || data.Filtered is null) return;

        var today = DateTime.Today;
        RecKpiCount.Text = PersianNumberHelper.ToPersianDigits(data.All.Count.ToString());
        RecKpiTotalConfirmed.Text = PersianNumberHelper.FormatMoneyRial(
            data.All.Where(r => !r.Receipt.IsCancelled).Sum(r => r.Receipt.Amount));
        RecKpiToday.Text = PersianNumberHelper.FormatMoneyRial(
            data.All.Where(r => !r.Receipt.IsCancelled && r.Receipt.Date.Date == today).Sum(r => r.Receipt.Amount));
        RecKpiCancelled.Text = PersianNumberHelper.ToPersianDigits(
            data.All.Count(r => r.Receipt.IsCancelled).ToString());

        _receiptVoucherVms = data.Filtered.Select(r => new ReceiptVoucherRowVm { Row = r }).ToList();
        ReceiptVouchersGrid.ItemsSource = _receiptVoucherVms;
    }

    private async void OnApplyReceiptVoucherFilters(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null || _loadingReceiptVoucherFilters) return;
        await RefreshReceiptVouchersGridAsync(_fiscalYear.Id);
    }

    private async void OnClearReceiptVoucherFilters(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        RecSearchBox.Text = "";
        RecFromDateBox.Text = "";
        RecToDateBox.Text = "";
        RecOpTypeFilter.SelectedIndex = 0;
        RecMethodFilter.SelectedIndex = 0;
        RecAccountFilter.SelectedIndex = 0;
        RecStatusFilter.SelectedIndex = 0;
        await RefreshReceiptVouchersGridAsync(_fiscalYear.Id);
    }

    private async void OnNewReceiptVoucher(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.ReceiptVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadReceiptVouchersAsync();
    }

    private async void OnEditReceiptVoucher(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (ReceiptVouchersGrid.SelectedItem is not ReceiptVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید دریافت را انتخاب کنید.");
            return;
        }
        if (vm.IsCancelled)
        {
            ShowError("امکان ویرایش رسید ابطال‌شده وجود ندارد.");
            return;
        }
        if (vm.IsTransferLinked)
        {
            ShowError("این رسید بخشی از یک انتقال دوطرفه بین حساب‌هاست و به‌صورت مستقل قابل ویرایش نیست. ابتدا انتقال را ابطال کنید.");
            return;
        }
        var dlg = new Dialogs.ReceiptVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, vm.Row.Receipt) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadReceiptVouchersAsync();
    }

    private async void OnViewReceiptVoucherDetails(object sender, RoutedEventArgs e)
    {
        if (ReceiptVouchersGrid.SelectedItem is not ReceiptVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید دریافت را انتخاب کنید.");
            return;
        }
        var data = await RunDbAsync(() => (
            Details: _receiptVoucherService.GetDetails(vm.Id),
            Company: _companyService.GetCompany()
        ));
        if (data.Details is null || data.Company is null) return;
        new Dialogs.VoucherDetailsDialog(this, data.Company, receiptDetails: data.Details) { Owner = this }.ShowDialog();
    }

    private void OnReceiptVouchersGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ReceiptVouchersGrid.SelectedItem is ReceiptVoucherRowVm)
            OnViewReceiptVoucherDetails(sender, e);
    }

    private async void OnPrintReceiptVoucher(object sender, RoutedEventArgs e)
    {
        if (ReceiptVouchersGrid.SelectedItem is not ReceiptVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید دریافت را انتخاب کنید.");
            return;
        }
        var data = await RunDbAsync(() => (
            Details: _receiptVoucherService.GetDetails(vm.Id),
            Company: _companyService.GetCompany()
        ));
        if (data.Details is null || data.Company is null) return;
        Dialogs.VoucherPrintHelper.ShowReceiptPreview(this, data.Company, data.Details);
    }

    private async void OnCancelReceiptVoucher(object sender, RoutedEventArgs e)
    {
        if (ReceiptVouchersGrid.SelectedItem is not ReceiptVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید دریافت را انتخاب کنید.");
            return;
        }
        if (vm.IsCancelled)
        {
            ShowInfo("این رسید قبلاً ابطال شده است.");
            return;
        }
        var reason = PromptCancelReason($"ابطال رسید دریافت #{vm.NumberText}");
        if (reason is null) return;
        try
        {
            var username = App.CurrentUsername;
            await Task.Run(() => _receiptVoucherService.Cancel(vm.Id, DateTime.Today, reason, username));
            await LoadReceiptVouchersAsync();
            ShowInfo("رسید دریافت باطل شد و سند معکوس حسابداری آن ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnOpenTreasuryReportsFromReceipt(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        new Dialogs.TreasuryReportsDialog(App.DatabasePath, _fiscalYear.Id, initialReportIndex: 0) { Owner = this }.ShowDialog();
    }

    // --- Payment Vouchers (رسید پرداخت و انتقال‌ها) module handlers ---

    private async Task LoadPaymentVouchersAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;

        var setup = await RunDbAsync(() => (
            OpTypes: _paymentOpTypeService.GetForPayment(includeTransfers: true, activeOnly: false),
            Accounts: _treasuryService.GetAccounts()
        ));
        if (setup.OpTypes is null || setup.Accounts is null) return;

        _loadingPaymentVoucherFilters = true;
        try
        {
            var selOpId = (PayOpTypeFilter.SelectedItem as PartyFilterOption)?.Id;
            var selAccId = (PayAccountFilter.SelectedItem as PartyFilterOption)?.Id;
            var selMethod = (PayMethodFilter.SelectedItem as VoucherMethodFilterOption)?.Value;

            var opItems = new List<PartyFilterOption> { new() { Id = null, Label = "همه انواع" } };
            opItems.AddRange(setup.OpTypes.Select(t => new PartyFilterOption { Id = t.Id, Label = t.Title }));
            PayOpTypeFilter.ItemsSource = opItems;
            PayOpTypeFilter.SelectedItem = opItems.FirstOrDefault(x => x.Id == selOpId) ?? opItems[0];

            var accItems = new List<PartyFilterOption> { new() { Id = null, Label = "همه حساب‌ها" } };
            accItems.AddRange(setup.Accounts.OrderBy(a => a.Type).ThenBy(a => a.Name)
                .Select(a => new PartyFilterOption { Id = a.Id, Label = $"{a.Name} ({(a.Type == TreasuryAccountType.Cash ? "صندوق" : "بانک")})" }));
            PayAccountFilter.ItemsSource = accItems;
            PayAccountFilter.SelectedItem = accItems.FirstOrDefault(x => x.Id == selAccId) ?? accItems[0];

            if (PayMethodFilter.ItemsSource is null)
            {
                var methods = new List<VoucherMethodFilterOption>
                {
                    new() { Value = null, Label = "همه روش‌ها" },
                    new() { Value = VoucherMethodKind.Cash, Label = "نقد" },
                    new() { Value = VoucherMethodKind.Check, Label = "چک" },
                    new() { Value = VoucherMethodKind.BankTransfer, Label = "انتقال / حواله بانکی" },
                    new() { Value = VoucherMethodKind.DepositSlip, Label = "فیش واریزی" },
                    new() { Value = VoucherMethodKind.Discount, Label = "تخفیف دریافتی" },
                };
                PayMethodFilter.ItemsSource = methods;
                PayMethodFilter.SelectedItem = methods.FirstOrDefault(x => x.Value == selMethod) ?? methods[0];
            }
        }
        finally
        {
            _loadingPaymentVoucherFilters = false;
        }

        await RefreshPaymentVouchersGridAsync(fyId);
    }

    private async Task RefreshPaymentVouchersGridAsync(int fyId)
    {
        var fromDt = TryParseOptionalFilterJalali(PayFromDateBox?.Text);
        var toDt = TryParseOptionalFilterJalali(PayToDateBox?.Text);
        var opId = (PayOpTypeFilter?.SelectedItem as PartyFilterOption)?.Id;
        var accId = (PayAccountFilter?.SelectedItem as PartyFilterOption)?.Id;
        var method = (PayMethodFilter?.SelectedItem as VoucherMethodFilterOption)?.Value;
        bool? isCancelled = PayStatusFilter?.SelectedIndex switch
        {
            1 => false,
            2 => true,
            _ => null,
        };
        var search = PaySearchBox?.Text;

        var filter = new VoucherFilter(search, fromDt, toDt, opId, method, accId, isCancelled);
        var data = await RunDbAsync(() => (
            All: _paymentVoucherService.GetAll(fyId, null),
            Filtered: _paymentVoucherService.GetAll(fyId, filter)
        ));
        if (data.All is null || data.Filtered is null) return;

        PayKpiCount.Text = PersianNumberHelper.ToPersianDigits(data.All.Count.ToString());
        PayKpiTotalConfirmed.Text = PersianNumberHelper.FormatMoneyRial(
            data.All.Where(p => !p.Payment.IsCancelled).Sum(p => p.Payment.Amount));
        PayKpiDiscount.Text = PersianNumberHelper.FormatMoneyRial(
            data.All.Where(p => !p.Payment.IsCancelled).Sum(p => p.Payment.DiscountAmount));
        var transferCount = data.All.Count(p => p.IsTransferLinked);
        var cancelledCount = data.All.Count(p => p.Payment.IsCancelled);
        PayKpiTransferCancelled.Text = $"{PersianNumberHelper.ToPersianDigits(transferCount.ToString())} / {PersianNumberHelper.ToPersianDigits(cancelledCount.ToString())}";

        _paymentVoucherVms = data.Filtered.Select(p => new PaymentVoucherRowVm { Row = p }).ToList();
        PaymentVouchersGrid.ItemsSource = _paymentVoucherVms;
    }

    private async void OnApplyPaymentVoucherFilters(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null || _loadingPaymentVoucherFilters) return;
        await RefreshPaymentVouchersGridAsync(_fiscalYear.Id);
    }

    private async void OnClearPaymentVoucherFilters(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        PaySearchBox.Text = "";
        PayFromDateBox.Text = "";
        PayToDateBox.Text = "";
        PayOpTypeFilter.SelectedIndex = 0;
        PayMethodFilter.SelectedIndex = 0;
        PayAccountFilter.SelectedIndex = 0;
        PayStatusFilter.SelectedIndex = 0;
        await RefreshPaymentVouchersGridAsync(_fiscalYear.Id);
    }

    private async void OnNewPaymentVoucher(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PaymentVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadPaymentVouchersAsync();
    }

    private async void OpenQuickTransferAsync(string operationCode)
    {
        if (_fiscalYear is null) return;
        var dlg = new Dialogs.PaymentVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, editing: null, presetOperationCode: operationCode) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadPaymentVouchersAsync();
    }

    private void OnQuickTransferCashToBank(object sender, RoutedEventArgs e) =>
        OpenQuickTransferAsync(PaymentOperationCodes.TransferCashToBank);

    private void OnQuickTransferBankToCash(object sender, RoutedEventArgs e) =>
        OpenQuickTransferAsync(PaymentOperationCodes.TransferBankToCash);

    private void OnQuickTransferBankToBank(object sender, RoutedEventArgs e) =>
        OpenQuickTransferAsync(PaymentOperationCodes.TransferBankToBank);

    private void OnQuickTransferCashierCharge(object sender, RoutedEventArgs e) =>
        OpenQuickTransferAsync(PaymentOperationCodes.TransferCashierCharge);

    private async void OnEditPaymentVoucher(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (PaymentVouchersGrid.SelectedItem is not PaymentVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید پرداخت را انتخاب کنید.");
            return;
        }
        if (vm.IsCancelled)
        {
            ShowError("امکان ویرایش رسید ابطال‌شده وجود ندارد.");
            return;
        }
        if (vm.IsTransferLinked)
        {
            ShowError("این رسید بخشی از یک انتقال دوطرفه بین حساب‌هاست و به‌صورت مستقل قابل ویرایش نیست. ابتدا انتقال را ابطال کنید.");
            return;
        }
        var dlg = new Dialogs.PaymentVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, vm.Row.Payment) { Owner = this };
        if (dlg.ShowDialog() == true)
            await LoadPaymentVouchersAsync();
    }

    private async void OnViewPaymentVoucherDetails(object sender, RoutedEventArgs e)
    {
        if (PaymentVouchersGrid.SelectedItem is not PaymentVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید پرداخت را انتخاب کنید.");
            return;
        }
        var data = await RunDbAsync(() => (
            Details: _paymentVoucherService.GetDetails(vm.Id),
            Company: _companyService.GetCompany()
        ));
        if (data.Details is null || data.Company is null) return;
        new Dialogs.VoucherDetailsDialog(this, data.Company, paymentDetails: data.Details) { Owner = this }.ShowDialog();
    }

    private void OnPaymentVouchersGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (PaymentVouchersGrid.SelectedItem is PaymentVoucherRowVm)
            OnViewPaymentVoucherDetails(sender, e);
    }

    private async void OnPrintPaymentVoucher(object sender, RoutedEventArgs e)
    {
        if (PaymentVouchersGrid.SelectedItem is not PaymentVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید پرداخت را انتخاب کنید.");
            return;
        }
        var data = await RunDbAsync(() => (
            Details: _paymentVoucherService.GetDetails(vm.Id),
            Company: _companyService.GetCompany()
        ));
        if (data.Details is null || data.Company is null) return;
        Dialogs.VoucherPrintHelper.ShowPaymentPreview(this, data.Company, data.Details);
    }

    private async void OnCancelPaymentVoucher(object sender, RoutedEventArgs e)
    {
        if (PaymentVouchersGrid.SelectedItem is not PaymentVoucherRowVm vm)
        {
            ShowInfo("ابتدا یک رسید پرداخت را انتخاب کنید.");
            return;
        }
        if (vm.IsCancelled)
        {
            ShowInfo("این رسید قبلاً ابطال شده است.");
            return;
        }
        var label = vm.IsTransferLinked
            ? $"ابطال کل انتقال دوطرفه مرتبط با رسید #{vm.NumberText}"
            : $"ابطال رسید پرداخت #{vm.NumberText}";
        var reason = PromptCancelReason(label);
        if (reason is null) return;
        try
        {
            var username = App.CurrentUsername;
            await Task.Run(() => _paymentVoucherService.Cancel(vm.Id, DateTime.Today, reason, username));
            await LoadPaymentVouchersAsync();
            ShowInfo(vm.IsTransferLinked
                ? "هر دو رسید مبدأ و مقصد انتقال باطل شدند و سند معکوس حسابداری ثبت گردید."
                : "رسید پرداخت باطل شد و سند معکوس حسابداری آن ثبت گردید.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnOpenTreasuryReportsFromPayment(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        new Dialogs.TreasuryReportsDialog(App.DatabasePath, _fiscalYear.Id, initialReportIndex: 1) { Owner = this }.ShowDialog();
    }
}
