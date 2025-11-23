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
/// User management view model with simplified user operations
/// </summary>
public class UserManagementViewModel : ResponsiveViewModelBase
{
    private readonly UserService _userService;
    private readonly IDialogService _dialogService;
    private ObservableCollection<User> _users = new();

    public UserManagementViewModel(UserService userService, IDialogService dialogService)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        // Commands
        LoadUsersCommand = new AsyncRelayCommand(LoadUsersAsync);
        CreateUserCommand = new AsyncRelayCommand(CreateUserAsync);
        EditUserCommand = new AsyncRelayCommand<User>(EditUserAsync);
        DeleteUserCommand = new AsyncRelayCommand<User>(DeleteUserAsync);
        RefreshCommand = new AsyncRelayCommand(RefreshUsersAsync);

        // Auto-load users on initialization
        Task.Run(LoadUsersAsync);
    }

    // Properties
    public ObservableCollection<User> Users
    {
        get => _users;
        set
        {
            _users = value;
            OnPropertyChanged();
        }
    }

    // Commands
    public AsyncRelayCommand LoadUsersCommand { get; }
    public AsyncRelayCommand CreateUserCommand { get; }
    public AsyncRelayCommand<User> EditUserCommand { get; }
    public AsyncRelayCommand<User> DeleteUserCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }

    // Helper properties for UI binding
    public bool HasUsers => Users.Any();

    // Load users with responsive feedback
    private async Task LoadUsersAsync()
    {
        await ExecuteWithLoadingAsync(async progress =>
        {
            progress.Report("تحميل بيانات المستخدمين...");

            var users = await _userService.GetAllUsersAsync();

            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                Users.Clear();
                foreach (var user in users)
                {
                    Users.Add(user);
                }
            });

            progress.Report($"تم تحميل {users.Count()} مستخدم");

        }, "جاري تحميل المستخدمين...", "تم تحميل المستخدمين بنجاح");
    }

    private async Task CreateUserAsync()
    {
        try
        {
            var createViewModel = new CreateUserDialogViewModel(_userService, _dialogService);

            // Handle dialog events
            User? createdUser = null;
            bool dialogCompleted = false;

            createViewModel.UserCreated += async (s, user) =>
            {
                createdUser = user;
                dialogCompleted = true;

                // Auto-close the dialog
                if (s is CreateUserDialogViewModel vm)
                {
                    // Use Dispatcher to ensure UI thread execution
                    await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        vm.CloseDialog();
                    });
                }
            };

            createViewModel.Cancelled += (s, e) =>
            {
                dialogCompleted = true;
            };

            // Show dialog
            var dialogResult = await _dialogService.ShowDialogAsync(
                "إضافة مستخدم جديد / Create New User",
                new Views.CreateUserDialog { DataContext = createViewModel }
            );

            // Wait for dialog completion
            while (!dialogCompleted)
            {
                await Task.Delay(100);
            }

            // If user was created, add to list and show success notification
            if (createdUser != null)
            {
                // Add to UI list immediately
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                {
                    Users.Add(createdUser);
                    OnPropertyChanged(nameof(HasUsers));
                });

                // Show success notification
                await _dialogService.ShowSuccessDialogAsync(
                    "تم إنشاء المستخدم بنجاح",
                    $"تم إنشاء المستخدم {createdUser.FullName} ({createdUser.Username}) بنجاح.\nالصلاحية: {GetRoleDisplayName(createdUser.Role)}"
                );
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating user");
            await _dialogService.ShowErrorDialogAsync(
                "خطأ في إضافة المستخدم",
                $"حدث خطأ أثناء إضافة المستخدم: {ex.Message}"
            );
        }
    }

    private string GetRoleDisplayName(UserRole role)
    {
        return role switch
        {
            UserRole.Admin => "مدير / Admin",
            UserRole.User => "مستخدم / User",
            _ => "غير محدد / Unknown"
        };
    }

    private async Task EditUserAsync(User? user)
    {
        if (user == null) return;

        try
        {
            var editViewModel = new EditUserDialogViewModel(_userService, _dialogService, user);

            // Handle dialog events
            User? updatedUser = null;
            bool dialogCompleted = false;

            editViewModel.UserUpdated += (s, updatedUserData) =>
            {
                updatedUser = updatedUserData;
                dialogCompleted = true;
            };

            editViewModel.Cancelled += (s, e) =>
            {
                dialogCompleted = true;
            };

            // Show dialog
            var dialogResult = await _dialogService.ShowDialogAsync(
                $"تعديل المستخدم / Edit User - {user.FullName}",
                new Views.EditUserDialog { DataContext = editViewModel }
            );

            // Wait for dialog completion
            while (!dialogCompleted)
            {
                await Task.Delay(100);
            }

            // If user was updated, refresh the list
            if (updatedUser != null)
            {
                // Update the user in the collection
                var index = Users.ToList().FindIndex(u => u.Id == updatedUser.Id);
                if (index >= 0)
                {
                    Users[index] = updatedUser;
                }

                await _dialogService.ShowSuccessDialogAsync(
                    "تم تحديث المستخدم",
                    $"تم تحديث بيانات المستخدم {updatedUser.FullName} بنجاح"
                );
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error editing user {UserId}", user?.Id);
            await _dialogService.ShowErrorDialogAsync(
                "خطأ في تعديل المستخدم",
                $"حدث خطأ أثناء تعديل المستخدم: {ex.Message}"
            );
        }
    }

    private async Task DeleteUserAsync(User? user)
    {
        if (user == null) return;

        // Prevent deleting current user
        if (user.Id == _userService.CurrentUser?.Id)
        {
            await _dialogService.ShowErrorDialogAsync(
                "لا يمكن الحذف",
                "لا يمكنك حذف حسابك الخاص أثناء تسجيل الدخول"
            );
            return;
        }

        // Check if user is an admin and prevent deleting the last admin
        if (user.Role == UserRole.Admin)
        {
            var adminCount = await _userService.GetAdminCountAsync();
            if (adminCount <= 1)
            {
                await _dialogService.ShowErrorDialogAsync(
                    "لا يمكن الحذف",
                    "لا يمكن حذف آخر مدير في النظام. يجب وجود مدير واحد على الأقل."
                );
                return;
            }
        }

        try
        {
            // Get device associations to show in confirmation dialog
            var (createdDevices, assignedDevices, deviceDetails) = await _userService.GetUserDeviceAssociationsAsync(user.Id);
            var totalDevices = createdDevices + assignedDevices;

            string confirmationMessage;
            if (totalDevices > 0)
            {
                confirmationMessage = $"هل أنت متأكد من حذف المستخدم {user.FullName}؟\n\n" +
                                    $"المستخدم مرتبط بـ {totalDevices} جهاز:\n" +
                                    $"• أجهزة تم إنشاؤها: {createdDevices}\n" +
                                    $"• أجهزة مكلف بها: {assignedDevices}\n\n" +
                                    "سيتم إعادة تكليف جميع الأجهزة المرتبطة إلى المدير تلقائياً.\n\n" +
                                    "هذا الإجراء لا يمكن التراجع عنه.";

                if (deviceDetails.Length > 0)
                {
                    confirmationMessage += $"\n\nأمثلة على الأجهزة المرتبطة:\n{string.Join("\n", deviceDetails.Take(5))}";
                    if (deviceDetails.Length > 5)
                    {
                        confirmationMessage += $"\n... و {deviceDetails.Length - 5} أجهزة أخرى";
                    }
                }
            }
            else
            {
                confirmationMessage = $"هل أنت متأكد من حذف المستخدم {user.FullName}؟\n\nهذا الإجراء لا يمكن التراجع عنه.";
            }

            var confirmDelete = await _dialogService.ShowConfirmationDialogAsync(
                "تأكيد الحذف",
                confirmationMessage,
                "حذف وإعادة التكليف",
                "إلغاء"
            );

            if (!confirmDelete) return;

            await ExecuteWithLoadingAsync(async progress =>
            {
                progress.Report($"حذف المستخدم {user.FullName}...");

                bool success;
                if (totalDevices > 0)
                {
                    progress.Report($"إعادة تكليف {totalDevices} جهاز للمدير...");
                    success = await _userService.DeleteUserWithReassignmentAsync(user.Id);
                }
                else
                {
                    success = await _userService.DeleteUserAsync(user.Id);
                }

                if (success)
                {
                    await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        var toRemove = Users.FirstOrDefault(u => u.Id == user.Id);
                        if (toRemove != null)
                        {
                            Users.Remove(toRemove);
                            OnPropertyChanged(nameof(HasUsers));
                        }
                    });

                    if (totalDevices > 0)
                    {
                        progress.Report($"تم حذف المستخدم وإعادة تكليف {totalDevices} جهاز بنجاح");
                    }
                    else
                    {
                        progress.Report("تم حذف المستخدم بنجاح");
                    }
                }
                else
                {
                    Log.Warning("Delete operation returned false for user {UserId}", user.Id);
                    throw new InvalidOperationException("فشل في حذف المستخدم من قاعدة البيانات");
                }

            }, "جاري حذف المستخدم...",
               totalDevices > 0 ? $"تم حذف المستخدم وإعادة تكليف {totalDevices} جهاز بنجاح" : "تم حذف المستخدم بنجاح");

            // Show detailed success notification
            if (totalDevices > 0)
            {
                await _dialogService.ShowSuccessDialogAsync(
                    "تم الحذف بنجاح",
                    $"تم حذف المستخدم {user.FullName} بنجاح.\n\n" +
                    $"تم إعادة تكليف {totalDevices} جهاز للمدير:\n" +
                    $"• {createdDevices} جهاز تم إنشاؤها\n" +
                    $"• {assignedDevices} جهاز مكلف بها"
                );
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deleting user {UserId}", user?.Id);
            await _dialogService.ShowErrorDialogAsync(
                "خطأ في حذف المستخدم",
                $"حدث خطأ أثناء حذف المستخدم: {ex.Message}"
            );
        }
    }

    private async Task RefreshUsersAsync()
    {
        await LoadUsersAsync();
    }
}
