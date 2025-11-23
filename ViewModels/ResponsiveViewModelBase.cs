using System;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Services;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// Base class for ViewModels with built-in loading state management and progress tracking
/// Provides comprehensive UI responsiveness features
/// </summary>
public abstract class ResponsiveViewModelBase : ViewModelBase
{

    protected ResponsiveViewModelBase()
    {
        // PerformanceMonitoringService removed. No-op.
    }

    #region Loading State Properties

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            SetProperty(ref _isLoading, value);
            OnPropertyChanged(nameof(IsNotLoading));
        }
    }

    public bool IsNotLoading => !IsLoading;

    private string _loadingMessage = "";
    public string LoadingMessage
    {
        get => _loadingMessage;
        set => SetProperty(ref _loadingMessage, value);
    }

    private double _progressValue;
    public double ProgressValue
    {
        get => _progressValue;
        set => SetProperty(ref _progressValue, value);
    }

    private bool _isProgressIndeterminate = true;
    public bool IsProgressIndeterminate
    {
        get => _isProgressIndeterminate;
        set => SetProperty(ref _isProgressIndeterminate, value);
    }

    private string _statusMessage = "";
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    private bool _hasError;
    public bool HasError
    {
        get => _hasError;
        set => SetProperty(ref _hasError, value);
    }

    private string _errorMessage = "";
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    #endregion

    #region Progress Reporting

    /// <summary>
    /// Report progress with message and percentage
    /// </summary>
    protected void ReportProgress(string message, double progressPercentage = -1)
    {
        LoadingMessage = message;

        if (progressPercentage >= 0)
        {
            IsProgressIndeterminate = false;
            ProgressValue = Math.Max(0, Math.Min(100, progressPercentage));
        }
        else
        {
            IsProgressIndeterminate = true;
        }
    }

    /// <summary>
    /// Show success message temporarily
    /// </summary>
    protected async Task ShowSuccessMessageAsync(string message, int durationMs = 3000)
    {
        StatusMessage = $"✅ {message}";
        HasError = false;

        if (durationMs > 0)
        {
            await Task.Delay(durationMs);
            if (StatusMessage == $"✅ {message}") // Only clear if it's still our message
            {
                StatusMessage = "";
            }
        }
    }

    /// <summary>
    /// Show error message
    /// </summary>
    public void ShowErrorMessage(string message) // Made public
    {
        ErrorMessage = message;
        StatusMessage = $"❌ {message}";
        HasError = true;
    }

    /// <summary>
    /// Clear all status messages
    /// </summary>
    protected void ClearStatus()
    {
        StatusMessage = "";
        ErrorMessage = "";
        HasError = false;
        LoadingMessage = "";
        IsLoading = false;
        IsRefreshing = false;
        ProgressValue = 0;
        IsProgressIndeterminate = true;
    }

    #endregion

    #region Async Operation Execution

    /// <summary>
    /// Execute an async operation with loading state management and error handling
    /// </summary>
    protected async Task ExecuteWithLoadingAsync(
        Func<IProgress<string>, Task> operation,
        string initialMessage = "جاري العمل...",
        string successMessage = "تم بنجاح",
        bool showSuccessMessage = true)
    {
        var startTime = DateTime.UtcNow;

        try
        {
            IsLoading = true;
            HasError = false;
            ReportProgress(initialMessage);

            var progress = new Progress<string>(message => ReportProgress(message));
            await operation(progress);

            if (showSuccessMessage)
            {
                await ShowSuccessMessageAsync(successMessage);
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "تم إلغاء العملية";
        }
        catch (Exception ex)
        {
            ShowErrorMessage($"خطأ: {ex.Message}");

            Serilog.Log.Error(ex, "Error in async operation");
        }
        finally
        {
            IsLoading = false;
            ProgressValue = 0;
            IsProgressIndeterminate = true;
        }
    }

    /// <summary>
    /// Execute an async operation with result and loading state management
    /// </summary>
    protected async Task<T?> ExecuteWithLoadingAsync<T>(
        Func<IProgress<string>, Task<T>> operation,
        string initialMessage = "جاري العمل...",
        string successMessage = "تم بنجاح",
        bool showSuccessMessage = true)
    {
        var startTime = DateTime.UtcNow;

        try
        {
            IsLoading = true;
            HasError = false;
            ReportProgress(initialMessage);

            var progress = new Progress<string>(message => ReportProgress(message));
            var result = await operation(progress);

            if (showSuccessMessage)
            {
                await ShowSuccessMessageAsync(successMessage);
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "تم إلغاء العملية";
            return default(T);
        }
        catch (Exception ex)
        {
            ShowErrorMessage($"خطأ: {ex.Message}");

            Serilog.Log.Error(ex, "Error in async operation");
            return default(T);
        }
        finally
        {
            IsLoading = false;
            ProgressValue = 0;
            IsProgressIndeterminate = true;
        }
    }

    /// <summary>
    /// Execute refresh operation with refresh state
    /// </summary>
    protected async Task ExecuteRefreshAsync(
        Func<IProgress<string>, Task> operation,
        string refreshMessage = "جاري التحديث...")
    {
        try
        {
            IsRefreshing = true;
            HasError = false;
            StatusMessage = refreshMessage;

            var progress = new Progress<string>(message => StatusMessage = message);
            await operation(progress);

            await ShowSuccessMessageAsync("تم التحديث بنجاح", 2000);
        }
        catch (Exception ex)
        {
            ShowErrorMessage($"خطأ في التحديث: {ex.Message}");
            Serilog.Log.Error(ex, "Error in refresh operation");
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    #endregion
}

/// <summary>
/// Enhanced RelayCommand with loading state awareness
/// Prevents multiple executions while loading
/// </summary>
public class ResponsiveAsyncCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly ResponsiveViewModelBase _viewModel;
    private bool _isExecuting;

    public ResponsiveAsyncCommand(ResponsiveViewModelBase viewModel, Func<Task> execute, Func<bool>? canExecute = null)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        return !_isExecuting && !_viewModel.IsLoading && (_canExecute?.Invoke() ?? true);
    }

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
            return;

        try
        {
            _isExecuting = true;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);

            await _execute();
        }
        catch (Exception ex)
        {
            _viewModel.ShowErrorMessage($"خطأ في تنفيذ العملية: {ex.Message}");
            Serilog.Log.Error(ex, "Error executing ResponsiveAsyncCommand");
        }
        finally
        {
            _isExecuting = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}