using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class DashboardViewModel : ResponsiveViewModelBase, INavigationAware
{
    private readonly DeviceService _deviceService;
    private readonly UserService _userService;
    private readonly INavigationService _navigationService;
    private readonly IDialogService _dialogService;
    private readonly SalesService _salesService;

    public DashboardViewModel(
        DeviceService deviceService,
        UserService userService,
        INavigationService navigationService,
        IDialogService dialogService,
        SalesService salesService)
    {
        _deviceService = deviceService;
        _userService = userService;
        _navigationService = navigationService;
        _dialogService = dialogService;
        _salesService = salesService;

        InitializeCommands();
        ReadyDevices = new ObservableCollection<Device>();
        ReadyDevices.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(HasReadyDevices)); OnPropertyChanged(nameof(NoReadyDevices)); };
        RecentSales = new ObservableCollection<Sale>();

        _deviceService.PaymentProcessed += OnPaymentProcessed;
        _deviceService.DeviceStatusChanged += OnDeviceStatusChanged;
        _salesService.SaleAdded += s => _ = RefreshSalesRevenueAsync();
    }

    public ObservableCollection<Device> ReadyDevices { get; }
    public bool HasReadyDevices => ReadyDevices.Count > 0;
    public bool NoReadyDevices => ReadyDevices.Count == 0;

    public ObservableCollection<Sale> RecentSales { get; }

    // Search properties for ready devices
    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _ = LoadReadyDevicesAsync(reset: true); }
    }

    private int _pageSize = 20; public int PageSize { get => _pageSize; set => SetProperty(ref _pageSize, value); }
    private int _currentPageIndex; public int CurrentPageIndex { get => _currentPageIndex; set => SetProperty(ref _currentPageIndex, value); }
    private int _totalPages; public int TotalPages { get => _totalPages; set => SetProperty(ref _totalPages, value); }
    public ICommand? NextPageCommand { get; private set; }
    public ICommand? PrevPageCommand { get; private set; }

    // Device revenues
    private decimal _todayRevenue; public decimal TodayRevenue { get => _todayRevenue; set => SetProperty(ref _todayRevenue, value); }

    // Sales revenue categories
    private decimal _partsRevenue; public decimal PartsRevenue { get => _partsRevenue; set => SetProperty(ref _partsRevenue, value); }
    private decimal _rechargeRevenue; public decimal RechargeRevenue { get => _rechargeRevenue; set => SetProperty(ref _rechargeRevenue, value); }
    private decimal _otherRevenue; public decimal OtherRevenue { get => _otherRevenue; set => SetProperty(ref _otherRevenue, value); }
    public decimal TotalSalesRevenue => PartsRevenue + RechargeRevenue + OtherRevenue;

    // Stats
    private int _totalActiveDevices; public int TotalActiveDevices { get => _totalActiveDevices; set => SetProperty(ref _totalActiveDevices, value); }
    private int _pendingDevices; public int PendingDevices { get => _pendingDevices; set => SetProperty(ref _pendingDevices, value); }
    private int _inProgressDevices; public int InProgressDevices { get => _inProgressDevices; set => SetProperty(ref _inProgressDevices, value); }
    private int _readyDevicesCount; public int ReadyDevicesCount { get => _readyDevicesCount; set => SetProperty(ref _readyDevicesCount, value); }
    private int _deliveredTodayDevices; public int DeliveredTodayDevices { get => _deliveredTodayDevices; set => SetProperty(ref _deliveredTodayDevices, value); }
    private int _pendingPayments; public int PendingPayments { get => _pendingPayments; set => SetProperty(ref _pendingPayments, value); }
    private int _overdueDevicesCount; public int OverdueDevicesCount { get => _overdueDevicesCount; set => SetProperty(ref _overdueDevicesCount, value); }
    private decimal _weekRevenue; public decimal WeekRevenue { get => _weekRevenue; set => SetProperty(ref _weekRevenue, value); }
    private decimal _monthRevenue; public decimal MonthRevenue { get => _monthRevenue; set => SetProperty(ref _monthRevenue, value); }
    private DateTime _lastUpdated = DateTime.Now; public DateTime LastUpdated { get => _lastUpdated; set => SetProperty(ref _lastUpdated, value); }
    private bool _autoRefreshEnabled = true; public bool AutoRefreshEnabled { get => _autoRefreshEnabled; set => SetProperty(ref _autoRefreshEnabled, value); }
    public User? CurrentUser { get; private set; }
    public bool IsAdmin { get; private set; }

    private double _scale = 1.0;
    public double Scale { get => _scale; set => SetProperty(ref _scale, value); }

    public ICommand? RefreshCommand { get; private set; }
    public ICommand? AddDeviceCommand { get; private set; }
    public ICommand? AddSaleCommand { get; private set; }
    public AsyncRelayCommand<Device>? DeliverCommand { get; private set; }
    public AsyncRelayCommand<Device>? PayCommand { get; private set; }

    private void InitializeCommands()
    {
        RefreshCommand = new ResponsiveAsyncCommand(this, RefreshDashboardAsync);
        AddDeviceCommand = new AsyncRelayCommand(async () =>
        {
            var vm = await _navigationService.ShowAddDeviceDialogAsync();
            if (vm?.DialogResult == true)
                await LoadReadyDevicesAsync(true);
        });
        AddSaleCommand = new AsyncRelayCommand(async () =>
        {
            var saleVm = await _dialogService.ShowSaleDialogAsync();
            if (saleVm?.DialogResult == true)
            {
                await LoadRecentSalesAsync();
                await RefreshSalesRevenueAsync();
            }
        });
        DeliverCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) await DeliverDeviceAsync(d); }, d => d != null && d.Status == DeviceStatus.Ready && d.PaymentStatus == PaymentStatus.FullyPaid);
        PayCommand = new AsyncRelayCommand<Device>(async d => { if (d != null) await ProcessPaymentAsync(d); }, d => d != null && d.Status == DeviceStatus.Ready);
        NextPageCommand = new ResponsiveAsyncCommand(this, async () =>
        {
            if (CurrentPageIndex + 1 < TotalPages)
            {
                CurrentPageIndex++;
                await LoadReadyDevicesPageAsync();
            }
        });
        PrevPageCommand = new ResponsiveAsyncCommand(this, async () =>
        {
            if (CurrentPageIndex > 0)
            {
                CurrentPageIndex--;
                await LoadReadyDevicesPageAsync();
            }
        });
    }

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        CurrentUser = _userService.CurrentUser;
        IsAdmin = CurrentUser?.Role == UserRole.Admin;
        OnPropertyChanged(nameof(IsAdmin));
        await ExecuteWithLoadingAsync(async progress =>
        {
            progress.Report("تحميل الإحصائيات...");
            await LoadDashboardStatsAsync();
            progress.Report("تحميل المبيعات...");
            await LoadRecentSalesAsync();
            await RefreshSalesRevenueAsync();
            progress.Report("تحميل الأجهزة الجاهزة...");
            await LoadReadyDevicesAsync(true);
        }, "جاري التحميل", showSuccessMessage: false);
        if (AutoRefreshEnabled) _ = Task.Run(AutoRefreshLoopAsync);
    }

    public Task OnNavigatedFromAsync() { AutoRefreshEnabled = false; return Task.CompletedTask; }
    Task INavigationAware.OnNavigatedFromAsync() => OnNavigatedFromAsync();

    private async Task RefreshDashboardAsync()
    {
        await ExecuteRefreshAsync(async p =>
        {
            await LoadDashboardStatsAsync();
            await LoadReadyDevicesAsync(true);
            await LoadRecentSalesAsync();
            await RefreshSalesRevenueAsync();
        });
    }

    private async Task LoadDashboardStatsAsync()
    {
        var stats = await _deviceService.GetDashboardStatsAsync();
        TotalActiveDevices = stats.GetValueOrDefault("TotalActive");
        PendingDevices = stats.GetValueOrDefault("Pending");
        InProgressDevices = stats.GetValueOrDefault("InProgress");
        ReadyDevicesCount = stats.GetValueOrDefault("Ready");
        PendingPayments = await _deviceService.GetPendingPaymentsCountAsync();
        TodayRevenue = await _deviceService.GetTotalRevenueAsync(DateTime.Today, DateTime.Today.AddDays(1));
        WeekRevenue = await _deviceService.GetTotalRevenueAsync(DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today.AddDays(7 - (int)DateTime.Today.DayOfWeek));
        MonthRevenue = await _deviceService.GetTotalRevenueAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1));
        LastUpdated = DateTime.Now;
    }

    private async Task RefreshSalesRevenueAsync()
    {
        var from = DateTime.Today; var to = from.AddDays(1);
        var grouped = await _salesService.GetSalesRevenueGroupedAsync(from, to);
        PartsRevenue = grouped.TryGetValue("قطعة غيار", out var p) ? p : 0m;
        RechargeRevenue = grouped.TryGetValue("خدمة شحن", out var r) ? r : 0m;
        OtherRevenue = grouped.TryGetValue("أخرى", out var o) ? o : 0m;
        OnPropertyChanged(nameof(TotalSalesRevenue));
        LastUpdated = DateTime.Now;
    }

    private async Task LoadReadyDevicesAsync(bool reset)
    {
        try
        {
            if (reset)
            {
                CurrentPageIndex = 0;
                ReadyDevices.Clear();
            }
            await LoadReadyDevicesPageAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed loading ready devices");
        }
    }

    private async Task LoadReadyDevicesPageAsync()
    {
        await ExecuteWithLoadingAsync(async _ =>
        {
            PagedResult<Device> paged;

            // If search text exists, use unified search (OR logic) with Ready status filter
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var criteria = new AbuEishaRepairShop.Desktop.Repositories.Interfaces.DeviceSearchCriteria
                {
                    Status = DeviceStatus.Ready,
                    // Set all three fields to the same value to trigger unified OR search
                    DeviceNumber = SearchText,
                    CustomerName = SearchText,
                    CustomerPhone = SearchText
                };

                paged = await _deviceService.SearchDevicesPagedAsync(criteria, CurrentPageIndex, PageSize);
            }
            else
            {
                // No search, just get ready devices
                paged = await _deviceService.GetDevicesByStatusPagedAsync(DeviceStatus.Ready, CurrentPageIndex, PageSize);
            }

            ReadyDevices.Clear();
            foreach (var d in paged.Items) ReadyDevices.Add(d);
            TotalPages = paged.TotalCount == 0 ? 1 : (int)Math.Ceiling(paged.TotalCount / (double)PageSize);
            OnPropertyChanged(nameof(HasReadyDevices));
            OnPropertyChanged(nameof(NoReadyDevices));
        }, "تحميل الأجهزة الجاهزة...", showSuccessMessage: false);
    }

    private async Task LoadRecentSalesAsync()
    {
        var sales = await _salesService.GetRecentSalesAsync(5);
        RecentSales.Clear(); foreach (var s in sales) RecentSales.Add(s);
    }

    private async Task ProcessPaymentAsync(Device device)
    {
        if (await _navigationService.ShowPaymentDialogAsync(device))
        {
            await LoadReadyDevicesAsync(true);
            await LoadDashboardStatsAsync();
        }
    }

    private async Task DeliverDeviceAsync(Device device)
    {
        if (device.PaymentStatus != PaymentStatus.FullyPaid)
        {
            await _dialogService.ShowWarningDialogAsync("لا يمكن التسليم", "يجب سداد كامل المبلغ قبل التسليم.");
            return;
        }

        // Show delivery confirmation dialog with print option
        var delivered = await _navigationService.ShowDeliveryConfirmationDialogAsync(device);

        if (delivered)
        {
            // Refresh the ready devices list
            await LoadReadyDevicesAsync(true);
            await LoadDashboardStatsAsync();
        }
    }

    private async Task AutoRefreshLoopAsync()
    {
        try
        {
            while (AutoRefreshEnabled)
            {
                await Task.Delay(30000);
                if (!AutoRefreshEnabled) break;
                await LoadDashboardStatsAsync();
                await RefreshSalesRevenueAsync();
            }
        }
        catch (Exception ex) { Log.Warning(ex, "Auto refresh failed"); }
    }

    private void OnPaymentProcessed(int id)
    {
        _ = LoadDashboardStatsAsync();
        _ = LoadReadyDevicesAsync(true);
    }
    private void OnDeviceStatusChanged(int id, DeviceStatus st)
    {
        _ = LoadDashboardStatsAsync();
        if (st == DeviceStatus.Ready || st == DeviceStatus.Delivered)
            _ = LoadReadyDevicesAsync(true);
    }
}
