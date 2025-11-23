using Avalonia.Controls;
using AbuEishaRepairShop.Desktop.ViewModels;
using System.ComponentModel;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Views;

/// <summary>
/// Base class for all dialogs with common functionality
/// </summary>
public abstract class BaseDialog<TViewModel> : Window where TViewModel : ViewModelBase
{
    protected TViewModel? ViewModel { get; private set; }

    protected BaseDialog()
    {
        try
        {
            Log.Information("BaseDialog<{ViewModelType}> constructor called", typeof(TViewModel).Name);
            // Don't call InitializeComponent here as it's not defined in this base class
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in BaseDialog<{ViewModelType}> constructor", typeof(TViewModel).Name);
            throw;
        }
    }

    protected BaseDialog(TViewModel viewModel)
    {
        try
        {
            Log.Information("BaseDialog<{ViewModelType}>(viewModel) constructor called", typeof(TViewModel).Name);
            if (viewModel == null)
            {
                Log.Error("BaseDialog constructor called with null viewModel");
                throw new ArgumentNullException(nameof(viewModel));
            }
            SetViewModel(viewModel);
            Log.Information("BaseDialog<{ViewModelType}>(viewModel) constructor completed", typeof(TViewModel).Name);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in BaseDialog<{ViewModelType}>(viewModel) constructor", typeof(TViewModel).Name);
            throw;
        }
    }

    protected void SetViewModel(TViewModel viewModel)
    {
        try
        {
            Log.Information("Setting ViewModel of type {ViewModelType}", typeof(TViewModel).Name);

            if (viewModel == null)
            {
                Log.Error("SetViewModel called with null viewModel");
                throw new ArgumentNullException(nameof(viewModel));
            }

            // Unsubscribe from previous view model if any
            if (ViewModel != null)
            {
                Log.Information("Unsubscribing from previous ViewModel");
                ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            ViewModel = viewModel;
            DataContext = viewModel;

            // Subscribe to new view model
            if (ViewModel != null)
            {
                Log.Information("Subscribing to new ViewModel property changes");
                ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            }

            Log.Information("ViewModel set successfully");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error setting ViewModel of type {ViewModelType}", typeof(TViewModel).Name);
            throw;
        }
    }

    protected virtual void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        try
        {
            // Override in derived classes to handle specific property changes
            Log.Debug("Property changed: {PropertyName}", e.PropertyName);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error handling property change: {PropertyName}", e.PropertyName);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            Log.Information("BaseDialog<{ViewModelType}> closing", typeof(TViewModel).Name);

            // Unsubscribe from events to prevent memory leaks
            if (ViewModel != null)
            {
                ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            base.OnClosed(e);
            Log.Information("BaseDialog<{ViewModelType}> closed successfully", typeof(TViewModel).Name);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error closing BaseDialog<{ViewModelType}>", typeof(TViewModel).Name);
            // Don't rethrow here as we're in cleanup
        }
    }
}

/// <summary>
/// Base class for dialogs that return a boolean result
/// </summary>
public abstract class BaseDialogWithResult<TViewModel> : BaseDialog<TViewModel>
    where TViewModel : ViewModelBase, IDialogViewModel
{
    protected BaseDialogWithResult() : base()
    {
        Log.Information("BaseDialogWithResult<{ViewModelType}> constructor called", typeof(TViewModel).Name);
    }

    protected BaseDialogWithResult(TViewModel viewModel) : base(viewModel)
    {
        Log.Information("BaseDialogWithResult<{ViewModelType}>(viewModel) constructor called", typeof(TViewModel).Name);
    }

    protected override void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        try
        {
            Log.Debug("BaseDialogWithResult property changed: {PropertyName}", e.PropertyName);

            if (e.PropertyName == nameof(IDialogViewModel.DialogResult))
            {
                Log.Information("DialogResult property changed, checking if dialog should close");

                if (ViewModel?.DialogResult.HasValue == true)
                {
                    Log.Information("Closing dialog with result: {Result}", ViewModel.DialogResult.Value);
                    Close(ViewModel.DialogResult.Value);
                }
            }

            base.OnViewModelPropertyChanged(sender, e);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error handling DialogResult property change");
        }
    }
}

/// <summary>
/// Interface for view models that support dialog results
/// </summary>
public interface IDialogViewModel
{
    bool? DialogResult { get; }
}