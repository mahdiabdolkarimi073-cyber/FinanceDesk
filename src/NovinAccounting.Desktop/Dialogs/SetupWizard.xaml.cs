using System.Windows;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public partial class SetupWizard : Window
{
    public string CompanyName { get; private set; } = "";
    public string? EconomicCode { get; private set; }
    public string? NationalId { get; private set; }
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public decimal Capital { get; private set; }
    public decimal OpeningCash { get; private set; }
    public int JYear { get; private set; }

    public SetupWizard()
    {
        InitializeComponent();
        CompanyNameBox.Text = "شرکت من";
        JYearBox.Text = PersianCalendarHelper.ToJalali(DateTime.Today).Year.ToString();
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var companyName = CompanyNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(companyName))
        {
            MessageBox.Show(this, "نام شرکت الزامی است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!InputValidation.TryParseInt(JYearBox.Text, out var jYear) || !InputValidation.IsValidJalaliYear(jYear))
        {
            MessageBox.Show(this, "سال مالی نامعتبر است (مثال: 1404).", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(CapitalBox.Text, allowEmptyAsZero: true, out var capital))
        {
            MessageBox.Show(this, "سرمایه اولیه نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!InputValidation.TryParseNonNegativeDecimal(OpeningCashBox.Text, allowEmptyAsZero: true, out var openingCash))
        {
            MessageBox.Show(this, "موجودی اولیه صندوق نامعتبر است.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        CompanyName = companyName;
        EconomicCode = string.IsNullOrWhiteSpace(EconomicCodeBox.Text) ? null : EconomicCodeBox.Text.Trim();
        NationalId = string.IsNullOrWhiteSpace(NationalIdBox.Text) ? null : NationalIdBox.Text.Trim();
        Phone = string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim();
        Address = string.IsNullOrWhiteSpace(AddressBox.Text) ? null : AddressBox.Text.Trim();
        Capital = capital;
        OpeningCash = openingCash;
        JYear = jYear;
        DialogResult = true;
    }
}
