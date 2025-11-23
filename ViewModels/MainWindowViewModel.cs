using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// Main window view model with navigation and user session management
/// </summary>
public class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly UserService _userService;
    private readonly INavigationService _navigationService;

    public MainWindowViewModel(UserService userService, INavigationService navigationService)
    {
        _userService = userService;
        _navigationService = navigationService;

        InitializeCommands();
        InitializeNavigation();

        // Subscribe to navigation events
        _navigationService.NavigatedTo += OnNavigatedTo;

        // Subscribe to user changes
        _userService.CurrentUserChanged += OnCurrentUserChangedEvent;

        // Check if user is already logged in
        if (_userService.CurrentUser != null)
        {
            OnCurrentUserChanged(_userService.CurrentUser);
        }
        else
        {
            // Navigate to login after initialization is complete
            Task.Run(async () =>
            {
                await Task.Delay(100); // Small delay to ensure UI is ready
                await _navigationService.NavigateToAsync<LoginViewModel>();
            });
        }
    }

    #region Properties

    private ViewModelBase? _currentView;
    public ViewModelBase? CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    private User? _currentUser;
    public User? CurrentUser
    {
        get => _currentUser;
        set => SetProperty(ref _currentUser, value);
    }

    private bool _isUserLoggedIn;
    public bool IsUserLoggedIn
    {
        get => _isUserLoggedIn;
        set
        {
            if (SetProperty(ref _isUserLoggedIn, value))
            {
                OnPropertyChanged(nameof(IsAppShellVisible));
                OnPropertyChanged(nameof(IsLoginVisible));
            }
        }
    }

    // Convenience flags for XAML bindings (avoid unsupported '!Binding' notation)
    public bool IsAppShellVisible => IsUserLoggedIn;
    public bool IsLoginVisible => !IsUserLoggedIn;

    private string _windowTitle = "مركز صيانة أبو عيشه";
    public string WindowTitle
    {
        get => _windowTitle;
        set => SetProperty(ref _windowTitle, value);
    }

    private string _statusText = "مرحباً بك في مركز صيانة أبو عيشه";
    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    private bool _canGoBack;
    public bool CanGoBack
    {
        get => _canGoBack;
        set => SetProperty(ref _canGoBack, value);
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; } = new();

    private double _windowWidth = 1200;
    public double WindowWidth
    {
        get => _windowWidth;
        set
        {
            if (SetProperty(ref _windowWidth, value))
                UpdateScale();
        }
    }

    #endregion

    #region Commands

    public ICommand? DashboardCommand { get; private set; }
    public ICommand? DeviceManagementCommand { get; private set; }
    public ICommand? UserManagementCommand { get; private set; }
    public ICommand? SalesCommand { get; private set; }
    public ICommand? InvoicesCommand { get; private set; }
    public ICommand? DailyReportsCommand { get; private set; }
    public ICommand? SettingsCommand { get; private set; }

    // Enhanced navigation commands
    public ICommand? GoBackCommand { get; private set; }

    public ICommand? LogoutCommand { get; private set; }

    private void InitializeCommands()
    {
        // Enhanced navigation commands using NavigationService (use AsyncRelayCommand to avoid async void crashes)
        DashboardCommand = new AsyncRelayCommand(() => _navigationService.NavigateToDashboardAsync());
        DeviceManagementCommand = new AsyncRelayCommand(() => _navigationService.NavigateToDeviceManagementAsync());
        UserManagementCommand = new AsyncRelayCommand(() => _navigationService.NavigateToUserManagementAsync(), () => CanAccessUserManagement());
        SalesCommand = new AsyncRelayCommand(() => _navigationService.NavigateToSalesAsync());
        InvoicesCommand = new AsyncRelayCommand(() => _navigationService.NavigateToInvoicesAsync());
        DailyReportsCommand = new AsyncRelayCommand(() => _navigationService.NavigateToAsync<DailyReportsViewModel>());
        SettingsCommand = new AsyncRelayCommand(() => _navigationService.NavigateToSettingsAsync());

        // Back navigation
        GoBackCommand = new AsyncRelayCommand(() => _navigationService.GoBackAsync(), () => CanGoBack);

        LogoutCommand = new RelayCommand(() => ExecuteLogout());
    }

    private void InitializeNavigation()
    {
        // Initialize navigation state
        CanGoBack = _navigationService.CanGoBack;
    }

    #endregion

    #region Navigation Event Handlers

    private void OnNavigatedTo(object? sender, NavigationEventArgs e)
    {
        try
        {
            // Update current view
            CurrentView = e.ViewModel;

            // Update navigation state
            CanGoBack = _navigationService.CanGoBack;

            // Update status text based on current view
            StatusText = GetViewStatusText(e.ViewModel.GetType().Name);

            Log.Information("Navigation completed to {ViewModelType}", e.ViewModel.GetType().Name);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error handling navigation event");
        }
    }

    private string GetViewStatusText(string viewModelType)
    {
        return viewModelType switch
        {
            nameof(DashboardViewModel) => "لوحة التحكم - عرض عام للنظام",
            nameof(DeviceManagementViewModel) => "إدارة الأجهزة - إضافة وتعديل ومتابعة الأجهزة",
            nameof(UserManagementViewModel) => "إدارة المستخدمين - إضافة وتعديل المستخدمين",
            nameof(SalesViewModel) => "المبيعات والخدمات - عرض جميع المبيعات والخدمات المقدمة",
            nameof(SettingsViewModel) => "الإعدادات - ضبط إعدادات النظام",
            nameof(LoginViewModel) => "تسجيل الدخول - أدخل بيانات المستخدم",
            _ => "مرحباً بك في نظام أبو عيشه لإدارة مراكز الصيانة"
        };
    }

    #endregion

    #region User Management

    private void OnCurrentUserChangedEvent(object? sender, User? user)
    {
        OnCurrentUserChanged(user);
    }

    private void OnCurrentUserChanged(User? user)
    {
        CurrentUser = user;
        IsUserLoggedIn = user != null;

        if (IsUserLoggedIn && user != null)
        {
            WindowTitle = $"مركز صيانة أبو عيشه - {user.FullName} ({GetRoleDisplayName(user.Role)})";

            SetupNavigation();
            // Clear current view immediately to avoid showing LoginView inside shell
            CurrentView = null;

            // Navigate on UI thread after a short delay
            Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
            {
                await Task.Delay(50);
                try { await _navigationService.NavigateToDashboardAsync(); }
                catch { /* ignore */ }
            });

            StatusText = $"مرحباً {user.FullName}، تم تسجيل الدخول بنجاح";
            Log.Information("User {Username} logged in successfully", user.Username);
        }
        else
        {
            WindowTitle = "مركز صيانة أبو عيشه";
            NavigationItems.Clear();
            _navigationService.ClearHistory();

            // Navigate to login on UI thread after a small delay
            Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
            {
                await Task.Delay(50);
                await _navigationService.NavigateToAsync<LoginViewModel>();
            });

            StatusText = "مرحباً بك في مركز صيانة أبو عيشه";
        }
    }

    private void SetupNavigation()
    {
        NavigationItems.Clear();

        NavigationItems.Add(new NavigationItem
        {
            Title = "لوحة التحكم",
            Command = DashboardCommand,
            Icon = "🏠"
        });

        NavigationItems.Add(new NavigationItem
        {
            Title = "إدارة الأجهزة",
            Command = DeviceManagementCommand,
            Icon = "📱"
        });

        NavigationItems.Add(new NavigationItem
        {
            Title = "المبيعات / الخدمات",
            Command = SalesCommand,
            Icon = "💰"
        });

        NavigationItems.Add(new NavigationItem
        {
            Title = "الفواتير",
            Command = InvoicesCommand,
            Icon = "🧾"
        });

        NavigationItems.Add(new NavigationItem
        {
            Title = "التقارير اليومية",
            Command = DailyReportsCommand,
            Icon = "📊"
        });

        if (CanAccessUserManagement())
        {
            NavigationItems.Add(new NavigationItem
            {
                Title = "إدارة المستخدمين",
                Command = UserManagementCommand,
                Icon = "👥"
            });
        }

        NavigationItems.Add(new NavigationItem
        {
            Title = "الإعدادات",
            Command = SettingsCommand,
            Icon = "⚙️"
        });
    }

    private bool CanAccessUserManagement()
    {
        return CurrentUser?.Role == UserRole.Admin;
    }

    private string GetRoleDisplayName(UserRole role)
    {
        return role switch
        {
            UserRole.Admin => "مدير",
            UserRole.User => "مستخدم",
            _ => "غير محدد"
        };
    }

    private void ExecuteLogout()
    {
        try
        {
            _userService.ClearCurrentUser();
            Log.Information("User logged out");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during logout");
        }
    }

    #endregion

    #region Scaling

    private void UpdateScale()
    {
        // If current content is dashboard, adjust its Scale property
        if (_navigationService.CurrentViewModel is DashboardViewModel dash)
        {
            double w = WindowWidth;
            double scale = 1.0;
            if (w < 950) scale = 0.90;
            if (w < 820) scale = 0.80;
            if (w < 720) scale = 0.70;
            if (w < 640) scale = 0.65;
            if (Math.Abs(dash.Scale - scale) > 0.001) dash.Scale = scale;
        }
    }

    #endregion

    #region IDisposable

    private bool _disposed = false;

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                // Unsubscribe from events
                if (_navigationService != null)
                {
                    _navigationService.NavigatedTo -= OnNavigatedTo;
                }
                if (_userService != null)
                {
                    _userService.CurrentUserChanged -= OnCurrentUserChangedEvent;
                }
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    #endregion
}

public class NavigationItem
{
    public string Title { get; set; } = string.Empty;
    public ICommand? Command { get; set; }
    public string Icon { get; set; } = string.Empty;
}
