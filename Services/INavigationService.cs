using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.ViewModels;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Interface for navigation awareness in ViewModels
/// ViewModels implementing this interface can respond to navigation events
/// </summary>
public interface INavigationAware
{
    Task OnNavigatedToAsync(object? parameter = null);
    Task OnNavigatedFromAsync();
}

/// <summary>
/// Interface for navigation service providing centralized navigation logic
/// </summary>
public interface INavigationService
{
    /// <summary>
    /// Navigate to a specific ViewModel type
    /// </summary>
    Task NavigateToAsync<T>() where T : ViewModelBase;

    /// <summary>
    /// Navigate to a specific ViewModel type with parameter
    /// </summary>
    Task NavigateToAsync<T>(object? parameter) where T : ViewModelBase;

    /// <summary>
    /// Navigate to a ViewModel by type name (useful for dynamic navigation)
    /// </summary>
    Task NavigateToAsync(string viewModelName, object? parameter = null);

    /// <summary>
    /// Go back to the previous view
    /// </summary>
    Task GoBackAsync();

    /// <summary>
    /// Check if navigation back is possible
    /// </summary>
    bool CanGoBack { get; }

    /// <summary>
    /// Get the current view model
    /// </summary>
    ViewModelBase? CurrentViewModel { get; }

    /// <summary>
    /// Clear navigation history
    /// </summary>
    void ClearHistory();

    /// <summary>
    /// Event fired when navigation occurs
    /// </summary>
    event EventHandler<NavigationEventArgs>? NavigatedTo;
}

/// <summary>
/// Event arguments for navigation events
/// </summary>
public class NavigationEventArgs : EventArgs
{
    public ViewModelBase ViewModel { get; }
    public object? Parameter { get; }
    public string? SourceViewModelName { get; }

    public NavigationEventArgs(ViewModelBase viewModel, object? parameter = null, string? sourceViewModelName = null)
    {
        ViewModel = viewModel;
        Parameter = parameter;
        SourceViewModelName = sourceViewModelName;
    }
}

/// <summary>
/// Navigation service implementation providing centralized navigation logic
/// </summary>
public class NavigationService : INavigationService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IDialogService _dialogService;
    private readonly Stack<NavigationHistoryItem> _navigationHistory;
    private ViewModelBase? _currentViewModel;

    public NavigationService(IServiceProvider serviceProvider, IDialogService dialogService)
    {
        _serviceProvider = serviceProvider;
        _dialogService = dialogService;
        _navigationHistory = new Stack<NavigationHistoryItem>();
    }

    public ViewModelBase? CurrentViewModel
    {
        get => _currentViewModel;
        private set => _currentViewModel = value;
    }

    public bool CanGoBack => _navigationHistory.Count > 0;

    public event EventHandler<NavigationEventArgs>? NavigatedTo;

    #region Navigation Methods

    public async Task NavigateToAsync<T>() where T : ViewModelBase
    {
        await NavigateToAsync<T>(null);
    }

    public async Task NavigateToAsync<T>(object? parameter) where T : ViewModelBase
    {
        try
        {
            Log.Information("Navigating to {ViewModelType} with parameter: {Parameter}",
                typeof(T).Name, parameter?.GetType().Name ?? "null");

            var viewModel = _serviceProvider.GetRequiredService<T>();
            await NavigateToInternalAsync(viewModel, parameter);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error navigating to {ViewModelType}", typeof(T).Name);
            try { await _dialogService.ShowErrorDialogAsync("خطأ", $"تعذر فتح الشاشة: {typeof(T).Name}\n{ex.Message}"); } catch { /* ignore UI failure */ }
        }
    }

    public async Task NavigateToAsync(string viewModelName, object? parameter = null)
    {
        try
        {
            Log.Information("Navigating to {ViewModelName} with parameter: {Parameter}",
                viewModelName, parameter?.GetType().Name ?? "null");

            // Map view model names to types
            var viewModelType = GetViewModelTypeByName(viewModelName);
            if (viewModelType == null)
                throw new ArgumentException($"Unknown ViewModel: {viewModelName}");

            var viewModel = (ViewModelBase)_serviceProvider.GetRequiredService(viewModelType);
            await NavigateToInternalAsync(viewModel, parameter);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error navigating to {ViewModelName}", viewModelName);
            try { await _dialogService.ShowErrorDialogAsync("خطأ", $"تعذر فتح الشاشة: {viewModelName}\n{ex.Message}"); } catch { /* ignore */ }
        }
    }

    public async Task GoBackAsync()
    {
        if (!CanGoBack)
        {
            Log.Warning("Cannot go back - no navigation history");
            return;
        }

        try
        {
            var historyItem = _navigationHistory.Pop();
            Log.Information("Going back to {ViewModelType}", historyItem.ViewModel.GetType().Name);

            // Notify current view model that we're leaving
            if (_currentViewModel is INavigationAware currentAware)
            {
                await currentAware.OnNavigatedFromAsync();
            }

            _currentViewModel = historyItem.ViewModel;

            // Notify target view model that we're returning
            if (_currentViewModel is INavigationAware targetAware)
            {
                await targetAware.OnNavigatedToAsync(historyItem.Parameter);
            }

            // Fire navigation event
            NavigatedTo?.Invoke(this, new NavigationEventArgs(_currentViewModel, historyItem.Parameter));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error going back in navigation");
            try { await _dialogService.ShowErrorDialogAsync("خطأ", $"تعذر الرجوع للخلف\n{ex.Message}"); } catch { }
        }
    }

    public void ClearHistory()
    {
        _navigationHistory.Clear();
        Log.Information("Navigation history cleared");
    }

    #endregion

    #region Dialog Methods
    // Centralized generic dialog helpers were removed.
    // Use IDialogService methods or specific extension helpers below.
    #endregion

    #region Private Methods

    private async Task NavigateToInternalAsync(ViewModelBase viewModel, object? parameter)
    {
        var sourceViewModelName = _currentViewModel?.GetType().Name;

        try
        {
            // Store current view model in history (if exists)
            if (_currentViewModel != null)
            {
                _navigationHistory.Push(new NavigationHistoryItem(_currentViewModel, parameter));

                // Notify current view model that we're leaving
                if (_currentViewModel is INavigationAware currentAware)
                {
                    await currentAware.OnNavigatedFromAsync();
                }
            }

            // Set new current view model
            _currentViewModel = viewModel;

            // Notify new view model that we're navigating to it
            if (_currentViewModel is INavigationAware targetAware)
            {
                await targetAware.OnNavigatedToAsync(parameter);
            }

            // Fire navigation event
            NavigatedTo?.Invoke(this, new NavigationEventArgs(_currentViewModel, parameter, sourceViewModelName));

            Log.Information("Navigation completed to {ViewModelType}", viewModel.GetType().Name);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error navigating internally to {ViewModelType}", viewModel.GetType().Name);
            try { await _dialogService.ShowErrorDialogAsync("خطأ", $"تعذر تحميل الشاشة\n{ex.Message}"); } catch { }
        }
    }

    private Type? GetViewModelTypeByName(string viewModelName)
    {
        // Map view model names to actual types
        return viewModelName switch
        {
            "Dashboard" => typeof(DashboardViewModel),
            "DeviceManagement" => typeof(DeviceManagementViewModel),
            "UserManagementViewModel" => typeof(UserManagementViewModel),
            "Sales" => typeof(SalesViewModel),
            "Invoices" => typeof(InvoicesViewModel),
            "DailyReports" => typeof(DailyReportsViewModel),
            "Settings" => typeof(SettingsViewModel),
            "Login" => typeof(LoginViewModel),
            _ => null
        };
    }

    #endregion
}

/// <summary>
/// Navigation history item for storing navigation state
/// </summary>
internal class NavigationHistoryItem
{
    public ViewModelBase ViewModel { get; }
    public object? Parameter { get; }
    public DateTime NavigatedAt { get; }

    public NavigationHistoryItem(ViewModelBase viewModel, object? parameter)
    {
        ViewModel = viewModel;
        Parameter = parameter;
        NavigatedAt = DateTime.Now;
    }
}

/// <summary>
/// Extension methods for navigation service
/// </summary>
public static class NavigationServiceExtensions
{
    /// <summary>
    /// Navigate to dashboard
    /// </summary>
    public static Task NavigateToDashboardAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<DashboardViewModel>();

    /// <summary>
    /// Navigate to device management
    /// </summary>
    public static Task NavigateToDeviceManagementAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<DeviceManagementViewModel>();

    /// <summary>
    /// Navigate to device management with specific device
    /// </summary>
    public static Task NavigateToDeviceManagementAsync(this INavigationService navigationService, int deviceId)
        => navigationService.NavigateToAsync<DeviceManagementViewModel>(deviceId);

    /// <summary>
    /// Navigate to user management (admin only)
    /// </summary>
    public static Task NavigateToUserManagementAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<UserManagementViewModel>();

    /// <summary>
    /// Navigate to settings
    /// </summary>
    public static Task NavigateToSettingsAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<SettingsViewModel>();

    /// <summary>
    /// Navigate to sales view
    /// </summary>
    public static Task NavigateToSalesAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<SalesViewModel>();

    /// <summary>
    /// Navigate to invoices view
    /// </summary>
    public static Task NavigateToInvoicesAsync(this INavigationService navigationService)
        => navigationService.NavigateToAsync<InvoicesViewModel>();

    /// <summary>
    /// Show payment dialog
    /// </summary>
    public static async Task<bool> ShowPaymentDialogAsync(this INavigationService navigationService, Device device)
    {
        var dialogService = App.GetService<IDialogService>();
        var result = await dialogService.ShowPaymentDialogAsync(device);
        return result != null;
    }

    /// <summary>
    /// Show work progress dialog
    /// </summary>
    public static async Task<bool> ShowWorkProgressDialogAsync(this INavigationService navigationService, Device device)
    {
        var dialogService = App.GetService<IDialogService>();
        var result = await dialogService.ShowWorkProgressDialogAsync(device);
        return result != null;
    }

    /// <summary>
    /// Show ready for delivery dialog
    /// </summary>
    public static async Task<bool> ShowReadyForDeliveryDialogAsync(this INavigationService navigationService, Device device)
    {
        var dialogService = App.GetService<IDialogService>();
        var result = await dialogService.ShowReadyForDeliveryDialogAsync(device);
        return result != null;
    }

    /// <summary>
    /// Show delete device dialog
    /// </summary>
    public static async Task<bool> ShowDeleteDeviceDialogAsync(this INavigationService navigationService, Device device)
    {
        var dialogService = App.GetService<IDialogService>();
        var result = await dialogService.ShowDeleteDeviceDialogAsync(device);
        return result != null;
    }

    /// <summary>
    /// Show add device dialog
    /// </summary>
    public static async Task<AddDeviceDialogViewModel?> ShowAddDeviceDialogAsync(this INavigationService navigationService)
    {
        var dialogService = App.GetService<IDialogService>();
        var vm = await dialogService.ShowAddDeviceDialogAsync();
        return vm;
    }

    /// <summary>
    /// Show delivery confirmation dialog with print option
    /// </summary>
    public static async Task<bool> ShowDeliveryConfirmationDialogAsync(this INavigationService navigationService, Device device)
    {
        var dialogService = App.GetService<IDialogService>();
        var result = await dialogService.ShowDeliveryConfirmationDialogAsync(device);
        return result;
    }
}