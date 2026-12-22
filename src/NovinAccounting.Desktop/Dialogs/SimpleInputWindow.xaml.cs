using System.Windows;
using System.Windows.Controls;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

// Reusable simple input window built from code (fields constructed dynamically).
public partial class SimpleInputWindow : Window
{
    private readonly List<(string Label, Func<FrameworkElement> Control, Action<FrameworkElement> Read)> _fields = new();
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

    public DateTime GetJalaliDate(int index)
    {
        var panel = (StackPanel)_controls[index];
        var wrapper = (StackPanel)panel.Children[1];
        var stack = wrapper.Children[0] is StackPanel inner ? inner : wrapper;
        var y = NormalizeDigits(((TextBox)stack.Children[0]).Text);
        var m = NormalizeDigits(((TextBox)stack.Children[2]).Text);
        var d = NormalizeDigits(((TextBox)stack.Children[4]).Text);
        if (!int.TryParse(y, out var yy) || !int.TryParse(m, out var mm) || !int.TryParse(d, out var dd))
            throw new InvalidOperationException("تاریخ نامعتبر است.");
        return PersianCalendarHelper.ToGregorian(yy, mm, dd);
    }

    public decimal Decimal(int index)
    {
        var normalized = NormalizeDigits(Text(index)).Replace(",", "").Replace("،", "").Trim();
        return decimal.TryParse(normalized, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0m;
    }

    public int Int(int index)
    {
        var normalized = NormalizeDigits(Text(index)).Replace(",", "").Replace("،", "").Trim();
        return int.TryParse(normalized, out var v) ? v : 0;
    }

    private static string NormalizeDigits(string input) =>
        input.Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
             .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9');

    public T Combo<T>(int index, IReadOnlyList<T> items) where T : class
    {
        var panel = (StackPanel)_controls[index];
        var cb = (ComboBox)panel.Children[1];
        return items[cb.SelectedIndex];
    }

    public int ComboIndex(int index)
    {
        var panel = (StackPanel)_controls[index];
        var cb = (ComboBox)panel.Children[1];
        return cb.SelectedIndex;
    }

    private void OnSave(object sender, RoutedEventArgs e) => DialogResult = true;
}
