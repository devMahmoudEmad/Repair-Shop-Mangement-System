using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// View model for creating new users
/// </summary>
public class CreateUserDialogViewModel : ResponsiveViewModelBase
{
    private readonly UserService _userService;
    private readonly IDialogService _dialogService;

    private string _username = string.Empty;
    private string _fullName = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private RoleDisplayItem? _selectedRole;

    // Error message properties
    private string _usernameError = string.Empty;
    private string _fullNameError = string.Empty;
    private string _passwordError = string.Empty;
    private string _confirmPasswordError = string.Empty;
    private string _roleError = string.Empty;

    public CreateUserDialogViewModel(UserService userService, IDialogService dialogService)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        // Initialize available roles
        AvailableRoles = new ObservableCollection<RoleDisplayItem>
        {
            new() { Role = UserRole.Admin, DisplayName = "مدير / Admin" },
            new() { Role = UserRole.User, DisplayName = "مستخدم / User" }
        };

        // Commands
        CreateUserCommand = new AsyncRelayCommand(CreateUserAsync, () => CanCreateUser);
        CancelCommand = new RelayCommand(OnCancel);

        // Property change handlers to clear errors and update validation
        PropertyChanged += (s, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(Username):
                    ClearUsernameError();
                    UpdateCanCreateUser();
                    break;
                case nameof(FullName):
                    ClearFullNameError();
                    UpdateCanCreateUser();
                    break;
                case nameof(Password):
                    ClearPasswordError();
                    ValidatePasswordMatch();
                    UpdateCanCreateUser();
                    break;
                case nameof(ConfirmPassword):
                    ClearConfirmPasswordError();
                    ValidatePasswordMatch();
                    UpdateCanCreateUser();
                    break;
                case nameof(SelectedRole):
                    ClearRoleError();
                    UpdateCanCreateUser();
                    break;
            }
        };
    }

    #region Properties

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set => SetProperty(ref _confirmPassword, value);
    }

    public RoleDisplayItem? SelectedRole
    {
        get => _selectedRole;
        set => SetProperty(ref _selectedRole, value);
    }

    public ObservableCollection<RoleDisplayItem> AvailableRoles { get; }

    // Error properties
    public string UsernameError
    {
        get => _usernameError;
        private set
        {
            _usernameError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasUsernameError));
        }
    }

    public string FullNameError
    {
        get => _fullNameError;
        private set
        {
            _fullNameError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasFullNameError));
        }
    }

    public string PasswordError
    {
        get => _passwordError;
        private set
        {
            _passwordError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPasswordError));
        }
    }

    public string ConfirmPasswordError
    {
        get => _confirmPasswordError;
        private set
        {
            _confirmPasswordError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasConfirmPasswordError));
        }
    }

    public string RoleError
    {
        get => _roleError;
        private set
        {
            _roleError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasRoleError));
        }
    }

    // Error flags for UI binding
    public bool HasUsernameError => !string.IsNullOrEmpty(UsernameError);
    public bool HasFullNameError => !string.IsNullOrEmpty(FullNameError);
    public bool HasPasswordError => !string.IsNullOrEmpty(PasswordError);
    public bool HasConfirmPasswordError => !string.IsNullOrEmpty(ConfirmPasswordError);
    public bool HasRoleError => !string.IsNullOrEmpty(RoleError);

    // Validation state
    public bool CanCreateUser =>
        !string.IsNullOrWhiteSpace(Username) &&
        !string.IsNullOrWhiteSpace(FullName) &&
        !string.IsNullOrWhiteSpace(Password) &&
        !string.IsNullOrWhiteSpace(ConfirmPassword) &&
        SelectedRole != null &&
        Password == ConfirmPassword &&
        !IsLoading &&
        !HasUsernameError &&
        !HasFullNameError &&
        !HasPasswordError &&
        !HasConfirmPasswordError &&
        !HasRoleError;

    #endregion

    #region Commands

    public AsyncRelayCommand CreateUserCommand { get; }
    public RelayCommand CancelCommand { get; }

    #endregion

    #region Events

    public event EventHandler<User>? UserCreated;
    public event EventHandler? Cancelled;
    public event Action? CloseDialogRequested;

    #endregion

    #region Methods

    private async Task CreateUserAsync()
    {
        try
        {
            // Final validation before creation
            if (!ValidateInput())
                return;

            await ExecuteWithLoadingAsync(async progress =>
            {
                progress.Report("التحقق من توفر اسم المستخدم...");

                // Check if username is available
                var existingUser = await _userService.GetUserByUsernameAsync(Username);
                if (existingUser != null)
                {
                    UsernameError = "اسم المستخدم موجود بالفعل / Username already exists";
                    return;
                }

                progress.Report("إنشاء المستخدم الجديد...");

                // Create new user
                var newUser = new User
                {
                    Username = Username.Trim(),
                    FullName = FullName.Trim(),
                    Role = SelectedRole!.Role,
                    IsActive = true, // Always create users as active
                    CreatedAt = DateTime.Now
                };

                var success = await _userService.CreateUserAsync(newUser, Password);

                if (success)
                {
                    progress.Report("تم إنشاء المستخدم بنجاح");

                    // Get the created user with ID
                    var createdUser = await _userService.GetUserByUsernameAsync(Username);

                    // Notify success
                    UserCreated?.Invoke(this, createdUser!);
                }
                else
                {
                    throw new InvalidOperationException("فشل في إنشاء المستخدم. يرجى المحاولة مرة أخرى.");
                }

            }, "جاري إنشاء المستخدم...", "تم إنشاء المستخدم بنجاح");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating user {Username}", Username);
            ShowErrorMessage($"خطأ في إنشاء المستخدم: {ex.Message}");
        }
    }

    private void OnCancel()
    {
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    public void CloseDialog()
    {
        CloseDialogRequested?.Invoke();
    }

    private bool ValidateInput()
    {
        ClearAllErrors();

        bool isValid = true;

        // Validate username
        if (string.IsNullOrWhiteSpace(Username))
        {
            UsernameError = "اسم المستخدم مطلوب / Username is required";
            isValid = false;
        }
        else if (Username.Length < 3)
        {
            UsernameError = "اسم المستخدم يجب أن يكون 3 أحرف على الأقل / Username must be at least 3 characters";
            isValid = false;
        }

        // Validate full name
        if (string.IsNullOrWhiteSpace(FullName))
        {
            FullNameError = "الاسم الكامل مطلوب / Full name is required";
            isValid = false;
        }

        // Validate password
        if (string.IsNullOrWhiteSpace(Password))
        {
            PasswordError = "كلمة المرور مطلوبة / Password is required";
            isValid = false;
        }
        else if (Password.Length < 6)
        {
            PasswordError = "كلمة المرور يجب أن تكون 6 أحرف على الأقل / Password must be at least 6 characters";
            isValid = false;
        }

        // Validate password confirmation
        if (string.IsNullOrWhiteSpace(ConfirmPassword))
        {
            ConfirmPasswordError = "تأكيد كلمة المرور مطلوب / Password confirmation is required";
            isValid = false;
        }
        else if (Password != ConfirmPassword)
        {
            ConfirmPasswordError = "كلمات المرور غير متطابقة / Passwords do not match";
            isValid = false;
        }

        // Validate role
        if (SelectedRole == null)
        {
            RoleError = "يجب اختيار صلاحية المستخدم / Role selection is required";
            isValid = false;
        }

        return isValid;
    }

    private void ValidatePasswordMatch()
    {
        if (!string.IsNullOrWhiteSpace(Password) && !string.IsNullOrWhiteSpace(ConfirmPassword))
        {
            if (Password != ConfirmPassword)
            {
                ConfirmPasswordError = "كلمات المرور غير متطابقة / Passwords do not match";
            }
        }
    }

    private void ClearAllErrors()
    {
        ClearUsernameError();
        ClearFullNameError();
        ClearPasswordError();
        ClearConfirmPasswordError();
        ClearRoleError();
    }

    private void ClearUsernameError() => UsernameError = string.Empty;
    private void ClearFullNameError() => FullNameError = string.Empty;
    private void ClearPasswordError() => PasswordError = string.Empty;
    private void ClearConfirmPasswordError() => ConfirmPasswordError = string.Empty;
    private void ClearRoleError() => RoleError = string.Empty;

    private void UpdateCanCreateUser()
    {
        OnPropertyChanged(nameof(CanCreateUser));
        CreateUserCommand.RaiseCanExecuteChanged();
    }

    #endregion
}

/// <summary>
/// Helper class for role display in ComboBox
/// </summary>
public class RoleDisplayItem
{
    public UserRole Role { get; set; }
    public string DisplayName { get; set; } = string.Empty;
}