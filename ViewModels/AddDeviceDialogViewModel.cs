using System;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Views;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// ViewModel for adding a new device
/// </summary>
public class AddDeviceDialogViewModel : ViewModelBase
{
    // Fields
    private string _ticketNumber = string.Empty;
    private string _customerName = string.Empty;
    private string _customerPhone = string.Empty;
    private string _deviceType = string.Empty;
    private string _reportedIssue = string.Empty;
    private string _deviceNotes = string.Empty;
    private bool? _dialogResult;
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private Device? _createdDevice;

    public AddDeviceDialogViewModel()
    {
        GenerateNumberCommand = new AsyncRelayCommand(GenerateNumberAsync, () => !IsBusy);
        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        CancelCommand = new RelayCommand(Cancel);
        CheckNumberAvailabilityCommand = new AsyncRelayCommand(CheckNumberAvailabilityAsync, () => !IsBusy);
    }

    // Properties bound to UI
    public string TicketNumber
    {
        get => _ticketNumber;
        set
        {
            if (SetProperty(ref _ticketNumber, value))
            {
                (SaveCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string CustomerName
    {
        get => _customerName;
        set
        {
            if (SetProperty(ref _customerName, value))
            {
                (SaveCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string CustomerPhone
    {
        get => _customerPhone;
        set
        {
            if (SetProperty(ref _customerPhone, value))
            {
                (SaveCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string DeviceType
    {
        get => _deviceType;
        set => SetProperty(ref _deviceType, value);
    }

    public string ReportedIssue
    {
        get => _reportedIssue;
        set
        {
            if (SetProperty(ref _reportedIssue, value))
            {
                (SaveCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string DeviceNotes
    {
        get => _deviceNotes;
        set => SetProperty(ref _deviceNotes, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                (GenerateNumberCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
                (SaveCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
                (CheckNumberAvailabilityCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    // Created device result
    public Device? CreatedDevice
    {
        get => _createdDevice;
        private set => SetProperty(ref _createdDevice, value);
    }

    // Dialog result
    public bool? DialogResult
    {
        get => _dialogResult;
        set => SetProperty(ref _dialogResult, value);
    }

    // Commands
    public ICommand GenerateNumberCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand CheckNumberAvailabilityCommand { get; }

    // Actions
    public event Action? RequestClose;

    private async Task GenerateNumberAsync()
    {
        try
        {
            IsBusy = true;
            var gen = App.GetService<IDeviceNumberGenerator>();
            TicketNumber = await gen.GenerateNextDeviceNumberAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generating ticket number");
            var dialog = App.GetService<IDialogService>();
            await dialog.ShowErrorDialogAsync("خطأ", "فشل إنشاء رقم التذكرة، حاول مرة أخرى");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave()
    {
        return !IsBusy
               && !string.IsNullOrWhiteSpace(CustomerName)
               && !string.IsNullOrWhiteSpace(CustomerPhone)
               && !string.IsNullOrWhiteSpace(ReportedIssue);
    }

    private async Task CheckNumberAvailabilityAsync()
    {
        if (string.IsNullOrWhiteSpace(TicketNumber))
        {
            var dialog = App.GetService<IDialogService>();
            await dialog.ShowWarningDialogAsync("تنبيه", "أدخل رقم التذكرة أولاً أو اضغط إنشاء رقم");
            return;
        }
        var gen = App.GetService<IDeviceNumberGenerator>();
        // Check active uniqueness: manually query active status
        var available = await gen.IsNumberAvailableAsync(TicketNumber.Trim());
        var dialogSvc = App.GetService<IDialogService>();
        if (available)
            await dialogSvc.ShowSuccessDialogAsync("متاح", $"رقم {TicketNumber} متاح للاستخدام");
        else
            await dialogSvc.ShowErrorDialogAsync("غير متاح", $"رقم {TicketNumber} مستخدم حالياً");
    }

    private async Task SaveAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var validation = App.GetService<ValidationService>();

            var nameRes = validation.ValidateCustomerName(CustomerName);
            if (!nameRes)
            {
                ErrorMessage = nameRes.ErrorMessage ?? "";
                return;
            }

            var phoneRes = validation.ValidateCustomerPhone(CustomerPhone);
            if (!phoneRes)
            {
                ErrorMessage = phoneRes.ErrorMessage ?? "";
                return;
            }

            var issueRes = validation.ValidateReportedIssue(ReportedIssue);
            if (!issueRes)
            {
                ErrorMessage = issueRes.ErrorMessage ?? "";
                return;
            }

            // If user left ticket number empty, generate one; if provided, validate uniqueness among active devices
            string finalTicket = TicketNumber?.Trim() ?? string.Empty;
            var gen = App.GetService<IDeviceNumberGenerator>();
            if (string.IsNullOrWhiteSpace(finalTicket))
            {
                finalTicket = await gen.GenerateNextDeviceNumberAsync();
                TicketNumber = finalTicket;
            }
            else
            {
                var available = await gen.IsNumberAvailableAsync(finalTicket);
                if (!available)
                {
                    ErrorMessage = $"رقم التذكرة {finalTicket} مستخدم حالياً";
                    var dialogSvc = App.GetService<IDialogService>();
                    await dialogSvc.ShowErrorDialogAsync("فشل الإضافة", ErrorMessage);
                    return;
                }
            }

            var userService = App.GetService<UserService>();
            var currentUser = userService.CurrentUser;

            var device = new Device
            {
                TicketNumber = finalTicket,
                CustomerName = CustomerName.Trim(),
                CustomerPhone = CustomerPhone.Trim(),
                DeviceType = DeviceType?.Trim() ?? string.Empty,
                ReportedIssue = ReportedIssue.Trim(),
                DeviceNotes = DeviceNotes?.Trim() ?? string.Empty,
                PaymentStatus = PaymentStatus.Unpaid,
                Status = DeviceStatus.Pending,
                CreatedByUserId = currentUser?.Id ?? 0,
                CreatedByUserName = currentUser?.FullName ?? "",
                AssignedTechnicianId = currentUser?.Id ?? 0,
                AssignedTechnicianName = currentUser?.FullName ?? ""
            };

            var deviceService = App.GetService<DeviceService>();
            var result = await deviceService.CreateDeviceAsync(device);

            if (result.Success)
            {
                CreatedDevice = result.Device;
                DialogResult = true;
                RequestClose?.Invoke();
            }
            else
            {
                ErrorMessage = result.ErrorMessage;
                var dialog = App.GetService<IDialogService>();
                await dialog.ShowErrorDialogAsync("فشل الإضافة", result.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error saving new device");
            var dialog = App.GetService<IDialogService>();
            await dialog.ShowErrorDialogAsync("خطأ", "حدث خطأ أثناء حفظ الجهاز");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Cancel()
    {
        DialogResult = false;
        RequestClose?.Invoke();
    }
}
