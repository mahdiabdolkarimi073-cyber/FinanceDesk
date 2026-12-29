using System.Windows;
using System.Windows.Controls;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

// Reusable simple input window built from code (fields constructed dynamically).
public partial class SimpleInputWindow : Window
{
    private readonly List<FrameworkElement> _controls = new();

    public SimpleInputWindow(string title)
    {
        InitializeComponent();
        HeaderTitle.Text = title;
    }

    public SimpleInputWindow AddTextBox(string label, string defaultValue = "")
    {
        var tb = new TextBox { Text = defaultValue };
        return Add(label, tb);
    }

    public SimpleInputWindow AddDecimal(string label, string defaultValue = "0")
    {
        var tb = new TextBox { Text = defaultValue };
        return Add(label, tb);
    }

    public SimpleInputWindow AddDate(string label)
    {
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var y = new TextBox { Width = 60, Text = today.Year.ToString() };
        var m = new TextBox { Width = 40, Text = today.Month.ToString() };
        var d = new TextBox { Width = 40, Text = today.Day.ToString() };
        panel.Children.Add(y);
        panel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        panel.Children.Add(m);
        panel.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
        panel.Children.Add(d);
        var wrapper = new StackPanel();
        wrapper.Children.Add(panel);
        return Add(label, wrapper);
    }

    public SimpleInputWindow AddCombo(string label, IReadOnlyList<string> items, int selectedIndex = 0)
    {
        var cb = new ComboBox { ItemsSource = items, SelectedIndex = items.Count > 0 ? selectedIndex : -1 };
        return Add(label, cb);
    }

    public SimpleInputWindow Add<T>(string label, T control) where T : FrameworkElement
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("FormLabel") });
        panel.Children.Add(control);
        FieldsHost.Children.Add(panel);
        _controls.Add(panel);
        return this;
    }

    public string Text(int index) => (_controls[index] is StackPanel p && p.Children[1] is TextBox tb) ? tb.Text : "";

    protected bool TryGetJalaliDate(int index, out DateTime date)
    {
        date = default;
        if (index < 0 || index >= _controls.Count) return false;
        var panel = (StackPanel)_controls[index];
        var wrapper = (StackPanel)panel.Children[1];
        var stack = wrapper.Children[0] is StackPanel inner ? inner : wrapper;
        if (stack.Children.Count < 5
            || stack.Children[0] is not TextBox yBox
            || stack.Children[2] is not TextBox mBox
            || stack.Children[4] is not TextBox dBox)
            return false;

        return InputValidation.TryParseJalaliDate(yBox.Text, mBox.Text, dBox.Text, out date);
    }

    public DateTime GetJalaliDate(int index)
    {
        if (!TryGetJalaliDate(index, out var date))
            throw new InvalidOperationException("تاریخ نامعتبر است.");
        return date;
    }

    protected bool TryGetNonNegativeDecimal(int index, bool allowEmptyAsZero, out decimal value) =>
        InputValidation.TryParseNonNegativeDecimal(Text(index), allowEmptyAsZero, out value);

    protected bool TryGetPositiveDecimal(int index, out decimal value) =>
        InputValidation.TryParsePositiveDecimal(Text(index), out value);

    public decimal Decimal(int index) =>
        InputValidation.TryParseDecimal(Text(index), out var v) ? v : 0m;

    public int Int(int index) =>
        InputValidation.TryParseInt(Text(index), out var v) ? v : 0;

    public T Combo<T>(int index, IReadOnlyList<T> items) where T : class
    {
        var panel = (StackPanel)_controls[index];
        var cb = (ComboBox)panel.Children[1];
        if (cb.SelectedIndex < 0 || cb.SelectedIndex >= items.Count)
            throw new InvalidOperationException("یک گزینه معتبر انتخاب کنید.");
        return items[cb.SelectedIndex];
    }

    public int ComboIndex(int index)
    {
        var panel = (StackPanel)_controls[index];
        var cb = (ComboBox)panel.Children[1];
        return cb.SelectedIndex;
    }

    protected virtual string? ValidateInput() => null;

    protected virtual void CacheValues() { }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var error = ValidateInput();
        if (!string.IsNullOrEmpty(error))
        {
            MessageBox.Show(this, error, "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CacheValues();
        DialogResult = true;
    }
}
