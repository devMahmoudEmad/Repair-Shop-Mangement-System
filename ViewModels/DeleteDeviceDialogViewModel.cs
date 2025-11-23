using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Views;
using System.Windows.Input;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// View model for device deletion confirmation dialog with enhanced security
/// </summary>
public class DeleteDeviceDialogViewModel : ViewModelBase, IDialogViewModel
{
    private readonly Device _device;
    private string _reason = "";
    private bool _confirmDeletion = false;
    private bool? _dialogResult;

    public DeleteDeviceDialogViewModel(Device device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));

        DeleteDeviceCommand = new RelayCommand(DeleteDevice, CanDeleteDevice);
        CancelCommand = new RelayCommand(Cancel);
    }

    /// <summary>
    /// Device to be deleted
    /// </summary>
    public Device Device => _device;

    /// <summary>
    /// Reason for deletion with enhanced validation
    /// </summary>
    public string Reason
    {
        get => _reason;
        set
        {
            if (SetField(ref _reason, value))
            {
                ((RelayCommand)DeleteDeviceCommand).RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(ReasonLength));
                OnPropertyChanged(nameof(IsReasonValid));
            }
        }
    }

    /// <summary>
    /// User must confirm deletion
    /// </summary>
    public bool ConfirmDeletion
    {
        get => _confirmDeletion;
        set
        {
            if (SetField(ref _confirmDeletion, value))
            {
                ((RelayCommand)DeleteDeviceCommand).RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>
    /// Device information display
    /// </summary>
    public string DeviceInfo => $"{Device.TicketNumber} - {Device.CustomerName}";

    /// <summary>
    /// Enhanced warning message in Egyptian Arabic only
    /// </summary>
    public string WarningMessage =>
        "تحذير: الجهاز ده هيتمسح نهائياً من النظام ومش هتقدر ترجعه تاني\n\n" +
        "كل البيانات والتاريخ بتاع الجهاز هيضيع نهائياً";

    /// <summary>
    /// Current length of reason text
    /// </summary>
    public int ReasonLength => Reason?.Length ?? 0;

    /// <summary>
    /// Whether the reason is valid
    /// </summary>
    public bool IsReasonValid => ReasonLength >= 10 && ReasonLength <= 500;

    /// <summary>
    /// Result of the dialog
    /// </summary>
    public bool? DialogResult
    {
        get => _dialogResult;
        private set => SetField(ref _dialogResult, value);
    }

    // Commands
    public ICommand DeleteDeviceCommand { get; }
    public ICommand CancelCommand { get; }

    /// <summary>
    /// Checks if device can be deleted with enhanced validation
    /// </summary>
    private bool CanDeleteDevice()
    {
        return ConfirmDeletion &&
               IsReasonValid &&
               !string.IsNullOrWhiteSpace(Reason) &&
               Reason.Length >= 10 &&
               Reason.Length <= 500;
    }

    /// <summary>
    /// Deletes the device with enhanced logging
    /// </summary>
    private void DeleteDevice()
    {
        if (CanDeleteDevice())
        {
            DialogResult = true;
            Log.Warning("Device deletion confirmed: TicketNumber={TicketNumber}, Customer={CustomerName}, Reason={Reason}",
                Device.TicketNumber, Device.CustomerName, Reason);
        }
    }

    /// <summary>
    /// Cancels the deletion
    /// </summary>
    private void Cancel()
    {
        DialogResult = false;
        Log.Information("Device deletion cancelled for device {TicketNumber}", Device.TicketNumber);
    }
}