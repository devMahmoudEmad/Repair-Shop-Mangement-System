using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// Enhanced DeviceManagementViewModel with navigation awareness and improved dialog handling
/// </summary>
public class DeviceManagementViewModel : ViewModelBase, INavigationAware
{
    private readonly DeviceService _deviceService;
    private readonly UserService _userService;
    private readonly INavigationService _navigationService;

    public DeviceManagementViewModel(DeviceService deviceService, UserService userService, INavigationService navigationService)
    {
        _deviceService = deviceService;
        _userService = userService;
        _navigationService = navigationService;

        InitializeCommands();
        FilteredDevices = new ObservableCollection<Device>();

        // Listen for user changes to update IsAdmin
        _userService.CurrentUserChanged += (_, __) => OnPropertyChanged(nameof(IsAdmin));
    }

    #region Properties

    private ObservableCollection<Device> _devices = new();
    public ObservableCollection<Device> Devices
    {
        get => _devices;
        set => SetProperty(ref _devices, value);
    }

    private ObservableCollection<Device> _filteredDevices = new();
    public ObservableCollection<Device> FilteredDevices
    {
        get => _filteredDevices;
        set => SetProperty(ref _filteredDevices, value);
    }

    private Device? _selectedDevice;
    public Device? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            SetProperty(ref _selectedDevice, value);
            OnPropertyChanged(nameof(IsDeviceSelected));
            OnPropertyChanged(nameof(CanProcessPayment));
            OnPropertyChanged(nameof(CanStartWork));
            OnPropertyChanged(nameof(CanMarkReady));
            OnPropertyChanged(nameof(CanDeliverDevice));
        }
    }

    // Separate search fields - trigger full DB search
    private string _searchName = string.Empty;
    public string SearchName
    {
        get => _searchName;
        set { if (SetProperty(ref _searchName, value)) _ = LoadDevicesAsync(reset: true); }
    }

    private string _searchPhone = string.Empty;
    public string SearchPhone
    {
        get => _searchPhone;
        set { if (SetProperty(ref _searchPhone, value)) _ = LoadDevicesAsync(reset: true); }
    }

    private string _searchInvoiceNumber = string.Empty;
    public string SearchInvoiceNumber
    {
        get => _searchInvoiceNumber;
        set { if (SetProperty(ref _searchInvoiceNumber, value)) _ = LoadDevicesAsync(reset: true); }
    }

    private string _searchDeviceNumber = string.Empty;
    public string SearchDeviceNumber
    {
        get => _searchDeviceNumber;
        set { if (SetProperty(ref _searchDeviceNumber, value)) _ = LoadDevicesAsync(reset: true); }
    }

    private DeviceStatus? _statusFilter;
    public DeviceStatus? StatusFilter
    {
        get => _statusFilter;
        set
        {
            SetProperty(ref _statusFilter, value);
            // Reset overdue flag when switching explicit status filter
            if (value != null) ShowOverdueOnly = false;
            // Reload data when switching filters to ensure delivered devices are loaded from DB
            _ = LoadDevicesAsync();
        }
    }

    private bool _showOverdueOnly;
    public bool ShowOverdueOnly
    {
        get => _showOverdueOnly;
        set { if (SetProperty(ref _showOverdueOnly, value)) _ = LoadDevicesAsync(reset: true); }
    }

    private string? _filterPayment;
    public string? FilterPayment
    {
        get => _filterPayment;
        set
        {
            if (SetProperty(ref _filterPayment, value))
                _ = LoadDevicesAsync(reset: true);
        }
    }

    private DateTime? _filterFromDate;
    public DateTime? FilterFromDate
    {
        get => _filterFromDate;
        set
        {
            if (SetProperty(ref _filterFromDate, value))
                _ = LoadDevicesAsync(reset: true);
        }
    }

    private DateTime? _filterToDate;
    public DateTime? FilterToDate
    {
        get => _filterToDate;
        set
        {
            if (SetProperty(ref _filterToDate, value))
                _ = LoadDevicesAsync(reset: true);
        }
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            SetProperty(ref _statusMessage, value);
            OnPropertyChanged(nameof(HasStatusMessage));
        }
    }

    // Pagination properties
    private int _pageSize = 20;
    public int PageSize
    {
        get => _pageSize;
        set
        {
            SetProperty(ref _pageSize, value);
            _ = LoadDevicesAsync(reset: true);
        }
    }

    private int _currentPageIndex;
    public int CurrentPageIndex
    {
        get => _currentPageIndex;
        set => SetProperty(ref _currentPageIndex, value);
    }

    private int _totalPages;
    public int TotalPages
    {
        get => _totalPages;
        set => SetProperty(ref _totalPages, value);
    }

    // Computed Properties
    public bool IsDeviceSelected => SelectedDevice != null;
    public bool CanProcessPayment => SelectedDevice?.Status == DeviceStatus.Ready;
    public bool CanStartWork => SelectedDevice?.Status == DeviceStatus.Pending;
    public bool CanMarkReady => SelectedDevice?.Status == DeviceStatus.InProgress;
    public bool CanDeliverDevice => SelectedDevice?.Status == DeviceStatus.Ready &&
                                   (SelectedDevice?.PaymentStatus == PaymentStatus.FullyPaid);

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public int PendingCount => Devices.Count(d => d.Status == DeviceStatus.Pending);
    public int InProgressCount => Devices.Count(d => d.Status == DeviceStatus.InProgress);
    public int ReadyCount => Devices.Count(d => d.Status == DeviceStatus.Ready);
    public int DeliveredTodayCount => Devices.Count(d => d.DeliveredDate?.Date == DateTime.Now.Date);

    public bool HasDevices => Devices.Any();
    public bool HasFilteredDevices => FilteredDevices.Any();

    public bool IsAdmin => _userService.CurrentUser?.Role == UserRole.Admin;

    #endregion

    #region Commands

    public ICommand? AddDeviceCommand { get; private set; }
    public ICommand? EditDeviceCommand { get; private set; }
    public ICommand? DeleteDeviceCommand { get; private set; }
    public ICommand? ProcessPaymentCommand { get; private set; }
    public ICommand? StartWorkCommand { get; private set; }
    public ICommand? MarkReadyCommand { get; private set; }
    public ICommand? DeliverDeviceCommand { get; private set; }
    public ICommand? RefreshCommand { get; private set; }
    public ICommand? ClearFiltersCommand { get; private set; }
    public ICommand? NextPageCommand { get; private set; }
    public ICommand? PrevPageCommand { get; private set; }

    // Parameterized commands for list items (to avoid selection requirement)
    public AsyncRelayCommand<Device>? MarkInProgressCommand { get; private set; }
    public AsyncRelayCommand<Device>? MarkReadyForDeliveryCommand { get; private set; }
    public AsyncRelayCommand<Device>? MarkDeliveredCommand { get; private set; }
    public AsyncRelayCommand<Device>? ProcessPaymentForDeviceCommand { get; private set; }
    public AsyncRelayCommand<Device>? DeleteDeviceWithParamCommand { get; private set; }

    // Quick filter commands
    public ICommand? ShowAllCommand { get; private set; }
    public ICommand? ShowPendingCommand { get; private set; }
    public ICommand? ShowInProgressCommand { get; private set; }
    public ICommand? ShowReadyCommand { get; private set; }
    public ICommand? ShowDeliveredCommand { get; private set; }
    public ICommand? ShowOverdueCommand { get; private set; }

    private void InitializeCommands()
    {
        AddDeviceCommand = new AsyncRelayCommand(ShowAddDeviceDialogAsync);
        EditDeviceCommand = new AsyncRelayCommand(ShowEditDeviceDialogAsync, () => IsDeviceSelected);
        DeleteDeviceCommand = new AsyncRelayCommand(ShowDeleteDeviceDialogAsync, () => IsDeviceSelected);

        // Enhanced commands using NavigationService
        ProcessPaymentCommand = new AsyncRelayCommand(ProcessPaymentAsync, () => CanProcessPayment);
        StartWorkCommand = new AsyncRelayCommand(StartWorkAsync, () => CanStartWork);
        MarkReadyCommand = new AsyncRelayCommand(MarkReadyAsync, () => CanMarkReady);
        DeliverDeviceCommand = new AsyncRelayCommand(DeliverDeviceAsync, () => CanDeliverDevice);

        RefreshCommand = new AsyncRelayCommand(async () => await LoadDevicesAsync(reset: true));
        ClearFiltersCommand = new RelayCommand(() => ClearFilters());

        // Pagination commands
        NextPageCommand = new AsyncRelayCommand(async () => { if (CurrentPageIndex + 1 < TotalPages) { CurrentPageIndex++; await LoadDevicesAsync(); } });
        PrevPageCommand = new AsyncRelayCommand(async () => { if (CurrentPageIndex > 0) { CurrentPageIndex--; await LoadDevicesAsync(); } });

        // Parameterized versions used in item templates - use AsyncRelayCommand<T> to avoid async void
        MarkInProgressCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) { SelectedDevice = d; await StartWorkAsync(); } }, d => d != null && d.Status == DeviceStatus.Pending);
        MarkReadyForDeliveryCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) { SelectedDevice = d; await MarkReadyAsync(); } }, d => d != null && d.Status == DeviceStatus.InProgress);
        MarkDeliveredCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) { SelectedDevice = d; await DeliverDeviceAsync(); } }, d => d != null && d.Status == DeviceStatus.Ready && d.PaymentStatus == PaymentStatus.FullyPaid);
        ProcessPaymentForDeviceCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) { SelectedDevice = d; await ProcessPaymentAsync(); } }, d => d != null && d.Status == DeviceStatus.Ready);
        DeleteDeviceWithParamCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) { SelectedDevice = d; await ShowDeleteDeviceDialogAsync(); } }, d => d != null);

        // Quick filter commands - overdue included
        ShowAllCommand = new RelayCommand(() => { ShowOverdueOnly = false; StatusFilter = null; });
        ShowPendingCommand = new RelayCommand(() => { ShowOverdueOnly = false; StatusFilter = DeviceStatus.Pending; });
        ShowInProgressCommand = new RelayCommand(() => { ShowOverdueOnly = false; StatusFilter = DeviceStatus.InProgress; });
        ShowReadyCommand = new RelayCommand(() => { ShowOverdueOnly = false; StatusFilter = DeviceStatus.Ready; });
        ShowDeliveredCommand = new RelayCommand(() => { ShowOverdueOnly = false; StatusFilter = DeviceStatus.Delivered; });
        ShowOverdueCommand = new RelayCommand(() => { ShowOverdueOnly = true; StatusFilter = DeviceStatus.InProgress; });
    }

    #endregion

    #region INavigationAware Implementation

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        try
        {
            Serilog.Log.Information("Navigated to DeviceManagement with parameter: {Parameter}", parameter?.ToString() ?? "null");

            // Load devices when navigating to this view
            await LoadDevicesAsync();

            // If a device ID is passed, select that device
            if (parameter is int deviceId)
            {
                var device = Devices.FirstOrDefault(d => d.Id == deviceId);
                if (device != null)
                {
                    SelectedDevice = device;
                    StatusMessage = $"تم تحديد الجهاز رقم {device.TicketNumber}";
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error in OnNavigatedToAsync for DeviceManagement");
            StatusMessage = "خطأ في تحميل البيانات";
        }
    }

    public async Task OnNavigatedFromAsync()
    {
        try
        {
            Serilog.Log.Information("Navigating away from DeviceManagement");

            // Clear selection and filters when leaving
            SelectedDevice = null;
            StatusMessage = string.Empty;

            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error in OnNavigatedFromAsync for DeviceManagement");
        }
    }

    #endregion

    #region Device Operations

    private async Task LoadDevicesAsync(bool reset = false)
    {
        try
        {
            IsLoading = true;
            if (reset) CurrentPageIndex = 0;

            // Build search criteria combining filters and search terms
            var criteria = new AbuEishaRepairShop.Desktop.Repositories.Interfaces.DeviceSearchCriteria();

            // Apply search terms
            // Search by InvoiceId (immutable)
            if (!string.IsNullOrWhiteSpace(SearchInvoiceNumber) && long.TryParse(SearchInvoiceNumber, out var invId))
                criteria.InvoiceId = invId;
            // Search by legacy device ticket number
            if (!string.IsNullOrWhiteSpace(SearchDeviceNumber))
                criteria.DeviceNumber = SearchDeviceNumber;
            if (!string.IsNullOrWhiteSpace(SearchName))
                criteria.CustomerName = SearchName;
            if (!string.IsNullOrWhiteSpace(SearchPhone))
                criteria.CustomerPhone = SearchPhone;

            // Apply status filter
            if (ShowOverdueOnly)
            {
                criteria.Status = DeviceStatus.InProgress;
                criteria.ToDate = DateTime.Now.AddDays(-7);
            }
            else if (StatusFilter.HasValue)
            {
                criteria.Status = StatusFilter.Value;
            }

            // Apply payment filter
            if (!string.IsNullOrEmpty(FilterPayment))
            {
                criteria.PaymentStatus = FilterPayment switch
                {
                    "FullyPaid" => PaymentStatus.FullyPaid,
                    "PartiallyPaid" => PaymentStatus.PartiallyPaid,
                    "Unpaid" => PaymentStatus.Unpaid,
                    _ => null
                };
            }

            // Apply date filters
            if (FilterFromDate.HasValue)
                criteria.FromDate = FilterFromDate.Value;
            if (FilterToDate.HasValue)
                criteria.ToDate = FilterToDate.Value;

            // Check if we have any search criteria (filters or search terms)
            bool hasAnyCriteria = !string.IsNullOrWhiteSpace(SearchInvoiceNumber) ||
                                  !string.IsNullOrWhiteSpace(SearchDeviceNumber) ||
                                  !string.IsNullOrWhiteSpace(SearchName) ||
                                  !string.IsNullOrWhiteSpace(SearchPhone) ||
                                  ShowOverdueOnly ||
                                  StatusFilter.HasValue ||
                                  !string.IsNullOrEmpty(FilterPayment) ||
                                  FilterFromDate.HasValue ||
                                  FilterToDate.HasValue;

            PagedResult<Device> page;

            if (hasAnyCriteria)
            {
                // Use search with criteria
                page = await _deviceService.SearchDevicesPagedAsync(criteria, CurrentPageIndex, PageSize);
            }
            else
            {
                // No filters, load all active devices
                page = await _deviceService.GetActiveDevicesPagedAsync(CurrentPageIndex, PageSize);
            }

            Devices.Clear();
            foreach (var d in page.Items) Devices.Add(d);
            TotalPages = page.TotalCount == 0 ? 1 : (int)Math.Ceiling(page.TotalCount / (double)PageSize);

            // Copy to filtered collection (no client-side filtering needed anymore)
            FilteredDevices.Clear();
            foreach (var d in Devices) FilteredDevices.Add(d);

            // Status message reflects the current view
            if (hasAnyCriteria)
            {
                var searchInfo = "";
                if (!string.IsNullOrWhiteSpace(SearchInvoiceNumber)) searchInfo += $" فاتورة:{SearchInvoiceNumber}";
                if (!string.IsNullOrWhiteSpace(SearchDeviceNumber)) searchInfo += $" جهاز:{SearchDeviceNumber}";
                if (!string.IsNullOrWhiteSpace(SearchName)) searchInfo += $" اسم:{SearchName}";
                if (!string.IsNullOrWhiteSpace(SearchPhone)) searchInfo += $" هاتف:{SearchPhone}";

                if (ShowOverdueOnly)
                {
                    StatusMessage = $"تم عرض {page.TotalCount} جهاز متأخر{searchInfo}";
                }
                else if (StatusFilter.HasValue)
                {
                    StatusMessage = $"تم عرض {page.TotalCount} جهاز للحالة {GetStatusDisplay(StatusFilter.Value)}{searchInfo}";
                }
                else
                {
                    StatusMessage = $"تم عرض {page.TotalCount} جهاز{searchInfo}";
                }
            }
            else
            {
                StatusMessage = $"تم عرض {page.TotalCount} جهاز نشط";
            }

            OnPropertyChanged(nameof(PendingCount));
            OnPropertyChanged(nameof(InProgressCount));
            OnPropertyChanged(nameof(ReadyCount));
            OnPropertyChanged(nameof(DeliveredTodayCount));
            OnPropertyChanged(nameof(HasDevices));
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error loading devices");
            StatusMessage = "خطأ في تحميل الأجهزة";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string GetStatusDisplay(DeviceStatus status) => status switch
    {
        DeviceStatus.Pending => "معلق",
        DeviceStatus.InProgress => "قيد العمل",
        DeviceStatus.Ready => "جاهز",
        DeviceStatus.Delivered => "مُسلم",
        _ => status.ToString()
    };

    private async Task DeliverDeviceAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            if (SelectedDevice.PaymentStatus != PaymentStatus.FullyPaid)
            {
                var dialog = App.GetService<IDialogService>();
                await dialog.ShowWarningDialogAsync("لا يمكن التسليم", "يجب سداد كامل المبلغ قبل التسليم.");
                return;
            }

            Serilog.Log.Information("Showing delivery confirmation for device {Ticket}", SelectedDevice.TicketNumber);

            // Show delivery confirmation dialog with print option
            var delivered = await _navigationService.ShowDeliveryConfirmationDialogAsync(SelectedDevice);

            if (delivered)
            {
                StatusMessage = $"تم تسليم الجهاز رقم {SelectedDevice.TicketNumber} بنجاح";
                await LoadDevicesAsync();
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error delivering device {Ticket}", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في تسليم الجهاز";
        }
    }

    private async Task ProcessPaymentAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            Serilog.Log.Information("Processing payment for device {Ticket}", SelectedDevice.TicketNumber);
            var result = await _navigationService.ShowPaymentDialogAsync(SelectedDevice);
            // Always refresh after dialog closes to reflect any changes
            await LoadDevicesAsync();
            if (result)
            {
                StatusMessage = $"تم تحديث الدفعة للجهاز رقم {SelectedDevice.TicketNumber}";
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error processing payment for device {Ticket}", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في معالجة الدفعة";
        }
    }

    private async Task StartWorkAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            Serilog.Log.Information("Starting work on device {Ticket}", SelectedDevice.TicketNumber);

            // Use NavigationService to show work progress dialog
            var result = await _navigationService.ShowWorkProgressDialogAsync(SelectedDevice);

            if (result)
            {
                StatusMessage = $"تم بدء العمل على الجهاز رقم {SelectedDevice.TicketNumber}";
                await LoadDevicesAsync(); // Refresh to show updated status
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error starting work on device {Ticket}", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في بدء العمل على الجهاز";
        }
    }

    private async Task MarkReadyAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            Serilog.Log.Information("Marking device {Ticket} as ready", SelectedDevice.TicketNumber);

            // Use NavigationService to show ready for delivery dialog
            var result = await _navigationService.ShowReadyForDeliveryDialogAsync(SelectedDevice);

            if (result)
            {
                StatusMessage = $"تم تجهيز الجهاز رقم {SelectedDevice.TicketNumber} للتسليم";
                await LoadDevicesAsync(); // Refresh to show updated status
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error marking device {Ticket} as ready", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في تجهيز الجهاز للتسليم";
        }
    }

    private async Task ShowDeleteDeviceDialogAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            Serilog.Log.Information("Showing delete dialog for device {Ticket}", SelectedDevice.TicketNumber);

            // Use NavigationService to show delete device dialog
            var result = await _navigationService.ShowDeleteDeviceDialogAsync(SelectedDevice);

            if (result)
            {
                StatusMessage = $"تم حذف الجهاز رقم {SelectedDevice.TicketNumber}";
                await LoadDevicesAsync(); // Refresh to remove deleted device
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error showing delete dialog for device {Ticket}", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في حذف الجهاز";
        }
    }

    private async Task ShowAddDeviceDialogAsync()
    {
        try
        {
            Serilog.Log.Information("Showing add device dialog");

            var vm = await _navigationService.ShowAddDeviceDialogAsync();
            if (vm?.DialogResult == true && vm.CreatedDevice != null)
            {
                StatusMessage = $"تم إضافة الجهاز رقم {vm.CreatedDevice.TicketNumber}";
                await LoadDevicesAsync();
                SelectedDevice = Devices.FirstOrDefault(d => d.Id == vm.CreatedDevice.Id);

                // Show success dialog after list refresh (owner is the main window)
                var dialog = App.GetService<IDialogService>();
                await dialog.ShowSuccessDialogAsync("تمت الإضافة", $"تم إضافة الجهاز برقم {vm.CreatedDevice.TicketNumber}");
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error showing add device dialog");
            StatusMessage = "خطأ في إضافة جهاز جديد";
        }
    }

    private async Task ShowEditDeviceDialogAsync()
    {
        if (SelectedDevice == null) return;

        try
        {
            Serilog.Log.Information("Showing edit dialog for device {TicketNumber}", SelectedDevice.TicketNumber);

            // TODO: Implement edit device dialog with NavigationService
            // For now, just refresh the list
            StatusMessage = $"تعديل الجهاز رقم {SelectedDevice.TicketNumber} - قريباً";
            await LoadDevicesAsync();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error showing edit dialog for device {TicketNumber}", SelectedDevice?.TicketNumber);
            StatusMessage = "خطأ في تعديل الجهاز";
        }
    }

    #endregion

    #region Filtering

    private void ApplyFilter()
    {
        // This method is now only used for payment and date filters that weren't moved to LoadDevicesAsync
        // Most filtering is now done at the repository level in LoadDevicesAsync
        // Keeping this for compatibility but it now just copies Devices to FilteredDevices
        try
        {
            FilteredDevices.Clear();
            foreach (var device in Devices)
            {
                FilteredDevices.Add(device);
            }

            OnPropertyChanged(nameof(HasFilteredDevices));

            Serilog.Log.Debug("Updated filtered devices - {FilteredCount} devices shown",
                FilteredDevices.Count);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error applying device filter");
        }
    }

    private void ClearFilters()
    {
        SearchName = string.Empty;
        SearchPhone = string.Empty;
        SearchInvoiceNumber = string.Empty;
        SearchDeviceNumber = string.Empty;
        ShowOverdueOnly = false;
        StatusFilter = null;
        FilterPayment = null;
        FilterFromDate = null;
        FilterToDate = null;
        StatusMessage = "تم إلغاء الفلاتر";
    }

    #endregion
}