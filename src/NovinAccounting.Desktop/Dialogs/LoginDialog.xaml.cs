using System.Threading.Tasks;
using System.Windows;
using NovinAccounting.Application;

namespace NovinAccounting.Desktop.Dialogs;

public partial class LoginDialog : Window
{
    public string AuthenticatedUsername { get; private set; } = "admin";
    public string? InitialPasswordForChange { get; private set; }
    private bool _isBusy;

    public LoginDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;

        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            ShowError("نام کاربری و رمز عبور را وارد کنید.");
            return;
        }

        _isBusy = true;
        LoginButton.IsEnabled = false;
        LoginButton.Content = "در حال بررسی...";
        ErrorBanner.Visibility = Visibility.Collapsed;

        try
        {
            var (ok, mustChange) = await Task.Run(() =>
            {
                var init = new DatabaseInitializationService(App.DatabasePath);
                var valid = init.VerifyLogin(username, password);
                return (valid, valid && init.RequiresPasswordChange(username));
            });

            if (!ok)
            {
                ShowError("نام کاربری یا رمز عبور اشتباه است.");
                PasswordBox.SelectAll();
                PasswordBox.Focus();
                return;
            }

            AuthenticatedUsername = username;
            InitialPasswordForChange = mustChange ? password : null;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            App.LogException("LoginDialog", ex);
            ShowError("خطا در ارتباط با پایگاه داده: " + ex.Message);
        }
        finally
        {
            _isBusy = false;
            LoginButton.IsEnabled = true;
            LoginButton.Content = "ورود به نرم‌افزار";
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBanner.Visibility = Visibility.Visible;
    }
}
