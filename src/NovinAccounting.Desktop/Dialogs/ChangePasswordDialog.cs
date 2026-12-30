using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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

        Title = "تغییر رمز عبور اجباری | NovinBin";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.RightToLeft;
        Background = BankUiUtil.TryBrush("MainBackgroundBrush", Color.FromRgb(0xF3, 0xF6, 0xFA));
        FontFamily = BankUiUtil.ResolveFont();
        try { Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/Images/novinbin.ico")); } catch { /* ignore */ }

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Border
        {
            Style = BankUiUtil.TryStyle("DialogHeaderBar"),
            Background = BankUiUtil.TryBrush("PrimaryNavyBrush", Color.FromRgb(0x14, 0x2B, 0x4A)),
            Padding = new Thickness(24, 16, 24, 16),
            Child = new TextBlock
            {
                Text = "تغییر رمز عبور اجباری",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = BankUiUtil.TryBrush("TextOnDarkBrush", Colors.White),
            },
        };
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var body = new Border
        {
            Background = BankUiUtil.TryBrush("ContentBackgroundBrush", Colors.White),
            Padding = new Thickness(24, 20, 24, 20),
        };
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "برای امنیت حساب، لطفاً پیش از ورود به برنامه رمز عبور جدیدی (حداقل ۶ کاراکتر) تعیین کنید.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = BankUiUtil.TryBrush("TextSecondaryBrush", Color.FromRgb(0x64, 0x74, 0x8B)),
            Margin = new Thickness(0, 0, 0, 12),
        });

        panel.Children.Add(new TextBlock { Text = "رمز عبور جدید", Style = BankUiUtil.TryStyle("FormLabel") });
        panel.Children.Add(_newPasswordBox);

        panel.Children.Add(new TextBlock { Text = "تکرار رمز عبور جدید", Style = BankUiUtil.TryStyle("FormLabel") });
        panel.Children.Add(_confirmPasswordBox);

        _errorText.Foreground = BankUiUtil.TryBrush("ErrorBrush", Color.FromRgb(0xB9, 0x1C, 0x1C));
        _errorText.FontWeight = FontWeights.SemiBold;
        _errorText.TextWrapping = TextWrapping.Wrap;
        _errorText.Margin = new Thickness(0, 10, 0, 0);
        _errorText.Visibility = Visibility.Collapsed;
        panel.Children.Add(_errorText);

        body.Child = panel;
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Border
        {
            Style = BankUiUtil.TryStyle("DialogFooterBar"),
            Background = BankUiUtil.TryBrush("ContentBackgroundBrush", Colors.White),
            BorderBrush = BankUiUtil.TryBrush("BorderBrush", Color.FromRgb(0xE2, 0xE8, 0xF0)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 14, 24, 14),
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        _saveButton.Content = "ثبت رمز جدید";
        _saveButton.IsDefault = true;
        _saveButton.MinWidth = 120;
        _saveButton.Margin = new Thickness(0, 0, 10, 0);
        _saveButton.Click += OnSave;

        var cancelButton = new Button
        {
            Content = "انصراف و خروج",
            IsCancel = true,
            MinWidth = 110,
            Style = BankUiUtil.TryStyle("SecondaryButton"),
        };
        buttons.Children.Add(_saveButton);
        buttons.Children.Add(cancelButton);
        footer.Child = buttons;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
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
