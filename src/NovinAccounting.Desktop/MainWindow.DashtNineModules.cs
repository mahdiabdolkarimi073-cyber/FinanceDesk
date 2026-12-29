using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using NovinAccounting.Application;
using NovinAccounting.Desktop.Dialogs;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop;

public partial class MainWindow
{
    private ExpenseSheetService ExpSheetSvc => new(App.DatabasePath);
    private CounterpartySettlementService SettleSvc => new(App.DatabasePath);
    private AccountOffsetService OffsetSvc => new(App.DatabasePath);
    private CashierService CashierSvc => new(App.DatabasePath);
    private CashierCloseService CashierCloseSvc => new(App.DatabasePath);
    private CheckOperationsService CheckOpsSvc => new(App.DatabasePath);
    private AssetGroupService AssetGrpSvc => new(App.DatabasePath);
    private FixedAssetService FixedAssetSvc => new(App.DatabasePath);
    private FixedAssetDisposalService FixedAssetDispSvc => new(App.DatabasePath);

    private List<ExpenseSheetRowVm> _expSheetVms = new();
    private List<SettlementOpenRowVm> _settlementOpenVms = new();
    private List<AccountOffsetRowVm> _offsetVms = new();
    private List<CashierRowVm> _cashierVms = new();
    private List<CashierCloseRowVm> _cashierCloseVms = new();
    private List<CheckOpRowVm> _checkOpVms = new();
    private List<CheckOpRowVm> _openingCheckVms = new();
    private List<FixedAssetEntryRowVm> _fixedAssetEntryVms = new();
    private List<FixedAssetExitRowVm> _fixedAssetExitVms = new();
    private bool _loadingSettlementCombos;
    private bool _loadingExpCatFilter;

    private string? PromptInputReason(string title, string prompt)
    {
        var win = new Window
        {
            Owner = this,
            Title = title,
            Width = 420,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            ResizeMode = ResizeMode.NoResize,
            FontFamily = BankUiUtil.ResolveFont(),
        };
        var tb = new TextBox { MinHeight = 46, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Margin = new Thickness(0, 6, 0, 12) };
        string? result = null;
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = prompt, FontWeight = FontWeights.SemiBold });
        sp.Children.Add(tb);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var ok = new Button { Content = "تأیید", Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => { result = tb.Text; win.DialogResult = true; win.Close(); };
        var cancel = new Button { Content = "انصراف", Padding = new Thickness(14, 5, 14, 5) };
        cancel.Click += (_, _) => win.Close();
        btns.Children.Add(ok);
        btns.Children.Add(cancel);
        sp.Children.Add(btns);
        win.Content = sp;
        return win.ShowDialog() == true ? result : null;
    }

    #region 14. صورت هزینه (Expense Sheet)

    private async Task LoadExpenseSheetAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var cats = await Task.Run(() => ExpSheetSvc.GetCategories(includeInactive: true));
        _loadingExpCatFilter = true;
        var prevId = (ExpSheetCategoryFilter.SelectedItem as VoucherComboOption<int?>)?.Value;
        ExpSheetCategoryFilter.Items.Clear();
        ExpSheetCategoryFilter.Items.Add(new VoucherComboOption<int?> { Value = null, Label = "همه انواع" });
        foreach (var c in cats)
            ExpSheetCategoryFilter.Items.Add(new VoucherComboOption<int?> { Value = c.Id, Label = c.Name });
        ExpSheetCategoryFilter.SelectedItem = ExpSheetCategoryFilter.Items.OfType<VoucherComboOption<int?>>()
            .FirstOrDefault(x => x.Value == prevId) ?? ExpSheetCategoryFilter.Items[0];
        _loadingExpCatFilter = false;

        var from = BankUiUtil.ParseJalaliDate(ExpSheetFromBox.Text);
        var to = BankUiUtil.ParseJalaliDate(ExpSheetToBox.Text);
        var catId = (ExpSheetCategoryFilter.SelectedItem as VoucherComboOption<int?>)?.Value;
        var search = ExpSheetSearchBox.Text;

        var rows = await Task.Run(() => ExpSheetSvc.GetList(fyId, from, to, catId, null, null, includeCancelled: true, search: search));
        _expSheetVms = rows.Select(r => new ExpenseSheetRowVm(r)).ToList();
        ExpenseSheetGrid.ItemsSource = _expSheetVms;
        var activeSum = rows.Where(r => !r.Entity.IsCancelled).Sum(r => r.Entity.Amount);
        ExpSheetSummaryText.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع فعال: {PersianNumberHelper.FormatMoneyRial(activeSum)}";
    }

    private async void OnApplyExpenseSheetFilters(object sender, RoutedEventArgs e)
    {
        if (_loadingExpCatFilter) return;
        try { await LoadExpenseSheetAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnNewExpenseSheet(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new ExpenseSheetDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadExpenseSheetAsync();
    }

    private async void OnEditExpenseSheet(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (ExpenseSheetGrid.SelectedItem is not ExpenseSheetRowVm vm) { ShowError("یک صورت هزینه انتخاب کنید."); return; }
        if (vm.Row.Entity.IsCancelled) { ShowError("صورت هزینه ابطال‌شده قابل ویرایش نیست."); return; }
        var dlg = new ExpenseSheetDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, vm.Row.Entity) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadExpenseSheetAsync();
    }

    private void OnViewExpenseSheetDetails(object sender, RoutedEventArgs e)
    {
        if (ExpenseSheetGrid.SelectedItem is not ExpenseSheetRowVm vm) { ShowError("یک صورت هزینه انتخاب کنید."); return; }
        try
        {
            var details = ExpSheetSvc.GetDetails(vm.Row.Entity.Id);
            new ExpenseDetailsDialog(_companyService.GetCompany(), details) { Owner = this }.ShowDialog();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPrintExpenseSheet(object sender, RoutedEventArgs e)
    {
        if (ExpenseSheetGrid.SelectedItem is not ExpenseSheetRowVm vm) { ShowError("یک صورت هزینه انتخاب کنید."); return; }
        try
        {
            var details = ExpSheetSvc.GetDetails(vm.Row.Entity.Id);
            DashtModulePrintHelper.PrintExpenseSheet(this, _companyService.GetCompany(), details);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelExpenseSheet(object sender, RoutedEventArgs e)
    {
        if (ExpenseSheetGrid.SelectedItem is not ExpenseSheetRowVm vm) { ShowError("یک صورت هزینه انتخاب کنید."); return; }
        var reason = PromptInputReason("ابطال صورت هزینه", $"علت ابطال صورت هزینه #{vm.Row.Entity.ExpenseNumber}:");
        if (reason is null) return;
        try
        {
            ExpSheetSvc.Cancel(vm.Row.Entity.Id, reason, App.CurrentUsername);
            await LoadExpenseSheetAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnManageExpenseCategories(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new ExpenseCategoryManageDialog(App.DatabasePath, _fiscalYear.Id) { Owner = this };
        dlg.ShowDialog();
        if (dlg.HasChanges) await LoadExpenseSheetAsync();
    }

    private void OnOpenExpenseReport(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        try
        {
            var from = BankUiUtil.ParseJalaliDate(ExpSheetFromBox.Text);
            var to = BankUiUtil.ParseJalaliDate(ExpSheetToBox.Text);
            var catId = (ExpSheetCategoryFilter.SelectedItem as VoucherComboOption<int?>)?.Value;
            var rep = ExpSheetSvc.GetReport(_fiscalYear.Id, from, to, catId);
            var summary = $"بازه: {(from.HasValue ? BankHelper.FormatJalali(from.Value) : "ابتدا")} تا {(to.HasValue ? BankHelper.FormatJalali(to.Value) : "انتها")}";
            new ExpenseReportDialog(_companyService.GetCompany(), rep, summary) { Owner = this }.ShowDialog();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    #endregion

    #region 15. تسویه طرف حساب (Counterparty Settlement)

    private SettlementPartyRole CurrentSettleRole =>
        SettleRoleCombo.SelectedIndex == 1 ? SettlementPartyRole.Supplier : SettlementPartyRole.Customer;

    private async Task LoadCounterpartySettlementAsync()
    {
        if (_fiscalYear is null) return;
        _loadingSettlementCombos = true;
        var role = CurrentSettleRole;
        var prevPartyId = (SettlePartyCombo.SelectedItem as VoucherComboOption<Party>)?.Value.Id;
        var parties = await Task.Run(() => SettleSvc.GetActiveParties(role));
        SettlePartyCombo.Items.Clear();
        foreach (var p in parties)
            SettlePartyCombo.Items.Add(new VoucherComboOption<Party> { Value = p, Label = $"{p.Code} — {p.DisplayName}" });
        var sel = SettlePartyCombo.Items.OfType<VoucherComboOption<Party>>().FirstOrDefault(x => x.Value.Id == prevPartyId)
                  ?? SettlePartyCombo.Items.OfType<VoucherComboOption<Party>>().FirstOrDefault();
        SettlePartyCombo.SelectedItem = sel;
        _loadingSettlementCombos = false;
        await RefreshSettlementForPartyAsync();
    }

    private async void OnSettleRoleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitialized || _loadingSettlementCombos) return;
        await LoadCounterpartySettlementAsync();
    }

    private async void OnSettlePartyChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitialized || _loadingSettlementCombos) return;
        await RefreshSettlementForPartyAsync();
    }

    private async void OnSettleFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized || _loadingSettlementCombos) return;
        await RefreshSettlementForPartyAsync();
    }

    private async Task RefreshSettlementForPartyAsync()
    {
        if (_fiscalYear is null) return;
        if (SettlePartyCombo.SelectedItem is not VoucherComboOption<Party> p)
        {
            SettlementOpenGrid.ItemsSource = null;
            SettlementHistoryGrid.ItemsSource = null;
            SettleBalanceText.Text = "";
            SettleSelectedTotalText.Text = "جمع انتخاب‌شده: ۰ ریال";
            return;
        }
        var fyId = _fiscalYear.Id;
        var role = CurrentSettleRole;
        var includeSettled = SettleIncludeSettledCheck.IsChecked == true;
        var (bal, openDocs, history) = await Task.Run(() => (
            SettleSvc.GetPartyNetBalance(fyId, p.Value.Id),
            SettleSvc.GetOpenDocuments(fyId, role, p.Value.Id, includeSettled),
            SettleSvc.GetPartySettlementHistory(fyId, p.Value.Id)));

        _settlementOpenVms = openDocs.Select(d =>
        {
            var vm = new SettlementOpenRowVm(d);
            vm.PropertyChanged += (_, _) => UpdateSettlementSelectedTotal();
            return vm;
        }).ToList();
        SettlementOpenGrid.ItemsSource = _settlementOpenVms;
        SettlementHistoryGrid.ItemsSource = history.Select(h => new
        {
            DateText = BankHelper.FormatJalali(h.Date),
            h.KindLabel,
            h.NumberLabel,
            AmountText = PersianNumberHelper.FormatMoney(h.Amount),
            h.StatusLabel,
            h.Description,
        }).ToList();
        SettleBalanceText.Text = $"مانده حساب: {PersianNumberHelper.FormatMoneyRial(Math.Abs(bal))} ({(bal > 0.01m ? "بدهکار" : bal < -0.01m ? "بستانکار" : "تسویه")})";
        UpdateSettlementSelectedTotal();
    }

    private void UpdateSettlementSelectedTotal()
    {
        var net = CounterpartySettlementService.ComputeNetSettleable(
            _settlementOpenVms.Where(x => x.IsSelected).Select(x => (x.SettleAmount, x.Row.IsDeduction)));
        SettleSelectedTotalText.Text = $"جمع انتخاب‌شده: {PersianNumberHelper.FormatMoneyRial(net)}";
    }

    private async void OnLaunchSettlementVoucher(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (SettlePartyCombo.SelectedItem is not VoucherComboOption<Party> party) { ShowError("ابتدا یک طرف حساب انتخاب کنید."); return; }

        var chosen = _settlementOpenVms.Where(x => x.IsSelected && x.SettleAmount > 0m).ToList();
        foreach (var c in chosen)
        {
            if (c.SettleAmount > c.Row.RemainingAmount + 0.01m)
            {
                ShowError($"مبلغ تسویه «{c.Row.TargetLabel} #{c.Row.DocumentNumber}» بیشتر از مانده قابل تسویه ({PersianNumberHelper.FormatMoney(c.Row.RemainingAmount)}) است.");
                return;
            }
        }

        var allocs = chosen.Select(c => (c.Row.TargetType, c.Row.TargetId, c.SettleAmount)).ToList();
        if (CurrentSettleRole == SettlementPartyRole.Customer)
        {
            var dlg = new ReceiptVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, null,
                PaymentOperationCodes.ReceiveCustomer, party.Value.Id, allocs) { Owner = this };
            if (dlg.ShowDialog() == true) await RefreshSettlementForPartyAsync();
        }
        else
        {
            var dlg = new PaymentVoucherDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, null,
                PaymentOperationCodes.PaySupplier, party.Value.Id, allocs) { Owner = this };
            if (dlg.ShowDialog() == true) await RefreshSettlementForPartyAsync();
        }
    }

    #endregion

    #region 16. تهاتر حساب‌ها (Account Offsets)

    private async Task LoadAccountOffsetsAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var search = OffsetSearchBox.Text;
        var rows = await Task.Run(() => OffsetSvc.GetAll(fyId, search: search));
        _offsetVms = rows.Select(r => new AccountOffsetRowVm(r)).ToList();
        AccountOffsetsGrid.ItemsSource = _offsetVms;
    }

    private async void OnApplyOffsetFilters(object sender, RoutedEventArgs e) => await LoadAccountOffsetsAsync();

    private async void OnNewAccountOffset(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new AccountOffsetDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadAccountOffsetsAsync();
    }

    private void OnViewAccountOffsetDetails(object sender, RoutedEventArgs e)
    {
        if (AccountOffsetsGrid.SelectedItem is not AccountOffsetRowVm vm) { ShowError("یک سند تهاتر انتخاب کنید."); return; }
        try
        {
            var details = OffsetSvc.GetDetails(vm.Row.Entity.Id);
            new AccountOffsetDetailsDialog(_companyService.GetCompany(), details) { Owner = this }.ShowDialog();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPrintAccountOffset(object sender, RoutedEventArgs e)
    {
        if (AccountOffsetsGrid.SelectedItem is not AccountOffsetRowVm vm) { ShowError("یک سند تهاتر انتخاب کنید."); return; }
        try
        {
            var details = OffsetSvc.GetDetails(vm.Row.Entity.Id);
            DashtModulePrintHelper.PrintAccountOffset(this, _companyService.GetCompany(), details);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelAccountOffset(object sender, RoutedEventArgs e)
    {
        if (AccountOffsetsGrid.SelectedItem is not AccountOffsetRowVm vm) { ShowError("یک سند تهاتر انتخاب کنید."); return; }
        var reason = PromptInputReason("ابطال سند تهاتر", $"علت ابطال تهاتر #{vm.Row.Entity.OffsetNumber}:");
        if (reason is null) return;
        try { OffsetSvc.Cancel(vm.Row.Entity.Id, reason, App.CurrentUsername); await LoadAccountOffsetsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    #endregion

    #region 17. حساب صندوق‌دار (Cashier Accounts)

    private async Task LoadCashierAccountsAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var (rows, central) = await Task.Run(() => (
            CashierSvc.GetCashiers(fyId, App.CurrentUsername, includeInactive: true),
            CashierSvc.GetCentralCashBox()));
        _cashierVms = rows.Select(r => new CashierRowVm(r)).ToList();
        CashierAccountsGrid.ItemsSource = _cashierVms;
        CashierCentralBadgeText.Text = central is not null ? $"صندوق مرکزی: {central.Name}" : "صندوق مرکزی تعیین نشده";
    }

    private async void OnNewCashierProfile(object sender, RoutedEventArgs e)
    {
        var dlg = new CashierProfileDialog(App.DatabasePath, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadCashierAccountsAsync();
    }

    private async void OnEditCashierProfile(object sender, RoutedEventArgs e)
    {
        if (CashierAccountsGrid.SelectedItem is not CashierRowVm vm) { ShowError("یک صندوق‌دار انتخاب کنید."); return; }
        var dlg = new CashierProfileDialog(App.DatabasePath, App.CurrentUsername, vm.Row.Profile) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadCashierAccountsAsync();
    }

    private async void OnSetCentralCashBox(object sender, RoutedEventArgs e)
    {
        if (CashierAccountsGrid.SelectedItem is not CashierRowVm vm) { ShowError("صندوق‌دار متصل به صندوق مرکزی را انتخاب کنید."); return; }
        try
        {
            CashierSvc.SetCentralCashBox(vm.Row.Profile.TreasuryAccountId, App.CurrentUsername);
            await LoadCashierAccountsAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCashierTransfer(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var presetSrc = (CashierAccountsGrid.SelectedItem as CashierRowVm)?.Row.Profile.TreasuryAccountId;
        var dlg = new CashierTransferDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, presetSrc) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadCashierAccountsAsync();
    }

    private void OnPrintCashierReport(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (CashierAccountsGrid.SelectedItem is not CashierRowVm vm) { ShowError("یک صندوق‌دار انتخاب کنید."); return; }
        try
        {
            var rep = CashierSvc.GetReport(_fiscalYear.Id, vm.Row.Profile.Id, _fiscalYear.StartDate, DateTime.Today, App.CurrentUsername);
            DashtModulePrintHelper.PrintCashierReport(this, _companyService.GetCompany(), rep);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    #endregion

    #region 18. بستن حساب صندوق‌دار (Cashier Period Close)

    private async Task LoadCashierCloseAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await Task.Run(() => CashierCloseSvc.GetHistory(fyId, currentUsername: App.CurrentUsername));
        _cashierCloseVms = rows.Select(r => new CashierCloseRowVm(r)).ToList();
        CashierCloseGrid.ItemsSource = _cashierCloseVms;
    }

    private async void OnNewCashierClose(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new CashierCloseDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadCashierCloseAsync();
    }

    private void OnViewCashierCloseDetails(object sender, RoutedEventArgs e)
    {
        if (CashierCloseGrid.SelectedItem is not CashierCloseRowVm vm) { ShowError("یک سند بستن حساب انتخاب کنید."); return; }
        new CashierCloseDetailsDialog(_companyService.GetCompany(), vm.Row) { Owner = this }.ShowDialog();
    }

    private void OnPrintCashierClose(object sender, RoutedEventArgs e)
    {
        if (CashierCloseGrid.SelectedItem is not CashierCloseRowVm vm) { ShowError("یک سند بستن حساب انتخاب کنید."); return; }
        DashtModulePrintHelper.PrintCashierClose(this, _companyService.GetCompany(), vm.Row);
    }

    private async void OnCancelCashierClose(object sender, RoutedEventArgs e)
    {
        if (CashierCloseGrid.SelectedItem is not CashierCloseRowVm vm) { ShowError("یک سند بستن حساب انتخاب کنید."); return; }
        var reason = PromptInputReason("ابطال سند بستن صندوق", $"علت ابطال سند #{vm.Row.Entity.CloseNumber}:");
        if (reason is null) return;
        try { CashierCloseSvc.CancelClose(vm.Row.Entity.Id, reason, App.CurrentUsername); await LoadCashierCloseAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    #endregion

    #region 19. عملیات چک (Check Operations)

    private async Task LoadCheckOperationsAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        CheckType? type = CheckOpsTypeFilter.SelectedIndex switch { 1 => CheckType.Received, 2 => CheckType.Payable, _ => null };
        CheckStatus? status = CheckOpsStatusFilter.SelectedIndex switch
        {
            1 => CheckStatus.InHand,
            2 => CheckStatus.Deposited,
            3 => CheckStatus.Cleared,
            4 => CheckStatus.Returned,
            5 => CheckStatus.Protested,
            6 => CheckStatus.ReturnedToGiver,
            _ => null,
        };
        var num = CheckOpsNumberFilter.Text;
        var dueSoon = CheckOpsDueSoonCheck.IsChecked == true;

        var rows = await Task.Run(() => CheckOpsSvc.GetFilteredChecks(fyId, type, status, null, null, num, null, null, dueSoon));
        _checkOpVms = rows.Select(r => new CheckOpRowVm(r)).ToList();
        CheckOperationsGrid.ItemsSource = _checkOpVms;
        CheckOpsSummaryText.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع: {PersianNumberHelper.FormatMoneyRial(rows.Sum(x => x.Check.Amount))}";
    }

    private async void OnApplyCheckOpsFilters(object sender, RoutedEventArgs e) => await LoadCheckOperationsAsync();

    private TreasuryAccount? PickActiveBankOrCash(bool bankOnly, string prompt)
    {
        var accs = _treasuryService.GetAccounts().Where(t => t.IsActive && (!bankOnly || t.Type == TreasuryAccountType.Bank)).ToList();
        if (accs.Count == 0) { ShowError(bankOnly ? "حساب بانکی فعالی تعریف نشده است." : "حساب صندوق/بانک فعالی تعریف نشده است."); return null; }
        var win = new Window { Owner = this, Title = prompt, Width = 380, Height = 170, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = FlowDirection.RightToLeft, FontFamily = BankUiUtil.ResolveFont() };
        var combo = new ComboBox { DisplayMemberPath = "Label", Margin = new Thickness(0, 8, 0, 12) };
        foreach (var a in accs) combo.Items.Add(new VoucherComboOption<TreasuryAccount> { Value = a, Label = $"{(a.Type == TreasuryAccountType.Bank ? "بانک" : "صندوق")}: {a.Name}" });
        combo.SelectedIndex = 0;
        TreasuryAccount? picked = null;
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = prompt, FontWeight = FontWeights.SemiBold });
        sp.Children.Add(combo);
        var ok = new Button { Content = "تأیید", Width = 100, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 5, 10, 5) };
        ok.Click += (_, _) => { picked = (combo.SelectedItem as VoucherComboOption<TreasuryAccount>)?.Value; win.DialogResult = true; win.Close(); };
        sp.Children.Add(ok);
        win.Content = sp;
        return win.ShowDialog() == true ? picked : null;
    }

    private async void OnCheckOpDeposit(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var bank = PickActiveBankOrCash(true, "انتخاب حساب بانکی جهت واگذاری چک:");
        if (bank is null) return;
        try { CheckOpsSvc.Deposit(vm.Row.Check.Id, bank.Id, App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCheckOpClear(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var bank = PickActiveBankOrCash(true, "انتخاب حساب بانکی جهت وصول چک:");
        if (bank is null) return;
        try { CheckOpsSvc.Clear(vm.Row.Check.Id, bank.Id, App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCheckOpCashCollect(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var acc = PickActiveBankOrCash(false, "انتخاب صندوق/بانک جهت نقد کردن چک:");
        if (acc is null) return;
        try { CheckOpsSvc.CashCollect(vm.Row.Check.Id, acc.Id, username: App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCheckOpBounce(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var reason = PromptInputReason("برگشت چک", $"علت برگشت چک {vm.Row.Check.CheckNumber}:");
        if (reason is null) return;
        try { CheckOpsSvc.Bounce(vm.Row.Check.Id, reason, App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCheckOpProtest(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var reason = PromptInputReason("واخواست چک", $"علت واخواست چک {vm.Row.Check.CheckNumber}:");
        if (reason is null) return;
        try { CheckOpsSvc.ProtestCheck(vm.Row.Check.Id, DateTime.Today, reason, App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCheckOpReturnToGiver(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var reason = PromptInputReason("عودت چک", $"توضیح عودت چک {vm.Row.Check.CheckNumber}:");
        if (reason is null) return;
        try { CheckOpsSvc.ReturnCheckToGiver(vm.Row.Check.Id, DateTime.Today, reason, App.CurrentUsername); await LoadCheckOperationsAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnCheckOpHistory(object sender, RoutedEventArgs e)
    {
        if (CheckOperationsGrid.SelectedItem is not CheckOpRowVm vm) { ShowError("یک چک انتخاب کنید."); return; }
        var hist = CheckOpsSvc.GetHistory(vm.Row.Check.Id);
        new CheckHistoryDialog(vm.Row.Check, hist) { Owner = this }.ShowDialog();
    }

    private void OnPrintCheckOps(object sender, RoutedEventArgs e) =>
        DashtModulePrintHelper.PrintCheckList(this, _companyService.GetCompany(), "گزارش عملیات چک", _checkOpVms.Select(v => v.Row).ToList());

    #endregion

    #region 20. چک‌های استقرار (Opening Checks)

    private async Task LoadOpeningChecksAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await Task.Run(() => CheckOpsSvc.GetOpeningChecks(fyId));
        _openingCheckVms = rows.Select(r => new CheckOpRowVm(r)).ToList();
        OpeningChecksGrid.ItemsSource = _openingCheckVms;
        OpeningChecksSummaryText.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع: {PersianNumberHelper.FormatMoneyRial(rows.Sum(x => x.Check.Amount))}";
    }

    private async void OnRefreshOpeningChecks(object sender, RoutedEventArgs e) => await LoadOpeningChecksAsync();

    private async void OnNewOpeningCheck(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new OpeningCheckDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadOpeningChecksAsync();
    }

    private void OnPrintOpeningChecks(object sender, RoutedEventArgs e) =>
        DashtModulePrintHelper.PrintCheckList(this, _companyService.GetCompany(), "لیست چک‌های استقرار (افتتاحیه)", _openingCheckVms.Select(v => v.Row).ToList());

    #endregion

    #region 21. ورود دارایی (Fixed Asset Entry)

    private async Task LoadFixedAssetEntryAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await Task.Run(() => FixedAssetSvc.GetAll(fyId));
        _fixedAssetEntryVms = rows.Select(r => new FixedAssetEntryRowVm(r)).ToList();
        FixedAssetEntryGrid.ItemsSource = _fixedAssetEntryVms;
        var activeBv = rows.Where(r => !r.Entity.IsCancelled).Sum(r => r.BookValue);
        AssetEntrySummaryText.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع ارزش دفتری فعال: {PersianNumberHelper.FormatMoneyRial(activeBv)}";
    }

    private async void OnNewFixedAsset(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new FixedAssetDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadFixedAssetEntryAsync();
    }

    private async void OnEditFixedAsset(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        if (FixedAssetEntryGrid.SelectedItem is not FixedAssetEntryRowVm vm) { ShowError("یک دارایی انتخاب کنید."); return; }
        var dlg = new FixedAssetDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername, vm.Row.Entity) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadFixedAssetEntryAsync();
    }

    private void OnViewFixedAssetDetails(object sender, RoutedEventArgs e)
    {
        if (FixedAssetEntryGrid.SelectedItem is not FixedAssetEntryRowVm vm) { ShowError("یک دارایی انتخاب کنید."); return; }
        try { new FixedAssetDetailsDialog(_companyService.GetCompany(), FixedAssetSvc.GetDetails(vm.Row.Entity.Id)) { Owner = this }.ShowDialog(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void OnPrintFixedAsset(object sender, RoutedEventArgs e)
    {
        if (FixedAssetEntryGrid.SelectedItem is not FixedAssetEntryRowVm vm) { ShowError("یک دارایی انتخاب کنید."); return; }
        try { DashtModulePrintHelper.PrintFixedAssetEntry(this, _companyService.GetCompany(), FixedAssetSvc.GetDetails(vm.Row.Entity.Id)); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnCancelFixedAsset(object sender, RoutedEventArgs e)
    {
        if (FixedAssetEntryGrid.SelectedItem is not FixedAssetEntryRowVm vm) { ShowError("یک دارایی انتخاب کنید."); return; }
        var reason = PromptInputReason("ابطال ورود دارایی", $"علت ابطال دارایی «{vm.Row.Entity.Name}»:");
        if (reason is null) return;
        try { FixedAssetSvc.Cancel(vm.Row.Entity.Id, reason, App.CurrentUsername); await LoadFixedAssetEntryAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void OnManageAssetGroups(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new AssetGroupManageDialog(App.DatabasePath, _fiscalYear.Id) { Owner = this };
        dlg.ShowDialog();
        if (dlg.HasChanges) await LoadFixedAssetEntryAsync();
    }

    #endregion

    #region 22. خروج دارایی (Fixed Asset Exit)

    private async Task LoadFixedAssetExitAsync()
    {
        if (_fiscalYear is null) return;
        var fyId = _fiscalYear.Id;
        var rows = await Task.Run(() => FixedAssetDispSvc.GetAll(fyId));
        _fixedAssetExitVms = rows.Select(r => new FixedAssetExitRowVm(r)).ToList();
        FixedAssetExitGrid.ItemsSource = _fixedAssetExitVms;
        var netGl = rows.Where(r => !r.Entity.IsCancelled).Sum(r => r.Entity.GainOrLoss);
        AssetExitSummaryText.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | خالص سود/زیان: {PersianNumberHelper.FormatMoneyRial(netGl)}";
    }

    private async void OnNewFixedAssetDisposal(object sender, RoutedEventArgs e)
    {
        if (_fiscalYear is null) return;
        var dlg = new FixedAssetDisposalDialog(App.DatabasePath, _fiscalYear.Id, App.CurrentUsername) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadFixedAssetExitAsync();
    }

    private void OnPrintFixedAssetDisposal(object sender, RoutedEventArgs e)
    {
        if (FixedAssetExitGrid.SelectedItem is not FixedAssetExitRowVm vm) { ShowError("یک سند خروج انتخاب کنید."); return; }
        DashtModulePrintHelper.PrintFixedAssetDisposal(this, _companyService.GetCompany(), vm.Row);
    }

    private async void OnCancelFixedAssetDisposal(object sender, RoutedEventArgs e)
    {
        if (FixedAssetExitGrid.SelectedItem is not FixedAssetExitRowVm vm) { ShowError("یک سند خروج انتخاب کنید."); return; }
        var reason = PromptInputReason("ابطال خروج دارایی", $"علت ابطال خروج #{vm.Row.Entity.DisposalNumber}:");
        if (reason is null) return;
        try { FixedAssetDispSvc.CancelDisposal(vm.Row.Entity.Id, reason, App.CurrentUsername); await LoadFixedAssetExitAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    #endregion

    #region ViewModels

    private sealed class ExpenseSheetRowVm(ExpenseSheetListRow row)
    {
        public ExpenseSheetListRow Row { get; } = row;
        public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Entity.ExpenseNumber.ToString());
        public string DateText => BankHelper.FormatJalali(Row.Entity.Date);
        public string CategoryName => Row.CategoryName;
        public string PartyName => Row.PartyName;
        public string AccountSummary => Row.AccountSummary;
        public string MethodsSummary => Row.MethodsSummary;
        public string AmountText => PersianNumberHelper.FormatMoney(Row.Entity.Amount);
        public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
        public string StatusLabel => Row.StatusLabel;
        public string Description => Row.Entity.Description;
    }

    private sealed class SettlementOpenRowVm : INotifyPropertyChanged
    {
        private bool _isSelected;
        private decimal _settleAmount;
        public event PropertyChangedEventHandler? PropertyChanged;
        public OpenSettlementDocumentRow Row { get; }
        public SettlementOpenRowVm(OpenSettlementDocumentRow row) { Row = row; _settleAmount = row.RemainingAmount; }
        public bool IsSelected { get => _isSelected; set { _isSelected = value; PropertyChanged?.Invoke(this, new(nameof(IsSelected))); } }
        public string TargetLabel => Row.TargetLabel;
        public string NumberText => PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.ToString());
        public string DateText => BankHelper.FormatJalali(Row.Date);
        public string TotalText => PersianNumberHelper.FormatMoney(Row.TotalAmount);
        public string SettledText => PersianNumberHelper.FormatMoney(Row.SettledAmount);
        public string RemainingText => PersianNumberHelper.FormatMoney(Row.RemainingAmount);
        public string SettlementStatusLabel => Row.SettlementStatusLabel;
        public decimal SettleAmount { get => _settleAmount; set { _settleAmount = value; PropertyChanged?.Invoke(this, new(nameof(SettleAmountText))); } }
        public string SettleAmountText
        {
            get => _settleAmount.ToString("0");
            set { if (BankUiUtil.TryParseMoney(value, out var v) && v >= 0m) SettleAmount = v; }
        }
    }

    private sealed class AccountOffsetRowVm(AccountOffsetListRow row)
    {
        public AccountOffsetListRow Row { get; } = row;
        public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Entity.OffsetNumber.ToString());
        public string DateText => BankHelper.FormatJalali(Row.Entity.Date);
        public string FirstPartyName => Row.FirstPartyName;
        public string SecondPartyName => Row.SecondPartyName;
        public string AmountText => PersianNumberHelper.FormatMoney(Row.Entity.Amount);
        public string LineCount => PersianNumberHelper.ToPersianDigits(Row.LineCount.ToString());
        public string DocNumberText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
        public string StatusLabel => Row.StatusLabel;
        public string Description => Row.Entity.Description;
    }

    private sealed class CashierRowVm(CashierSummaryRow row)
    {
        public CashierSummaryRow Row { get; } = row;
        public string Code => Row.Profile.Code;
        public string DisplayName => Row.Profile.DisplayName;
        public string CashBoxName => Row.CashBoxName;
        public string CentralLabel => Row.IsCentralCashBox ? "بله" : "—";
        public string OpeningText => PersianNumberHelper.FormatMoney(Row.OpeningBalance);
        public string ReceiptsText => PersianNumberHelper.FormatMoney(Row.PeriodReceipts);
        public string PaymentsText => PersianNumberHelper.FormatMoney(Row.PeriodPayments);
        public string CurrentText => PersianNumberHelper.FormatMoney(Row.CurrentBalance);
        public string DeliverableText => PersianNumberHelper.FormatMoney(Row.DeliverableBalance);
        public string StatusLabel => Row.StatusLabel;
    }

    private sealed class CashierCloseRowVm(CashierCloseListRow row)
    {
        public CashierCloseListRow Row { get; } = row;
        public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Entity.CloseNumber.ToString());
        public string CashierName => Row.CashierName;
        public string PeriodText => $"{BankHelper.FormatJalali(Row.Entity.PeriodFrom)} تا {BankHelper.FormatJalali(Row.Entity.PeriodTo)}";
        public string ExpectedText => PersianNumberHelper.FormatMoney(Row.Entity.ExpectedCash);
        public string CountedText => PersianNumberHelper.FormatMoney(Row.Entity.CountedCash);
        public string DiffText => Row.DifferenceStatusLabel;
        public string HandoverText => PersianNumberHelper.FormatMoney(Row.Entity.HandoverAmount);
        public string DocNumberText => Row.DifferenceDocNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DifferenceDocNumber.Value.ToString()) : "—";
        public string StatusLabel => Row.StatusLabel;
    }

    private sealed class CheckOpRowVm(CheckOperationListRow row)
    {
        public CheckOperationListRow Row { get; } = row;
        public string CheckNumberText => PersianNumberHelper.ToPersianDigits(Row.Check.CheckNumber);
        public string SayadText => string.IsNullOrWhiteSpace(Row.Check.SayadId) ? "—" : PersianNumberHelper.ToPersianDigits(Row.Check.SayadId);
        public string TypeLabel => Row.TypeLabel;
        public string KindLabel => Row.KindLabel;
        public string PartyName => Row.PartyName;
        public string BankName => Row.Check.BankName ?? "—";
        public string DueDateText => BankHelper.FormatJalali(Row.Check.DueDate);
        public string AmountText => PersianNumberHelper.FormatMoney(Row.Check.Amount);
        public string StatusLabel => Row.StatusLabel;
    }

    private sealed class FixedAssetEntryRowVm(FixedAssetListRow row)
    {
        public FixedAssetListRow Row { get; } = row;
        public string Code => Row.Entity.Code;
        public string Name => Row.Entity.Name;
        public string GroupName => Row.GroupName;
        public string DateText => BankHelper.FormatJalali(Row.Entity.AcquisitionDate);
        public string QtyText => $"{Row.Entity.Quantity:0.##} ({Row.Entity.RemainingQuantity:0.##})";
        public string InitialValueText => PersianNumberHelper.FormatMoney(Row.Entity.InitialValue);
        public string BookValueText => PersianNumberHelper.FormatMoney(Row.BookValue);
        public string SettlementLabel => Row.SettlementLabel;
        public string StatusLabel => Row.StatusLabel;
    }

    private sealed class FixedAssetExitRowVm(FixedAssetDisposalListRow row)
    {
        public FixedAssetDisposalListRow Row { get; } = row;
        public string NumberText => PersianNumberHelper.ToPersianDigits(Row.Entity.DisposalNumber.ToString());
        public string DateText => BankHelper.FormatJalali(Row.Entity.DisposalDate);
        public string AssetCode => Row.AssetCode;
        public string AssetName => Row.AssetName;
        public string ReasonLabel => Row.ReasonLabel;
        public string QtyText => Row.Entity.Quantity.ToString("0.##");
        public string BookValueText => PersianNumberHelper.FormatMoney(Row.Entity.BookValue);
        public string SaleText => PersianNumberHelper.FormatMoney(Row.Entity.SaleAmount);
        public string GainLossLabel => Row.GainLossLabel;
        public string StatusLabel => Row.StatusLabel;
    }

    #endregion
}
