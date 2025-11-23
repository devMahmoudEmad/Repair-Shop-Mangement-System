using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Layout;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.ViewModels;
using AbuEishaRepairShop.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

public interface IDialogService
{
    Task<WorkProgressDialogViewModel?> ShowWorkProgressDialogAsync();
    Task<WorkProgressDialogViewModel?> ShowWorkProgressDialogAsync(Device device);
    Task<PaymentDialogViewModel?> ShowPaymentDialogAsync(Device device);
    Task<ReadyForDeliveryDialogViewModel?> ShowReadyForDeliveryDialogAsync(Device device);
    Task<DeleteDeviceDialogViewModel?> ShowDeleteDeviceDialogAsync(Device device);
    Task<AddDeviceDialogViewModel?> ShowAddDeviceDialogAsync();
    Task<bool> ShowConfirmationDialogAsync(string title, string message, string? confirmText = null, string? cancelText = null);
    Task ShowSuccessDialogAsync(string title, string message, string? okText = null);
    Task ShowErrorDialogAsync(string title, string message, string? okText = null);
    Task ShowWarningDialogAsync(string title, string message);
    Task<SaleDialogViewModel?> ShowSaleDialogAsync();
    Task<bool> ShowDialogAsync(string title, UserControl content);
    Task<bool> ShowDeliveryConfirmationDialogAsync(Device device);
}

public class DialogService : IDialogService
{
    public static IServiceProvider? ServiceProvider { get; set; }

    private static Window? ResolveOwner()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (desktop.Windows.Count > 0)
                return desktop.Windows[0];
            return desktop.MainWindow;
        }
        return null;
    }

    private static async Task<T?> ShowWithSafeOwnerAsync<T>(Window dialog) where T : struct
    {
        var owner = ResolveOwner();
        if (owner != null)
            return await dialog.ShowDialog<T?>(owner);
        // fallback non-modal
        var tcs = new TaskCompletionSource<T?>();
        dialog.Closed += (_, _) => tcs.TrySetResult(default);
        dialog.Show();
        return await tcs.Task;
    }

    private static async Task ShowWithSafeOwnerAsync(Window dialog)
    {
        var owner = ResolveOwner();
        if (owner != null) await dialog.ShowDialog(owner); else dialog.Show();
    }

    public async Task<WorkProgressDialogViewModel?> ShowWorkProgressDialogAsync()
    {
        try
        {
            var vm = ServiceProvider!.GetRequiredService<WorkProgressDialogViewModel>();
            var view = new WorkProgressDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            return result == true && vm.DialogResult == true ? vm : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing work progress dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<WorkProgressDialogViewModel?> ShowWorkProgressDialogAsync(Device device)
    {
        try
        {
            var vm = ServiceProvider!.GetRequiredService<WorkProgressDialogViewModel>();
            var view = new WorkProgressDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            if (result == true && vm.DialogResult == true)
            {
                // Persist: move device to InProgress with notes
                var userService = App.GetService<UserService>();
                var deviceService = App.GetService<DeviceService>();
                var currentUser = userService.CurrentUser;
                if (currentUser == null)
                {
                    await ShowErrorDialogAsync("خطأ", "لا يوجد مستخدم مسجل دخول");
                    return null;
                }
                var ok = await deviceService.UpdateToInProgressAsync(device.Id, currentUser.Id, currentUser.FullName, vm.WorkNotes);
                if (!ok)
                {
                    await ShowErrorDialogAsync("فشل", "فشل بدء العمل على الجهاز");
                    return null;
                }
                return vm;
            }
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing work progress dialog with device");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<PaymentDialogViewModel?> ShowPaymentDialogAsync(Device device)
    {
        try
        {
            if (device == null)
            {
                await ShowErrorDialogAsync("خطأ", "الجهاز غير موجود");
                return null;
            }
            var vm = new PaymentDialogViewModel(device);
            var view = new PaymentDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            return result == true && vm.DialogResult == true ? vm : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing payment dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<ReadyForDeliveryDialogViewModel?> ShowReadyForDeliveryDialogAsync(Device device)
    {
        try
        {
            var vm = new ReadyForDeliveryDialogViewModel(device);
            var view = new ReadyForDeliveryDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            return result == true && vm.DialogResult == true ? vm : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing ready for delivery dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<DeleteDeviceDialogViewModel?> ShowDeleteDeviceDialogAsync(Device device)
    {
        try
        {
            var vm = new DeleteDeviceDialogViewModel(device);
            var view = new DeleteDeviceDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            if (result == true && vm.DialogResult == true)
            {
                // Persist delete
                var repo = App.GetService<Repositories.Interfaces.IDeviceRepository>();
                var success = await repo.DeleteAsync(device.Id);
                if (!success)
                {
                    await ShowErrorDialogAsync("فشل", "فشل حذف الجهاز");
                    return null;
                }
                return vm;
            }
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing delete device dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<AddDeviceDialogViewModel?> ShowAddDeviceDialogAsync()
    {
        try
        {
            var vm = new AddDeviceDialogViewModel();
            var view = new AddDeviceDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(view);
            return result == true && vm.DialogResult == true ? vm : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing add device dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<SaleDialogViewModel?> ShowSaleDialogAsync()
    {
        try
        {
            var vm = ServiceProvider!.GetRequiredService<SaleDialogViewModel>();
            var dlg = new SaleDialog(vm);
            var result = await ShowWithSafeOwnerAsync<bool>(dlg);
            return result == true && vm.DialogResult ? vm : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing sale dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return null;
        }
    }

    public async Task<bool> ShowDeliveryConfirmationDialogAsync(Device device)
    {
        try
        {
            if (device == null)
            {
                await ShowErrorDialogAsync("خطأ", "الجهاز غير موجود");
                return false;
            }

            var invoiceService = ServiceProvider!.GetRequiredService<InvoiceService>();
            var deviceService = ServiceProvider!.GetRequiredService<DeviceService>();
            var userService = ServiceProvider!.GetRequiredService<UserService>();

            var vm = new DeliveryConfirmationDialogViewModel(device, invoiceService, deviceService, userService);
            var view = new DeliveryConfirmationDialog { DataContext = vm };

            vm.RequestClose += () => view.Close();

            var result = await ShowWithSafeOwnerAsync<bool>(view);
            return result == true && vm.DialogResult == true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing delivery confirmation dialog");
            await ShowErrorDialogAsync("خطأ", ex.Message);
            return false;
        }
    }

    public async Task<bool> ShowConfirmationDialogAsync(string title, string message, string? confirmText = null, string? cancelText = null)
    {
        confirmText ??= "تأكيد";
        cancelText ??= "إلغاء";
        try
        {
            var dialog = new Window
            {
                Title = title,
                Width = 500,
                Height = 350,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brushes.White
            };

            // Create main content panel
            var mainPanel = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 20,
                VerticalAlignment = VerticalAlignment.Stretch
            };

            // Message text block with scroll viewer for long messages
            var messageScrollViewer = new ScrollViewer
            {
                MaxHeight = 200,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            };

            var messageTextBlock = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14,
                LineHeight = 20,
                Foreground = Brushes.Black
            };

            messageScrollViewer.Content = messageTextBlock;
            mainPanel.Children.Add(messageScrollViewer);

            // Buttons panel
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 15,
                Margin = new Thickness(0, 10, 0, 0)
            };

            // Confirm button
            var confirmButton = new Button
            {
                Content = confirmText,
                Background = Brushes.Red,
                Foreground = Brushes.White,
                Padding = new Thickness(25, 8),
                FontSize = 14,
                FontWeight = FontWeight.SemiBold,
                MinWidth = 100
            };
            confirmButton.Click += (_, _) => dialog.Close(true);

            // Cancel button
            var cancelButton = new Button
            {
                Content = cancelText,
                Background = Brushes.Gray,
                Foreground = Brushes.White,
                Padding = new Thickness(25, 8),
                FontSize = 14,
                MinWidth = 100
            };
            cancelButton.Click += (_, _) => dialog.Close(false);

            buttonPanel.Children.Add(cancelButton);
            buttonPanel.Children.Add(confirmButton);
            mainPanel.Children.Add(buttonPanel);

            dialog.Content = mainPanel;

            var result = await ShowWithSafeOwnerAsync<bool>(dialog);
            return result == true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing confirmation dialog");
            return false;
        }
    }

    public async Task ShowSuccessDialogAsync(string title, string message, string? okText = null)
        => await ShowSimpleDialogAsync(title, message, okText ?? "موافق", Brushes.Green);

    public async Task ShowErrorDialogAsync(string title, string message, string? okText = null)
        => await ShowSimpleDialogAsync(title, message, okText ?? "موافق", Brushes.Red);

    public async Task ShowWarningDialogAsync(string title, string message)
        => await ShowSimpleDialogAsync(title, message, "موافق", Brushes.Orange);

    private async Task ShowSimpleDialogAsync(string title, string message, string ok, IBrush? accent = null)
    {
        accent ??= Brushes.Green;
        var dialog = new Window
        {
            Title = title,
            Width = 450,
            Height = 280,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var mainPanel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 20,
            VerticalAlignment = VerticalAlignment.Center
        };

        var messageScrollViewer = new ScrollViewer
        {
            MaxHeight = 180,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };

        var messageTextBlock = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            LineHeight = 20,
            Foreground = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };

        messageScrollViewer.Content = messageTextBlock;
        mainPanel.Children.Add(messageScrollViewer);

        var okButton = new Button
        {
            Content = ok,
            Background = accent,
            Foreground = Brushes.White,
            Padding = new Thickness(30, 10),
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            MinWidth = 120
        };
        okButton.Click += (_, _) => dialog.Close();

        mainPanel.Children.Add(okButton);
        dialog.Content = mainPanel;

        await ShowWithSafeOwnerAsync(dialog);
    }

    public async Task<bool> ShowDialogAsync(string title, UserControl content)
    {
        try
        {
            var dialog = new Window
            {
                Title = title,
                Width = 550,
                Height = 650,
                CanResize = true,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = content
            };

            var result = await ShowWithSafeOwnerAsync<bool>(dialog);
            return result == true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error showing generic dialog");
            return false;
        }
    }
}

internal static class ControlExtensions
{
    public static T With<T>(this T control, Action<T> action) where T : class
    {
        action(control);
        return control;
    }
}