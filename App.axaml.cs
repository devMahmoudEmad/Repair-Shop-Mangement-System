using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure; // added for license setup
using Serilog;
using AbuEishaRepairShop.Desktop.Repositories;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.ViewModels;
using AbuEishaRepairShop.Desktop.Views;

namespace AbuEishaRepairShop.Desktop;

public partial class App : Application
{
    private static IServiceProvider? _serviceProvider;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Configure QuestPDF license (Community by default)
        try { QuestPDF.Settings.License = LicenseType.Community; } catch { /* ignore */ }

        // Configure Serilog (ensure consistent file location under AppData)
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var logsDir = System.IO.Path.Combine(appData, "AbuEishaRepairShop", "logs");
            System.IO.Directory.CreateDirectory(logsDir);
            var logPath = System.IO.Path.Combine(logsDir, "app-.txt");

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.Console()
                .WriteTo.File(logPath, rollingInterval: RollingInterval.Day)
                .CreateLogger();
        }
        catch
        {
            // Fallback to console-only logging if file setup fails
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.Console()
                .CreateLogger();
        }

        // Build the service collection
        var services = new ServiceCollection();

        // Core infrastructure
        services.AddMemoryCache();
        services.AddSingleton<DatabaseService>();
        services.AddSingleton<ValidationService>();
        services.AddSingleton<IDialogService, DialogService>();

        // Configuration and Navigation
        services.AddSingleton<IConfigurationService, ConfigurationService>();
        services.AddSingleton<INavigationService, NavigationService>();

        // Enhanced services
        services.AddSingleton<IDeviceNumberGenerator, DeviceNumberGenerator>();
        services.AddSingleton<UserService>();
        services.AddSingleton<ICachedDashboardService, SimpleDashboardService>();
        services.AddSingleton<DeviceService>();
        services.AddSingleton<SalesService>();
        services.AddSingleton<InvoiceService>();
        services.AddSingleton<InvoiceNumberService>();
        services.AddSingleton<BackupService>();

        // Repository layer
        services.AddSingleton<IDeviceRepository, DeviceRepository>();
        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<ISaleRepository, SaleRepository>();
        services.AddSingleton<IInvoiceRepository, InvoiceRepository>();
        services.AddSingleton<IDailyReportRepository, DailyReportRepository>();

        // ViewModels
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<DeviceManagementViewModel>();
        services.AddTransient<UserManagementViewModel>();
        services.AddTransient<SalesViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<InvoicesViewModel>();
        services.AddTransient<DailyReportsViewModel>();

        // Dialog ViewModels
        services.AddTransient<PaymentDialogViewModel>();
        services.AddTransient<WorkProgressDialogViewModel>();
        services.AddTransient<ReadyForDeliveryDialogViewModel>();
        services.AddTransient<DeleteDeviceDialogViewModel>();
        services.AddTransient<SaleDialogViewModel>();

        _serviceProvider = services.BuildServiceProvider();
        DialogService.ServiceProvider = _serviceProvider;

        try
        {
            var databaseService = _serviceProvider.GetRequiredService<DatabaseService>();
            databaseService.InitializeDatabase();
            Log.Information("Database initialized successfully");

            // Generate today's daily report automatically
            try
            {
                var dailyRepo = _serviceProvider.GetRequiredService<IDailyReportRepository>();
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    for (int i = 0; i <= 30; i++)
                    {
                        try { await dailyRepo.GenerateForDateAsync(DateTime.Today.AddDays(-i)); } catch { }
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to queue daily report generation at startup");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database initialization failed");
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindowViewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
            var window = new MainWindow(mainWindowViewModel);
            window.Opened += (_, _) => Log.Information("Main window opened");
            window.TemplateApplied += (_, _) => Log.Information("Main window template applied");
            desktop.MainWindow = window;
            window.Show();
            window.Activate();
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static T GetService<T>() where T : class
    {
        if (_serviceProvider == null)
            throw new InvalidOperationException("Service provider not initialized");
        return _serviceProvider.GetRequiredService<T>();
    }

    public static IServiceProvider GetServiceProvider()
    {
        return _serviceProvider ?? throw new InvalidOperationException("Service provider not initialized");
    }
}
