using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Logging;
using Serilog.Events;
using Serilog.Debugging;
using System.IO;
using System.Threading.Tasks;
using Serilog;
using System;
using Avalonia.Controls;

namespace AbuEishaRepairShop.Desktop;

class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Console.WriteLine("Starting Abu Eisha Phone Repair Shop...");

            // Configure Serilog early with stable AppData path
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var appDir = Path.Combine(appData, "AbuEishaRepairShop");
            Directory.CreateDirectory(appDir);
            var logsDir = Path.Combine(appDir, "logs");
            Directory.CreateDirectory(logsDir);
            var logPath = Path.Combine(logsDir, "app-.txt");

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.Console()
                .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7)
                .CreateLogger();

            Console.WriteLine($"Logging to: {logPath}");

            // Capture Serilog internal errors
            var selfLogPath = Path.Combine(logsDir, "serilog-selflog.txt");
            SelfLog.Enable(msg => File.AppendAllText(selfLogPath, msg));

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try
                {
                    var ex = e.ExceptionObject as Exception;
                    Log.Fatal(ex, "Unhandled exception");
                    TryShowCrashDialog(ex);
                }
                finally { Log.CloseAndFlush(); }
            };
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                try
                {
                    Log.Error(e.Exception, "Unobserved task exception");
                    TryShowCrashDialog(e.Exception);
                }
                finally { e.SetObserved(); }
            };

            var useTestApp = args.Length > 0 && args[0] == "--test";

            AppBuilder builder;
            if (useTestApp)
            {
                Console.WriteLine("Using TestApp for debugging...");
                builder = BuildTestApp();
            }
            else
            {
                Console.WriteLine("Using main App...");
                builder = BuildAvaloniaApp();
            }

            Console.WriteLine("Avalonia app built successfully");

            builder.StartWithClassicDesktopLifetime(args);
            Console.WriteLine("Application started with desktop lifetime");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Critical error starting application: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
            TryShowCrashDialog(ex);
            Log.Fatal(ex, "Application terminated unexpectedly");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static void TryShowCrashDialog(Exception? ex)
    {
        try
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
            {
                var dlg = new Window
                {
                    Title = "خطأ غير متوقع",
                    Width = 520,
                    Height = 260,
                    Content = new TextBlock
                    {
                        Text = $"حدث خطأ وأُغلق التطبيق:\n{ex?.Message}",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Margin = new Thickness(16)
                    },
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                dlg.ShowDialog(desktop.MainWindow);
            }
        }
        catch { /* avoid recursive crash */ }
    }

    // Test app builder for debugging
    public static AppBuilder BuildTestApp()
    {
        var builder = AppBuilder.Configure<TestApp>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace(Avalonia.Logging.LogEventLevel.Debug);
        return builder;
    }

    // Main Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace(Avalonia.Logging.LogEventLevel.Debug);
        return builder;
    }
}
