using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Views;
using System.Windows.Input;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// View model for work progress dialog when marking device as in progress
/// Enhanced with better validation and user experience
/// </summary>
public class WorkProgressDialogViewModel : ViewModelBase, IDialogViewModel
{
    private string _workNotes = "";
    private string _errorMessage = "";
    private bool _isValid = false;
    private bool? _dialogResult;

    public WorkProgressDialogViewModel()
    {
        StartWorkCommand = new RelayCommand(StartWork, CanStartWork);
        CancelCommand = new RelayCommand(Cancel);

        // Set default work notes in Egyptian Arabic only
        WorkNotes = "فحص الجهاز وتشخيص الأعطال";
    }

    /// <summary>
    /// Work notes for the device
    /// </summary>
    public string WorkNotes
    {
        get => _workNotes;
        set
        {
            if (SetField(ref _workNotes, value))
            {
                ValidateWorkNotes();
                ((RelayCommand)StartWorkCommand).RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>
    /// Error message for validation
    /// </summary>
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetField(ref _errorMessage, value);
    }

    /// <summary>
    /// Whether the form is valid
    /// </summary>
    public bool IsValid
    {
        get => _isValid;
        private set => SetField(ref _isValid, value);
    }

    /// <summary>
    /// Result of the dialog
    /// </summary>
    public bool? DialogResult
    {
        get => _dialogResult;
        private set => SetField(ref _dialogResult, value);
    }

    // Commands
    public ICommand StartWorkCommand { get; }
    public ICommand CancelCommand { get; }

    /// <summary>
    /// Validates work notes input with enhanced rules
    /// </summary>
    private void ValidateWorkNotes()
    {
        if (string.IsNullOrWhiteSpace(WorkNotes))
        {
            IsValid = false;
            ErrorMessage = "لازم تكتب ملاحظات العمل";
        }
        else if (WorkNotes.Length < 5)
        {
            IsValid = false;
            ErrorMessage = "الملاحظات قصيرة أوي (5 حروف على الأقل)";
        }
        else if (WorkNotes.Length > 500)
        {
            IsValid = false;
            ErrorMessage = "الملاحظات طويلة أوي (500 حرف بالكتير)";
        }
        else
        {
            IsValid = true;
            ErrorMessage = "";
        }
    }

    /// <summary>
    /// Checks if start work command can be executed
    /// </summary>
    private bool CanStartWork()
    {
        return IsValid && !string.IsNullOrWhiteSpace(WorkNotes) && WorkNotes.Length >= 5;
    }

    /// <summary>
    /// Starts work on the device
    /// </summary>
    private void StartWork()
    {
        if (CanStartWork())
        {
            DialogResult = true;
            Log.Information("Work started with notes: {WorkNotes}", WorkNotes);
        }
    }

    /// <summary>
    /// Cancels the dialog
    /// </summary>
    private void Cancel()
    {
        DialogResult = false;
        Log.Information("Work progress dialog cancelled");
    }
}