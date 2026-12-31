using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace NovinAccounting.Desktop;

public partial class MainWindow
{
    private bool _isNavigating;
    private FrameworkElement? _activePanel;

    /// <summary>
    /// Returns all 35 main page panels hosted inside MainContentHost.
    /// Hidden panels stay alive in memory (Collapsed) so filters, drafts,
    /// selections, and scroll positions are preserved across navigation.
    /// </summary>
    private FrameworkElement[] AllMainPanels() => new FrameworkElement[]
    {
        PanelDashboard,
        PanelDocuments,
        PanelAccounts,
        PanelCustomers,
        PanelSuppliers,
        PanelSales,
        PanelPurchases,
        PanelSalesProformas,
        PanelPurchaseProformas,
        PanelTreasury,
        PanelChecks,
        PanelInventory,
        PanelExpenses,
        PanelReports,
        PanelPriceList,
        PanelParties,
        PanelPartyGroups,
        PanelSalesReturns,
        PanelPurchaseReturns,
        PanelBanks,
        PanelPaymentTypes,
        PanelReceiptVouchers,
        PanelPaymentVouchers,
        PanelExpenseSheet,
        PanelCounterpartySettlement,
        PanelAccountOffsets,
        PanelCashierAccounts,
        PanelCashierClose,
        PanelCheckOperations,
        PanelOpeningChecks,
        PanelFixedAssetEntry,
        PanelFixedAssetExit,
        PanelFiscalYears,
        PanelAiReports,
        PanelSettings,
    };

    private Popup[] AllMenuPopups() => new[]
    {
        MenuDashAccPopup,
        MenuSalesBuyPopup,
        MenuPartiesPopup,
        MenuTreasuryPopup,
        MenuSettingsPopup,
    };

    private (RadioButton Button, FrameworkElement Panel, string Title)[] GetNavButtonRoutes() => new (RadioButton, FrameworkElement, string)[]
    {
        (NavDashboard, PanelDashboard, "داشبورد مالی"),
        (NavDocuments, PanelDocuments, "اسناد حسابداری"),
        (NavAccounts, PanelAccounts, "کدینگ حساب‌ها"),
        (NavCustomers, PanelCustomers, "مشتریان"),
        (NavSuppliers, PanelSuppliers, "تامین‌کنندگان"),
        (NavSales, PanelSales, "فاکتورهای فروش"),
        (NavSalesProformas, PanelSalesProformas, "پیش‌فاکتور فروش"),
        (NavPurchases, PanelPurchases, "فاکتورهای خرید"),
        (NavPurchaseProformas, PanelPurchaseProformas, "پیش‌فاکتور خرید"),
        (NavTreasury, PanelTreasury, "خزانه‌داری"),
        (NavChecks, PanelChecks, "مدیریت چک‌ها"),
        (NavInventory, PanelInventory, "انبار و کالا"),
        (NavExpenses, PanelExpenses, "هزینه و درآمد"),
        (NavReports, PanelReports, "گزارش‌ها"),
        (NavSettings, PanelSettings, "تنظیمات شرکت و امنیت"),
    };

    /// <summary>
    /// Single authoritative page switcher for the entire MainWindow.
    /// Guarantees that AT MOST ONE direct main panel inside MainContentHost is Visible
    /// at any moment while keeping every hidden panel alive in memory (Visibility.Collapsed).
    /// Also deterministically syncs Nav* RadioButtons across separate WPF Popup visual trees.
    /// </summary>
    private void ShowOnlyPage(
        FrameworkElement targetPanel,
        string? pageTitle = null,
        RadioButton? activeNavButton = null,
        TopNavSection activeTopNav = TopNavSection.None)
    {
        if (targetPanel is null) return;

        var wasNavigating = _isNavigating;
        _isNavigating = true;
        _switchingToTopNav = true;
        try
        {
            // 1. Always close all top dropdown popups so nothing floats over the new page.
            CloseTopMenus();

            // 2. Collapse every registered main panel and reset Z-Index.
            foreach (var panel in AllMainPanels())
            {
                if (panel is null) continue;
                panel.Visibility = Visibility.Collapsed;
                Panel.SetZIndex(panel, 0);
            }

            // 3. Defensive sweep: collapse any other direct child inside MainContentHost as well.
            if (MainContentHost is not null)
            {
                foreach (UIElement child in MainContentHost.Children)
                {
                    child.Visibility = Visibility.Collapsed;
                    Panel.SetZIndex(child, 0);
                }
            }

            // 4. Show ONLY the requested target panel on top.
            targetPanel.Visibility = Visibility.Visible;
            Panel.SetZIndex(targetPanel, 1);
            _activePanel = targetPanel;

            // 5. Deterministically enforce mutual exclusion across ALL Popups and the main window.
            //    (WPF RadioButton.GroupName does NOT span separate PopupRoot HwndSources!)
            foreach (var rb in AllNavButtons())
            {
                if (rb is null) continue;
                rb.IsChecked = ReferenceEquals(rb, activeNavButton);
            }

            // 6. Sync top-nav submenu button highlighting.
            UpdateTopNavHighlight(activeTopNav);

            // 7. Update active page header title.
            if (!string.IsNullOrWhiteSpace(pageTitle))
                PageTitleText.Text = pageTitle;

            // 8. Runtime invariant check in Debug builds: strictly one visible panel.
            if (MainContentHost is not null)
            {
                var visibleCount = 0;
                foreach (UIElement child in MainContentHost.Children)
                {
                    if (child.Visibility == Visibility.Visible)
                        visibleCount++;
                }
                Debug.Assert(visibleCount == 1 && targetPanel.Visibility == Visibility.Visible,
                    $"Navigation invariant violated: expected exactly 1 visible panel, found {visibleCount}.");
            }
        }
        finally
        {
            _switchingToTopNav = false;
            _isNavigating = wasNavigating;
        }
    }

    private async Task NavigateToPageAsync(
        FrameworkElement targetPanel,
        string pageTitle,
        RadioButton? activeNavButton = null,
        TopNavSection activeTopNav = TopNavSection.None,
        Func<Task>? loadAction = null)
    {
        ShowOnlyPage(targetPanel, pageTitle, activeNavButton, activeTopNav);

        if (_isInitialized && loadAction is not null)
            await loadAction();
    }

    private async void OnNavButtonClick(object sender, RoutedEventArgs e)
    {
        if (PanelDashboard is null || _isNavigating || _switchingToTopNav) return;
        if (sender is not RadioButton rb) return;

        var route = GetNavButtonRoutes().FirstOrDefault(r => ReferenceEquals(r.Button, rb));
        if (route.Panel is null) return;

        var title = rb.Content?.ToString() ?? route.Title;
        ShowOnlyPage(route.Panel, title, rb, TopNavSection.None);

        if (_isInitialized)
            await LoadActivePanelAsync();
    }

    private void CloseAllMenuPopupsExplicitly()
    {
        foreach (var popup in AllMenuPopups())
        {
            if (popup is not null && popup.IsOpen)
                popup.IsOpen = false;
        }
    }

    /// <summary>
    /// Diagnostic helper returning the count of currently visible main panels inside MainContentHost.
    /// Always expected to be exactly 1 after initialization.
    /// </summary>
    internal int CountVisibleMainPanels()
    {
        if (MainContentHost is null)
            return AllMainPanels().Count(p => p is not null && p.Visibility == Visibility.Visible);

        var count = 0;
        foreach (UIElement child in MainContentHost.Children)
        {
            if (child.Visibility == Visibility.Visible)
                count++;
        }
        return count;
    }

    /// <summary>
    /// Programmatically navigates by panel name (useful for shortcuts and verification).
    /// </summary>
    internal void ShowOnlyPageByPanel(FrameworkElement targetPanel, string? pageTitle = null)
    {
        var navMatch = GetNavButtonRoutes().FirstOrDefault(r => ReferenceEquals(r.Panel, targetPanel));
        ShowOnlyPage(
            targetPanel,
            pageTitle ?? (navMatch.Panel is not null ? navMatch.Title : null),
            navMatch.Button,
            TopNavSection.None);
    }
}
