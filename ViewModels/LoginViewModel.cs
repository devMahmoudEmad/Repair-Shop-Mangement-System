using System;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// Login view model with enhanced validation and user session management
/// </summary>
public class LoginViewModel : ResponsiveViewModelBase
{
    private readonly UserService _userService;
    private readonly ValidationService _validationService;

    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _loginErrorMessage = string.Empty;
    private bool _rememberMe;

    public LoginViewModel(UserService userService, ValidationService validationService)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _validationService = validationService ?? throw new ArgumentNullException(nameof(validationService));

        // Commands - Use AsyncRelayCommand for async operations
        LoginCommand = new AsyncRelayCommand(LoginAsync, CanLogin);
        ClearCommand = new RelayCommand(() => ClearForm());

        // Set default values for development/testing
        if (System.Diagnostics.Debugger.IsAttached)
        {
            Username = "admin";
            Password = "admin123";
        }
    }

    // Properties
    public string Username
    {
        get => _username;
        set
        {
            _username = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanLoginValue));
            LoginCommand?.RaiseCanExecuteChanged();
            ClearLoginErrorMessage();
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            _password = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanLoginValue));
            LoginCommand?.RaiseCanExecuteChanged();
            ClearLoginErrorMessage();
        }
    }

    // Use new keyword to intentionally hide the base property if needed
    public new string ErrorMessage
    {
        get => _loginErrorMessage;
        set
        {
            _loginErrorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasLoginError));
        }
    }

    public bool RememberMe
    {
        get => _rememberMe;
        set
        {
            _rememberMe = value;
            OnPropertyChanged();
        }
    }

    // Use new keyword to intentionally hide the base property if needed
    public new bool HasError => !string.IsNullOrEmpty(_loginErrorMessage);
    public bool HasLoginError => !string.IsNullOrEmpty(_loginErrorMessage);
    public bool CanLoginValue => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);

    // Commands
    public AsyncRelayCommand LoginCommand { get; }
    public RelayCommand ClearCommand { get; }

    // Login logic with responsive feedback
    private async Task LoginAsync()
    {
        try
        {
            await ExecuteWithLoadingAsync(async progress =>
            {
                progress.Report("جاري التحقق من بيانات المستخدم...");

                // Validate input
                var validation = _validationService.ValidateLogin(Username, Password);
                if (!validation.IsValid)
                {
                    throw new InvalidOperationException($"بيانات غير صحيحة: {validation.ErrorMessage}");
                }

                progress.Report("جاري تسجيل الدخول...");

                // Attempt authentication
                var user = await _userService.AuthenticateAsync(Username, Password);

                if (user == null)
                {
                    throw new InvalidOperationException("اسم المستخدم أو كلمة المرور غير صحيحة");
                }

                if (!user.IsActive)
                {
                    throw new InvalidOperationException("حساب المستخدم غير مفعل. يرجى الاتصال بالمدير");
                }

                progress.Report("تم تسجيل الدخول بنجاح");

                // Set current user
                _userService.SetCurrentUser(user);

                // Save remember me preference if needed
                if (RememberMe)
                {
                    // This would typically save to secure storage
                    // For now, we'll just log the preference
                    Serilog.Log.Information("Remember me preference saved for user {Username}", user.Username);
                }

            }, "جاري تسجيل الدخول...", "تم تسجيل الدخول بنجاح");
        }
        catch (Exception ex)
        {
            HandleLoginError(ex, "Login");
        }
    }

    private bool CanLogin()
    {
        return !IsLoading &&
               !string.IsNullOrWhiteSpace(Username) &&
               !string.IsNullOrWhiteSpace(Password);
    }

    private void ClearForm()
    {
        Username = string.Empty;
        Password = string.Empty;
        RememberMe = false;
        ClearLoginErrorMessage();
    }

    private void ClearLoginErrorMessage()
    {
        if (!string.IsNullOrEmpty(_loginErrorMessage))
        {
            ErrorMessage = string.Empty;
        }
    }

    // Helper properties for UI binding
    public string WelcomeMessage => "مرحباً بك في نظام أبو عيشه لإدارة مراكز الصيانة";
    public string UsernameLabel => "اسم المستخدم";
    public string PasswordLabel => "كلمة المرور";
    public string LoginButtonText => "تسجيل الدخول";
    public string RememberMeText => "تذكرني";
    public string ClearButtonText => "مسح";

    // Default credentials helper (for development)
    public string DefaultCredentialsHint => System.Diagnostics.Debugger.IsAttached ?
        "المستخدم الافتراضي: admin / admin123" : string.Empty;

    // Validation helpers
    public bool IsUsernameValid => !string.IsNullOrWhiteSpace(Username);
    public bool IsPasswordValid => !string.IsNullOrWhiteSpace(Password) && Password.Length >= 6;

    // Enhanced error handling - Custom method instead of override
    private void HandleLoginError(Exception exception, string operation)
    {
        // Set user-friendly error message
        ErrorMessage = exception.Message;

        // Log the full exception details
        Serilog.Log.Error(exception, "Login error during {Operation} for user {Username}", operation, Username);
    }
}
