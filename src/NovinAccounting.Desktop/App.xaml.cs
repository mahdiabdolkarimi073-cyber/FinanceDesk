using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using NovinAccounting.Application;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Desktop;

public partial class App : System.Windows.Application
{
    public static string DatabasePath { get; } = NovinDbContext.GetDefaultDbPath();
    public static string CurrentUsername { get; set; } = "admin";

    private static readonly object LogLock = new();
    private const long MaxLogBytes = 5 * 1024 * 1024;
    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private bool _isShowingError;

    protected override async void OnStartup(StartupEventArgs e)
    {
        RegisterExceptionHandlers();

        // Prevent duplicate competing instances from locking SQLite.
        _singleInstanceMutex = new Mutex(true, @"Local\NovinAccounting.Desktop.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            MessageBox.Show(
                "نرم‌افزار حسابداری نوین در حال حاضر باز است.\nاگر پنجره را نمی‌بینید، از نوار وظیفه (Taskbar) یا Task Manager آن را بررسی کنید.",
                "اجرای تکراری",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        base.OnStartup(e);

        try
        {
            await Task.Run(() =>
            {
                var init = new DatabaseInitializationService(DatabasePath);
                init.Initialize();
                if (!init.HasAdminUser())
                    init.CreateDefaultAdmin("admin", "admin123");
            });
        }
        catch (Exception ex)
        {
            LogException("Startup/Database", ex);
            MessageBox.Show(
                "خطا در راه‌اندازی پایگاه داده:\n" + ex.Message +
                "\n\nمسیر دیتابیس:\n" + DatabasePath,
                "خطای راه‌اندازی",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var login = new Dialogs.LoginDialog();
        if (login.ShowDialog() != true)
        {
            Shutdown(0);
            return;
        }

        CurrentUsername = login.AuthenticatedUsername;

        if (login.InitialPasswordForChange is not null)
        {
            var changePass = new Dialogs.ChangePasswordDialog(login.AuthenticatedUsername, login.InitialPasswordForChange);
            if (changePass.ShowDialog() != true)
            {
                Shutdown(0);
                return;
            }
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex && _singleInstanceMutex is not null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); } catch { }
        }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                LogException("AppDomain", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogException("UnobservedTask", args.Exception);
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException("Dispatcher", e.Exception);
        e.Handled = true;
        if (_isShowingError) return;
        _isShowingError = true;
        try
        {
            MessageBox.Show(
                "یک خطای غیرمنتظره رخ داد:\n" + e.Exception.Message,
                "خطای برنامه",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _isShowingError = false;
        }
    }

    public static void LogException(string context, Exception ex)
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var logDir = Path.Combine(appData, "NovinAccounting", "Logs");
            var logPath = Path.Combine(logDir, "app.log");
            var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}] {ex}\n\n";
            lock (LogLock)
            {
                Directory.CreateDirectory(logDir);
                if (File.Exists(logPath) && new FileInfo(logPath).Length > MaxLogBytes)
                {
                    var rotated = Path.Combine(logDir, "app.log.old");
                    if (File.Exists(rotated)) File.Delete(rotated);
                    File.Move(logPath, rotated);
                }
                File.AppendAllText(logPath, entry);
            }
        }
        catch
        {
            // Never throw inside error logger.
        }
    }
}
