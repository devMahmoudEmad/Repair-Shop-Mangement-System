using System;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// ViewModel for delivery confirmation dialog with optional invoice printing
/// </summary>
public class DeliveryConfirmationDialogViewModel : ViewModelBase
{
    private readonly Device _device;
    private readonly InvoiceService _invoiceService;
    private readonly DeviceService _deviceService;
    private readonly UserService _userService;

    private bool _printInvoice = true;
    private bool? _dialogResult;
    private bool _isProcessing;

    public DeliveryConfirmationDialogViewModel(
        Device device,
        InvoiceService invoiceService,
        DeviceService deviceService,
        UserService userService)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _invoiceService = invoiceService ?? throw new ArgumentNullException(nameof(invoiceService));
        _deviceService = deviceService ?? throw new ArgumentNullException(nameof(deviceService));
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));

        DeliverCommand = new AsyncRelayCommand(DeliverAsync, () => !IsProcessing);
        CancelCommand = new RelayCommand(Cancel);
    }

    #region Properties

    public Device Device => _device;

    public string DeviceInfo => $"{_device.TicketNumber} - {_device.CustomerName}";
    public string DeviceDetails => $"{_device.DeviceType} | {_device.ReportedIssue}";
    public string PaymentInfo => $"التكلفة: {_device.Cost:F2} جنيه | المدفوع: {_device.PaidAmount:F2} جنيه | المتبقي: {_device.RemainingAmount:F2} جنيه";
    public string PaymentStatusText => _device.PaymentStatus == PaymentStatus.FullyPaid
        ? "✅ مدفوع بالكامل"
        : $"⚠️ متبقي {_device.RemainingAmount:F2} جنيه";

    public bool IsFullyPaid => _device.PaymentStatus == PaymentStatus.FullyPaid;

    public bool PrintInvoice
    {
        get => _printInvoice;
        set => SetProperty(ref _printInvoice, value);
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        set
        {
            SetProperty(ref _isProcessing, value);
            DeliverCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool? DialogResult
    {
        get => _dialogResult;
        set => SetProperty(ref _dialogResult, value);
    }

    #endregion

    #region Commands

    public AsyncRelayCommand DeliverCommand { get; }
    public RelayCommand CancelCommand { get; }

    #endregion

    #region Events

    public event Action? RequestClose;

    #endregion

    #region Methods

    private async Task DeliverAsync()
    {
        try
        {
            IsProcessing = true;

            var currentUser = _userService.CurrentUser;
            if (currentUser == null)
            {
                Log.Warning("No current user found for delivery");
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowErrorDialogAsync("خطأ", "لم يتم العثور على المستخدم الحالي");
                return;
            }

            Log.Information("Delivering device {TicketNumber} by user {UserName}, PrintInvoice={PrintInvoice}",
                _device.TicketNumber, currentUser.FullName, PrintInvoice);

            // Check payment status
            if (_device.PaymentStatus != PaymentStatus.FullyPaid)
            {
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowWarningDialogAsync(
                    "لا يمكن التسليم",
                    "يجب سداد كامل المبلغ قبل التسليم. المتبقي: " + _device.RemainingAmount.ToString("F2") + " جنيه");
                return;
            }

            // Generate invoice if requested
            if (PrintInvoice)
            {
                Log.Information("Generating invoice for device {TicketNumber}", _device.TicketNumber);
                var invoicePath = await _invoiceService.GenerateAndOpenAsync(_device.Id);

                if (string.IsNullOrEmpty(invoicePath))
                {
                    Log.Warning("Failed to generate invoice for device {TicketNumber}", _device.TicketNumber);
                    var dialogService = App.GetService<IDialogService>();
                    var continueWithoutInvoice = await dialogService.ShowConfirmationDialogAsync(
                        "فشل طباعة الفاتورة",
                        "لم يتم إنشاء الفاتورة بنجاح. هل تريد المتابعة بدون طباعة؟");

                    if (!continueWithoutInvoice)
                    {
                        IsProcessing = false;
                        return;
                    }
                }
                else
                {
                    Log.Information("Invoice generated successfully at {InvoicePath}", invoicePath);
                }
            }
            else
            {
                // Ensure an invoice record is created even when not printing, to finalize revenue
                try
                {
                    var invNumSvc = App.GetService<InvoiceNumberService>();
                    if (invNumSvc != null)
                    {
                        await invNumSvc.CreateInvoiceAsync(_device.Id, null, _device.Cost);
                        Log.Information("Invoice record created without printing for device {TicketNumber}", _device.TicketNumber);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to create non-printed invoice record for device {TicketNumber}", _device.TicketNumber);
                }
            }

            // Deliver the device
            var (success, errorMessage) = await _deviceService.DeliverIfFullyPaidAsync(
                _device.Id,
                currentUser.Id,
                currentUser.FullName,
                PrintInvoice ? "تم التسليم مع طباعة الفاتورة" : "تم التسليم بدون طباعة");

            if (success)
            {
                Log.Information("Device {TicketNumber} delivered successfully", _device.TicketNumber);
                DialogResult = true;
                RequestClose?.Invoke();

                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowSuccessDialogAsync(
                    "تم التسليم بنجاح",
                    $"تم تسليم الجهاز رقم {_device.TicketNumber} للعميل {_device.CustomerName}" +
                    (PrintInvoice ? "\n\nتم طباعة الفاتورة" : ""));
            }
            else
            {
                Log.Error("Failed to deliver device {TicketNumber}: {Error}", _device.TicketNumber, errorMessage);
                var dialogService = App.GetService<IDialogService>();
                await dialogService.ShowErrorDialogAsync(
                    "فشل التسليم",
                    errorMessage ?? "حدث خطأ أثناء تسليم الجهاز");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error delivering device {TicketNumber}", _device.TicketNumber);
            var dialogService = App.GetService<IDialogService>();
            await dialogService.ShowErrorDialogAsync(
                "خطأ في التسليم",
                $"حدث خطأ غير متوقع: {ex.Message}");
        }
        finally
        {
            IsProcessing = false;
        }
    }

    private void Cancel()
    {
        Log.Information("Delivery cancelled for device {TicketNumber}", _device.TicketNumber);
        DialogResult = false;
        RequestClose?.Invoke();
    }

    #endregion
}
