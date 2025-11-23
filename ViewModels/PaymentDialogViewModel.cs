using System;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Views;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class PaymentDialogViewModel : ViewModelBase, IDialogViewModel
{
    private Device _device;
    private decimal _paymentAmount;
    private decimal _discountAmount;
    private bool _isDiscounted;
    private string _paymentNotes = string.Empty;
    private bool? _dialogResult;

    public PaymentDialogViewModel()
    {
        _device = new Device();
        PayCommand = new RelayCommand(async () => await ProcessPaymentAsync(), () => CanProcessPayment());
        CancelCommand = new RelayCommand(() => CancelPayment());
        ApplyDiscountCommand = new RelayCommand(() => { IsDiscounted = true; });
        PayFullAmountCommand = new RelayCommand(() => PaymentAmount = ComputedRemaining);
        ClearDiscountCommand = new RelayCommand(() => { IsDiscounted = false; DiscountAmount = 0; });
        Apply5PercentDiscountCommand = new RelayCommand(() => { IsDiscounted = true; DiscountAmount = Math.Round(TotalCost * 0.05m, 2); });
        Apply10PercentDiscountCommand = new RelayCommand(() => { IsDiscounted = true; DiscountAmount = Math.Round(TotalCost * 0.10m, 2); });
    }

    public PaymentDialogViewModel(Device device) : this()
    {
        Device = device;
        PaymentAmount = device.RemainingAmount > 0 ? device.RemainingAmount : ComputedRemaining;
    }

    public Device Device
    {
        get => _device;
        set
        {
            _device = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DeviceNumber));
            OnPropertyChanged(nameof(CustomerName));
            OnPropertyChanged(nameof(TotalCost));
            OnPropertyChanged(nameof(PaidAmount));
            OnPropertyChanged(nameof(RemainingAmount));
            OnPropertyChanged(nameof(DisplayRemainingAmount));
            OnPropertyChanged(nameof(DisplayTotalCost));
            OnPropertyChanged(nameof(DisplayPaidAmount));
            OnPropertyChanged(nameof(PreviousPaymentInfo));
            OnPropertyChanged(nameof(ComputedRemaining));
            OnPropertyChanged(nameof(DisplayComputedRemaining));
            (PayCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public string DeviceNumber => Device?.TicketNumber ?? string.Empty;
    public string CustomerName => Device?.CustomerName ?? string.Empty;
    public decimal TotalCost => Device?.Cost ?? 0;
    public decimal PaidAmount => Device?.PaidAmount ?? 0;
    public decimal RemainingAmount => Device?.RemainingAmount ?? 0;

    public decimal PaymentAmount
    {
        get => _paymentAmount;
        set
        {
            var clamped = value;
            if (clamped < 0) clamped = 0;
            var max = ComputedRemaining;
            if (clamped > max) clamped = max;
            _paymentAmount = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayPaymentAmount));
            OnPropertyChanged(nameof(NewRemainingAmount));
            OnPropertyChanged(nameof(DisplayNewRemainingAmount));
            OnPropertyChanged(nameof(IsValid));
            (PayCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public decimal DiscountAmount
    {
        get => _discountAmount;
        set
        {
            _discountAmount = Math.Max(0, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayDiscountAmount));
            OnPropertyChanged(nameof(AdjustedCost));
            OnPropertyChanged(nameof(DisplayAdjustedCost));
            OnPropertyChanged(nameof(ComputedRemaining));
            OnPropertyChanged(nameof(DisplayComputedRemaining));
            PaymentAmount = Math.Min(PaymentAmount, ComputedRemaining);
            OnPropertyChanged(nameof(NewRemainingAmount));
            OnPropertyChanged(nameof(DisplayNewRemainingAmount));
            OnPropertyChanged(nameof(IsValid));
            (PayCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public bool IsDiscounted
    {
        get => _isDiscounted;
        set
        {
            _isDiscounted = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AdjustedCost));
            OnPropertyChanged(nameof(DisplayAdjustedCost));
            OnPropertyChanged(nameof(ComputedRemaining));
            OnPropertyChanged(nameof(DisplayComputedRemaining));
            PaymentAmount = Math.Min(PaymentAmount, ComputedRemaining);
            OnPropertyChanged(nameof(NewRemainingAmount));
            OnPropertyChanged(nameof(DisplayNewRemainingAmount));
            OnPropertyChanged(nameof(ShowDiscountInput));
            OnPropertyChanged(nameof(IsValid));
            if (!value)
            {
                DiscountAmount = 0;
            }
            (PayCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public string PaymentNotes
    {
        get => _paymentNotes;
        set
        {
            _paymentNotes = value;
            OnPropertyChanged();
        }
    }

    public decimal AdjustedCost => IsDiscounted ? Math.Max(0, TotalCost - DiscountAmount) : TotalCost;
    public decimal ComputedRemaining => Math.Max(0, AdjustedCost - PaidAmount);
    public decimal NewRemainingAmount => Math.Max(0, ComputedRemaining - PaymentAmount);

    public string DisplayRemainingAmount => $"{RemainingAmount:F2} جنيه";
    public string DisplayComputedRemaining => $"{ComputedRemaining:F2} جنيه";
    public string DisplayPaymentAmount => $"{PaymentAmount:F2} جنيه";
    public string DisplayDiscountAmount => $"{DiscountAmount:F2} جنيه";
    public string DisplayAdjustedCost => $"{AdjustedCost:F2} جنيه";
    public string DisplayNewRemainingAmount => $"{NewRemainingAmount:F2} جنيه";
    public string DisplayTotalCost => $"{TotalCost:F2} جنيه";
    public string DisplayPaidAmount => $"{PaidAmount:F2} جنيه";
    public string PreviousPaymentInfo => $"مدفوع: {PaidAmount:F2} جنيه | متبقي: {ComputedRemaining:F2} جنيه";

    public bool ShowDiscountInput => IsDiscounted;
    public bool IsValid => CanProcessPayment();

    public bool? DialogResult
    {
        get => _dialogResult;
        set
        {
            _dialogResult = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand PayCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ApplyDiscountCommand { get; }

    public RelayCommand PayFullAmountCommand { get; }

    public RelayCommand Apply5PercentDiscountCommand { get; }
    public RelayCommand Apply10PercentDiscountCommand { get; }
    public RelayCommand ClearDiscountCommand { get; }

    public event Action? RequestClose;

    private async Task ProcessPaymentAsync()
    {
        try
        {
            if (PaymentAmount <= 0)
            {
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowWarningDialogAsync("قيمة غير صحيحة", "لا يمكن دفع مبلغ 0. من فضلك أدخل مبلغاً صحيحاً.");
                return;
            }

            Log.Information("Processing payment for device {TicketNumber}: Amount={PaymentAmount}, Discount={DiscountAmount}", DeviceNumber, PaymentAmount, DiscountAmount);
            var deviceService = App.GetService<DeviceService>();
            var userService = App.GetService<UserService>();
            var currentUser = userService?.CurrentUser;
            var success = await deviceService.ProcessPaymentAsync(Device.Id, PaymentAmount, IsDiscounted, DiscountAmount, currentUser?.Id ?? 0, currentUser?.FullName ?? "System");

            if (success)
            {
                DialogResult = true;
                RequestClose?.Invoke();

                var dialogService = App.GetService<IDialogService>();

                // Calculate new remaining amount after this payment
                var newRemainingAmount = Math.Max(0, AdjustedCost - (PaidAmount + PaymentAmount));

                // Show success message
                await dialogService.ShowSuccessDialogAsync("تم الدفع بنجاح",
                    $"تم دفع مبلغ {PaymentAmount:F2} جنيه بنجاح\nالمبلغ المتبقي: {newRemainingAmount:F2} جنيه");

                // If device is now fully paid, prompt for immediate delivery
                if (newRemainingAmount <= 0)
                {
                    var deliverNow = await dialogService.ShowConfirmationDialogAsync(
                        "الجهاز مدفوع بالكامل",
                        "تم سداد كامل المبلغ. هل تريد تسليم الجهاز الآن؟",
                        "تسليم الآن",
                        "تسليم لاحقاً");

                    if (deliverNow)
                    {
                        // Refresh device data to get updated payment status
                        var updatedDevice = await deviceService.GetDeviceByIdAsync(Device.Id);
                        if (updatedDevice != null && updatedDevice.Status == DeviceStatus.Ready)
                        {
                            // Show delivery confirmation dialog
                            var navigationService = App.GetService<INavigationService>();
                            var delivered = await navigationService.ShowDeliveryConfirmationDialogAsync(updatedDevice);

                            if (delivered)
                            {
                                Log.Information("Device {TicketNumber} delivered immediately after payment", DeviceNumber);
                            }
                        }
                        else
                        {
                            await dialogService.ShowWarningDialogAsync(
                                "لا يمكن التسليم الآن",
                                "الجهاز غير جاهز للتسليم بعد. يجب أن تكون حالة الجهاز 'جاهز' للتسليم.");
                        }
                    }
                }
            }
            else
            {
                var dialogService3 = App.GetService<IDialogService>();
                await dialogService3.ShowErrorDialogAsync("خطأ في الدفع", "فشل في معالجة عملية الدفع. حاول مرة أخرى.");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error processing payment for device {TicketNumber}", DeviceNumber);
            var dialogService = App.GetService<IDialogService>();
            await dialogService.ShowErrorDialogAsync("خطأ في الدفع", $"حدث خطأ أثناء معالجة الدفع: {ex.Message}");
        }
    }

    private void CancelPayment()
    {
        DialogResult = false;
        RequestClose?.Invoke();
    }

    private bool CanProcessPayment()
    {
        return PaymentAmount > 0 && PaymentAmount <= ComputedRemaining && (!IsDiscounted || DiscountAmount >= 0) && (AdjustedCost >= 0);
    }
}