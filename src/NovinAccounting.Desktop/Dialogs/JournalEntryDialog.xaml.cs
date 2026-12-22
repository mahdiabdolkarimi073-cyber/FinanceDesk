using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public class JournalLineVm : INotifyPropertyChanged
{
    private Account? _selectedAccount;
    private string _debit = "";
    private string _credit = "";

    public List<Account> Accounts { get; set; } = new();

    public Account? SelectedAccount
    {
        get => _selectedAccount;
        set { _selectedAccount = value; OnPropertyChanged(); }
    }

    public string Debit
    {
        get => _debit;
        set { _debit = value; OnPropertyChanged(); }
    }

    public string Credit
    {
        get => _credit;
        set { _credit = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class JournalEntryDialog : Window
{
    public DateTime DocumentDate { get; private set; }
    public string Description => DescriptionBox.Text.Trim();

    private readonly ObservableCollection<JournalLineVm> _lines = new();
    private readonly List<Account> _accounts;

    public JournalEntryDialog(List<Account> accounts)
    {
        InitializeComponent();
        var today = PersianCalendarHelper.ToJalali(DateTime.Today);
        JYearBox.Text = today.Year.ToString();
        JMonthBox.Text = today.Month.ToString();
        JDayBox.Text = today.Day.ToString();
        _accounts = accounts;
        LinesControl.ItemsSource = _lines;
        AddLine();
        AddLine();
        UpdateTotals();
    }

    private void AddLine()
    {
        var vm = new JournalLineVm { Accounts = _accounts };
        vm.PropertyChanged += (_, _) => UpdateTotals();
        _lines.Add(vm);
    }

    private void OnAddLine(object sender, RoutedEventArgs e)
    {
        AddLine();
        UpdateTotals();
    }

    private void OnRemoveLine(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is JournalLineVm vm && _lines.Count > 2)
        {
            _lines.Remove(vm);
            UpdateTotals();
        }
    }

    private void UpdateTotals()
    {
        decimal totalDebit = 0m, totalCredit = 0m;
        foreach (var vm in _lines)
        {
            decimal.TryParse(NormalizeAmount(vm.Debit), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d);
            decimal.TryParse(NormalizeAmount(vm.Credit), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var c);
            totalDebit += d;
            totalCredit += c;
        }
        TotalDebitLabel.Text = $"جمع بدهکار: {PersianNumberHelper.FormatMoneyRial(totalDebit)}";
        TotalCreditLabel.Text = $"جمع بستانکار: {PersianNumberHelper.FormatMoneyRial(totalCredit)}";
        var balanced = totalDebit > 0m && totalDebit == totalCredit;
        BalanceStatusLabel.Text = balanced ? "تراز است" : "نامتوازن";
        BalanceStatusLabel.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, balanced ? "SuccessBrush" : "DangerBrush");
    }

    public List<AccountingEngine.JournalLine> GetLines()
    {
        var result = new List<AccountingEngine.JournalLine>();
        foreach (var vm in _lines)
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
        if (!int.TryParse(NormalizeAmount(JYearBox.Text), out var y)
            || !int.TryParse(NormalizeAmount(JMonthBox.Text), out var m)
            || !int.TryParse(NormalizeAmount(JDayBox.Text), out var d))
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
