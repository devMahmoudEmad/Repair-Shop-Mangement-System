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
/// ViewModel for Sales/Services view - displays all sales records
/// </summary>
public class SalesViewModel : ResponsiveViewModelBase, INavigationAware
{
    private readonly SalesService _salesService;
    private ObservableCollection<Sale> _sales = new();
    private string _dateFilter = "الكل";
    private decimal _totalSales;

    public SalesViewModel(SalesService salesService)
    {
        _salesService = salesService ?? throw new ArgumentNullException(nameof(salesService));

        // Initialize commands
        RefreshCommand = new ResponsiveAsyncCommand(this, LoadSalesAsync);
        FilterTodayCommand = new ResponsiveAsyncCommand(this, async () => { DateFilter = "اليوم"; await LoadSalesAsync(); });
        FilterWeekCommand = new ResponsiveAsyncCommand(this, async () => { DateFilter = "هذا الأسبوع"; await LoadSalesAsync(); });
        FilterMonthCommand = new ResponsiveAsyncCommand(this, async () => { DateFilter = "هذا الشهر"; await LoadSalesAsync(); });
        FilterAllCommand = new ResponsiveAsyncCommand(this, async () => { DateFilter = "الكل"; await LoadSalesAsync(); });
    }

    #region Properties

    public ObservableCollection<Sale> Sales
    {
        get => _sales;
        set => SetProperty(ref _sales, value);
    }

    public string DateFilter
    {
        get => _dateFilter;
        set => SetProperty(ref _dateFilter, value);
    }

    public decimal TotalSales
    {
        get => _totalSales;
        set => SetProperty(ref _totalSales, value);
    }

    public bool HasSales => Sales.Any();
    public bool NoSales => !HasSales;

    #endregion

    #region Commands

    public ICommand RefreshCommand { get; }
    public ICommand FilterTodayCommand { get; }
    public ICommand FilterWeekCommand { get; }
    public ICommand FilterMonthCommand { get; }
    public ICommand FilterAllCommand { get; }

    #endregion

    #region INavigationAware

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        Log.Information("Navigated to Sales view");
        await ExecuteWithLoadingAsync(async progress =>
        {
            progress.Report("تحميل المبيعات...");
            await LoadSalesAsync();
        }, "جاري التحميل", showSuccessMessage: false);
    }

    public Task OnNavigatedFromAsync()
    {
        Log.Information("Navigating away from Sales view");
        return Task.CompletedTask;
    }

    #endregion

    #region Methods

    private async Task LoadSalesAsync()
    {
        try
        {
            Log.Information("Loading sales with filter: {DateFilter}", DateFilter);

            // Determine date range based on filter
            DateTime? fromDate = DateFilter switch
            {
                "اليوم" => DateTime.Today,
                "هذا الأسبوع" => DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek),
                "هذا الشهر" => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1),
                _ => null
            };

            DateTime? toDate = DateFilter switch
            {
                "اليوم" => DateTime.Today.AddDays(1),
                "هذا الأسبوع" => DateTime.Today.AddDays(7 - (int)DateTime.Today.DayOfWeek),
                "هذا الشهر" => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1),
                _ => null
            };

            // Load sales from service
            var salesList = await _salesService.GetAllSalesAsync(fromDate, toDate);

            // Update collection
            Sales.Clear();
            foreach (var sale in salesList.OrderByDescending(s => s.CreatedAt))
            {
                Sales.Add(sale);
            }

            // Calculate total
            TotalSales = salesList.Sum(s => s.Price);

            OnPropertyChanged(nameof(HasSales));
            OnPropertyChanged(nameof(NoSales));

            Log.Information("Loaded {Count} sales, total: {Total:F2} EGP", Sales.Count, TotalSales);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error loading sales");
            ShowErrorMessage("خطأ في تحميل المبيعات: " + ex.Message);
        }
    }

    #endregion
}
