using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.ViewModels;

/// <summary>
/// View model for editing existing users
/// </summary>
public class EditUserDialogViewModel : ResponsiveViewModelBase
{
    private readonly UserService _userService;
    private readonly IDialogService _dialogService;
    private readonly User _originalUser;

    private string _fullName = string.Empty;
    private RoleDisplayItem? _selectedRole;
    private bool _changePassword = false;
    private string _newPassword = string.Empty;
    private string _confirmNewPassword = string.Empty;

    // Error message properties
    private string _fullNameError = string.Empty;
    private string _roleError = string.Empty;
    private string _newPasswordError = string.Empty;
    private string _confirmNewPasswordError = string.Empty;

    public EditUserDialogViewModel(UserService userService, IDialogService dialogService, User user)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        _originalUser = user ?? throw new ArgumentNullException(nameof(user));

        // Initialize available roles
        AvailableRoles = new ObservableCollection<RoleDisplayItem>
        {
            new() { Role = UserRole.Admin, DisplayName = "مدير / Admin" },
            new() { Role = UserRole.User, DisplayName = "مستخدم / User" }
        };

        // Load user data
        LoadUserData();

        // Commands
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanSave);
        CancelCommand = new RelayCommand(OnCancel);

        // Property change handlers
        PropertyChanged += (s, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(FullName):
                    ClearFullNameError();
                    UpdateCanSave();
                    break;
                case nameof(SelectedRole):
                    ClearRoleError();
                    UpdateCanSave();
                    break;
                case nameof(NewPassword):
                    ClearNewPasswordError();
                    ValidatePasswordMatch();
                    UpdateCanSave();
                    break;
                case nameof(ConfirmNewPassword):
                    ClearConfirmNewPasswordError();
                    ValidatePasswordMatch();
                    UpdateCanSave();
                    break;
                case nameof(ChangePassword):
                    ClearPasswordErrors();
                    UpdateCanSave();
                    break;
            }
        };
    }

    #region Properties

    public int UserId => _originalUser.Id;
    public string Username => _originalUser.Username;

    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value);
    }

    public RoleDisplayItem? SelectedRole
    {
        get => _selectedRole;
        set => SetProperty(ref _selectedRole, value);
    }

    public bool ChangePassword
    {
        get => _changePassword;
        set => SetProperty(ref _changePassword, value);
    }

    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    public string ConfirmNewPassword
    {
        get => _confirmNewPassword;
        set => SetProperty(ref _confirmNewPassword, value);
    }

    public ObservableCollection<RoleDisplayItem> AvailableRoles { get; }

    // Error properties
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

    public string NewPasswordError
    {
        get => _newPasswordError;
        private set
        {
            _newPasswordError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasNewPasswordError));
        }
    }

    public string ConfirmNewPasswordError
    {
        get => _confirmNewPasswordError;
        private set
        {
            _confirmNewPasswordError = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasConfirmNewPasswordError));
        }
    }

    // Error flags for UI binding
    public bool HasFullNameError => !string.IsNullOrEmpty(FullNameError);
    public bool HasRoleError => !string.IsNullOrEmpty(RoleError);
    public bool HasNewPasswordError => !string.IsNullOrEmpty(NewPasswordError);
    public bool HasConfirmNewPasswordError => !string.IsNullOrEmpty(ConfirmNewPasswordError);

    // Display properties
    public string CreatedAtDisplay => $"تاريخ الإنشاء / Created: {_originalUser.CreatedAt:yyyy-MM-dd HH:mm}";
    public string LastLoginDisplay => _originalUser.LastLoginAt.HasValue
        ? $"آخر تسجيل دخول / Last Login: {_originalUser.LastLoginAt.Value:yyyy-MM-dd HH:mm}"
        : "لم يسجل دخول من قبل / Never logged in";

    // Validation state
    public bool CanSave =>
        !string.IsNullOrWhiteSpace(FullName) &&
        SelectedRole != null &&
        !IsLoading &&
        (!ChangePassword || (IsPasswordValid() && NewPassword == ConfirmNewPassword)) &&
        !HasFullNameError &&
        !HasRoleError &&
        !HasNewPasswordError &&
        !HasConfirmNewPasswordError &&
        HasChanges();

    #endregion

    #region Commands

    public AsyncRelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }

    #endregion

    #region Events

    public event EventHandler<User>? UserUpdated;
    public event EventHandler? Cancelled;

    #endregion

    #region Methods

    private void LoadUserData()
    {
        FullName = _originalUser.FullName;
        SelectedRole = AvailableRoles.FirstOrDefault(r => r.Role == _originalUser.Role);
    }

    private async Task SaveAsync()
    {
        try
        {
            // Final validation before saving
            if (!ValidateInput())
                return;

            await ExecuteWithLoadingAsync(async progress =>
            {
                progress.Report("حفظ التغييرات...");

                // Update user properties
                var updatedUser = new User
                {
                    Id = _originalUser.Id,
                    Username = _originalUser.Username,
                    PasswordHash = _originalUser.PasswordHash,
                    FullName = FullName.Trim(),
                    Role = SelectedRole!.Role,
                    IsActive = _originalUser.IsActive, // Preserve existing active status
                    CreatedAt = _originalUser.CreatedAt,
                    LastLoginAt = _originalUser.LastLoginAt
                };

                // Update user information
                var success = await _userService.UpdateUserAsync(updatedUser);

                if (!success)
                {
                    throw new InvalidOperationException("فشل في حفظ تغييرات المستخدم");
                }

                // Update password if requested
                if (ChangePassword && !string.IsNullOrWhiteSpace(NewPassword))
                {
                    progress.Report("تحديث كلمة المرور...");
                    var passwordChanged = await _userService.ChangePasswordAsync(_originalUser.Id, NewPassword);

                    if (!passwordChanged)
                    {
                        throw new InvalidOperationException("فشل في تحديث كلمة المرور");
                    }
                }

                progress.Report("تم حفظ التغييرات بنجاح");

                // Notify success
                UserUpdated?.Invoke(this, updatedUser);

            }, "جاري حفظ التغييرات...", "تم حفظ التغييرات بنجاح");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating user {UserId}", UserId);
            ShowErrorMessage($"خطأ في حفظ التغييرات: {ex.Message}");
        }
    }

    private void OnCancel()
    {
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    private bool ValidateInput()
    {
        ClearAllErrors();

        bool isValid = true;

        // Validate full name
        if (string.IsNullOrWhiteSpace(FullName))
        {
            FullNameError = "الاسم الكامل مطلوب / Full name is required";
            isValid = false;
        }

        // Validate role
        if (SelectedRole == null)
        {
            RoleError = "يجب اختيار صلاحية المستخدم / Role selection is required";
            isValid = false;
        }

        // Validate password if changing
        if (ChangePassword)
        {
            if (string.IsNullOrWhiteSpace(NewPassword))
            {
                NewPasswordError = "كلمة المرور الجديدة مطلوبة / New password is required";
                isValid = false;
            }
            else if (NewPassword.Length < 6)
            {
                NewPasswordError = "كلمة المرور يجب أن تكون 6 أحرف على الأقل / Password must be at least 6 characters";
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(ConfirmNewPassword))
            {
                ConfirmNewPasswordError = "تأكيد كلمة المرور مطلوب / Password confirmation is required";
                isValid = false;
            }
            else if (NewPassword != ConfirmNewPassword)
            {
                ConfirmNewPasswordError = "كلمات المرور غير متطابقة / Passwords do not match";
                isValid = false;
            }
        }

        return isValid;
    }

    private void ValidatePasswordMatch()
    {
        if (ChangePassword && !string.IsNullOrWhiteSpace(NewPassword) && !string.IsNullOrWhiteSpace(ConfirmNewPassword))
        {
            if (NewPassword != ConfirmNewPassword)
            {
                ConfirmNewPasswordError = "كلمات المرور غير متطابقة / Passwords do not match";
            }
        }
    }

    private bool IsPasswordValid()
    {
        return !ChangePassword ||
               (!string.IsNullOrWhiteSpace(NewPassword) &&
                NewPassword.Length >= 6);
    }

    private bool HasChanges()
    {
        return FullName != _originalUser.FullName ||
               SelectedRole?.Role != _originalUser.Role ||
               ChangePassword;
    }

    private void ClearAllErrors()
    {
        ClearFullNameError();
        ClearRoleError();
        ClearPasswordErrors();
    }

    private void ClearFullNameError() => FullNameError = string.Empty;
    private void ClearRoleError() => RoleError = string.Empty;
    private void ClearNewPasswordError() => NewPasswordError = string.Empty;
    private void ClearConfirmNewPasswordError() => ConfirmNewPasswordError = string.Empty;

    private void ClearPasswordErrors()
    {
        ClearNewPasswordError();
        ClearConfirmNewPasswordError();
    }

    private void UpdateCanSave()
    {
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.RaiseCanExecuteChanged();
    }

    #endregion
}