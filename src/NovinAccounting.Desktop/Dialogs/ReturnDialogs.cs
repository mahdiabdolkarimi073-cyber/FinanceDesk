using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

internal sealed record ConditionChoice(ReturnItemCondition Value, string Label)
{
    public override string ToString() => Label;
}

internal sealed record SettlementMethodChoice(ReturnSettlementMethod Value, string Label)
{
    public override string ToString() => Label;
}

internal sealed record ReturnInvoiceOption(int InvoiceId, string Label)
{
    public override string ToString() => Label;
}

internal sealed record ReturnWarehouseOption(int WarehouseId, string Label, bool IsScrap)
{
    public override string ToString() => Label;
}

internal sealed record ReturnPartyOption(int Id, string Label)
{
    public override string ToString() => Label;
}

internal static class ReturnDialogUi
{
    public static readonly ConditionChoice[] Conditions =
    {
        new(ReturnItemCondition.Healthy, "سالم"),
        new(ReturnItemCondition.Defective, "معیوب"),
        new(ReturnItemCondition.Scrap, "ضایعاتی"),
    };

    public static readonly SettlementMethodChoice[] Methods =
    {
        new(ReturnSettlementMethod.Credit, "اعتبار / اصلاح مانده"),
        new(ReturnSettlementMethod.Cash, "نقد"),
        new(ReturnSettlementMethod.Pos, "کارتخوان"),
        new(ReturnSettlementMethod.BankTransfer, "حواله بانکی"),
        new(ReturnSettlementMethod.Check, "چک"),
    };

    public static DataTemplate TextBoxCellTemplate(string path, bool readOnly, TextAlignment align = TextAlignment.Center)
    {
        var tb = new FrameworkElementFactory(typeof(TextBox));
        tb.SetBinding(TextBox.TextProperty, new Binding(path) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
        tb.SetValue(TextBox.MinHeightProperty, 26.0);
        tb.SetValue(TextBox.PaddingProperty, new Thickness(4, 1, 4, 1));
        tb.SetValue(TextBox.TextAlignmentProperty, align);
        tb.SetValue(TextBox.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        tb.SetValue(TextBox.IsReadOnlyProperty, readOnly);
        tb.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
        return new DataTemplate { VisualTree = tb };
    }

    public static DataTemplate ConditionComboTemplate(bool enabled)
    {
        var cb = new FrameworkElementFactory(typeof(ComboBox));
        cb.SetValue(ItemsControl.ItemsSourceProperty, Conditions);
        cb.SetValue(ItemsControl.DisplayMemberPathProperty, "Label");
        cb.SetValue(System.Windows.Controls.Primitives.Selector.SelectedValuePathProperty, "Value");
        cb.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, new Binding("Condition") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        cb.SetValue(UIElement.IsEnabledProperty, enabled);
        cb.SetValue(FrameworkElement.MinHeightProperty, 26.0);
        cb.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
        return new DataTemplate { VisualTree = cb };
    }

    public static TextBlock MakeBadge(string text, string bgKey = "BrandBlueSoftBrush", string fgKey = "NavyBrush")
    {
        var _ = bgKey;
        return new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = PartyDialogHelpers.BrushRes(fgKey),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public static Border WrapBadge(TextBlock tb, string bgKey = "BrandBlueSoftBrush", string borderKey = "BorderStrongBrush") => new()
    {
        Background = PartyDialogHelpers.BrushRes(bgKey),
        BorderBrush = PartyDialogHelpers.BrushRes(borderKey),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(10, 4, 10, 4),
        VerticalAlignment = VerticalAlignment.Center,
        Child = tb,
    };

    public static StackPanel MakeSummaryRow(string label, TextBlock valueBlock, bool bold = false)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
        sp.Children.Add(new TextBlock
        {
            Text = label,
            Width = 155,
            FontSize = bold ? 12.5 : 11.5,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = bold ? PartyDialogHelpers.BrushRes("NavyBrush") : PartyDialogHelpers.BrushRes("TextLightBrush"),
        });
        valueBlock.FontSize = bold ? 13 : 11.5;
        valueBlock.FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold;
        valueBlock.Foreground = bold ? PartyDialogHelpers.BrushRes("BrandBlueBrush") : Brushes.Black;
        sp.Children.Add(valueBlock);
        return sp;
    }

    public static void SetJalaliBoxes(DateTime dt, TextBox y, TextBox m, TextBox d)
    {
        var (jy, jm, jd) = PersianCalendarHelper.ToJalali(dt);
        y.Text = jy.ToString("0000");
        m.Text = jm.ToString("00");
        d.Text = jd.ToString("00");
    }
}

public sealed class ReturnSettlementRowVm
{
    public ReturnSettlementMethod Method { get; set; } = ReturnSettlementMethod.Credit;
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public string TreasuryAccountName { get; set; } = "—";
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public DateTime? CheckDueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }

    public string MethodLabel => ReturnHelper.SettlementMethodLabel(Method);
    public string AmountText => PersianNumberHelper.FormatMoney(Amount);
    public string DetailText
    {
        get
        {
            if (Method == ReturnSettlementMethod.Credit) return "اصلاح مانده طرف حساب";
            if (Method == ReturnSettlementMethod.Check)
            {
                var due = CheckDueDate.HasValue ? PartyDialogHelpers.FormatJalali(CheckDueDate.Value) : "";
                return string.Join(" | ", new[]
                {
                    string.IsNullOrWhiteSpace(CheckNumber) ? "" : $"چک: {CheckNumber}",
                    string.IsNullOrWhiteSpace(BankName) ? "" : BankName,
                    string.IsNullOrWhiteSpace(due) ? "" : $"سررسید: {due}",
                }.Where(x => !string.IsNullOrEmpty(x)));
            }
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(TreasuryAccountName) && TreasuryAccountName != "—") parts.Add(TreasuryAccountName);
            if (!string.IsNullOrWhiteSpace(ReferenceNumber)) parts.Add($"پیگیری: {ReferenceNumber}");
            return parts.Count == 0 ? "—" : string.Join(" | ", parts);
        }
    }
}

internal sealed class ReturnSettlementEditor
{
    private readonly List<TreasuryAccount> _treasury;
    private readonly ObservableCollection<ReturnSettlementRowVm> _rows = new();
    private readonly Func<decimal> _getTotal;
    private readonly Action<string> _showErr;
    private readonly Action _clearErr;
    private readonly bool _readOnly;

    private readonly ComboBox _methodBox = new() { MinHeight = 29, Width = 165, ItemsSource = ReturnDialogUi.Methods, DisplayMemberPath = "Label" };
    private readonly TextBox _amountBox = new() { MinHeight = 29, Width = 130, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _treasuryBox = new() { MinHeight = 29, Width = 160, DisplayMemberPath = "Name" };
    private readonly TextBox _checkNumBox = new() { MinHeight = 29, Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _bankNameBox = new() { MinHeight = 29, Width = 115 };
    private readonly TextBox _dueY = new(), _dueM = new(), _dueD = new();
    private readonly TextBox _refBox = new() { MinHeight = 29, Width = 115, TextAlignment = TextAlignment.Center };
    private readonly TextBox _descBox = new() { MinHeight = 29, Width = 175 };
    private readonly StackPanel _treasuryHost = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly StackPanel _checkHost = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly StackPanel _refHost = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly DataGrid _grid = new() { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, Height = 120 };
    private readonly TextBlock _statusText = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };

    public ReturnSettlementEditor(
        List<TreasuryAccount> treasury,
        Func<decimal> getTotal,
        Action<string> showErr,
        Action clearErr,
        bool readOnly)
    {
        _treasury = treasury;
        _getTotal = getTotal;
        _showErr = showErr;
        _clearErr = clearErr;
        _readOnly = readOnly;

        _treasuryBox.ItemsSource = treasury;
        if (treasury.Count > 0) _treasuryBox.SelectedIndex = 0;
        _methodBox.SelectedIndex = 0;
        _methodBox.SelectionChanged += (_, _) => UpdateFieldVisibility();
        ReturnDialogUi.SetJalaliBoxes(DateTime.Today.AddDays(30), _dueY, _dueM, _dueD);
        UpdateFieldVisibility();
    }

    public UIElement BuildCard(string title)
    {
        var card = PartyDialogHelpers.MakeCard();
        var stack = new StackPanel();

        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, Foreground = PartyDialogHelpers.BrushRes("NavyBrush"), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_statusText, 1);
        topRow.Children.Add(_statusText);
        stack.Children.Add(topRow);

        if (!_readOnly)
        {
            var controls = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            controls.Children.Add(new TextBlock { Text = "روش:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            controls.Children.Add(_methodBox);
            controls.Children.Add(new TextBlock { Text = "مبلغ:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) });
            controls.Children.Add(_amountBox);

            var fillBtn = new Button { Content = "باقی‌مانده", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
            fillBtn.Click += (_, _) =>
            {
                var rem = Math.Max(0m, _getTotal() - _rows.Sum(r => r.Amount));
                _amountBox.Text = rem.ToString("0");
            };
            controls.Children.Add(fillBtn);

            _treasuryHost.Children.Add(new TextBlock { Text = "حساب:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            _treasuryHost.Children.Add(_treasuryBox);
            controls.Children.Add(_treasuryHost);

            _refHost.Children.Add(new TextBlock { Text = "شماره پیگیری:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            _refHost.Children.Add(_refBox);
            controls.Children.Add(_refHost);

            _checkHost.Children.Add(new TextBlock { Text = "شماره چک:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            _checkHost.Children.Add(_checkNumBox);
            _checkHost.Children.Add(new TextBlock { Text = "بانک:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) });
            _checkHost.Children.Add(_bankNameBox);
            _checkHost.Children.Add(new TextBlock { Text = "سررسید:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) });
            _checkHost.Children.Add(PartyDialogHelpers.MakeJalaliDatePanel(_dueY, _dueM, _dueD));
            controls.Children.Add(_checkHost);

            controls.Children.Add(new TextBlock { Text = "شرح:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) });
            controls.Children.Add(_descBox);

            var addBtn = new Button { Content = "+ افزودن تسویه", MinHeight = 29, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(8, 2, 0, 2) };
            addBtn.Click += (_, _) => OnAdd();
            controls.Children.Add(addBtn);

            stack.Children.Add(controls);
        }

        _grid.Columns.Add(new DataGridTextColumn { Header = "روش تسویه", Binding = new Binding("MethodLabel"), Width = new DataGridLength(150) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "مبلغ (ریال)", Binding = new Binding("AmountText"), Width = new DataGridLength(125) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "جزئیات حساب / چک", Binding = new Binding("DetailText"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "شرح", Binding = new Binding("Description"), Width = new DataGridLength(180) });
        _grid.ItemsSource = _rows;
        stack.Children.Add(_grid);

        if (!_readOnly)
        {
            var act = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            var autoCredit = new Button { Content = "تسویه کامل با اعتبار / اصلاح مانده", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 26, Margin = new Thickness(0, 0, 8, 0) };
            autoCredit.Click += (_, _) =>
            {
                _rows.Clear();
                var total = _getTotal();
                if (total > 0m)
                {
                    _rows.Add(new ReturnSettlementRowVm { Method = ReturnSettlementMethod.Credit, Amount = total });
                }
                RefreshStatus();
            };
            var remBtn = new Button { Content = "حذف ردیف تسویه", Style = PartyDialogHelpers.StyleRes("DangerButton"), MinHeight = 26 };
            remBtn.Click += (_, _) =>
            {
                if (_grid.SelectedItem is ReturnSettlementRowVm sel)
                {
                    _rows.Remove(sel);
                    RefreshStatus();
                }
            };
            act.Children.Add(autoCredit);
            act.Children.Add(remBtn);
            stack.Children.Add(act);
        }

        card.Child = stack;
        RefreshStatus();
        return card;
    }

    public void LoadFromSales(IEnumerable<SalesReturnSettlement> items)
    {
        _rows.Clear();
        foreach (var s in items)
        {
            _rows.Add(new ReturnSettlementRowVm
            {
                Method = s.Method,
                Amount = s.Amount,
                TreasuryAccountId = s.TreasuryAccountId,
                TreasuryAccountName = s.TreasuryAccount?.Name ?? (_treasury.FirstOrDefault(t => t.Id == s.TreasuryAccountId)?.Name ?? "—"),
                CheckNumber = s.CheckNumber,
                BankName = s.BankName,
                CheckDueDate = s.CheckDueDate,
                ReferenceNumber = s.ReferenceNumber,
                Description = s.Description,
            });
        }
        RefreshStatus();
    }

    public void LoadFromPurchase(IEnumerable<PurchaseReturnSettlement> items)
    {
        _rows.Clear();
        foreach (var s in items)
        {
            _rows.Add(new ReturnSettlementRowVm
            {
                Method = s.Method,
                Amount = s.Amount,
                TreasuryAccountId = s.TreasuryAccountId,
                TreasuryAccountName = s.TreasuryAccount?.Name ?? (_treasury.FirstOrDefault(t => t.Id == s.TreasuryAccountId)?.Name ?? "—"),
                CheckNumber = s.CheckNumber,
                BankName = s.BankName,
                CheckDueDate = s.CheckDueDate,
                ReferenceNumber = s.ReferenceNumber,
                Description = s.Description,
            });
        }
        RefreshStatus();
    }

    public List<ReturnSettlementInput> BuildInputsOrAutoCredit(decimal total)
    {
        if (_rows.Count == 0)
        {
            return total > 0m
                ? new List<ReturnSettlementInput> { new(ReturnSettlementMethod.Credit, total) }
                : new List<ReturnSettlementInput>();
        }
        return _rows.Select(r => new ReturnSettlementInput(
            r.Method, r.Amount, r.TreasuryAccountId, r.CheckNumber, r.BankName, r.CheckDueDate, r.ReferenceNumber, r.Description)).ToList();
    }

    public bool HasExplicitRows => _rows.Count > 0;
    public decimal Sum => _rows.Sum(r => r.Amount);

    public void RefreshStatus()
    {
        var total = _getTotal();
        var sum = _rows.Sum(r => r.Amount);
        var diff = total - sum;
        if (_rows.Count == 0)
        {
            _statusText.Text = total > 0m
                ? $"تسویه پیش‌فرض هنگام ثبت: اعتبار / اصلاح مانده ({PersianNumberHelper.FormatMoneyRial(total)})"
                : "مبلغ برگشتی صفر است";
            _statusText.Foreground = PartyDialogHelpers.BrushRes("TextLightBrush");
        }
        else if (diff == 0m)
        {
            _statusText.Text = $"جمع تسویه‌ها: {PersianNumberHelper.FormatMoneyRial(sum)} — تراز است ✓";
            _statusText.Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D));
        }
        else if (diff > 0m)
        {
            _statusText.Text = $"جمع تسویه‌ها: {PersianNumberHelper.FormatMoneyRial(sum)} | باقی‌مانده: {PersianNumberHelper.FormatMoneyRial(diff)}";
            _statusText.Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        }
        else
        {
            _statusText.Text = $"جمع تسویه‌ها از مبلغ کل بیشتر است ({PersianNumberHelper.FormatMoneyRial(-diff)})";
            _statusText.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C));
        }
    }

    private void UpdateFieldVisibility()
    {
        var method = (_methodBox.SelectedItem as SettlementMethodChoice)?.Value ?? ReturnSettlementMethod.Credit;
        var isTreasury = method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer;
        var isCheck = method == ReturnSettlementMethod.Check;
        _treasuryHost.Visibility = isTreasury ? Visibility.Visible : Visibility.Collapsed;
        _refHost.Visibility = isTreasury ? Visibility.Visible : Visibility.Collapsed;
        _checkHost.Visibility = isCheck ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnAdd()
    {
        _clearErr();
        var method = (_methodBox.SelectedItem as SettlementMethodChoice)?.Value ?? ReturnSettlementMethod.Credit;
        if (!InputValidation.TryParsePositiveDecimal(_amountBox.Text, out var amount))
        {
            _showErr("مبلغ تسویه باید عدد مثبت باشد.");
            return;
        }
        amount = AccountingEngine.Round(amount);

        int? treasuryId = null;
        string treasuryName = "—";
        string? checkNum = null, bankName = null, refNum = null;
        DateTime? dueDate = null;

        if (method is ReturnSettlementMethod.Cash or ReturnSettlementMethod.Pos or ReturnSettlementMethod.BankTransfer)
        {
            if (_treasuryBox.SelectedItem is not TreasuryAccount acc)
            {
                _showErr("یک حساب صندوق یا بانک انتخاب کنید.");
                return;
            }
            treasuryId = acc.Id;
            treasuryName = acc.Name;
            refNum = string.IsNullOrWhiteSpace(_refBox.Text) ? null : _refBox.Text.Trim();
        }
        else if (method == ReturnSettlementMethod.Check)
        {
            checkNum = InputValidation.NormalizeDigits(_checkNumBox.Text).Trim();
            if (string.IsNullOrWhiteSpace(checkNum))
            {
                _showErr("شماره چک الزامی است.");
                return;
            }
            bankName = string.IsNullOrWhiteSpace(_bankNameBox.Text) ? null : _bankNameBox.Text.Trim();
            if (!InputValidation.TryParseJalaliDate(_dueY.Text, _dueM.Text, _dueD.Text, out var dt))
            {
                _showErr("تاریخ سررسید چک نامعتبر است.");
                return;
            }
            dueDate = dt;
        }

        _rows.Add(new ReturnSettlementRowVm
        {
            Method = method,
            Amount = amount,
            TreasuryAccountId = treasuryId,
            TreasuryAccountName = treasuryName,
            CheckNumber = checkNum,
            BankName = bankName,
            CheckDueDate = dueDate,
            ReferenceNumber = refNum,
            Description = string.IsNullOrWhiteSpace(_descBox.Text) ? null : _descBox.Text.Trim(),
        });
        _amountBox.Clear();
        _checkNumBox.Clear();
        _bankNameBox.Clear();
        _refBox.Clear();
        _descBox.Clear();
        RefreshStatus();
    }
}

public sealed class SalesReturnLineVm : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private decimal _returnQty;
    private decimal _unitPrice;
    private decimal _discountPercent;
    private decimal _discountAmount;
    private ReturnItemCondition _condition = ReturnItemCondition.Healthy;
    private string _description = "";

    public SalesReturnLineVm(Action onChanged) => _onChanged = onChanged;

    public int SalesInvoiceLineId { get; init; }
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public string? ProductBarcode { get; init; }
    public string UnitName { get; init; } = "عدد";
    public decimal SoldQuantity { get; init; }
    public decimal PreviouslyReturnedQuantity { get; init; }
    public decimal RemainingQuantity { get; init; }
    public decimal UnitCost { get; init; }

    public string SoldText => PersianNumberHelper.FormatMoney(SoldQuantity);
    public string PrevReturnedText => PersianNumberHelper.FormatMoney(PreviouslyReturnedQuantity);
    public string RemainingText => PersianNumberHelper.FormatMoney(RemainingQuantity);
    public string UnitCostText => PersianNumberHelper.FormatMoney(UnitCost);

    public decimal ReturnQuantity
    {
        get => _returnQty;
        set
        {
            if (value < 0m) value = 0m;
            if (_returnQty == value) return;
            _returnQty = value;
            RecalcDiscountFromPercentIfNeeded();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReturnQtyText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string ReturnQtyText
    {
        get => _returnQty == 0m ? "" : _returnQty.ToString("0.###");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { ReturnQuantity = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var q))
            {
                ReturnQuantity = q > RemainingQuantity ? RemainingQuantity : q;
            }
        }
    }

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            if (value < 0m) value = 0m;
            if (_unitPrice == value) return;
            _unitPrice = value;
            RecalcDiscountFromPercentIfNeeded();
            OnPropertyChanged();
            OnPropertyChanged(nameof(UnitPriceText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string UnitPriceText
    {
        get => _unitPrice.ToString("0");
        set { if (InputValidation.TryParseNonNegativeDecimal(value, true, out var p)) UnitPrice = p; }
    }

    public decimal DiscountPercent
    {
        get => _discountPercent;
        set
        {
            value = Math.Clamp(value, 0m, 100m);
            if (_discountPercent == value) return;
            _discountPercent = value;
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * _discountPercent / 100m);
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiscountPercentText));
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string DiscountPercentText
    {
        get => _discountPercent == 0m ? "" : _discountPercent.ToString("0.##");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { DiscountPercent = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var p)) DiscountPercent = p;
        }
    }

    public decimal DiscountAmount
    {
        get => _discountAmount;
        set
        {
            var max = _returnQty * _unitPrice;
            if (value < 0m) value = 0m;
            if (max > 0m && value > max) value = max;
            if (_discountAmount == value) return;
            _discountAmount = value;
            _discountPercent = 0m;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiscountAmountText));
            OnPropertyChanged(nameof(DiscountPercent));
            OnPropertyChanged(nameof(DiscountPercentText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string DiscountAmountText
    {
        get => _discountAmount == 0m ? "" : _discountAmount.ToString("0");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { DiscountAmount = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var a)) DiscountAmount = a;
        }
    }

    public ReturnItemCondition Condition
    {
        get => _condition;
        set { if (_condition == value) return; _condition = value; OnPropertyChanged(); _onChanged(); }
    }

    public string Description
    {
        get => _description;
        set { if (_description == value) return; _description = value; OnPropertyChanged(); }
    }

    public decimal GrossTotal => _returnQty * _unitPrice;
    public decimal LineTotal => Math.Max(0m, GrossTotal - _discountAmount);
    public string LineTotalText => PersianNumberHelper.FormatMoney(LineTotal);

    public void SetOriginalDiscountRatio(decimal origLineQty, decimal origDiscPct, decimal origDiscAmt)
    {
        if (origDiscPct > 0m)
        {
            _discountPercent = origDiscPct;
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * origDiscPct / 100m);
        }
        else if (origLineQty > 0m && origDiscAmt > 0m)
        {
            _discountPercent = 0m;
            _discountAmount = AccountingEngine.Round(origDiscAmt * (_returnQty / origLineQty));
        }
        OnPropertyChanged(nameof(DiscountPercent));
        OnPropertyChanged(nameof(DiscountPercentText));
        OnPropertyChanged(nameof(DiscountAmount));
        OnPropertyChanged(nameof(DiscountAmountText));
        OnPropertyChanged(nameof(LineTotal));
        OnPropertyChanged(nameof(LineTotalText));
    }

    private void RecalcDiscountFromPercentIfNeeded()
    {
        if (_discountPercent > 0m)
        {
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * _discountPercent / 100m);
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
        }
        else if (_discountAmount > _returnQty * _unitPrice)
        {
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice);
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class SalesReturnDialog : Window
{
    private readonly int? _editingId;
    private readonly bool _readOnly;
    private readonly Func<int, List<SalesInvoice>> _getInvoicesForCustomer;
    private readonly Func<int, int?, SalesInvoiceReturnContext> _getInvoiceContext;
    private readonly ObservableCollection<SalesReturnLineVm> _lines = new();
    private readonly ReturnSettlementEditor _settlementEditor;

    private readonly ComboBox _customerBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBlock _customerBalanceText = ReturnDialogUi.MakeBadge("مانده مشتری: —");
    private readonly ComboBox _invoiceBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBox _dateY = new(), _dateM = new(), _dateD = new();
    private readonly ComboBox _warehouseBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBox _reasonBox = new() { MinHeight = 31, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _notesBox = new() { MinHeight = 44, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 4, 8, 4) };
    private readonly TextBox _itemSearchBox = new() { MinHeight = 29, Width = 240, Padding = new Thickness(8, 2, 8, 2) };
    private readonly DataGrid _linesGrid = new() { AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column, MinHeight = 195, MaxHeight = 280 };

    private readonly TextBox _invDiscPctBox = new() { MinHeight = 28, Width = 68, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _invDiscAmtBox = new() { MinHeight = 28, Width = 120, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _taxRateBox = new() { MinHeight = 28, Width = 68, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _shippingBox = new() { MinHeight = 28, Width = 120, TextAlignment = TextAlignment.Center, Text = "0" };

    private readonly TextBlock _sumGrossText = new();
    private readonly TextBlock _sumLineDiscText = new();
    private readonly TextBlock _sumInvDiscText = new();
    private readonly TextBlock _sumTaxText = new();
    private readonly TextBlock _sumShipText = new();
    private readonly TextBlock _sumTotalText = new();
    private readonly TextBlock _scrapNoticeText = new() { FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09)), Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    private SalesInvoiceReturnContext? _ctx;
    private bool _suppressRecalc;

    public int CustomerId { get; private set; }
    public int SalesInvoiceId { get; private set; }
    public int WarehouseId { get; private set; }
    public DateTime ReturnDate { get; private set; }
    public string Reason { get; private set; } = "";
    public string? Notes { get; private set; }
    public decimal InvoiceDiscountPercent { get; private set; }
    public decimal InvoiceDiscountAmount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal ShippingRefund { get; private set; }
    public List<SalesReturnLineInput> Items { get; private set; } = new();
    public List<ReturnSettlementInput> Settlements { get; private set; } = new();
    public bool ConfirmImmediately { get; private set; }

    public SalesReturnDialog(
        List<Customer> customers,
        List<Warehouse> warehouses,
        List<TreasuryAccount> treasuryAccounts,
        Func<int, List<SalesInvoice>> getInvoicesForCustomer,
        Func<int, int?, SalesInvoiceReturnContext> getInvoiceContext,
        SalesReturn? existing = null,
        bool readOnly = false,
        int? initialCustomerId = null,
        int? initialSalesInvoiceId = null)
    {
        _editingId = existing?.Id;
        _readOnly = readOnly;
        _getInvoicesForCustomer = getInvoicesForCustomer;
        _getInvoiceContext = getInvoiceContext;
        _settlementEditor = new ReturnSettlementEditor(treasuryAccounts, ComputeCurrentTotal, ShowErr, HideErr, readOnly);

        var title = existing is null
            ? "ثبت برگشت از فروش جدید | NovinBin"
            : readOnly
                ? $"مشاهده برگشت از فروش #{PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())} | NovinBin"
                : $"ویرایش برگشت از فروش #{PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())} | NovinBin";
        PartyDialogHelpers.InitWindow(this, title, 1140, 770, 960, 640);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var subtitle = existing is null
            ? "انتخاب مشتری و فاکتور فروش مرجع، کنترل دقیق مقدار باقی‌مانده، تفکیک کالای سالم/معیوب/ضایعاتی و تسویه ترکیبی"
            : $"وضعیت: {ReturnHelper.StatusLabel(existing.Status)}  |  فاکتور فروش مرجع: #{PersianNumberHelper.ToPersianDigits((existing.SalesInvoice?.InvoiceNumber ?? 0).ToString())}";
        var header = PartyDialogHelpers.MakeHeader(
            existing is null ? "برگشت از فروش جدید" : $"برگشت از فروش شماره {PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())}",
            subtitle);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(14, 10, 14, 10) };
        var body = new StackPanel();
        body.Children.Add(BuildHeaderCard(customers, warehouses, existing));
        body.Children.Add(BuildItemsCard());
        body.Children.Add(BuildTotalsCard());
        body.Children.Add(_settlementEditor.BuildCard("تسویه / استرداد وجه به مشتری (ترکیبی یا اعتبار حساب)"));
        scroll.Content = body;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = BuildFooterElement();
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        ReturnDialogUi.SetJalaliBoxes(existing?.Date ?? DateTime.Today, _dateY, _dateM, _dateD);
        _reasonBox.Text = existing?.Reason ?? "مرجوعی کالا توسط مشتری";
        _notesBox.Text = existing?.Notes ?? "";

        if (existing is not null)
        {
            LoadExisting(existing);
        }
        else if (initialCustomerId.HasValue && _customerBox.ItemsSource is IEnumerable<ReturnPartyOption> initCustOpts)
        {
            var matchCust = initCustOpts.FirstOrDefault(x => x.Id == initialCustomerId.Value);
            if (matchCust is not null)
                _customerBox.SelectedItem = matchCust;
            else if (_customerBox.Items.Count > 0)
                _customerBox.SelectedIndex = 0;

            if (initialSalesInvoiceId.HasValue && _invoiceBox.ItemsSource is IEnumerable<ReturnInvoiceOption> initInvOpts)
            {
                var matchInv = initInvOpts.FirstOrDefault(x => x.InvoiceId == initialSalesInvoiceId.Value);
                if (matchInv is not null) _invoiceBox.SelectedItem = matchInv;
            }
        }
        else if (_customerBox.Items.Count > 0)
        {
            _customerBox.SelectedIndex = 0;
        }
        RecalcTotals();
    }

    private Border BuildHeaderCard(List<Customer> customers, List<Warehouse> warehouses, SalesReturn? existing)
    {
        var card = PartyDialogHelpers.MakeCard();
        var stack = new StackPanel();

        var r1 = new Grid();
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var custOpts = customers.Select(c => new ReturnPartyOption(c.Id, $"{c.Code} — {c.Name}{(c.IsActive ? "" : " (غیرفعال)")}")).ToList();
        _customerBox.ItemsSource = custOpts;
        _customerBox.IsEnabled = existing is null && !_readOnly;
        _customerBox.SelectionChanged += (_, _) => OnCustomerChanged();
        PartyDialogHelpers.AddLabeled(r1, 0, "مشتری *", _customerBox);

        _invoiceBox.IsEnabled = existing is null && !_readOnly;
        _invoiceBox.SelectionChanged += (_, _) => OnInvoiceChanged();
        PartyDialogHelpers.AddLabeled(r1, 2, "فاکتور فروش مرجع (تأییدشده) *", _invoiceBox);

        PartyDialogHelpers.AddLabeled(r1, 4, "تاریخ برگشت (شمسی) *", PartyDialogHelpers.MakeJalaliDatePanel(_dateY, _dateM, _dateD));
        _dateY.IsReadOnly = _dateM.IsReadOnly = _dateD.IsReadOnly = _readOnly;
        stack.Children.Add(r1);

        var r2 = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var whOpts = warehouses.Where(w => w.IsActive || (existing is not null && w.Id == existing.WarehouseId))
            .Select(w => new ReturnWarehouseOption(w.Id, $"{w.Code} — {w.Name}", w.IsScrapWarehouse)).ToList();
        _warehouseBox.ItemsSource = whOpts;
        _warehouseBox.IsEnabled = !_readOnly;
        var defaultWh = existing is not null
            ? whOpts.FirstOrDefault(w => w.WarehouseId == existing.WarehouseId)
            : whOpts.FirstOrDefault(w => !w.IsScrap) ?? whOpts.FirstOrDefault();
        _warehouseBox.SelectedItem = defaultWh;
        PartyDialogHelpers.AddLabeled(r2, 0, "انبار مقصد (کالاهای سالم) *", _warehouseBox);

        _reasonBox.IsReadOnly = _readOnly;
        PartyDialogHelpers.AddLabeled(r2, 2, "دلیل برگشت *", _reasonBox);

        var balWrap = ReturnDialogUi.WrapBadge(_customerBalanceText);
        balWrap.Margin = new Thickness(0, 18, 0, 0);
        Grid.SetColumn(balWrap, 4);
        r2.Children.Add(balWrap);
        stack.Children.Add(r2);

        var r3 = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _notesBox.IsReadOnly = _readOnly;
        PartyDialogHelpers.AddLabeled(r3, 0, "توضیحات تکمیلی", _notesBox);
        stack.Children.Add(r3);

        card.Child = stack;
        return card;
    }

    private Border BuildItemsCard()
    {
        var card = PartyDialogHelpers.MakeCard();
        var stack = new StackPanel();

        var bar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = "اقلام قابل برگشت از فاکتور مرجع", FontWeight = FontWeights.Bold, Foreground = PartyDialogHelpers.BrushRes("NavyBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
        left.Children.Add(new TextBlock { Text = "جست‌وجو / بارکد:", FontSize = 11.5, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _itemSearchBox.ToolTip = "نام، کد یا بارکد کالا (با Enter تعداد برگشتی ۱ عدد افزوده می‌شود)";
        _itemSearchBox.TextChanged += (_, _) => ApplyItemsFilter();
        _itemSearchBox.KeyDown += OnItemSearchKeyDown;
        left.Children.Add(_itemSearchBox);
        bar.Children.Add(left);

        if (!_readOnly)
        {
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var fullBtn = new Button { Content = "برگشت کامل باقی‌مانده", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0) };
            fullBtn.Click += (_, _) => OnFillFullReturn();
            var clearBtn = new Button { Content = "صفر کردن مقادیر", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Padding = new Thickness(10, 2, 10, 2) };
            clearBtn.Click += (_, _) => { foreach (var l in _lines) l.ReturnQuantity = 0m; RecalcTotals(); };
            btns.Children.Add(fullBtn);
            btns.Children.Add(clearBtn);
            Grid.SetColumn(btns, 1);
            bar.Children.Add(btns);
        }
        stack.Children.Add(bar);

        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "کد", Binding = new Binding("ProductCode"), Width = new DataGridLength(72), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "نام کالا", Binding = new Binding("ProductName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 140, IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "فروخته‌شده", Binding = new Binding("SoldText"), Width = new DataGridLength(68), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "برگشتی قبلی", Binding = new Binding("PrevReturnedText"), Width = new DataGridLength(70), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "باقی‌مانده", Binding = new Binding("RemainingText"), Width = new DataGridLength(68), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تعداد برگشتی", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("ReturnQtyText", _readOnly), Width = new DataGridLength(78) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "قیمت واحد", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("UnitPriceText", _readOnly), Width = new DataGridLength(96) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تخفیف٪", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("DiscountPercentText", _readOnly), Width = new DataGridLength(60) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تخفیف مبلغی", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("DiscountAmountText", _readOnly), Width = new DataGridLength(88) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "وضعیت کالا", CellTemplate = ReturnDialogUi.ConditionComboTemplate(!_readOnly), Width = new DataGridLength(96) });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "بهای تمام‌شده", Binding = new Binding("UnitCostText"), Width = new DataGridLength(84), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "جمع خالص", Binding = new Binding("LineTotalText"), Width = new DataGridLength(96), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "توضیح", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("Description", _readOnly, TextAlignment.Right), Width = new DataGridLength(110) });
        _linesGrid.ItemsSource = _lines;
        stack.Children.Add(_linesGrid);
        stack.Children.Add(_scrapNoticeText);

        card.Child = stack;
        return card;
    }

    private Border BuildTotalsCard()
    {
        var card = PartyDialogHelpers.MakeCard();
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var inputs = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        _invDiscPctBox.IsReadOnly = _invDiscAmtBox.IsReadOnly = _taxRateBox.IsReadOnly = _shippingBox.IsReadOnly = _readOnly;
        _invDiscPctBox.TextChanged += (_, _) => { if (!_suppressRecalc) { _invDiscAmtBox.Text = "0"; RecalcTotals(); } };
        _invDiscAmtBox.TextChanged += (_, _) => { if (!_suppressRecalc) { _invDiscPctBox.Text = "0"; RecalcTotals(); } };
        _taxRateBox.TextChanged += (_, _) => { if (!_suppressRecalc) RecalcTotals(); };
        _shippingBox.TextChanged += (_, _) => { if (!_suppressRecalc) RecalcTotals(); };

        inputs.Children.Add(MakeInlineField("تخفیف کل (٪):", _invDiscPctBox));
        inputs.Children.Add(MakeInlineField("تخفیف کل (ریال):", _invDiscAmtBox));
        inputs.Children.Add(MakeInlineField("نرخ مالیات (٪):", _taxRateBox));
        inputs.Children.Add(MakeInlineField("برگشت هزینه حمل:", _shippingBox));

        if (!_readOnly)
        {
            var prorateBtn = new Button { Content = "تسهیم خودکار تخفیف و حمل فاکتور", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Margin = new Thickness(0, 8, 0, 0) };
            prorateBtn.Click += (_, _) => ApplyProratedInvoiceAdjustments();
            inputs.Children.Add(prorateBtn);
        }
        g.Children.Add(inputs);

        var summary = new StackPanel();
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("جمع ناخالص اقلام:", _sumGrossText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("تخفیف ردیف‌ها:", _sumLineDiscText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("تخفیف کلی برگشتی:", _sumInvDiscText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("مالیات بر ارزش افزوده:", _sumTaxText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("برگشت هزینه حمل:", _sumShipText));
        summary.Children.Add(new Border { Height = 1, Background = PartyDialogHelpers.BrushRes("BorderBrush"), Margin = new Thickness(0, 4, 0, 4) });
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("مبلغ نهایی برگشتی:", _sumTotalText, bold: true));
        Grid.SetColumn(summary, 2);
        g.Children.Add(summary);

        card.Child = g;
        return card;
    }

    private UIElement BuildFooterElement()
    {
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = PartyDialogHelpers.BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _errText.VerticalAlignment = VerticalAlignment.Center;
        _errText.Margin = new Thickness(0, 0, 12, 0);
        g.Children.Add(_errText);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        if (!_readOnly)
        {
            var draftBtn = new Button { Content = "ذخیره پیش‌نویس", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinWidth = 128, Margin = new Thickness(0, 0, 8, 0) };
            draftBtn.Click += (_, _) => OnSubmit(confirmImmediately: false);
            var confirmBtn = new Button { Content = "ثبت و تأیید قطعی", MinWidth = 148, Margin = new Thickness(0, 0, 8, 0) };
            confirmBtn.Click += (_, _) => OnSubmit(confirmImmediately: true);
            actions.Children.Add(draftBtn);
            actions.Children.Add(confirmBtn);
        }
        var closeBtn = new Button { Content = _readOnly ? "بستن" : "انصراف", IsCancel = true, Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinWidth = 90 };
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        g.Children.Add(actions);
        footer.Child = g;
        return footer;
    }

    private static StackPanel MakeInlineField(string label, Control box)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 2, 12, 6) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush"), Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(box);
        return sp;
    }

    private void OnCustomerChanged()
    {
        if (_customerBox.SelectedItem is not ReturnPartyOption opt) return;
        _ctx = null;
        _lines.Clear();
        var invoices = _getInvoicesForCustomer(opt.Id);
        var opts = invoices.Select(i => new ReturnInvoiceOption(
            i.Id,
            $"فاکتور #{PersianNumberHelper.ToPersianDigits(i.InvoiceNumber.ToString())} — {PartyDialogHelpers.FormatJalali(i.Date)} — {PersianNumberHelper.FormatMoneyRial(i.Total)}")).ToList();
        _invoiceBox.ItemsSource = opts;
        if (opts.Count > 0)
            _invoiceBox.SelectedIndex = 0;
        else
            _customerBalanceText.Text = "فاکتور فروش تأییدشده‌ای یافت نشد";
        RecalcTotals();
    }

    private void OnInvoiceChanged()
    {
        if (_invoiceBox.SelectedItem is not ReturnInvoiceOption opt) return;
        LoadInvoiceContext(opt.InvoiceId);
    }

    private void LoadInvoiceContext(int invoiceId)
    {
        _ctx = _getInvoiceContext(invoiceId, _editingId);
        _customerBalanceText.Text = $"مانده مشتری: {_ctx.CustomerBalanceText}";
        _lines.Clear();
        foreach (var l in _ctx.Lines)
        {
            _lines.Add(new SalesReturnLineVm(RecalcTotals)
            {
                SalesInvoiceLineId = l.SalesInvoiceLineId,
                ProductId = l.ProductId,
                ProductCode = l.ProductCode,
                ProductName = l.ProductName,
                ProductBarcode = l.ProductBarcode,
                UnitName = l.UnitName,
                SoldQuantity = l.SoldQuantity,
                PreviouslyReturnedQuantity = l.PreviouslyReturnedQuantity,
                RemainingQuantity = l.RemainingReturnableQuantity,
                UnitCost = l.UnitCost,
                UnitPrice = l.UnitPrice,
            });
        }
        _suppressRecalc = true;
        try
        {
            _taxRateBox.Text = _ctx.Invoice.TaxRate.ToString("0.##");
            _invDiscPctBox.Text = "0";
            _invDiscAmtBox.Text = "0";
            _shippingBox.Text = "0";
        }
        finally { _suppressRecalc = false; }
        ApplyItemsFilter();
        RecalcTotals();
    }

    private void LoadExisting(SalesReturn existing)
    {
        var custOpts = _customerBox.ItemsSource as IEnumerable<ReturnPartyOption>;
        _customerBox.SelectedItem = custOpts?.FirstOrDefault(x => x.Id == existing.CustomerId);
        if (_invoiceBox.ItemsSource is IEnumerable<ReturnInvoiceOption> invOpts)
        {
            var match = invOpts.FirstOrDefault(x => x.InvoiceId == existing.SalesInvoiceId);
            if (match is not null) _invoiceBox.SelectedItem = match;
        }
        if (_ctx is null) LoadInvoiceContext(existing.SalesInvoiceId);

        foreach (var row in _lines)
        {
            var saved = existing.Lines.FirstOrDefault(l =>
                (l.SalesInvoiceLineId.HasValue && l.SalesInvoiceLineId == row.SalesInvoiceLineId)
                || (!l.SalesInvoiceLineId.HasValue && l.ProductId == row.ProductId));
            if (saved is null) continue;
            row.ReturnQuantity = saved.Quantity;
            row.UnitPrice = saved.UnitPrice;
            if (saved.DiscountPercent > 0m) row.DiscountPercent = saved.DiscountPercent;
            else row.DiscountAmount = saved.DiscountAmount;
            row.Condition = saved.Condition;
            row.Description = saved.Description ?? "";
        }

        _suppressRecalc = true;
        try
        {
            _invDiscPctBox.Text = existing.DiscountPercent.ToString("0.##");
            _invDiscAmtBox.Text = existing.DiscountPercent > 0m ? "0" : existing.Discount.ToString("0");
            _taxRateBox.Text = existing.TaxRate.ToString("0.##");
            _shippingBox.Text = existing.ShippingRefund.ToString("0");
        }
        finally { _suppressRecalc = false; }

        _settlementEditor.LoadFromSales(existing.Settlements);
        RecalcTotals();
    }

    private void ApplyItemsFilter()
    {
        var q = InputValidation.NormalizeDigits(_itemSearchBox.Text).Trim();
        if (string.IsNullOrEmpty(q))
        {
            _linesGrid.ItemsSource = _lines;
            return;
        }
        _linesGrid.ItemsSource = _lines.Where(l =>
            l.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase)
            || l.ProductCode.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(l.ProductBarcode) && l.ProductBarcode.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private void OnItemSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _readOnly) return;
        var q = InputValidation.NormalizeDigits(_itemSearchBox.Text).Trim();
        if (string.IsNullOrEmpty(q)) return;
        var match = _lines.FirstOrDefault(l =>
            string.Equals(l.ProductBarcode, q, StringComparison.OrdinalIgnoreCase)
            || string.Equals(l.ProductCode, q, StringComparison.OrdinalIgnoreCase))
            ?? _lines.FirstOrDefault(l => l.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase));
        if (match is null) return;
        if (match.ReturnQuantity < match.RemainingQuantity)
        {
            match.ReturnQuantity = Math.Min(match.RemainingQuantity, match.ReturnQuantity + 1m);
            ApplyOriginalLineDiscount(match);
            _itemSearchBox.Clear();
            RecalcTotals();
        }
        else
        {
            ShowErr($"حداکثر مقدار قابل برگشت برای «{match.ProductName}» انتخاب شده است.");
        }
    }

    private void OnFillFullReturn()
    {
        if (_ctx is null) return;
        foreach (var l in _lines)
        {
            l.ReturnQuantity = l.RemainingQuantity;
            ApplyOriginalLineDiscount(l);
        }
        ApplyProratedInvoiceAdjustments();
        RecalcTotals();
    }

    private void ApplyOriginalLineDiscount(SalesReturnLineVm row)
    {
        var orig = _ctx?.Lines.FirstOrDefault(x => x.SalesInvoiceLineId == row.SalesInvoiceLineId);
        if (orig is not null)
            row.SetOriginalDiscountRatio(orig.SoldQuantity, orig.DiscountPercent, orig.DiscountAmount);
    }

    private void ApplyProratedInvoiceAdjustments()
    {
        if (_ctx is null || _ctx.OriginalSubTotalAfterLineDiscounts <= 0m) return;
        var returnedSub = _lines.Sum(l => l.LineTotal);
        var ratio = Math.Min(1m, returnedSub / _ctx.OriginalSubTotalAfterLineDiscounts);
        _suppressRecalc = true;
        try
        {
            _invDiscPctBox.Text = "0";
            _invDiscAmtBox.Text = Math.Min(_ctx.RemainingInvoiceDiscount, AccountingEngine.Round(_ctx.Invoice.Discount * ratio)).ToString("0");
            _shippingBox.Text = Math.Min(_ctx.RemainingShipping, AccountingEngine.Round(_ctx.Invoice.ShippingCost * ratio)).ToString("0");
        }
        finally { _suppressRecalc = false; }
        RecalcTotals();
    }

    private decimal ComputeCurrentTotal()
    {
        var subAfter = _lines.Sum(l => l.LineTotal);
        InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var pct);
        InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var amt);
        InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate);
        InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var ship);
        var effDisc = pct > 0m && amt == 0m ? AccountingEngine.Round(subAfter * pct / 100m) : AccountingEngine.Round(amt);
        if (effDisc > subAfter) effDisc = subAfter;
        var net = subAfter - effDisc;
        var tax = AccountingEngine.Round(net * taxRate / 100m);
        return net + tax + AccountingEngine.Round(ship);
    }

    private void RecalcTotals()
    {
        if (_suppressRecalc) return;
        var gross = _lines.Sum(l => l.GrossTotal);
        var lineDisc = _lines.Sum(l => l.DiscountAmount);
        var subAfter = _lines.Sum(l => l.LineTotal);
        InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var pct);
        InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var amt);
        InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate);
        InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var ship);
        var effDisc = pct > 0m && amt == 0m ? AccountingEngine.Round(subAfter * pct / 100m) : AccountingEngine.Round(amt);
        var net = Math.Max(0m, subAfter - effDisc);
        var tax = AccountingEngine.Round(net * taxRate / 100m);
        var total = net + tax + AccountingEngine.Round(ship);

        _sumGrossText.Text = PersianNumberHelper.FormatMoneyRial(gross);
        _sumLineDiscText.Text = PersianNumberHelper.FormatMoneyRial(lineDisc);
        _sumInvDiscText.Text = PersianNumberHelper.FormatMoneyRial(effDisc);
        _sumTaxText.Text = PersianNumberHelper.FormatMoneyRial(tax);
        _sumShipText.Text = PersianNumberHelper.FormatMoneyRial(ship);
        _sumTotalText.Text = PersianNumberHelper.FormatMoneyRial(total);

        var scrapCount = _lines.Count(l => l.ReturnQuantity > 0m && l.Condition != ReturnItemCondition.Healthy);
        _scrapNoticeText.Text = scrapCount > 0
            ? $"توجه: {PersianNumberHelper.ToPersianDigits(scrapCount.ToString())} ردیف معیوب/ضایعاتی به انبار مجزای ضایعات منتقل می‌شوند و به موجودی قابل فروش اضافه نخواهند شد."
            : "";

        _settlementEditor.RefreshStatus();
    }

    private void OnSubmit(bool confirmImmediately)
    {
        HideErr();
        if (_customerBox.SelectedItem is not ReturnPartyOption custOpt) { ShowErr("مشتری را انتخاب کنید."); return; }
        if (_invoiceBox.SelectedItem is not ReturnInvoiceOption invOpt) { ShowErr("فاکتور فروش مرجع را انتخاب کنید."); return; }
        if (_warehouseBox.SelectedItem is not ReturnWarehouseOption whOpt) { ShowErr("انبار مقصد را انتخاب کنید."); return; }
        if (!InputValidation.TryParseJalaliDate(_dateY.Text, _dateM.Text, _dateD.Text, out var dt)) { ShowErr("تاریخ برگشت نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var invDiscPct) || invDiscPct > 100m) { ShowErr("درصد تخفیف کل نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var invDiscAmt)) { ShowErr("مبلغ تخفیف کل نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate) || taxRate > 100m) { ShowErr("نرخ مالیات نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var shipRefund)) { ShowErr("مبلغ برگشت هزینه حمل نامعتبر است."); return; }

        var chosen = _lines.Where(l => l.ReturnQuantity > 0m).ToList();
        if (chosen.Count == 0) { ShowErr("حداقل یک کالا با تعداد برگشتی بیشتر از صفر وارد کنید."); return; }
        foreach (var l in chosen)
        {
            if (l.ReturnQuantity > l.RemainingQuantity)
            {
                ShowErr($"تعداد برگشتی کالای «{l.ProductName}» بیشتر از مقدار باقی‌مانده قابل برگشت است.");
                return;
            }
        }

        var total = ComputeCurrentTotal();
        if (_settlementEditor.HasExplicitRows && _settlementEditor.Sum != total)
        {
            ShowErr($"جمع روش‌های تسویه ({PersianNumberHelper.FormatMoneyRial(_settlementEditor.Sum)}) با مبلغ نهایی برگشتی ({PersianNumberHelper.FormatMoneyRial(total)}) برابر نیست.");
            return;
        }

        CustomerId = custOpt.Id;
        SalesInvoiceId = invOpt.InvoiceId;
        WarehouseId = whOpt.WarehouseId;
        ReturnDate = dt;
        Reason = string.IsNullOrWhiteSpace(_reasonBox.Text) ? "برگشت از فروش" : _reasonBox.Text.Trim();
        Notes = string.IsNullOrWhiteSpace(_notesBox.Text) ? null : _notesBox.Text.Trim();
        InvoiceDiscountPercent = invDiscPct;
        InvoiceDiscountAmount = invDiscPct > 0m ? 0m : invDiscAmt;
        TaxRate = taxRate;
        ShippingRefund = shipRefund;
        Items = chosen.Select(l => new SalesReturnLineInput(
            l.SalesInvoiceLineId,
            l.ProductId,
            l.ReturnQuantity,
            l.UnitPrice,
            l.DiscountPercent,
            l.DiscountPercent > 0m ? 0m : l.DiscountAmount,
            l.Condition,
            l.Condition == ReturnItemCondition.Healthy ? whOpt.WarehouseId : null,
            string.IsNullOrWhiteSpace(l.Description) ? null : l.Description.Trim())).ToList();
        Settlements = _settlementEditor.BuildInputsOrAutoCredit(total);
        ConfirmImmediately = confirmImmediately;
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }
    private void HideErr() { _errText.Text = ""; _errText.Visibility = Visibility.Collapsed; }
}

public sealed class PurchaseReturnLineVm : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private decimal _returnQty;
    private decimal _unitPrice;
    private decimal _discountPercent;
    private decimal _discountAmount;
    private ReturnItemCondition _condition = ReturnItemCondition.Healthy;
    private string _description = "";

    public PurchaseReturnLineVm(Action onChanged) => _onChanged = onChanged;

    public int PurchaseInvoiceLineId { get; init; }
    public int ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public string? ProductBarcode { get; init; }
    public string UnitName { get; init; } = "عدد";
    public decimal PurchasedQuantity { get; init; }
    public decimal PreviouslyReturnedQuantity { get; init; }
    public decimal RemainingQuantity { get; init; }
    public decimal CurrentStock { get; init; }
    public bool TrackInventory { get; init; } = true;

    public string PurchasedText => PersianNumberHelper.FormatMoney(PurchasedQuantity);
    public string PrevReturnedText => PersianNumberHelper.FormatMoney(PreviouslyReturnedQuantity);
    public string RemainingText => PersianNumberHelper.FormatMoney(RemainingQuantity);
    public string CurrentStockText => TrackInventory ? PersianNumberHelper.FormatMoney(CurrentStock) : "نامحدود";

    public decimal ReturnQuantity
    {
        get => _returnQty;
        set
        {
            if (value < 0m) value = 0m;
            if (_returnQty == value) return;
            _returnQty = value;
            RecalcDiscount();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReturnQtyText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string ReturnQtyText
    {
        get => _returnQty == 0m ? "" : _returnQty.ToString("0.###");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { ReturnQuantity = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var q))
                ReturnQuantity = q > RemainingQuantity ? RemainingQuantity : q;
        }
    }

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            if (value < 0m) value = 0m;
            if (_unitPrice == value) return;
            _unitPrice = value;
            RecalcDiscount();
            OnPropertyChanged();
            OnPropertyChanged(nameof(UnitPriceText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string UnitPriceText
    {
        get => _unitPrice.ToString("0");
        set { if (InputValidation.TryParseNonNegativeDecimal(value, true, out var p)) UnitPrice = p; }
    }

    public decimal DiscountPercent
    {
        get => _discountPercent;
        set
        {
            value = Math.Clamp(value, 0m, 100m);
            if (_discountPercent == value) return;
            _discountPercent = value;
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * _discountPercent / 100m);
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiscountPercentText));
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string DiscountPercentText
    {
        get => _discountPercent == 0m ? "" : _discountPercent.ToString("0.##");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { DiscountPercent = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var p)) DiscountPercent = p;
        }
    }

    public decimal DiscountAmount
    {
        get => _discountAmount;
        set
        {
            var max = _returnQty * _unitPrice;
            if (value < 0m) value = 0m;
            if (max > 0m && value > max) value = max;
            if (_discountAmount == value) return;
            _discountAmount = value;
            _discountPercent = 0m;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiscountAmountText));
            OnPropertyChanged(nameof(DiscountPercent));
            OnPropertyChanged(nameof(DiscountPercentText));
            OnPropertyChanged(nameof(LineTotal));
            OnPropertyChanged(nameof(LineTotalText));
            _onChanged();
        }
    }

    public string DiscountAmountText
    {
        get => _discountAmount == 0m ? "" : _discountAmount.ToString("0");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { DiscountAmount = 0m; return; }
            if (InputValidation.TryParseNonNegativeDecimal(value, true, out var a)) DiscountAmount = a;
        }
    }

    public ReturnItemCondition Condition
    {
        get => _condition;
        set { if (_condition == value) return; _condition = value; OnPropertyChanged(); }
    }

    public string Description
    {
        get => _description;
        set { if (_description == value) return; _description = value; OnPropertyChanged(); }
    }

    public decimal GrossTotal => _returnQty * _unitPrice;
    public decimal LineTotal => Math.Max(0m, GrossTotal - _discountAmount);
    public string LineTotalText => PersianNumberHelper.FormatMoney(LineTotal);

    public void SetOriginalDiscountRatio(decimal origLineQty, decimal origDiscPct, decimal origDiscAmt)
    {
        if (origDiscPct > 0m)
        {
            _discountPercent = origDiscPct;
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * origDiscPct / 100m);
        }
        else if (origLineQty > 0m && origDiscAmt > 0m)
        {
            _discountPercent = 0m;
            _discountAmount = AccountingEngine.Round(origDiscAmt * (_returnQty / origLineQty));
        }
        OnPropertyChanged(nameof(DiscountPercent));
        OnPropertyChanged(nameof(DiscountPercentText));
        OnPropertyChanged(nameof(DiscountAmount));
        OnPropertyChanged(nameof(DiscountAmountText));
        OnPropertyChanged(nameof(LineTotal));
        OnPropertyChanged(nameof(LineTotalText));
    }

    private void RecalcDiscount()
    {
        if (_discountPercent > 0m)
        {
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice * _discountPercent / 100m);
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
        }
        else if (_discountAmount > _returnQty * _unitPrice)
        {
            _discountAmount = AccountingEngine.Round(_returnQty * _unitPrice);
            OnPropertyChanged(nameof(DiscountAmount));
            OnPropertyChanged(nameof(DiscountAmountText));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class PurchaseReturnDialog : Window
{
    private readonly int? _editingId;
    private readonly bool _readOnly;
    private readonly Func<int, List<PurchaseInvoice>> _getInvoicesForSupplier;
    private readonly Func<int, int?, PurchaseInvoiceReturnContext> _getInvoiceContext;
    private readonly ObservableCollection<PurchaseReturnLineVm> _lines = new();
    private readonly ReturnSettlementEditor _settlementEditor;

    private readonly ComboBox _supplierBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBlock _supplierBalanceText = ReturnDialogUi.MakeBadge("مانده تأمین‌کننده: —");
    private readonly ComboBox _invoiceBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBox _dateY = new(), _dateM = new(), _dateD = new();
    private readonly ComboBox _warehouseBox = new() { MinHeight = 31, DisplayMemberPath = "Label" };
    private readonly TextBox _reasonBox = new() { MinHeight = 31, Padding = new Thickness(8, 3, 8, 3) };
    private readonly TextBox _notesBox = new() { MinHeight = 44, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(8, 4, 8, 4) };
    private readonly TextBox _itemSearchBox = new() { MinHeight = 29, Width = 240, Padding = new Thickness(8, 2, 8, 2) };
    private readonly DataGrid _linesGrid = new() { AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column, MinHeight = 195, MaxHeight = 280 };

    private readonly TextBox _invDiscPctBox = new() { MinHeight = 28, Width = 68, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _invDiscAmtBox = new() { MinHeight = 28, Width = 120, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _taxRateBox = new() { MinHeight = 28, Width = 68, TextAlignment = TextAlignment.Center, Text = "0" };
    private readonly TextBox _shippingBox = new() { MinHeight = 28, Width = 120, TextAlignment = TextAlignment.Center, Text = "0" };

    private readonly TextBlock _sumGrossText = new();
    private readonly TextBlock _sumLineDiscText = new();
    private readonly TextBlock _sumInvDiscText = new();
    private readonly TextBlock _sumTaxText = new();
    private readonly TextBlock _sumShipText = new();
    private readonly TextBlock _sumTotalText = new();
    private readonly TextBlock _errText = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)), FontSize = 12, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    private PurchaseInvoiceReturnContext? _ctx;
    private bool _suppressRecalc;

    public int SupplierId { get; private set; }
    public int PurchaseInvoiceId { get; private set; }
    public int WarehouseId { get; private set; }
    public DateTime ReturnDate { get; private set; }
    public string Reason { get; private set; } = "";
    public string? Notes { get; private set; }
    public decimal InvoiceDiscountPercent { get; private set; }
    public decimal InvoiceDiscountAmount { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal ShippingRefund { get; private set; }
    public List<PurchaseReturnLineInput> Items { get; private set; } = new();
    public List<ReturnSettlementInput> Settlements { get; private set; } = new();
    public bool ConfirmImmediately { get; private set; }

    public PurchaseReturnDialog(
        List<Supplier> suppliers,
        List<Warehouse> warehouses,
        List<TreasuryAccount> treasuryAccounts,
        Func<int, List<PurchaseInvoice>> getInvoicesForSupplier,
        Func<int, int?, PurchaseInvoiceReturnContext> getInvoiceContext,
        PurchaseReturn? existing = null,
        bool readOnly = false,
        int? initialSupplierId = null,
        int? initialPurchaseInvoiceId = null)
    {
        _editingId = existing?.Id;
        _readOnly = readOnly;
        _getInvoicesForSupplier = getInvoicesForSupplier;
        _getInvoiceContext = getInvoiceContext;
        _settlementEditor = new ReturnSettlementEditor(treasuryAccounts, ComputeCurrentTotal, ShowErr, HideErr, readOnly);

        var title = existing is null
            ? "ثبت برگشت از خرید جدید | NovinBin"
            : readOnly
                ? $"مشاهده برگشت از خرید #{PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())} | NovinBin"
                : $"ویرایش برگشت از خرید #{PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())} | NovinBin";
        PartyDialogHelpers.InitWindow(this, title, 1140, 770, 960, 640);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var subtitle = existing is null
            ? "انتخاب تأمین‌کننده و فاکتور خرید مرجع، کنترل موجودی انبار و مقدار باقی‌مانده قابل برگشت، و تسویه ترکیبی"
            : $"وضعیت: {ReturnHelper.StatusLabel(existing.Status)}  |  فاکتور خرید مرجع: #{PersianNumberHelper.ToPersianDigits((existing.PurchaseInvoice?.InvoiceNumber ?? 0).ToString())}";
        var header = PartyDialogHelpers.MakeHeader(
            existing is null ? "برگشت از خرید جدید" : $"برگشت از خرید شماره {PersianNumberHelper.ToPersianDigits(existing.ReturnNumber.ToString())}",
            subtitle);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(14, 10, 14, 10) };
        var body = new StackPanel();
        body.Children.Add(BuildHeaderCard(suppliers, warehouses, existing));
        body.Children.Add(BuildItemsCard());
        body.Children.Add(BuildTotalsCard());
        body.Children.Add(_settlementEditor.BuildCard("دریافت / کاهش بدهی از تأمین‌کننده (ترکیبی یا اعتبار حساب)"));
        scroll.Content = body;
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = BuildFooter();
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        ReturnDialogUi.SetJalaliBoxes(existing?.Date ?? DateTime.Today, _dateY, _dateM, _dateD);
        _reasonBox.Text = existing?.Reason ?? "مرجوعی کالا به تأمین‌کننده";
        _notesBox.Text = existing?.Notes ?? "";

        if (existing is not null)
        {
            LoadExisting(existing);
        }
        else if (initialSupplierId.HasValue && _supplierBox.ItemsSource is IEnumerable<ReturnPartyOption> initSupOpts)
        {
            var matchSup = initSupOpts.FirstOrDefault(x => x.Id == initialSupplierId.Value);
            if (matchSup is not null)
                _supplierBox.SelectedItem = matchSup;
            else if (_supplierBox.Items.Count > 0)
                _supplierBox.SelectedIndex = 0;

            if (initialPurchaseInvoiceId.HasValue && _invoiceBox.ItemsSource is IEnumerable<ReturnInvoiceOption> initInvOpts)
            {
                var matchInv = initInvOpts.FirstOrDefault(x => x.InvoiceId == initialPurchaseInvoiceId.Value);
                if (matchInv is not null) _invoiceBox.SelectedItem = matchInv;
            }
        }
        else if (_supplierBox.Items.Count > 0)
        {
            _supplierBox.SelectedIndex = 0;
        }
        RecalcTotals();
    }

    private Border BuildHeaderCard(List<Supplier> suppliers, List<Warehouse> warehouses, PurchaseReturn? existing)
    {
        var card = PartyDialogHelpers.MakeCard();
        var stack = new StackPanel();

        var r1 = new Grid();
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var supOpts = suppliers.Select(s => new ReturnPartyOption(s.Id, $"{s.Code} — {s.Name}{(s.IsActive ? "" : " (غیرفعال)")}")).ToList();
        _supplierBox.ItemsSource = supOpts;
        _supplierBox.IsEnabled = existing is null && !_readOnly;
        _supplierBox.SelectionChanged += (_, _) => OnSupplierChanged();
        PartyDialogHelpers.AddLabeled(r1, 0, "تأمین‌کننده *", _supplierBox);

        _invoiceBox.IsEnabled = existing is null && !_readOnly;
        _invoiceBox.SelectionChanged += (_, _) => OnInvoiceChanged();
        PartyDialogHelpers.AddLabeled(r1, 2, "فاکتور خرید مرجع (تأییدشده) *", _invoiceBox);

        PartyDialogHelpers.AddLabeled(r1, 4, "تاریخ برگشت (شمسی) *", PartyDialogHelpers.MakeJalaliDatePanel(_dateY, _dateM, _dateD));
        _dateY.IsReadOnly = _dateM.IsReadOnly = _dateD.IsReadOnly = _readOnly;
        stack.Children.Add(r1);

        var r2 = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        r2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var whOpts = warehouses.Where(w => w.IsActive || (existing is not null && w.Id == existing.WarehouseId))
            .Select(w => new ReturnWarehouseOption(w.Id, $"{w.Code} — {w.Name}", w.IsScrapWarehouse)).ToList();
        _warehouseBox.ItemsSource = whOpts;
        _warehouseBox.IsEnabled = !_readOnly;
        var defaultWh = existing is not null
            ? whOpts.FirstOrDefault(w => w.WarehouseId == existing.WarehouseId)
            : whOpts.FirstOrDefault(w => !w.IsScrap) ?? whOpts.FirstOrDefault();
        _warehouseBox.SelectedItem = defaultWh;
        PartyDialogHelpers.AddLabeled(r2, 0, "انبار مبدأ *", _warehouseBox);

        _reasonBox.IsReadOnly = _readOnly;
        PartyDialogHelpers.AddLabeled(r2, 2, "دلیل برگشت *", _reasonBox);

        var balWrap = ReturnDialogUi.WrapBadge(_supplierBalanceText);
        balWrap.Margin = new Thickness(0, 18, 0, 0);
        Grid.SetColumn(balWrap, 4);
        r2.Children.Add(balWrap);
        stack.Children.Add(r2);

        var r3 = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _notesBox.IsReadOnly = _readOnly;
        PartyDialogHelpers.AddLabeled(r3, 0, "توضیحات تکمیلی", _notesBox);
        stack.Children.Add(r3);

        card.Child = stack;
        return card;
    }

    private Border BuildItemsCard()
    {
        var card = PartyDialogHelpers.MakeCard();
        var stack = new StackPanel();

        var bar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = "اقلام قابل برگشت از فاکتور خرید مرجع", FontWeight = FontWeights.Bold, Foreground = PartyDialogHelpers.BrushRes("NavyBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
        left.Children.Add(new TextBlock { Text = "جست‌وجو / بارکد:", FontSize = 11.5, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _itemSearchBox.ToolTip = "نام، کد یا بارکد کالا (با Enter تعداد برگشتی ۱ عدد افزوده می‌شود)";
        _itemSearchBox.TextChanged += (_, _) => ApplyItemsFilter();
        _itemSearchBox.KeyDown += OnItemSearchKeyDown;
        left.Children.Add(_itemSearchBox);
        bar.Children.Add(left);

        if (!_readOnly)
        {
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var fullBtn = new Button { Content = "برگشت کامل باقی‌مانده", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0) };
            fullBtn.Click += (_, _) => OnFillFullReturn();
            var clearBtn = new Button { Content = "صفر کردن مقادیر", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Padding = new Thickness(10, 2, 10, 2) };
            clearBtn.Click += (_, _) => { foreach (var l in _lines) l.ReturnQuantity = 0m; RecalcTotals(); };
            btns.Children.Add(fullBtn);
            btns.Children.Add(clearBtn);
            Grid.SetColumn(btns, 1);
            bar.Children.Add(btns);
        }
        stack.Children.Add(bar);

        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "کد", Binding = new Binding("ProductCode"), Width = new DataGridLength(72), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "نام کالا", Binding = new Binding("ProductName"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 140, IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "خریده‌شده", Binding = new Binding("PurchasedText"), Width = new DataGridLength(68), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "برگشتی قبلی", Binding = new Binding("PrevReturnedText"), Width = new DataGridLength(70), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "باقی‌مانده", Binding = new Binding("RemainingText"), Width = new DataGridLength(68), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "موجودی فعلی", Binding = new Binding("CurrentStockText"), Width = new DataGridLength(74), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تعداد برگشتی", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("ReturnQtyText", _readOnly), Width = new DataGridLength(78) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "قیمت خرید", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("UnitPriceText", _readOnly), Width = new DataGridLength(96) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تخفیف٪", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("DiscountPercentText", _readOnly), Width = new DataGridLength(60) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "تخفیف مبلغی", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("DiscountAmountText", _readOnly), Width = new DataGridLength(88) });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "وضعیت کالا", CellTemplate = ReturnDialogUi.ConditionComboTemplate(!_readOnly), Width = new DataGridLength(96) });
        _linesGrid.Columns.Add(new DataGridTextColumn { Header = "جمع خالص", Binding = new Binding("LineTotalText"), Width = new DataGridLength(96), IsReadOnly = true });
        _linesGrid.Columns.Add(new DataGridTemplateColumn { Header = "توضیح", CellTemplate = ReturnDialogUi.TextBoxCellTemplate("Description", _readOnly, TextAlignment.Right), Width = new DataGridLength(110) });
        _linesGrid.ItemsSource = _lines;
        stack.Children.Add(_linesGrid);

        card.Child = stack;
        return card;
    }

    private Border BuildTotalsCard()
    {
        var card = PartyDialogHelpers.MakeCard();
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var inputs = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        _invDiscPctBox.IsReadOnly = _invDiscAmtBox.IsReadOnly = _taxRateBox.IsReadOnly = _shippingBox.IsReadOnly = _readOnly;
        _invDiscPctBox.TextChanged += (_, _) => { if (!_suppressRecalc) { _invDiscAmtBox.Text = "0"; RecalcTotals(); } };
        _invDiscAmtBox.TextChanged += (_, _) => { if (!_suppressRecalc) { _invDiscPctBox.Text = "0"; RecalcTotals(); } };
        _taxRateBox.TextChanged += (_, _) => { if (!_suppressRecalc) RecalcTotals(); };
        _shippingBox.TextChanged += (_, _) => { if (!_suppressRecalc) RecalcTotals(); };

        inputs.Children.Add(MakeInlineField("تخفیف کل (٪):", _invDiscPctBox));
        inputs.Children.Add(MakeInlineField("تخفیف کل (ریال):", _invDiscAmtBox));
        inputs.Children.Add(MakeInlineField("نرخ مالیات (٪):", _taxRateBox));
        inputs.Children.Add(MakeInlineField("برگشت هزینه حمل:", _shippingBox));

        if (!_readOnly)
        {
            var prorateBtn = new Button { Content = "تسهیم خودکار تخفیف و حمل فاکتور", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinHeight = 28, Margin = new Thickness(0, 8, 0, 0) };
            prorateBtn.Click += (_, _) => ApplyProratedInvoiceAdjustments();
            inputs.Children.Add(prorateBtn);
        }
        g.Children.Add(inputs);

        var summary = new StackPanel();
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("جمع ناخالص اقلام:", _sumGrossText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("تخفیف ردیف‌ها:", _sumLineDiscText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("تخفیف کلی برگشتی:", _sumInvDiscText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("مالیات بر ارزش افزوده:", _sumTaxText));
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("برگشت هزینه حمل:", _sumShipText));
        summary.Children.Add(new Border { Height = 1, Background = PartyDialogHelpers.BrushRes("BorderBrush"), Margin = new Thickness(0, 4, 0, 4) });
        summary.Children.Add(ReturnDialogUi.MakeSummaryRow("مبلغ نهایی برگشتی:", _sumTotalText, bold: true));
        Grid.SetColumn(summary, 2);
        g.Children.Add(summary);

        card.Child = g;
        return card;
    }

    private Border BuildFooter()
    {
        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = PartyDialogHelpers.BrushRes("BorderBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _errText.VerticalAlignment = VerticalAlignment.Center;
        _errText.Margin = new Thickness(0, 0, 12, 0);
        g.Children.Add(_errText);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        if (!_readOnly)
        {
            var draftBtn = new Button { Content = "ذخیره پیش‌نویس", Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinWidth = 128, Margin = new Thickness(0, 0, 8, 0) };
            draftBtn.Click += (_, _) => OnSubmit(confirmImmediately: false);
            var confirmBtn = new Button { Content = "ثبت و تأیید قطعی", MinWidth = 148, Margin = new Thickness(0, 0, 8, 0) };
            confirmBtn.Click += (_, _) => OnSubmit(confirmImmediately: true);
            actions.Children.Add(draftBtn);
            actions.Children.Add(confirmBtn);
        }
        var closeBtn = new Button { Content = _readOnly ? "بستن" : "انصراف", IsCancel = true, Style = PartyDialogHelpers.StyleRes("SecondaryButton"), MinWidth = 90 };
        actions.Children.Add(closeBtn);
        Grid.SetColumn(actions, 1);
        g.Children.Add(actions);
        footer.Child = g;
        return footer;
    }

    private static StackPanel MakeInlineField(string label, Control box)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 2, 12, 6) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = PartyDialogHelpers.BrushRes("TextLightBrush"), Margin = new Thickness(0, 0, 0, 3) });
        sp.Children.Add(box);
        return sp;
    }

    private void OnSupplierChanged()
    {
        if (_supplierBox.SelectedItem is not ReturnPartyOption opt) return;
        _ctx = null;
        _lines.Clear();
        var invoices = _getInvoicesForSupplier(opt.Id);
        var opts = invoices.Select(i => new ReturnInvoiceOption(
            i.Id,
            $"فاکتور #{PersianNumberHelper.ToPersianDigits(i.InvoiceNumber.ToString())} — {PartyDialogHelpers.FormatJalali(i.Date)} — {PersianNumberHelper.FormatMoneyRial(i.Total)}")).ToList();
        _invoiceBox.ItemsSource = opts;
        if (opts.Count > 0)
            _invoiceBox.SelectedIndex = 0;
        else
            _supplierBalanceText.Text = "فاکتور خرید تأییدشده‌ای یافت نشد";
        RecalcTotals();
    }

    private void OnInvoiceChanged()
    {
        if (_invoiceBox.SelectedItem is not ReturnInvoiceOption opt) return;
        LoadInvoiceContext(opt.InvoiceId);
    }

    private void LoadInvoiceContext(int invoiceId)
    {
        _ctx = _getInvoiceContext(invoiceId, _editingId);
        _supplierBalanceText.Text = $"مانده تأمین‌کننده: {_ctx.SupplierBalanceText}";
        _lines.Clear();
        foreach (var l in _ctx.Lines)
        {
            _lines.Add(new PurchaseReturnLineVm(RecalcTotals)
            {
                PurchaseInvoiceLineId = l.PurchaseInvoiceLineId,
                ProductId = l.ProductId,
                ProductCode = l.ProductCode,
                ProductName = l.ProductName,
                ProductBarcode = l.ProductBarcode,
                UnitName = l.UnitName,
                PurchasedQuantity = l.PurchasedQuantity,
                PreviouslyReturnedQuantity = l.PreviouslyReturnedQuantity,
                RemainingQuantity = l.RemainingReturnableQuantity,
                CurrentStock = l.CurrentStock,
                TrackInventory = l.TrackInventory,
                UnitPrice = l.UnitPrice,
            });
        }
        _suppressRecalc = true;
        try
        {
            _taxRateBox.Text = _ctx.Invoice.TaxRate.ToString("0.##");
            _invDiscPctBox.Text = "0";
            _invDiscAmtBox.Text = "0";
            _shippingBox.Text = "0";
        }
        finally { _suppressRecalc = false; }
        ApplyItemsFilter();
        RecalcTotals();
    }

    private void LoadExisting(PurchaseReturn existing)
    {
        var supOpts = _supplierBox.ItemsSource as IEnumerable<ReturnPartyOption>;
        _supplierBox.SelectedItem = supOpts?.FirstOrDefault(x => x.Id == existing.SupplierId);
        if (_invoiceBox.ItemsSource is IEnumerable<ReturnInvoiceOption> invOpts)
        {
            var match = invOpts.FirstOrDefault(x => x.InvoiceId == existing.PurchaseInvoiceId);
            if (match is not null) _invoiceBox.SelectedItem = match;
        }
        if (_ctx is null) LoadInvoiceContext(existing.PurchaseInvoiceId);

        foreach (var row in _lines)
        {
            var saved = existing.Lines.FirstOrDefault(l =>
                (l.PurchaseInvoiceLineId.HasValue && l.PurchaseInvoiceLineId == row.PurchaseInvoiceLineId)
                || (!l.PurchaseInvoiceLineId.HasValue && l.ProductId == row.ProductId));
            if (saved is null) continue;
            row.ReturnQuantity = saved.Quantity;
            row.UnitPrice = saved.UnitPrice;
            if (saved.DiscountPercent > 0m) row.DiscountPercent = saved.DiscountPercent;
            else row.DiscountAmount = saved.DiscountAmount;
            row.Condition = saved.Condition;
            row.Description = saved.Description ?? "";
        }

        _suppressRecalc = true;
        try
        {
            _invDiscPctBox.Text = existing.DiscountPercent.ToString("0.##");
            _invDiscAmtBox.Text = existing.DiscountPercent > 0m ? "0" : existing.Discount.ToString("0");
            _taxRateBox.Text = existing.TaxRate.ToString("0.##");
            _shippingBox.Text = existing.ShippingRefund.ToString("0");
        }
        finally { _suppressRecalc = false; }

        _settlementEditor.LoadFromPurchase(existing.Settlements);
        RecalcTotals();
    }

    private void ApplyItemsFilter()
    {
        var q = InputValidation.NormalizeDigits(_itemSearchBox.Text).Trim();
        if (string.IsNullOrEmpty(q))
        {
            _linesGrid.ItemsSource = _lines;
            return;
        }
        _linesGrid.ItemsSource = _lines.Where(l =>
            l.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase)
            || l.ProductCode.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(l.ProductBarcode) && l.ProductBarcode.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private void OnItemSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _readOnly) return;
        var q = InputValidation.NormalizeDigits(_itemSearchBox.Text).Trim();
        if (string.IsNullOrEmpty(q)) return;
        var match = _lines.FirstOrDefault(l =>
            string.Equals(l.ProductBarcode, q, StringComparison.OrdinalIgnoreCase)
            || string.Equals(l.ProductCode, q, StringComparison.OrdinalIgnoreCase))
            ?? _lines.FirstOrDefault(l => l.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase));
        if (match is null) return;
        if (match.ReturnQuantity < match.RemainingQuantity)
        {
            match.ReturnQuantity = Math.Min(match.RemainingQuantity, match.ReturnQuantity + 1m);
            ApplyOriginalLineDiscount(match);
            _itemSearchBox.Clear();
            RecalcTotals();
        }
        else
        {
            ShowErr($"حداکثر مقدار قابل برگشت برای «{match.ProductName}» انتخاب شده است.");
        }
    }

    private void OnFillFullReturn()
    {
        if (_ctx is null) return;
        foreach (var l in _lines)
        {
            l.ReturnQuantity = l.RemainingQuantity;
            ApplyOriginalLineDiscount(l);
        }
        ApplyProratedInvoiceAdjustments();
        RecalcTotals();
    }

    private void ApplyOriginalLineDiscount(PurchaseReturnLineVm row)
    {
        var orig = _ctx?.Lines.FirstOrDefault(x => x.PurchaseInvoiceLineId == row.PurchaseInvoiceLineId);
        if (orig is not null)
            row.SetOriginalDiscountRatio(orig.PurchasedQuantity, orig.DiscountPercent, orig.DiscountAmount);
    }

    private void ApplyProratedInvoiceAdjustments()
    {
        if (_ctx is null || _ctx.OriginalSubTotalAfterLineDiscounts <= 0m) return;
        var returnedSub = _lines.Sum(l => l.LineTotal);
        var ratio = Math.Min(1m, returnedSub / _ctx.OriginalSubTotalAfterLineDiscounts);
        _suppressRecalc = true;
        try
        {
            _invDiscPctBox.Text = "0";
            _invDiscAmtBox.Text = Math.Min(_ctx.RemainingInvoiceDiscount, AccountingEngine.Round(_ctx.Invoice.Discount * ratio)).ToString("0");
            _shippingBox.Text = Math.Min(_ctx.RemainingShipping, AccountingEngine.Round(_ctx.Invoice.ShippingCost * ratio)).ToString("0");
        }
        finally { _suppressRecalc = false; }
        RecalcTotals();
    }

    private decimal ComputeCurrentTotal()
    {
        var subAfter = _lines.Sum(l => l.LineTotal);
        InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var pct);
        InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var amt);
        InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate);
        InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var ship);
        var effDisc = pct > 0m && amt == 0m ? AccountingEngine.Round(subAfter * pct / 100m) : AccountingEngine.Round(amt);
        if (effDisc > subAfter) effDisc = subAfter;
        var net = subAfter - effDisc;
        var tax = AccountingEngine.Round(net * taxRate / 100m);
        return net + tax + AccountingEngine.Round(ship);
    }

    private void RecalcTotals()
    {
        if (_suppressRecalc) return;
        var gross = _lines.Sum(l => l.GrossTotal);
        var lineDisc = _lines.Sum(l => l.DiscountAmount);
        var subAfter = _lines.Sum(l => l.LineTotal);
        InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var pct);
        InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var amt);
        InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate);
        InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var ship);
        var effDisc = pct > 0m && amt == 0m ? AccountingEngine.Round(subAfter * pct / 100m) : AccountingEngine.Round(amt);
        var net = Math.Max(0m, subAfter - effDisc);
        var tax = AccountingEngine.Round(net * taxRate / 100m);
        var total = net + tax + AccountingEngine.Round(ship);

        _sumGrossText.Text = PersianNumberHelper.FormatMoneyRial(gross);
        _sumLineDiscText.Text = PersianNumberHelper.FormatMoneyRial(lineDisc);
        _sumInvDiscText.Text = PersianNumberHelper.FormatMoneyRial(effDisc);
        _sumTaxText.Text = PersianNumberHelper.FormatMoneyRial(tax);
        _sumShipText.Text = PersianNumberHelper.FormatMoneyRial(ship);
        _sumTotalText.Text = PersianNumberHelper.FormatMoneyRial(total);
        _settlementEditor.RefreshStatus();
    }

    private void OnSubmit(bool confirmImmediately)
    {
        HideErr();
        if (_supplierBox.SelectedItem is not ReturnPartyOption supOpt) { ShowErr("تأمین‌کننده را انتخاب کنید."); return; }
        if (_invoiceBox.SelectedItem is not ReturnInvoiceOption invOpt) { ShowErr("فاکتور خرید مرجع را انتخاب کنید."); return; }
        if (_warehouseBox.SelectedItem is not ReturnWarehouseOption whOpt) { ShowErr("انبار مبدأ را انتخاب کنید."); return; }
        if (!InputValidation.TryParseJalaliDate(_dateY.Text, _dateM.Text, _dateD.Text, out var dt)) { ShowErr("تاریخ برگشت نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_invDiscPctBox.Text, true, out var invDiscPct) || invDiscPct > 100m) { ShowErr("درصد تخفیف کل نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_invDiscAmtBox.Text, true, out var invDiscAmt)) { ShowErr("مبلغ تخفیف کل نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_taxRateBox.Text, true, out var taxRate) || taxRate > 100m) { ShowErr("نرخ مالیات نامعتبر است."); return; }
        if (!InputValidation.TryParseNonNegativeDecimal(_shippingBox.Text, true, out var shipRefund)) { ShowErr("مبلغ برگشت هزینه حمل نامعتبر است."); return; }

        var chosen = _lines.Where(l => l.ReturnQuantity > 0m).ToList();
        if (chosen.Count == 0) { ShowErr("حداقل یک کالا با تعداد برگشتی بیشتر از صفر وارد کنید."); return; }
        foreach (var l in chosen)
        {
            if (l.ReturnQuantity > l.RemainingQuantity)
            {
                ShowErr($"تعداد برگشتی کالای «{l.ProductName}» بیشتر از مقدار باقی‌مانده قابل برگشت است.");
                return;
            }
            if (l.TrackInventory && l.ReturnQuantity > l.CurrentStock)
            {
                ShowErr($"موجودی فعلی کالای «{l.ProductName}» ({PersianNumberHelper.FormatMoney(l.CurrentStock)}) کمتر از مقدار برگشتی است.");
                return;
            }
        }

        var total = ComputeCurrentTotal();
        if (_settlementEditor.HasExplicitRows && _settlementEditor.Sum != total)
        {
            ShowErr($"جمع روش‌های تسویه ({PersianNumberHelper.FormatMoneyRial(_settlementEditor.Sum)}) با مبلغ نهایی برگشتی ({PersianNumberHelper.FormatMoneyRial(total)}) برابر نیست.");
            return;
        }

        SupplierId = supOpt.Id;
        PurchaseInvoiceId = invOpt.InvoiceId;
        WarehouseId = whOpt.WarehouseId;
        ReturnDate = dt;
        Reason = string.IsNullOrWhiteSpace(_reasonBox.Text) ? "برگشت از خرید" : _reasonBox.Text.Trim();
        Notes = string.IsNullOrWhiteSpace(_notesBox.Text) ? null : _notesBox.Text.Trim();
        InvoiceDiscountPercent = invDiscPct;
        InvoiceDiscountAmount = invDiscPct > 0m ? 0m : invDiscAmt;
        TaxRate = taxRate;
        ShippingRefund = shipRefund;
        Items = chosen.Select(l => new PurchaseReturnLineInput(
            l.PurchaseInvoiceLineId,
            l.ProductId,
            l.ReturnQuantity,
            l.UnitPrice,
            l.DiscountPercent,
            l.DiscountPercent > 0m ? 0m : l.DiscountAmount,
            l.Condition,
            string.IsNullOrWhiteSpace(l.Description) ? null : l.Description.Trim())).ToList();
        Settlements = _settlementEditor.BuildInputsOrAutoCredit(total);
        ConfirmImmediately = confirmImmediately;
        DialogResult = true;
    }

    private void ShowErr(string msg) { _errText.Text = msg; _errText.Visibility = Visibility.Visible; }
    private void HideErr() { _errText.Text = ""; _errText.Visibility = Visibility.Collapsed; }
}
