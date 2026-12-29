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
    public string Description { get; private set; } = "";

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
            if (InputValidation.TryParseNonNegativeDecimal(vm.Debit, allowEmptyAsZero: true, out var d))
                totalDebit += d;
            if (InputValidation.TryParseNonNegativeDecimal(vm.Credit, allowEmptyAsZero: true, out var c))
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
            if (!InputValidation.TryParseNonNegativeDecimal(vm.Debit, allowEmptyAsZero: true, out var debit))
                throw new InvalidOperationException("مبلغ بدهکار نامعتبر است.");
            if (!InputValidation.TryParseNonNegativeDecimal(vm.Credit, allowEmptyAsZero: true, out var credit))
                throw new InvalidOperationException("مبلغ بستانکار نامعتبر است.");
            if ((debit > 0m && credit > 0m) || (debit == 0m && credit == 0m))
                throw new InvalidOperationException("در هر ردیف باید فقط یکی از مقادیر بدهکار یا بستانکار مثبت وارد شود.");
            result.Add(new AccountingEngine.JournalLine(vm.SelectedAccount.Id, debit, credit, Description));
        }
        return result;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!InputValidation.TryParseJalaliDate(JYearBox.Text, JMonthBox.Text, JDayBox.Text, out var docDate))
        {
            MessageBox.Show(this, "تاریخ نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var description = DescriptionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(description))
        {
            MessageBox.Show(this, "شرح سند الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_lines.Count < 2)
        {
            MessageBox.Show(this, "سند باید حداقل دو ردیف داشته باشد.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        decimal totalDebit = 0m, totalCredit = 0m;
        for (int i = 0; i < _lines.Count; i++)
        {
            var vm = _lines[i];
            var rowNum = i + 1;
            if (vm.SelectedAccount is null)
            {
                MessageBox.Show(this, $"حساب ردیف {rowNum} انتخاب نشده است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(vm.Debit, allowEmptyAsZero: true, out var debit))
            {
                MessageBox.Show(this, $"مبلغ بدهکار ردیف {rowNum} نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!InputValidation.TryParseNonNegativeDecimal(vm.Credit, allowEmptyAsZero: true, out var credit))
            {
                MessageBox.Show(this, $"مبلغ بستانکار ردیف {rowNum} نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if ((debit > 0m && credit > 0m) || (debit == 0m && credit == 0m))
            {
                MessageBox.Show(this, $"در ردیف {rowNum} باید دقیقاً یکی از بدهکار یا بستانکار مثبت باشد.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            totalDebit += debit;
            totalCredit += credit;
        }

        if (totalDebit != totalCredit)
        {
            MessageBox.Show(this, "جمع بدهکار و بستانکار برابر نیست.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DocumentDate = docDate;
        Description = description;
        DialogResult = true;
    }
}
