using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public sealed class PosTerminalRowVm
{
    public required PosTerminalListRow Row { get; init; }
    public int Id => Row.Terminal.Id;
    public string Name => Row.Terminal.Name;
    public string PspDisplayName => Row.PspDisplayName;
    public string TerminalId => Row.Terminal.TerminalId;
    public string MerchantId => string.IsNullOrWhiteSpace(Row.Terminal.MerchantId) ? "—" : Row.Terminal.MerchantId;
    public string BankDisplay => $"{Row.BankName} — {Row.BankAccountName}";
    public string ConnectionLabel => Row.ConnectionLabel;
    public string EndpointText => Row.Terminal.ConnectionType switch
    {
        PosConnectionType.Lan => $"{Row.Terminal.IpAddress ?? "—"}:{Row.Terminal.Port?.ToString() ?? "—"}",
        PosConnectionType.LocalService => Row.Terminal.LocalServiceUrl ?? "—",
        PosConnectionType.SdkDll => string.IsNullOrWhiteSpace(Row.Terminal.SdkDllPath) ? "تعیین‌نشده" : Path.GetFileName(Row.Terminal.SdkDllPath),
        PosConnectionType.Usb or PosConnectionType.Serial => Row.Terminal.ComPort ?? "—",
        _ => "—",
    };
    public string StatusLabel => Row.StatusLabel;
    public Brush StatusBrush => Row.Terminal.LastConnectionStatus switch
    {
        PosConnectionStatus.Connected => new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
        PosConnectionStatus.SdkRequired => new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
        PosConnectionStatus.Disconnected or PosConnectionStatus.Error => new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
        _ => new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
    };
    public string DefaultLabel => Row.Terminal.IsDefault ? "پیش‌فرض" : "—";
    public string ActiveLabel => Row.Terminal.IsActive ? "فعال" : "غیرفعال";
    public Brush ActiveBrush => Row.Terminal.IsActive ? new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)) : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
    public string TransactionCountText => PersianNumberHelper.ToPersianDigits(Row.TransactionCount.ToString("N0"));
    public string SucceededTotalText => PersianNumberHelper.FormatMoneyRial(Row.SucceededTotal);
}

public sealed class PosTransactionRowVm
{
    public required PosTransactionListRow Row { get; init; }
    public int Id => Row.Transaction.Id;
    public int? SalesInvoiceId => Row.Transaction.SalesInvoiceId;
    public string DateTimeText
    {
        get
        {
            var local = Row.Transaction.CreatedAt.ToLocalTime();
            return $"{BankHelper.FormatJalali(local)} {PersianNumberHelper.ToPersianDigits(local.ToString("HH:mm"))}";
        }
    }
    public string TerminalName => Row.Transaction.TerminalNameSnapshot;
    public string TerminalId => Row.Transaction.TerminalIdSnapshot;
    public string PspDisplayName => Row.PspDisplayName;
    public string BankDisplay => $"{Row.BankName} — {Row.BankAccountName}";
    public string TypeLabel => Row.TypeLabel;
    public string AmountText => PersianNumberHelper.FormatMoney(Row.Transaction.Amount);
    public string TraceNumber => string.IsNullOrWhiteSpace(Row.Transaction.TraceNumber) ? "—" : Row.Transaction.TraceNumber;
    public string ReferenceNumber => string.IsNullOrWhiteSpace(Row.Transaction.ReferenceNumber) ? "—" : Row.Transaction.ReferenceNumber;
    public string MaskedCard => string.IsNullOrWhiteSpace(Row.Transaction.MaskedCardNumber) ? "—" : Row.Transaction.MaskedCardNumber;
    public string InvoiceText => Row.SalesInvoiceNumber.HasValue ? $"فاکتور {PersianNumberHelper.ToPersianDigits(Row.SalesInvoiceNumber.Value.ToString())}" : (Row.Transaction.RequiresRecovery ? "بدون فاکتور!" : "—");
    public string ReceiptText => Row.ReceiptNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.ReceiptNumber.Value.ToString()) : "—";
    public string DocText => Row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(Row.DocumentNumber.Value.ToString()) : "—";
    public string StatusLabel => Row.StatusLabel;
    public PosTransactionStatus Status => Row.Transaction.Status;
    public Brush StatusBrush => Row.Transaction.Status switch
    {
        PosTransactionStatus.Succeeded => new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
        PosTransactionStatus.Failed or PosTransactionStatus.Cancelled => new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
        PosTransactionStatus.Unknown => new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
        _ => new SolidColorBrush(Color.FromRgb(0x03, 0x69, 0xA1)),
    };
    public string MessageText => string.IsNullOrWhiteSpace(Row.Transaction.ResponseMessage) ? "—" : Row.Transaction.ResponseMessage;
}

/// <summary>
/// Full POS terminal management dialog opened from the Banks section.
/// </summary>
public sealed class PosTerminalsManageDialog : Window
{
    private readonly string _dbPath;
    private readonly PosTerminalService _terminalService;
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 36 };
    private readonly TextBlock _hintText = new() { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private List<PosTerminalRowVm> _rows = new();

    public bool HasChanges { get; private set; }

    public PosTerminalsManageDialog(string dbPath)
    {
        _dbPath = dbPath;
        _terminalService = new PosTerminalService(dbPath);

        Title = "مدیریت دستگاه‌های کارتخوان (POS) | NovinBin";
        Width = 1120;
        Height = 680;
        MinWidth = 900;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var tabs = new TabControl();

        // Tab 1: Terminals
        var listTab = new TabItem { Header = "دستگاه‌های کارتخوان" };
        var listGrid = new Grid { Margin = new Thickness(8) };
        listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var btnAdd = new Button { Content = "+ کارتخوان جدید", Margin = new Thickness(0, 0, 8, 4) };
        var btnEdit = new Button { Content = "ویرایش", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 4) };
        var btnTest = new Button { Content = "تست اتصال", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 4) };
        var btnDefault = new Button { Content = "تعیین پیش‌فرض", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 4) };
        var btnToggle = new Button { Content = "فعال / غیرفعال", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 4) };
        var btnDel = new Button { Content = "حذف / غیرفعال‌سازی امن", Style = BankUiUtil.TryStyle("DangerButton"), Margin = new Thickness(0, 0, 0, 4) };

        btnAdd.Click += OnAdd;
        btnEdit.Click += OnEdit;
        btnTest.Click += OnTestConnection;
        btnDefault.Click += OnSetDefault;
        btnToggle.Click += OnToggleActive;
        btnDel.Click += OnDelete;

        bar.Children.Add(btnAdd);
        bar.Children.Add(btnEdit);
        bar.Children.Add(btnTest);
        bar.Children.Add(btnDefault);
        bar.Children.Add(btnToggle);
        bar.Children.Add(btnDel);
        listGrid.Children.Add(bar);

        _grid.Columns.Add(BankUiUtil.Col("نام دستگاه", "Name", 145));
        _grid.Columns.Add(BankUiUtil.Col("شرکت پرداخت (PSP)", "PspDisplayName", 165));
        _grid.Columns.Add(BankUiUtil.Col("ترمینال", "TerminalId", 95));
        _grid.Columns.Add(BankUiUtil.Col("حساب بانکی متصل", "BankDisplay", 160, isStar: true));
        _grid.Columns.Add(BankUiUtil.Col("نوع ارتباط", "ConnectionLabel", 130));
        _grid.Columns.Add(BankUiUtil.Col("آدرس / پورت", "EndpointText", 130));
        _grid.Columns.Add(BankUiUtil.Col("پیش‌فرض", "DefaultLabel", 72));
        _grid.Columns.Add(BuildColoredColumn("وضعیت اتصال", "StatusLabel", "StatusBrush", 155));
        _grid.Columns.Add(BuildColoredColumn("فعال", "ActiveLabel", "ActiveBrush", 64));
        _grid.Columns.Add(BankUiUtil.Col("تراکنش", "TransactionCountText", 64));
        _grid.SelectionChanged += (_, _) => UpdateSelectedHint();
        _grid.MouseDoubleClick += (_, _) => OnEdit(this, new RoutedEventArgs());
        Grid.SetRow(_grid, 1);
        listGrid.Children.Add(_grid);

        Grid.SetRow(_hintText, 2);
        listGrid.Children.Add(_hintText);
        listTab.Content = listGrid;
        tabs.Items.Add(listTab);

        // Tab 2: PSP Protocol & SDK Status Matrix
        var pspTab = new TabItem { Header = "پروتکل و وضعیت SDK شرکت‌های پرداخت (PSP)" };
        var pspGrid = new Grid { Margin = new Thickness(8) };
        pspGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pspGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        pspGrid.Children.Add(new TextBlock
        {
            Text = "NovinBin هیچ تراکنش کارتخوانی را شبیه‌سازی نمی‌کند. برای اتصال مستقیم، از سرویس واسط محلی HTTP/JSON یا SDK رسمی هر شرکت PSP استفاده کنید.",
            Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
            Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 10),
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
        });

        var pspTable = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 40 };
        pspTable.Columns.Add(BankUiUtil.Col("شرکت پرداخت (PSP)", "DisplayName", 210));
        pspTable.Columns.Add(BankUiUtil.Col("پورت پیش‌فرض", "PortText", 88));
        pspTable.Columns.Add(BankUiUtil.Col("SDK / سرویس رسمی", "OfficialSdkHint", 195));
        pspTable.Columns.Add(BankUiUtil.Col("وضعیت یکپارچه‌سازی", "IntegrationStatus", 165));
        pspTable.Columns.Add(BankUiUtil.Col("توضیحات فنی", "ProtocolNote", 240, isStar: true));
        pspTable.ItemsSource = PosProviderRegistry.GetAllDescriptors().Select(d => new
        {
            d.DisplayName,
            PortText = d.DefaultPort?.ToString() ?? "متغیر",
            d.OfficialSdkHint,
            IntegrationStatus = d.HasDirectProtocol ? "آماده (پروتکل واقعی)" : "نیازمند SDK یا سرویس واسط",
            d.ProtocolNote,
        }).ToList();
        Grid.SetRow(pspTable, 1);
        pspGrid.Children.Add(pspTable);
        pspTab.Content = pspGrid;
        tabs.Items.Add(pspTab);

        root.Children.Add(tabs);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 96, Style = BankUiUtil.TryStyle("SecondaryButton") };
        footer.Children.Add(closeBtn);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);

        Content = root;
        LoadData();
    }

    private static DataGridTemplateColumn BuildColoredColumn(string header, string textPath, string brushPath, double width)
    {
        var factory = new FrameworkElementFactory(typeof(TextBlock));
        factory.SetBinding(TextBlock.TextProperty, new Binding(textPath));
        factory.SetBinding(TextBlock.ForegroundProperty, new Binding(brushPath));
        factory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        factory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        return new DataGridTemplateColumn
        {
            Header = header,
            Width = new DataGridLength(width),
            CellTemplate = new DataTemplate { VisualTree = factory },
        };
    }

    private void LoadData()
    {
        _rows = _terminalService.GetTerminalRows(includeInactive: true).Select(r => new PosTerminalRowVm { Row = r }).ToList();
        _grid.ItemsSource = _rows;
        UpdateSelectedHint();
    }

    private void UpdateSelectedHint()
    {
        if (_grid.SelectedItem is PosTerminalRowVm vm)
        {
            var lastMsg = string.IsNullOrWhiteSpace(vm.Row.Terminal.LastConnectionMessage)
                ? "هنوز تست اتصال انجام نشده است."
                : vm.Row.Terminal.LastConnectionMessage;
            _hintText.Text = $"آخرین وضعیت «{vm.Name}»: {lastMsg} | جمع تراکنش‌های موفق: {vm.SucceededTotalText}";
        }
        else
        {
            _hintText.Text = "برای ویرایش روی هر کارتخوان دو بار کلیک کنید. هر کارتخوان باید به یک حساب بانکی فعال متصل باشد.";
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var bankAccounts = new BankService(_dbPath).GetBankAccounts(includeInactive: false);
        if (bankAccounts.Count == 0)
        {
            MessageBox.Show(this, "ابتدا حداقل یک حساب بانکی فعال در بخش بانک‌ها تعریف کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dlg = new PosTerminalEditDialog(bankAccounts, null) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Request is null) return;
        try
        {
            _terminalService.Save(dlg.Request);
            HasChanges = true;
            LoadData();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not PosTerminalRowVm vm) return;
        var bankAccounts = new BankService(_dbPath).GetBankAccounts(includeInactive: true);
        var dlg = new PosTerminalEditDialog(bankAccounts, vm.Row.Terminal) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Request is null) return;
        try
        {
            _terminalService.Save(dlg.Request);
            HasChanges = true;
            LoadData();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async void OnTestConnection(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not PosTerminalRowVm vm)
        {
            MessageBox.Show(this, "ابتدا یک دستگاه کارتخوان انتخاب کنید.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Cursor = System.Windows.Input.Cursors.Wait;
            var res = await _terminalService.TestConnectionAsync(vm.Id);
            LoadData();
            var icon = res.Status == PosConnectionStatus.Connected
                ? MessageBoxImage.Information
                : res.Status == PosConnectionStatus.SdkRequired
                    ? MessageBoxImage.Warning
                    : MessageBoxImage.Error;
            var latency = res.LatencyMs.HasValue ? $"\nزمان پاسخ: {PersianNumberHelper.ToPersianDigits(res.LatencyMs.Value.ToString())} میلی‌ثانیه" : "";
            MessageBox.Show(this, $"{PosHelper.ConnectionStatusLabel(res.Status)}\n\n{res.Message}{latency}", "نتیجه تست اتصال کارتخوان", MessageBoxButton.OK, icon);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { Cursor = null; }
    }

    private void OnSetDefault(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not PosTerminalRowVm vm) return;
        try
        {
            _terminalService.SetDefault(vm.Id);
            HasChanges = true;
            LoadData();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnToggleActive(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not PosTerminalRowVm vm) return;
        try
        {
            _terminalService.SetActive(vm.Id, !vm.Row.Terminal.IsActive);
            HasChanges = true;
            LoadData();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (_grid.SelectedItem is not PosTerminalRowVm vm) return;
        if (MessageBox.Show(this, $"آیا از حذف کارتخوان «{vm.Name}» مطمئن هستید؟ در صورت وجود سابقه تراکنش، دستگاه به‌جای حذف، غیرفعال خواهد شد.",
                "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            _terminalService.DeleteOrDisable(vm.Id, out var msg);
            HasChanges = true;
            LoadData();
            MessageBox.Show(this, msg, "نتیجه", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
}

public sealed class PosTerminalEditDialog : Window
{
    private readonly List<TreasuryAccount> _bankAccounts;
    private readonly PosTerminal? _existing;

    private readonly TextBox _nameBox = new();
    private readonly ComboBox _pspBox = new();
    private readonly ComboBox _bankAccBox = new();
    private readonly TextBox _brandBox = new();
    private readonly TextBox _modelBox = new();
    private readonly TextBox _terminalIdBox = new();
    private readonly TextBox _merchantIdBox = new();
    private readonly TextBox _serialBox = new();
    private readonly ComboBox _connTypeBox = new();
    private readonly TextBox _ipBox = new();
    private readonly TextBox _portBox = new();
    private readonly TextBox _comPortBox = new();
    private readonly TextBox _urlBox = new();
    private readonly TextBox _dllBox = new();
    private readonly PasswordBox _secretBox = new();
    private readonly CheckBox _clearSecretChk = new() { Content = "حذف کلید/توکن ذخیره‌شده" };
    private readonly TextBox _timeoutBox = new() { Text = "90" };
    private readonly CheckBox _activeChk = new() { Content = "دستگاه فعال باشد", IsChecked = true };
    private readonly CheckBox _defaultChk = new() { Content = "کارتخوان پیش‌فرض" };
    private readonly TextBox _notesBox = new();
    private readonly TextBlock _sdkNotice = new() { TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };

    public PosTerminalUpsertRequest? Request { get; private set; }

    public PosTerminalEditDialog(List<TreasuryAccount> bankAccounts, PosTerminal? existing)
    {
        _bankAccounts = bankAccounts;
        _existing = existing;

        Title = existing is null ? "تعریف دستگاه کارتخوان جدید | NovinBin" : $"ویرایش کارتخوان: {existing.Name}";
        Width = 680;
        Height = 680;
        MinWidth = 600;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var form = new StackPanel();

        var noticeBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 12),
            Child = _sdkNotice,
        };
        form.Children.Add(noticeBorder);

        form.Children.Add(Row2("نام دستگاه *", _nameBox, "حساب بانکی متصل *", _bankAccBox));
        form.Children.Add(Row2("شرکت پرداخت (PSP) *", _pspBox, "نوع ارتباط *", _connTypeBox));
        form.Children.Add(Row2("شماره ترمینال (Terminal ID) *", _terminalIdBox, "شماره پذیرنده (Merchant ID)", _merchantIdBox));
        form.Children.Add(Row2("برند دستگاه", _brandBox, "مدل دستگاه", _modelBox));
        form.Children.Add(Row2("شماره سریال", _serialBox, "مهلت انتظار پاسخ (ثانیه)", _timeoutBox));
        form.Children.Add(Row2("آدرس IP (برای LAN)", _ipBox, "شماره Port", _portBox));
        form.Children.Add(Row2("آدرس سرویس واسط محلی", _urlBox, "پورت سریال / COM", _comPortBox));

        var dllGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        dllGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dllGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        dllGrid.Children.Add(_dllBox);
        var browseBtn = new Button { Content = "انتخاب فایل...", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 2, 10, 2) };
        browseBtn.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog { Filter = "DLL Files (*.dll)|*.dll|All Files (*.*)|*.*" };
            if (ofd.ShowDialog(this) == true) _dllBox.Text = ofd.FileName;
        };
        Grid.SetColumn(browseBtn, 1);
        dllGrid.Children.Add(browseBtn);
        form.Children.Add(Labeled("مسیر کتابخانه رسمی SDK/DLL (در صورت وجود)", dllGrid));

        var secretPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var secretLabel = existing is not null && !string.IsNullOrWhiteSpace(existing.ProtectedCredentials)
            ? "کلید / توکن احراز هویت (ذخیره شده — برای تغییر مقدار جدید وارد کنید)"
            : "کلید / توکن احراز هویت سرویس (رمزنگاری‌شده ذخیره می‌شود)";
        secretPanel.Children.Add(new TextBlock { Text = secretLabel, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        secretPanel.Children.Add(_secretBox);
        if (existing is not null && !string.IsNullOrWhiteSpace(existing.ProtectedCredentials))
        {
            _clearSecretChk.Margin = new Thickness(0, 4, 0, 0);
            secretPanel.Children.Add(_clearSecretChk);
        }
        form.Children.Add(secretPanel);

        var flags = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
        _activeChk.Margin = new Thickness(0, 0, 18, 0);
        flags.Children.Add(_activeChk);
        flags.Children.Add(_defaultChk);
        form.Children.Add(flags);

        _notesBox.MinHeight = 56;
        _notesBox.TextWrapping = TextWrapping.Wrap;
        _notesBox.AcceptsReturn = true;
        form.Children.Add(Labeled("توضیحات", _notesBox));

        scroll.Content = form;
        root.Children.Add(scroll);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        var saveBtn = new Button { Content = "ذخیره دستگاه", IsDefault = true, MinWidth = 120, Margin = new Thickness(0, 0, 8, 0) };
        var cancelBtn = new Button { Content = "انصراف", IsCancel = true, MinWidth = 90, Style = BankUiUtil.TryStyle("SecondaryButton") };
        saveBtn.Click += OnSave;
        footer.Children.Add(saveBtn);
        footer.Children.Add(cancelBtn);
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);

        Content = root;

        _bankAccBox.DisplayMemberPath = "Name";
        _bankAccBox.ItemsSource = _bankAccounts;

        _pspBox.DisplayMemberPath = "DisplayName";
        _pspBox.ItemsSource = PosProviderRegistry.GetAllDescriptors().ToList();
        _pspBox.SelectionChanged += (_, _) => OnPspChanged();

        foreach (PosConnectionType ct in Enum.GetValues(typeof(PosConnectionType)))
            _connTypeBox.Items.Add(new ComboBoxItem { Content = PosHelper.ConnectionTypeLabel(ct), Tag = ct });

        if (existing is not null)
        {
            _nameBox.Text = existing.Name;
            _bankAccBox.SelectedItem = _bankAccounts.FirstOrDefault(a => a.Id == existing.TreasuryAccountId);
            _pspBox.SelectedItem = PosProviderRegistry.GetAllDescriptors().FirstOrDefault(d => d.PspType == existing.PspType);
            _connTypeBox.SelectedItem = _connTypeBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (PosConnectionType)i.Tag == existing.ConnectionType);
            _brandBox.Text = existing.Brand ?? "";
            _modelBox.Text = existing.Model ?? "";
            _terminalIdBox.Text = existing.TerminalId;
            _merchantIdBox.Text = existing.MerchantId ?? "";
            _serialBox.Text = existing.SerialNumber ?? "";
            _ipBox.Text = existing.IpAddress ?? "";
            _portBox.Text = existing.Port?.ToString() ?? "";
            _comPortBox.Text = existing.ComPort ?? "";
            _urlBox.Text = existing.LocalServiceUrl ?? "";
            _dllBox.Text = existing.SdkDllPath ?? "";
            _timeoutBox.Text = existing.TimeoutSeconds.ToString();
            _activeChk.IsChecked = existing.IsActive;
            _defaultChk.IsChecked = existing.IsDefault;
            _notesBox.Text = existing.Notes ?? "";
        }
        else
        {
            _bankAccBox.SelectedIndex = _bankAccounts.Count > 0 ? 0 : -1;
            _pspBox.SelectedIndex = 0;
            _connTypeBox.SelectedIndex = 1; // LocalService default for GenericLocalHttpBridge
            _urlBox.Text = "http://127.0.0.1:8090";
        }

        OnPspChanged();
    }

    private void OnPspChanged()
    {
        if (_pspBox.SelectedItem is not PosProviderDescriptor desc) return;
        _sdkNotice.Text = desc.HasDirectProtocol
            ? $"وضعیت: آماده اتصال واقعی — {desc.ProtocolNote}"
            : $"{desc.RequiresSdkMessage}\n{desc.ProtocolNote}";
        if (_existing is null && desc.DefaultPort.HasValue && string.IsNullOrWhiteSpace(_portBox.Text))
            _portBox.Text = desc.DefaultPort.Value.ToString();
    }

    private static FrameworkElement Labeled(string label, UIElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(control);
        return sp;
    }

    private static Grid Row2(string l1, UIElement c1, string l2, UIElement c2)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = Labeled(l1, c1);
        var right = Labeled(l2, c2);
        Grid.SetColumn(right, 2);
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            MessageBox.Show(this, "نام دستگاه کارتخوان الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_bankAccBox.SelectedItem is not TreasuryAccount acc)
        {
            MessageBox.Show(this, "انتخاب حساب بانکی متصل الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_pspBox.SelectedItem is not PosProviderDescriptor desc)
        {
            MessageBox.Show(this, "شرکت پرداخت (PSP) را انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(_terminalIdBox.Text))
        {
            MessageBox.Show(this, "شماره ترمینال (Terminal ID) الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int? port = null;
        if (!string.IsNullOrWhiteSpace(_portBox.Text))
        {
            if (!int.TryParse(BankHelper.NormalizeDigits(_portBox.Text).Trim(), out var parsedPort) || parsedPort is < 1 or > 65535)
            {
                MessageBox.Show(this, "شماره Port باید عددی بین ۱ تا ۶۵۵۳۵ باشد.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            port = parsedPort;
        }

        var timeout = 90;
        if (int.TryParse(BankHelper.NormalizeDigits(_timeoutBox.Text).Trim(), out var parsedTimeout))
            timeout = parsedTimeout;

        var connType = (_connTypeBox.SelectedItem as ComboBoxItem)?.Tag is PosConnectionType ct ? ct : PosConnectionType.Lan;

        Request = new PosTerminalUpsertRequest(
            _existing?.Id,
            _nameBox.Text.Trim(),
            desc.PspType,
            _brandBox.Text,
            _modelBox.Text,
            _terminalIdBox.Text,
            _merchantIdBox.Text,
            _serialBox.Text,
            acc.Id,
            connType,
            _ipBox.Text,
            port,
            _comPortBox.Text,
            _urlBox.Text,
            _dllBox.Text,
            string.IsNullOrWhiteSpace(_secretBox.Password) ? null : _secretBox.Password,
            _clearSecretChk.IsChecked == true,
            timeout,
            _activeChk.IsChecked == true,
            _defaultChk.IsChecked == true,
            _notesBox.Text);

        DialogResult = true;
    }
}

/// <summary>
/// Live POS payment execution dialog ("لطفاً کارت بکشید").
/// Handles Succeeded, Failed, Cancelled, and Unknown (with mandatory Inquiry option before retry).
/// Never simulates or fakes a successful payment!
/// </summary>
public sealed class PosPaymentProgressDialog : Window
{
    private readonly PosTransactionService _txnService;
    private readonly int _fiscalYearId;
    private readonly PosTerminal _terminal;
    private readonly decimal _amount;
    private readonly string _username;
    private readonly string? _invoiceHint;
    private string _currentIdempotencyKey;
    private PosTransaction? _currentTxn;
    private CancellationTokenSource? _cts;
    private bool _running;

    private readonly Border _statusBanner = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 12, 0, 12) };
    private readonly TextBlock _statusTitle = new() { FontSize = 15, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _statusDetail = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
    private readonly ProgressBar _progress = new() { IsIndeterminate = true, Height = 6, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _metaText = new() { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly Button _btnStart = new() { Content = "ارسال مبلغ به کارتخوان", MinWidth = 160, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _btnInquire = new() { Content = "استعلام نتیجه تراکنش", MinWidth = 155, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    private readonly Button _btnRetry = new() { Content = "تلاش مجدد", MinWidth = 110, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    private readonly Button _btnUseResult = new() { Content = "تأیید و ادامه ثبت فاکتور", MinWidth = 175, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed };
    private readonly Button _btnClose = new() { Content = "انصراف / بستن", MinWidth = 110, Style = BankUiUtil.TryStyle("SecondaryButton") };

    public PosTransaction? SucceededTransaction { get; private set; }

    public PosPaymentProgressDialog(
        string dbPath,
        int fiscalYearId,
        PosTerminal terminal,
        decimal amount,
        string username,
        string? invoiceHint = null)
    {
        _txnService = new PosTransactionService(dbPath);
        _fiscalYearId = fiscalYearId;
        _terminal = terminal;
        _amount = amount;
        _username = username;
        _invoiceHint = invoiceHint;
        _currentIdempotencyKey = Guid.NewGuid().ToString("N");

        Title = "دریافت از طریق دستگاه کارتخوان (POS) | NovinBin";
        Width = 520;
        Height = 400;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = Brushes.White;

        var root = new Grid { Margin = new Thickness(20) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel();
        header.Children.Add(new TextBlock
        {
            Text = $"مبلغ ارسالی به کارتخوان: {PersianNumberHelper.FormatMoneyRial(_amount)}",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)),
            TextAlignment = TextAlignment.Center,
        });
        header.Children.Add(new TextBlock
        {
            Text = $"دستگاه: {_terminal.Name} ({PosHelper.PspLabel(_terminal.PspType)}) | ترمینال: {_terminal.TerminalId}\nحساب متصل: {_terminal.TreasuryAccount?.Name ?? "—"}",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0),
        });
        root.Children.Add(header);

        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var inner = new StackPanel();
        inner.Children.Add(_statusTitle);
        inner.Children.Add(_statusDetail);
        inner.Children.Add(_progress);
        _statusBanner.Child = inner;
        center.Children.Add(_statusBanner);
        center.Children.Add(_metaText);
        Grid.SetRow(center, 1);
        root.Children.Add(center);

        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        _btnStart.Click += async (_, _) => await StartPaymentAsync();
        _btnInquire.Click += async (_, _) => await InquireAsync();
        _btnRetry.Click += async (_, _) =>
        {
            if (_currentTxn?.Status == PosTransactionStatus.Unknown)
            {
                MessageBox.Show(this, "وضعیت تراکنش قبلی نامشخص است. ابتدا دکمه «استعلام نتیجه تراکنش» را بزنید تا از کسر مضاعف جلوگیری شود.",
                    "هشدار تراکنش نامشخص", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _currentIdempotencyKey = Guid.NewGuid().ToString("N");
            await StartPaymentAsync();
        };
        _btnUseResult.Click += (_, _) =>
        {
            SucceededTransaction = _currentTxn;
            DialogResult = true;
        };
        _btnClose.Click += (_, _) =>
        {
            if (_running)
            {
                _cts?.Cancel();
                return;
            }
            DialogResult = false;
        };

        footer.Children.Add(_btnStart);
        footer.Children.Add(_btnInquire);
        footer.Children.Add(_btnRetry);
        footer.Children.Add(_btnUseResult);
        footer.Children.Add(_btnClose);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        ApplyUiState(PosTransactionStatus.Pending, "آماده ارسال مبلغ به دستگاه کارتخوان", "برای شروع روی «ارسال مبلغ به کارتخوان» کلیک کنید.", showProgress: false);

        Loaded += async (_, _) => await StartPaymentAsync();
        Closing += (_, e) =>
        {
            if (_running)
            {
                _cts?.Cancel();
                e.Cancel = true;
            }
        };
    }

    private async Task StartPaymentAsync()
    {
        if (_running) return;
        _running = true;
        _cts = new CancellationTokenSource();
        _btnStart.Visibility = Visibility.Collapsed;
        _btnInquire.Visibility = Visibility.Collapsed;
        _btnRetry.Visibility = Visibility.Collapsed;
        _btnUseResult.Visibility = Visibility.Collapsed;
        _btnClose.Content = "لغو انتظار";
        _metaText.Text = $"شناسه یکتا: {_currentIdempotencyKey[..12]}…";

        ApplyUiState(PosTransactionStatus.SendingAmount, "در حال ارسال مبلغ...", "در حال ارتباط با دستگاه کارتخوان...", showProgress: true);

        try
        {
            var txn = await _txnService.ExecutePurchaseAsync(
                _fiscalYearId,
                _terminal.Id,
                _amount,
                _currentIdempotencyKey,
                _username,
                _invoiceHint,
                $"پرداخت فاکتور فروش {_invoiceHint}",
                (st, msg) => Dispatcher.Invoke(() =>
                {
                    var title = st switch
                    {
                        PosTransactionStatus.SendingAmount => "در حال ارسال مبلغ...",
                        PosTransactionStatus.WaitingForCard => "لطفاً کارت بکشید",
                        _ => PosHelper.TransactionStatusLabel(st),
                    };
                    ApplyUiState(st, title, msg, showProgress: st is PosTransactionStatus.SendingAmount or PosTransactionStatus.WaitingForCard);
                }),
                ct: _cts.Token);

            _currentTxn = txn;
            RenderFinalState(txn);
        }
        catch (Exception ex)
        {
            ApplyUiState(PosTransactionStatus.Failed, "خطا در اجرای تراکنش", ex.Message, showProgress: false);
            _btnRetry.Visibility = Visibility.Visible;
        }
        finally
        {
            _running = false;
            _cts?.Dispose();
            _cts = null;
            _btnClose.Content = "بستن";
        }
    }

    private async Task InquireAsync()
    {
        if (_currentTxn is null || _running) return;
        _running = true;
        _btnInquire.IsEnabled = false;
        ApplyUiState(PosTransactionStatus.SendingAmount, "در حال استعلام نتیجه...", "در حال بررسی آخرین وضعیت تراکنش از کارتخوان...", showProgress: true);
        try
        {
            var txn = await _txnService.InquireAsync(_currentTxn.Id);
            _currentTxn = txn;
            RenderFinalState(txn);
        }
        catch (Exception ex)
        {
            ApplyUiState(PosTransactionStatus.Unknown, "استعلام ناموفق", ex.Message, showProgress: false);
        }
        finally
        {
            _running = false;
            _btnInquire.IsEnabled = true;
        }
    }

    private void RenderFinalState(PosTransaction txn)
    {
        var metaParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(txn.TraceNumber)) metaParts.Add($"شماره پیگیری: {txn.TraceNumber}");
        if (!string.IsNullOrWhiteSpace(txn.ReferenceNumber)) metaParts.Add($"شماره مرجع (RRN): {txn.ReferenceNumber}");
        if (!string.IsNullOrWhiteSpace(txn.MaskedCardNumber)) metaParts.Add($"کارت: {txn.MaskedCardNumber}");
        if (!string.IsNullOrWhiteSpace(txn.ResponseCode)) metaParts.Add($"کد پاسخ: {txn.ResponseCode}");
        _metaText.Text = metaParts.Count > 0 ? string.Join(" | ", metaParts) : $"شناسه یکتا: {txn.IdempotencyKey[..12]}…";

        var detail = txn.ResponseMessage ?? PosHelper.TransactionStatusLabel(txn.Status);
        ApplyUiState(txn.Status, PosHelper.TransactionStatusLabel(txn.Status), detail, showProgress: false);

        _btnUseResult.Visibility = txn.Status == PosTransactionStatus.Succeeded ? Visibility.Visible : Visibility.Collapsed;
        _btnInquire.Visibility = txn.Status == PosTransactionStatus.Unknown ? Visibility.Visible : Visibility.Collapsed;
        _btnRetry.Visibility = txn.Status is PosTransactionStatus.Failed or PosTransactionStatus.Cancelled ? Visibility.Visible : Visibility.Collapsed;

        if (txn.Status == PosTransactionStatus.Succeeded)
        {
            SucceededTransaction = txn;
            _btnUseResult.Focus();
        }
    }

    private void ApplyUiState(PosTransactionStatus status, string title, string detail, bool showProgress)
    {
        var (bg, border, fg) = status switch
        {
            PosTransactionStatus.Succeeded => (Color.FromRgb(0xDC, 0xFC, 0xE7), Color.FromRgb(0x86, 0xEF, 0xAC), Color.FromRgb(0x15, 0x80, 0x3D)),
            PosTransactionStatus.Failed or PosTransactionStatus.Cancelled => (Color.FromRgb(0xFE, 0xE2, 0xE2), Color.FromRgb(0xB9, 0x1C, 0x1C), Color.FromRgb(0xB9, 0x1C, 0x1C)),
            PosTransactionStatus.Unknown => (Color.FromRgb(0xFE, 0xF3, 0xC7), Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0xB4, 0x53, 0x09)),
            _ => (Color.FromRgb(0xE0, 0xF2, 0xFE), Color.FromRgb(0x7D, 0xD3, 0xFC), Color.FromRgb(0x03, 0x69, 0xA1)),
        };

        _statusBanner.Background = new SolidColorBrush(bg);
        _statusBanner.BorderBrush = new SolidColorBrush(border);
        _statusBanner.BorderThickness = new Thickness(1.2);
        _statusTitle.Foreground = new SolidColorBrush(fg);
        _statusTitle.Text = title;
        _statusDetail.Text = detail;
        _progress.Visibility = showProgress ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>
/// Recovery & reconciliation dialog for:
/// 1) Successful POS payments whose invoice/receipt save failed (unlinked).
/// 2) Unknown/Timeout POS payments awaiting status inquiry before retry.
/// </summary>
public sealed class PosUnlinkedRecoveryDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly PosTransactionService _txnService;
    private readonly DataGrid _unlinkedGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 36 };
    private readonly DataGrid _unknownGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 36 };

    public bool HasChanges { get; private set; }

    public PosUnlinkedRecoveryDialog(string dbPath, int fiscalYearId, string username)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _txnService = new PosTransactionService(dbPath);

        Title = "بازیابی و تطبیق تراکنش‌های کارتخوان | NovinBin";
        Width = 980;
        Height = 600;
        MinWidth = 760;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var tabs = new TabControl();

        // Tab 1: Unlinked Succeeded
        var t1 = new TabItem { Header = "موفقِ بدون فاکتور / رسید" };
        var g1 = new Grid { Margin = new Thickness(8) };
        g1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g1.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var bar1 = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var btnReconcile = new Button { Content = "ثبت رسید و اتصال به فاکتور / مشتری", Margin = new Thickness(0, 0, 8, 0) };
        btnReconcile.Click += OnReconcileSelected;
        bar1.Children.Add(btnReconcile);
        bar1.Children.Add(new TextBlock
        {
            Text = "اگر پس از پرداخت موفق کارتخوان، ذخیره فاکتور متوقف شده باشد، می‌توانید اینجا سند و رسید بانکی آن را ثبت کنید.",
            Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11.5,
        });
        g1.Children.Add(bar1);

        _unlinkedGrid.Columns.Add(BankUiUtil.Col("تاریخ / ساعت", "DateText", 125));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("دستگاه", "TerminalName", 130));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("حساب بانکی", "BankAccountName", 145));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 120));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("پیگیری", "TraceNumber", 95));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("مرجع (RRN)", "ReferenceNumber", 105));
        _unlinkedGrid.Columns.Add(BankUiUtil.Col("کارت", "MaskedCard", 125));
        Grid.SetRow(_unlinkedGrid, 1);
        g1.Children.Add(_unlinkedGrid);
        t1.Content = g1;
        tabs.Items.Add(t1);

        // Tab 2: Unknown
        var t2 = new TabItem { Header = "تراکنش‌های نامشخص (Timeout)" };
        var g2 = new Grid { Margin = new Thickness(8) };
        g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g2.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var bar2 = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var btnInq = new Button { Content = "استعلام نتیجه از کارتخوان", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        btnInq.Click += OnInquireSelected;
        bar2.Children.Add(btnInq);
        bar2.Children.Add(new TextBlock
        {
            Text = "هرگز قطع ارتباط یا Timeout را به‌معنای ناموفق فرض نکنید؛ ابتدا استعلام بگیرید.",
            Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11.5,
        });
        g2.Children.Add(bar2);

        _unknownGrid.Columns.Add(BankUiUtil.Col("تاریخ / ساعت", "DateText", 125));
        _unknownGrid.Columns.Add(BankUiUtil.Col("دستگاه", "TerminalName", 130));
        _unknownGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 120));
        _unknownGrid.Columns.Add(BankUiUtil.Col("پیگیری", "TraceNumber", 95));
        _unknownGrid.Columns.Add(BankUiUtil.Col("پیام خطا / وضعیت", "Message", 220, isStar: true));
        Grid.SetRow(_unknownGrid, 1);
        g2.Children.Add(_unknownGrid);
        t2.Content = g2;
        tabs.Items.Add(t2);

        root.Children.Add(tabs);

        var closeBtn = new Button { Content = "بستن", IsCancel = true, MinWidth = 96, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), Style = BankUiUtil.TryStyle("SecondaryButton") };
        Grid.SetRow(closeBtn, 1);
        root.Children.Add(closeBtn);
        Content = root;

        LoadData();
    }

    private void LoadData()
    {
        var unlinked = _txnService.GetUnlinkedSucceededTransactions(_fiscalYearId);
        _unlinkedGrid.ItemsSource = unlinked.Select(t => new
        {
            t.Id,
            DateText = $"{BankHelper.FormatJalali(t.CreatedAt.ToLocalTime())} {t.CreatedAt.ToLocalTime():HH:mm}",
            TerminalName = t.TerminalNameSnapshot,
            BankAccountName = t.TreasuryAccount?.Name ?? "—",
            AmountText = PersianNumberHelper.FormatMoney(t.Amount),
            TraceNumber = t.TraceNumber ?? "—",
            ReferenceNumber = t.ReferenceNumber ?? "—",
            MaskedCard = t.MaskedCardNumber ?? "—",
        }).ToList();

        var unknown = _txnService.GetUnknownTransactions(_fiscalYearId);
        _unknownGrid.ItemsSource = unknown.Select(t => new
        {
            t.Id,
            DateText = $"{BankHelper.FormatJalali(t.CreatedAt.ToLocalTime())} {t.CreatedAt.ToLocalTime():HH:mm}",
            TerminalName = t.TerminalNameSnapshot,
            AmountText = PersianNumberHelper.FormatMoney(t.Amount),
            TraceNumber = t.TraceNumber ?? "—",
            Message = t.ResponseMessage ?? "نامشخص",
        }).ToList();
    }

    private void OnReconcileSelected(object sender, RoutedEventArgs e)
    {
        if (_unlinkedGrid.SelectedItem is not { } row) return;
        var id = (int)row.GetType().GetProperty("Id")!.GetValue(row)!;

        var invoices = new SalesService(_dbPath).GetAll(_fiscalYearId).Where(i => i.Status == InvoiceStatus.Confirmed).ToList();
        var customers = new CustomerSupplierService(_dbPath).GetCustomers();

        var pickWin = new Window
        {
            Owner = this,
            Title = "اتصال تراکنش کارتخوان به فاکتور یا مشتری",
            Width = 480,
            Height = 310,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = BankUiUtil.ResolveFont(),
            Background = Brushes.White,
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = "فاکتور فروش مرتبط (اختیاری):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var invBox = new ComboBox { Margin = new Thickness(0, 0, 0, 10) };
        invBox.Items.Add("— بدون لینک به فاکتور —");
        foreach (var inv in invoices)
            invBox.Items.Add($"فاکتور {inv.InvoiceNumber} — {inv.Customer.Name} ({PersianNumberHelper.FormatMoney(inv.Total)})");
        invBox.SelectedIndex = 0;
        sp.Children.Add(invBox);

        sp.Children.Add(new TextBlock { Text = "مشتری (اختیاری):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var custBox = new ComboBox { Margin = new Thickness(0, 0, 0, 10) };
        custBox.Items.Add("— بدون مشتری (سایر درآمدها) —");
        foreach (var c in customers)
            custBox.Items.Add($"{c.Code} — {c.Name}");
        custBox.SelectedIndex = 0;
        sp.Children.Add(custBox);

        sp.Children.Add(new TextBlock { Text = "شرح:", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var descBox = new TextBox { Margin = new Thickness(0, 0, 0, 14) };
        sp.Children.Add(descBox);

        var okBtn = new Button { Content = "ثبت رسید و سند بانکی", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 150 };
        okBtn.Click += (_, _) => pickWin.DialogResult = true;
        sp.Children.Add(okBtn);
        pickWin.Content = sp;

        if (pickWin.ShowDialog() != true) return;
        try
        {
            int? salesInvoiceId = invBox.SelectedIndex > 0 ? invoices[invBox.SelectedIndex - 1].Id : null;
            int? customerId = custBox.SelectedIndex > 0 ? customers[custBox.SelectedIndex - 1].Id : null;
            _txnService.ReconcileUnlinkedToReceipt(id, DateTime.Today, salesInvoiceId, customerId, descBox.Text, _username);
            HasChanges = true;
            LoadData();
            MessageBox.Show(this, "رسید بانکی و سند حسابداری این تراکنش با موفقیت ثبت و متصل شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async void OnInquireSelected(object sender, RoutedEventArgs e)
    {
        if (_unknownGrid.SelectedItem is not { } row) return;
        var id = (int)row.GetType().GetProperty("Id")!.GetValue(row)!;
        try
        {
            Cursor = System.Windows.Input.Cursors.Wait;
            var res = await _txnService.InquireAsync(id);
            HasChanges = true;
            LoadData();
            MessageBox.Show(this, $"نتیجه استعلام: {PosHelper.TransactionStatusLabel(res.Status)}\n{res.ResponseMessage}", "نتیجه استعلام", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { Cursor = null; }
    }
}

/// <summary>
/// Full printable/exportable POS reports dialog.
/// </summary>
public sealed class PosReportsDialog : Window
{
    private readonly string _dbPath;
    private readonly int _fiscalYearId;
    private readonly string _username;
    private readonly PosTransactionService _txnService;
    private readonly PosReportService _reportService;

    private readonly TextBox _searchBox = new() { Width = 170, ToolTip = "شماره پیگیری، RRN، کارت ماسک‌شده یا شماره فاکتور" };
    private readonly ComboBox _terminalFilter = new() { Width = 155, DisplayMemberPath = "Label" };
    private readonly ComboBox _pspFilter = new() { Width = 160 };
    private readonly ComboBox _statusFilter = new() { Width = 140 };
    private readonly TextBox _fromBox = new() { Width = 92, TextAlignment = TextAlignment.Center, ToolTip = "1405/01/01" };
    private readonly TextBox _toBox = new() { Width = 92, TextAlignment = TextAlignment.Center, ToolTip = "1405/12/29" };

    private readonly DataGrid _txnsGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _byTermGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _byPspGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _byBankGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _dailyGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly DataGrid _monthlyGrid = new() { AutoGenerateColumns = false, IsReadOnly = true, RowHeight = 34 };
    private readonly TextBlock _summaryBar = new() { FontWeight = FontWeights.SemiBold, Foreground = BankUiUtil.TryBrush("NavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)) };
    private readonly TabControl _tabs = new();

    private List<PosTransactionRowVm> _currentTxns = new();

    public PosReportsDialog(string dbPath, int fiscalYearId, string username)
    {
        _dbPath = dbPath;
        _fiscalYearId = fiscalYearId;
        _username = username;
        _txnService = new PosTransactionService(dbPath);
        _reportService = new PosReportService(dbPath);

        Title = "گزارش‌های تراکنش‌های کارتخوان (POS) | NovinBin";
        Width = 1180;
        Height = 720;
        MinWidth = 920;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = BankUiUtil.ResolveFont();
        Background = BankUiUtil.TryBrush("SurfaceBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Filters
        var filterBorder = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 10),
        };
        var fw = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        fw.Children.Add(Lbl("جست‌وجو:")); fw.Children.Add(M(_searchBox));
        fw.Children.Add(Lbl("کارتخوان:")); fw.Children.Add(M(_terminalFilter));
        fw.Children.Add(Lbl("PSP:")); fw.Children.Add(M(_pspFilter));
        fw.Children.Add(Lbl("وضعیت:")); fw.Children.Add(M(_statusFilter));
        fw.Children.Add(Lbl("از:")); fw.Children.Add(M(_fromBox));
        fw.Children.Add(Lbl("تا:")); fw.Children.Add(M(_toBox));
        var btnApply = new Button { Content = "اعمال فیلتر", Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(12, 3, 12, 3) };
        btnApply.Click += (_, _) => LoadReports();
        fw.Children.Add(btnApply);
        filterBorder.Child = fw;
        root.Children.Add(filterBorder);

        // Tabs
        SetupGrids();
        _tabs.Items.Add(new TabItem { Header = "ریز تراکنش‌ها", Content = BuildTxnsTabContent() });
        _tabs.Items.Add(new TabItem { Header = "گردش هر کارتخوان", Content = _byTermGrid });
        _tabs.Items.Add(new TabItem { Header = "تفکیک PSP", Content = _byPspGrid });
        _tabs.Items.Add(new TabItem { Header = "تفکیک حساب بانکی", Content = _byBankGrid });
        _tabs.Items.Add(new TabItem { Header = "خلاصه روزانه", Content = _dailyGrid });
        _tabs.Items.Add(new TabItem { Header = "خلاصه ماهانه", Content = _monthlyGrid });
        Grid.SetRow(_tabs, 1);
        root.Children.Add(_tabs);

        // Footer
        var footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _summaryBar.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_summaryBar);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var btnPrint = new Button { Content = "چاپ گزارش", Style = BankUiUtil.TryStyle("NavyButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnExcel = new Button { Content = "خروجی Excel", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnCsv = new Button { Content = "خروجی CSV", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var btnClose = new Button { Content = "بستن", IsCancel = true, Style = BankUiUtil.TryStyle("SecondaryButton"), MinWidth = 86 };
        btnPrint.Click += OnPrint;
        btnExcel.Click += (_, _) => ExportCurrent(isExcel: true);
        btnCsv.Click += (_, _) => ExportCurrent(isExcel: false);
        actions.Children.Add(btnPrint);
        actions.Children.Add(btnExcel);
        actions.Children.Add(btnCsv);
        actions.Children.Add(btnClose);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        InitFilters();
        LoadReports();
    }

    private UIElement BuildTxnsTabContent()
    {
        var g = new Grid { Margin = new Thickness(4) };
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        var btnInv = new Button { Content = "بازکردن فاکتور مرتبط", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 2, 10, 2) };
        var btnInq = new Button { Content = "استعلام وضعیت نامشخص", Style = BankUiUtil.TryStyle("SecondaryButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 2, 10, 2) };
        var btnVoid = new Button { Content = "ابطال تراکنش (Void)", Style = BankUiUtil.TryStyle("DangerButton"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 2, 10, 2) };
        btnInv.Click += OnOpenLinkedInvoice;
        btnInq.Click += OnInquireTxn;
        btnVoid.Click += OnVoidTxn;
        bar.Children.Add(btnInv);
        bar.Children.Add(btnInq);
        bar.Children.Add(btnVoid);
        g.Children.Add(bar);
        Grid.SetRow(_txnsGrid, 1);
        g.Children.Add(_txnsGrid);
        return g;
    }

    private static TextBlock Lbl(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 4), FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)) };
    private static FrameworkElement M(FrameworkElement el) { el.Margin = new Thickness(0, 0, 8, 4); return el; }

    private void SetupGrids()
    {
        _txnsGrid.Columns.Add(BankUiUtil.Col("زمان", "DateTimeText", 120));
        _txnsGrid.Columns.Add(BankUiUtil.Col("کارتخوان", "TerminalName", 120));
        _txnsGrid.Columns.Add(BankUiUtil.Col("PSP", "PspDisplayName", 130));
        _txnsGrid.Columns.Add(BankUiUtil.Col("حساب بانکی", "BankDisplay", 140));
        _txnsGrid.Columns.Add(BankUiUtil.Col("نوع", "TypeLabel", 80));
        _txnsGrid.Columns.Add(BankUiUtil.Col("مبلغ (ریال)", "AmountText", 110));
        _txnsGrid.Columns.Add(BankUiUtil.Col("پیگیری", "TraceNumber", 90));
        _txnsGrid.Columns.Add(BankUiUtil.Col("مرجع (RRN)", "ReferenceNumber", 100));
        _txnsGrid.Columns.Add(BankUiUtil.Col("کارت ماسک‌شده", "MaskedCard", 120));
        _txnsGrid.Columns.Add(BankUiUtil.Col("فاکتور", "InvoiceText", 85));
        _txnsGrid.Columns.Add(BankUiUtil.Col("سند", "DocText", 60));
        var stFactory = new FrameworkElementFactory(typeof(TextBlock));
        stFactory.SetBinding(TextBlock.TextProperty, new Binding("StatusLabel"));
        stFactory.SetBinding(TextBlock.ForegroundProperty, new Binding("StatusBrush"));
        stFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        stFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        stFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        _txnsGrid.Columns.Add(new DataGridTemplateColumn { Header = "وضعیت", Width = new DataGridLength(120), CellTemplate = new DataTemplate { VisualTree = stFactory } });
        _txnsGrid.MouseDoubleClick += OnOpenLinkedInvoice;

        _byTermGrid.Columns.Add(BankUiUtil.Col("نام کارتخوان", "TerminalName", 160));
        _byTermGrid.Columns.Add(BankUiUtil.Col("شماره ترمینال", "TerminalId", 105));
        _byTermGrid.Columns.Add(BankUiUtil.Col("PSP", "PspDisplayName", 170));
        _byTermGrid.Columns.Add(BankUiUtil.Col("حساب بانکی", "BankAccountName", 170, isStar: true));
        _byTermGrid.Columns.Add(BankUiUtil.Col("کل", "TotalCount", 60));
        _byTermGrid.Columns.Add(BankUiUtil.Col("موفق", "SucceededCount", 65));
        _byTermGrid.Columns.Add(BankUiUtil.Col("ناموفق", "FailedCount", 65));
        _byTermGrid.Columns.Add(BankUiUtil.Col("لغو", "CancelledCount", 60));
        _byTermGrid.Columns.Add(BankUiUtil.Col("نامشخص", "UnknownCount", 70));
        _byTermGrid.Columns.Add(BankUiUtil.Col("جمع موفق (ریال)", "TotalText", 140));

        foreach (var g in new[] { _byPspGrid, _byBankGrid })
        {
            g.Columns.Add(BankUiUtil.Col("عنوان", "GroupLabel", 260, isStar: true));
            g.Columns.Add(BankUiUtil.Col("کل", "TotalCount", 70));
            g.Columns.Add(BankUiUtil.Col("موفق", "SucceededCount", 70));
            g.Columns.Add(BankUiUtil.Col("ناموفق", "FailedCount", 70));
            g.Columns.Add(BankUiUtil.Col("نامشخص", "UnknownCount", 75));
            g.Columns.Add(BankUiUtil.Col("جمع موفق (ریال)", "TotalText", 150));
        }

        foreach (var g in new[] { _dailyGrid, _monthlyGrid })
        {
            g.Columns.Add(BankUiUtil.Col("دوره", "PeriodLabel", 200, isStar: true));
            g.Columns.Add(BankUiUtil.Col("کل", "TotalCount", 70));
            g.Columns.Add(BankUiUtil.Col("موفق", "SucceededCount", 70));
            g.Columns.Add(BankUiUtil.Col("ناموفق", "FailedCount", 70));
            g.Columns.Add(BankUiUtil.Col("نامشخص", "UnknownCount", 75));
            g.Columns.Add(BankUiUtil.Col("جمع موفق (ریال)", "TotalText", 150));
        }
    }

    private void InitFilters()
    {
        var terminals = new PosTerminalService(_dbPath).GetTerminals(includeInactive: true);
        var tOpts = new List<PartyFilterOption> { new() { Id = null, Label = "همه کارتخوان‌ها" } };
        tOpts.AddRange(terminals.Select(t => new PartyFilterOption { Id = t.Id, Label = t.Name }));
        _terminalFilter.ItemsSource = tOpts;
        _terminalFilter.SelectedIndex = 0;

        _pspFilter.Items.Add(new ComboBoxItem { Content = "همه PSPها", Tag = null });
        foreach (var d in PosProviderRegistry.GetAllDescriptors())
            _pspFilter.Items.Add(new ComboBoxItem { Content = d.ShortName, Tag = d.PspType });
        _pspFilter.SelectedIndex = 0;

        _statusFilter.Items.Add(new ComboBoxItem { Content = "همه وضعیت‌ها", Tag = null });
        foreach (PosTransactionStatus st in Enum.GetValues(typeof(PosTransactionStatus)))
            _statusFilter.Items.Add(new ComboBoxItem { Content = PosHelper.TransactionStatusLabel(st), Tag = st });
        _statusFilter.SelectedIndex = 0;
    }

    private void LoadReports()
    {
        var termId = (_terminalFilter.SelectedItem as PartyFilterOption)?.Id;
        var psp = (_pspFilter.SelectedItem as ComboBoxItem)?.Tag as PosPspType?;
        var status = (_statusFilter.SelectedItem as ComboBoxItem)?.Tag as PosTransactionStatus?;
        var from = BankUiUtil.ParseJalaliDate(_fromBox.Text);
        var to = BankUiUtil.ParseJalaliDate(_toBox.Text);

        var txns = _txnService.GetTransactions(_fiscalYearId, termId, psp, null, status, from, to, _searchBox.Text);
        _currentTxns = txns.Select(r => new PosTransactionRowVm { Row = r }).ToList();
        _txnsGrid.ItemsSource = _currentTxns;

        var succeededSum = txns.Where(t => t.Transaction.Status == PosTransactionStatus.Succeeded && t.Transaction.TransactionType == PosTransactionType.Purchase).Sum(t => t.Transaction.Amount);
        var failCount = txns.Count(t => t.Transaction.Status == PosTransactionStatus.Failed);
        var unkCount = txns.Count(t => t.Transaction.Status == PosTransactionStatus.Unknown);
        var unlinkedCount = txns.Count(t => t.Transaction.RequiresRecovery);
        _summaryBar.Text = $"تعداد: {PersianNumberHelper.ToPersianDigits(txns.Count.ToString())} | جمع موفق: {PersianNumberHelper.FormatMoneyRial(succeededSum)} | ناموفق: {PersianNumberHelper.ToPersianDigits(failCount.ToString())} | نامشخص: {PersianNumberHelper.ToPersianDigits(unkCount.ToString())} | بدون فاکتور: {PersianNumberHelper.ToPersianDigits(unlinkedCount.ToString())}";

        _byTermGrid.ItemsSource = _reportService.GetTerminalTurnoverReport(_fiscalYearId, from, to)
            .Select(r => new { r.TerminalName, r.TerminalId, r.PspDisplayName, r.BankAccountName, r.TotalCount, r.SucceededCount, r.FailedCount, r.CancelledCount, r.UnknownCount, TotalText = PersianNumberHelper.FormatMoney(r.SucceededTotal) }).ToList();

        _byPspGrid.ItemsSource = _reportService.GetByPspReport(_fiscalYearId, from, to)
            .Select(r => new { r.GroupLabel, r.TotalCount, r.SucceededCount, r.FailedCount, r.UnknownCount, TotalText = PersianNumberHelper.FormatMoney(r.SucceededTotal) }).ToList();

        _byBankGrid.ItemsSource = _reportService.GetByBankAccountReport(_fiscalYearId, from, to)
            .Select(r => new { r.GroupLabel, r.TotalCount, r.SucceededCount, r.FailedCount, r.UnknownCount, TotalText = PersianNumberHelper.FormatMoney(r.SucceededTotal) }).ToList();

        _dailyGrid.ItemsSource = _reportService.GetDailySummaryReport(_fiscalYearId, from, to, termId)
            .Select(r => new { r.PeriodLabel, r.TotalCount, r.SucceededCount, r.FailedCount, r.UnknownCount, TotalText = PersianNumberHelper.FormatMoney(r.SucceededTotal) }).ToList();

        _monthlyGrid.ItemsSource = _reportService.GetMonthlySummaryReport(_fiscalYearId, from, to, termId)
            .Select(r => new { r.PeriodLabel, r.TotalCount, r.SucceededCount, r.FailedCount, r.UnknownCount, TotalText = PersianNumberHelper.FormatMoney(r.SucceededTotal) }).ToList();
    }

    private void OnOpenLinkedInvoice(object sender, RoutedEventArgs e)
    {
        if (_txnsGrid.SelectedItem is not PosTransactionRowVm vm || !vm.SalesInvoiceId.HasValue)
        {
            MessageBox.Show(this, "این تراکنش به فاکتور فروش متصل نیست.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var summary = new SalesService(_dbPath).GetSummaryById(vm.SalesInvoiceId.Value);
        if (summary is null) { MessageBox.Show(this, "فاکتور مرتبط یافت نشد.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        new SalesInvoiceDetailsDialog(summary) { Owner = this }.ShowDialog();
    }

    private async void OnInquireTxn(object sender, RoutedEventArgs e)
    {
        if (_txnsGrid.SelectedItem is not PosTransactionRowVm vm) return;
        if (vm.Status != PosTransactionStatus.Unknown)
        {
            MessageBox.Show(this, "استعلام فقط برای تراکنش‌های نامشخص لازم است.", "راهنما", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var res = await _txnService.InquireAsync(vm.Id);
            LoadReports();
            MessageBox.Show(this, $"وضعیت جدید: {PosHelper.TransactionStatusLabel(res.Status)}\n{res.ResponseMessage}", "نتیجه استعلام", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async void OnVoidTxn(object sender, RoutedEventArgs e)
    {
        if (_txnsGrid.SelectedItem is not PosTransactionRowVm vm) return;
        var term = vm.Row.Transaction.PosTerminal;
        if (term is null || !PosProviderRegistry.SupportsRefundForTerminal(term))
        {
            MessageBox.Show(this, "ابطال/بازگشت وجه مستقیم برای این شرکت PSP بدون سرویس واسط پشتیبانی نمی‌شود.", "عدم پشتیبانی", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show(this, "آیا درخواست ابطال تراکنش به کارتخوان ارسال شود؟", "تأیید ابطال", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var res = await _txnService.ExecuteVoidOrRefundAsync(vm.Id, isVoid: true, _username);
            LoadReports();
            MessageBox.Show(this, $"نتیجه ابطال: {PosHelper.TransactionStatusLabel(res.Status)}\n{res.ResponseMessage}", "نتیجه", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        var company = new CompanyService(_dbPath).GetCompany();
        var headers = new[] { "زمان", "کارتخوان", "PSP", "حساب بانکی", "مبلغ (ریال)", "پیگیری", "مرجع (RRN)", "کارت", "فاکتور", "وضعیت" };
        var rows = _currentTxns.Select(v => (IReadOnlyList<string>)new[]
        {
            v.DateTimeText, v.TerminalName, v.PspDisplayName, v.BankDisplay, v.AmountText,
            v.TraceNumber, v.ReferenceNumber, v.MaskedCard, v.InvoiceText, v.StatusLabel
        }).ToList();
        BankPrintHelper.ShowTableReportPreview(this, company, "گزارش تراکنش‌های کارتخوان (POS)", _summaryBar.Text, headers, rows);
    }

    private void ExportCurrent(bool isExcel)
    {
        var sfd = new SaveFileDialog
        {
            Filter = isExcel ? "Excel XML (*.xls)|*.xls" : "CSV UTF-8 (*.csv)|*.csv",
            FileName = $"pos-transactions-{DateTime.Today:yyyyMMdd}." + (isExcel ? "xls" : "csv"),
        };
        if (sfd.ShowDialog(this) != true) return;
        var headers = new[] { "زمان", "کارتخوان", "ترمینال", "PSP", "حساب بانکی", "نوع", "مبلغ (ریال)", "پیگیری", "مرجع (RRN)", "کارت ماسک‌شده", "فاکتور", "سند", "وضعیت", "پیام" };
        var rows = _currentTxns.Select(v => (IReadOnlyList<object?>)new object?[]
        {
            v.DateTimeText, v.TerminalName, v.TerminalId, v.PspDisplayName, v.BankDisplay, v.TypeLabel,
            v.Row.Transaction.Amount, v.TraceNumber, v.ReferenceNumber, v.MaskedCard, v.InvoiceText, v.DocText, v.StatusLabel, v.MessageText
        }).ToList();
        if (isExcel)
            BankExcelExporter.ExportToExcelXml(sfd.FileName, "POS Report", headers, rows);
        else
            BankExcelExporter.ExportToCsv(sfd.FileName, headers, rows);
        MessageBox.Show(this, "خروجی با موفقیت ذخیره شد.", "موفق", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
