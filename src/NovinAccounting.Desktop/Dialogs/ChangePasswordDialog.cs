using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NovinAccounting.Application;

namespace NovinAccounting.Desktop.Dialogs;

/// <summary>
/// Modal dialog used to enforce changing the default administrator password on first login.
/// </summary>
public sealed class ChangePasswordDialog : Window
{
    private readonly string _username;
    private readonly string _currentPassword;
    private readonly PasswordBox _newPasswordBox = new();
    private readonly PasswordBox _confirmPasswordBox = new();
    private readonly TextBlock _errorText = new();
    private readonly Button _saveButton = new();

    public ChangePasswordDialog(string username, string currentPassword)
    {
        _username = username;
        _currentPassword = currentPassword;

        Title = "تغییر رمز عبور اجباری";
        Width = 400;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.RightToLeft;

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock
        {
            Text = "برای امنیت حساب، لطفاً پیش از ورود به برنامه رمز عبور جدیدی (حداقل ۶ کاراکتر) تعیین کنید.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });

        panel.Children.Add(new TextBlock { Text = "رمز عبور جدید", Margin = new Thickness(0, 4, 0, 4) });
        panel.Children.Add(_newPasswordBox);

        panel.Children.Add(new TextBlock { Text = "تکرار رمز عبور جدید", Margin = new Thickness(0, 10, 0, 4) });
        panel.Children.Add(_confirmPasswordBox);

        _errorText.Foreground = System.Windows.Media.Brushes.Firebrick;
        _errorText.TextWrapping = TextWrapping.Wrap;
        _errorText.Margin = new Thickness(0, 10, 0, 0);
        _errorText.Visibility = Visibility.Collapsed;
        panel.Children.Add(_errorText);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
        _saveButton.Content = "ثبت رمز جدید";
        _saveButton.IsDefault = true;
        _saveButton.MinWidth = 110;
        _saveButton.Margin = new Thickness(0, 0, 8, 0);
        _saveButton.Click += OnSave;

        var cancelButton = new Button { Content = "انصراف و خروج", IsCancel = true, MinWidth = 100 };
        buttons.Children.Add(_saveButton);
        buttons.Children.Add(cancelButton);
        panel.Children.Add(buttons);

        Content = panel;
        Loaded += (_, _) => _newPasswordBox.Focus();
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        var next = _newPasswordBox.Password;
        var confirm = _confirmPasswordBox.Password;

        if (string.IsNullOrWhiteSpace(next) || next.Length < 6)
        {
            ShowError("رمز عبور جدید باید حداقل ۶ کاراکتر باشد.");
            return;
        }
        if (next != confirm)
        {
            ShowError("رمز عبور جدید و تکرار آن یکسان نیستند.");
            return;
        }
        if (next == _currentPassword)
        {
            ShowError("رمز عبور جدید نباید با رمز پیش‌فرض یکسان باشد.");
            return;
        }

        _saveButton.IsEnabled = false;
        _errorText.Visibility = Visibility.Collapsed;
        try
        {
            var username = _username;
            var current = _currentPassword;
            await Task.Run(() => new DatabaseInitializationService(App.DatabasePath).ChangePassword(username, current, next));
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _saveButton.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        _errorText.Text = message;
        _errorText.Visibility = Visibility.Visible;
    }
}
