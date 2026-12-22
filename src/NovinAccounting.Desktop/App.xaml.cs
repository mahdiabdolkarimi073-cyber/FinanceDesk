using System.Windows;
using NovinAccounting.Application;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Desktop;

public partial class App : System.Windows.Application
{
    public static string DatabasePath { get; } = NovinDbContext.GetDefaultDbPath();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var init = new DatabaseInitializationService();
            init.Initialize();
            if (!init.HasAdminUser())
                init.CreateDefaultAdmin("admin", "admin123");
        }
        catch (Exception ex)
        {
            MessageBox.Show("خطا در راه‌اندازی پایگاه داده: " + ex.Message, "خطا",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
