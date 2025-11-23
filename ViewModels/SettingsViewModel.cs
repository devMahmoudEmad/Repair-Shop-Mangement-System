using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes; // added
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using System.Linq;
using System.Threading.Tasks; // added

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class SettingsViewModel : ResponsiveViewModelBase
{
    private readonly UserService _userService;
    private readonly IDialogService _dialogService;
    private readonly BackupService _backupService;
    private string _appVersion = "3.0.0";

    public SettingsViewModel(UserService userService, IDialogService dialogService, BackupService backupService)
    {
        _userService = userService;
        _dialogService = dialogService;
        _backupService = backupService;

        // Force Light theme once at construction
        ApplyLightTheme();

        IsAdmin = _userService.CurrentUser?.Role == UserRole.Admin;

        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync, () => IsAdmin && !IsLoading);
        RestoreBackupCommand = new AsyncRelayCommand(RestoreBackupAsync, () => IsAdmin && !IsLoading);

        PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(IsLoading))
            {
                CreateBackupCommand.RaiseCanExecuteChanged();
                RestoreBackupCommand.RaiseCanExecuteChanged();
            }
        };
    }

    public string AppVersion
    {
        get => _appVersion;
        set => SetField(ref _appVersion, value);
    }

    public bool IsAdmin { get; private set; }

    public string CurrentUserInfo
    {
        get
        {
            var u = _userService.CurrentUser;
            return u != null ? $"مستخدم حالي: {u.FullName} ({u.Role})" : "لم يتم تسجيل الدخول";
        }
    }

    public AsyncRelayCommand CreateBackupCommand { get; }
    public AsyncRelayCommand RestoreBackupCommand { get; }

    private void ApplyLightTheme()
    {
        try
        {
            if (Application.Current is App app)
            {
                app.RequestedThemeVariant = ThemeVariant.Light;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error forcing light theme");
        }
    }

    private async Task CreateBackupAsync()
    {
        await ExecuteWithLoadingAsync(async progress =>
        {
            progress.Report("اختيار مجلد النسخ الاحتياطي...");
            var folder = await PickFolderAsync("اختر مجلد لحفظ النسخة الاحتياطية");
            if (string.IsNullOrWhiteSpace(folder)) { progress.Report("تم الإلغاء"); return; }

            progress.Report("جاري إنشاء النسخة الاحتياطية...");
            var (success, backupFolder, error, fileCount) = await _backupService.CreateBackupAsync(folder);
            if (success)
            {
                await _dialogService.ShowSuccessDialogAsync("نسخة احتياطية", $"تم إنشاء النسخة في:\n{backupFolder}\nعدد الملفات: {fileCount}");
            }
            else
            {
                await _dialogService.ShowErrorDialogAsync("فشل النسخ الاحتياطي", error ?? "خطأ غير معروف");
            }
        }, "جاري إنشاء النسخة الاحتياطية...", showSuccessMessage: false);
    }

    private async Task RestoreBackupAsync()
    {
        await ExecuteWithLoadingAsync(async progress =>
        {
            progress.Report("اختيار مجلد الاستعادة...");
            var folder = await PickFolderAsync("اختر مجلد النسخة للاستعادة");
            if (string.IsNullOrWhiteSpace(folder)) { progress.Report("تم الإلغاء"); return; }

            progress.Report("جاري التحقق من محتويات النسخة...");
            var (success, error) = await _backupService.RestoreBackupAsync(folder);
            if (success)
            {
                await _dialogService.ShowSuccessDialogAsync("استعادة", "تمت الاستعادة بنجاح. يُفضل إعادة تشغيل التطبيق.");
            }
            else
            {
                await _dialogService.ShowErrorDialogAsync("فشل الاستعادة", error ?? "خطأ غير معروف");
            }
        }, "جاري الاستعادة...", showSuccessMessage: false);
    }

    // Helpers
    private static async Task<string?> PickFolderAsync(string title)
    {
        var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var window = lifetime?.MainWindow;
        if (window == null || window.StorageProvider is null)
            return null;

        var result = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        var folder = result?.FirstOrDefault();
        return folder?.TryGetLocalPath();
    }
}
