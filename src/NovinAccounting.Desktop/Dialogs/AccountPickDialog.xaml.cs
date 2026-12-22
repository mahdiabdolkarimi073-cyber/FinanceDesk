using System.Windows;
using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Desktop.Dialogs;

public partial class AccountPickDialog : Window
{
    public int AccountId { get; private set; }

    public AccountPickDialog(List<Account> accounts)
    {
        InitializeComponent();
        AccountBox.ItemsSource = accounts;
        AccountBox.DisplayMemberPath = "Name";
        AccountBox.SelectedIndex = accounts.Count > 0 ? 0 : -1;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (AccountBox.SelectedItem is not Account account)
        {
            MessageBox.Show(this, "یک حساب انتخاب کنید.", "خطا", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        AccountId = account.Id;
        DialogResult = true;
    }
}
