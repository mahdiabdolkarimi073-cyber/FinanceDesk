using System.Windows;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public partial class SetupWizard : Window
{
    public string CompanyName => CompanyNameBox.Text.Trim();
    public string? EconomicCode => string.IsNullOrWhiteSpace(EconomicCodeBox.Text) ? null : EconomicCodeBox.Text.Trim();
    public string? NationalId => string.IsNullOrWhiteSpace(NationalIdBox.Text) ? null : NationalIdBox.Text.Trim();
    public string? Phone => string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim();
    public string? Address => string.IsNullOrWhiteSpace(AddressBox.Text) ? null : AddressBox.Text.Trim();
    public decimal Capital { get; private set; }
    public decimal OpeningCash { get; private set; }
    public int JYear { get; private set; }

    public SetupWizard()
    {
        InitializeComponent();
        CompanyNameBox.Text = "شرکت من";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CompanyName))
        {
            MessageBox.Show(this, "نام شرکت الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!int.TryParse(JYearBox.Text, out var jYear) || jYear < 1300 || jYear > 1500)
        {
            MessageBox.Show(this, "سال مالی نامعتبر است (مثال: 1404).", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        decimal.TryParse(CapitalBox.Text, out var capital);
        decimal.TryParse(OpeningCashBox.Text, out var openingCash);
        Capital = capital;
        OpeningCash = openingCash;
        JYear = jYear;
        DialogResult = true;
    }
}
