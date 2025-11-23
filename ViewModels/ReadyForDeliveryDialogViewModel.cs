using System;
using System.Globalization;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Views;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// ViewModel for ready for delivery dialog
/// </summary>
public class ReadyForDeliveryDialogViewModel : ViewModelBase, IDialogViewModel
{
    private Device _device;
    private decimal _finalCost;
    private string _finalNotes = string.Empty;
    private bool? _dialogResult;
    private string _costText = string.Empty;
    private string _costInputError = string.Empty;

    public ReadyForDeliveryDialogViewModel()
    {
        _device = new Device();
        MarkReadyCommand = new RelayCommand(async () => await MarkAsReadyAsync(), () => CanMarkAsReady());
        CancelCommand = new RelayCommand(() => CancelDialog());
    }

    public ReadyForDeliveryDialogViewModel(Device device) : this()
    {
        Device = device;
        FinalCost = device.Cost;
        CostText = FinalCost.ToString("0.##");
    }

    // Device information
    public Device Device
    {
        get => _device;
        set
        {
            _device = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TicketNumber));
            OnPropertyChanged(nameof(CustomerName));
            OnPropertyChanged(nameof(DeviceType));
            OnPropertyChanged(nameof(ReportedIssue));
            FinalCost = value.Cost;
            CostText = FinalCost.ToString("0.##");
        }
    }

    public string TicketNumber => Device?.TicketNumber ?? string.Empty;
    public string CustomerName => Device?.CustomerName ?? string.Empty;
    public string DeviceType => Device?.DeviceType ?? string.Empty;
    public string ReportedIssue => Device?.ReportedIssue ?? string.Empty;

    // Final details
    public decimal FinalCost
    {
        get => _finalCost;
        set
        {
            _finalCost = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayFinalCost));
            (MarkReadyCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    // Safe string binding for the TextBox to prevent InvalidCast when empty
    public string CostText
    {
        get => _costText;
        set
        {
            _costText = value;
            OnPropertyChanged();
            ParseAndApplyCost(_costText);
        }
    }

    private void ParseAndApplyCost(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            FinalCost = 0;
            CostInputError = string.Empty; // don't show error on empty; button stays disabled by CanMarkAsReady
            return;
        }

        if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ||
            decimal.TryParse(text, out d))
        {
            FinalCost = d;
            CostInputError = d <= 0 ? "القيمة يجب أن تكون أكبر من صفر" : string.Empty;
        }
        else
        {
            CostInputError = "من فضلك أدخل رقم صحيح";
        }
        (MarkReadyCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    public string FinalNotes
    {
        get => _finalNotes;
        set
        {
            _finalNotes = value;
            OnPropertyChanged();
        }
    }

    // Display properties
    public string DisplayFinalCost => $"{FinalCost:F2} جنيه";

    // Dialog result - IDialogViewModel implementation
    public bool? DialogResult
    {
        get => _dialogResult;
        set
        {
            _dialogResult = value;
            OnPropertyChanged();
        }
    }

    // Commands
    public RelayCommand MarkReadyCommand { get; }
    public RelayCommand CancelCommand { get; }

    // Events - Fixed: Using proper delegate type
    public event Action? RequestClose;

    // Mark as ready processing
    private async Task MarkAsReadyAsync()
    {
        try
        {
            if (FinalCost <= 0)
            {
                var dialog = App.GetService<IDialogService>();
                await dialog.ShowWarningDialogAsync("قيمة غير صحيحة", "لا يمكن تحديد تكلفة 0. من فضلك أدخل تكلفة صحيحة قبل التجهيز للتسليم.");
                return;
            }

            Log.Information("Marking device {TicketNumber} as ready with cost {FinalCost}",
                TicketNumber, FinalCost);

            var deviceService = App.GetService<DeviceService>();
            var userService = App.GetService<UserService>();

            var currentUser = userService.CurrentUser;
            if (currentUser == null)
            {
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowErrorDialogAsync(
                    "خطأ في النظام",
                    "لم يتم العثور على المستخدم الحالي"
                );
                return;
            }

            // persist notes into device object for downstream use
            Device.FinalNotes = FinalNotes;
            var success = await deviceService.UpdateToReadyAsync(
                Device.Id,
                currentUser.Id,
                currentUser.FullName,
                FinalCost,
                FinalNotes
            );

            if (success)
            {
                DialogResult = true;
                RequestClose?.Invoke();

                // Show success message
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowSuccessDialogAsync(
                    "تم بنجاح",
                    $"تم تحويل الجهاز {TicketNumber} إلى حالة جاهز للتسليم\nالتكلفة النهائية: {FinalCost:F2} جنيه"
                );
            }
            else
            {
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowErrorDialogAsync(
                    "خطأ في التحديث",
                    "فشل في تحديث حالة الجهاز. حاول مرة أخرى."
                );
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error marking device {TicketNumber} as ready", TicketNumber);

            var dialogService = App.GetService<IDialogService>();
            await dialogService.ShowErrorDialogAsync(
                "خطأ في التحديث",
                $"حدث خطأ أثناء تحديث حالة الجهاز: {ex.Message}"
            );
        }
    }

    private void CancelDialog()
    {
        DialogResult = false;
        RequestClose?.Invoke();
    }

    private bool CanMarkAsReady() => FinalCost > 0 && !string.IsNullOrWhiteSpace(TicketNumber);

    // Cost preset buttons
    public RelayCommand UseOriginalCostCommand => new(() => { FinalCost = Device?.Cost ?? 0; CostText = FinalCost.ToString("0.##"); });
    public RelayCommand Add50Command => new(() => { FinalCost += 50; CostText = FinalCost.ToString("0.##"); });
    public RelayCommand Add100Command => new(() => { FinalCost += 100; CostText = FinalCost.ToString("0.##"); });
    public RelayCommand Subtract50Command => new(() => { FinalCost = Math.Max(0, FinalCost - 50); CostText = FinalCost.ToString("0.##"); });

    public string CostInputError { get => _costInputError; private set { _costInputError = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasCostInputError)); } }
    public bool HasCostInputError => !string.IsNullOrEmpty(CostInputError);

    public void UpdateCostFromString(string? text)
    {
        // Keep compatibility with code-behind LostFocus handler
        ParseAndApplyCost(text);
    }
}