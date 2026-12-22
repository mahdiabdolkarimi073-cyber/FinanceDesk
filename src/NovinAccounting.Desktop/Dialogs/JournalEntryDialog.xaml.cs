using System.Collections.ObjectModel;
using System.Windows;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public class JournalLineVm
{
    public string Code { get; set; } = "";
    public List<Account> Accounts { get; set; } = new();
    public Account? SelectedAccount { get; set; }
    public string Debit { get; set; } = "";
    public string Credit { get; set; } = "";
}

public partial class JournalEntryDialog : Window
{
    public DateTime DocumentDate { get; private set; }
    public string Description => DescriptionBox.Text.Trim();

    public JournalEntryDialog(List<Account> accounts)
    {
        InitializeComponent();
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        JYearBox.Text = today.Year.ToString();
        JMonthBox.Text = today.Month.ToString();
        JDayBox.Text = today.Day.ToString();
        _accounts = accounts;
        AddLine();
        AddLine();
    }

    private readonly List<Account> _accounts;

    private void AddLine()
    {
        var lines = LinesControl.ItemsSource as ObservableCollection<JournalLineVm> ?? new ObservableCollection<JournalLineVm>();
        lines.Add(new JournalLineVm { Accounts = _accounts });
        LinesControl.ItemsSource = lines;
    }

    private void OnAddLine(object sender, RoutedEventArgs e) => AddLine();

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is JournalLineVm vm
            && LinesControl.ItemsSource is ObservableCollection<JournalLineVm> lines
            && lines.Count > 2)
        {
            lines.Remove(vm);
        }
    }

    public List<AccountingEngine.JournalLine> GetLines()
    {
        var lines = (LinesControl.ItemsSource as ObservableCollection<JournalLineVm>) ?? new();
        var result = new List<AccountingEngine.JournalLine>();
        foreach (var vm in lines)
        {
            if (vm.SelectedAccount is null)
                throw new InvalidOperationException("همه ردیف‌ها باید حساب داشته باشند.");
            decimal.TryParse(NormalizeAmount(vm.Debit), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var debit);
            decimal.TryParse(NormalizeAmount(vm.Credit), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var credit);
            result.Add(new AccountingEngine.JournalLine(vm.SelectedAccount.Id, debit, credit, Description));
        }
        return result;
    }

    private static string NormalizeAmount(string input) =>
        input.Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
             .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9')
             .Replace(",", "").Replace("،", "").Trim();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(JYearBox.Text, out var y) || !int.TryParse(JMonthBox.Text, out var m) || !int.TryParse(JDayBox.Text, out var d))
        {
            MessageBox.Show(this, "تاریخ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try { DocumentDate = PersianCalendarHelper.ToGregorian(y, m, d); }
        catch
        {
            MessageBox.Show(this, "تاریخ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(Description))
        {
            MessageBox.Show(this, "شرح سند الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
