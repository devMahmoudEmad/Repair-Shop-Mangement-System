using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using System.Diagnostics;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.ViewModels;
using Avalonia.Input;

namespace AbuEishaRepairShop.Desktop.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
#if DEBUG
            this.AttachDevTools();
#endif
        }

        // DI-friendly constructor
        public MainWindow(MainWindowViewModel vm) : this()
        {
            DataContext = vm;
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        // Open portfolio URL in default browser
        public void OnPortfolioClick(object? sender, RoutedEventArgs e)
        {
            var url = "https://devmahmoudemad.github.io/Mahmoud-NET/";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to open URL: {ex.Message}");
            }
        }

        // Copy phone to clipboard (or try to start tel: on supported platforms)
        public async void OnPhoneClick(object? sender, RoutedEventArgs e)
        {
            const string phone = "01270880911";
            try
            {
                // Try tel: first
                var psi = new ProcessStartInfo
                {
                    FileName = $"tel:{phone}",
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            catch
            {
                // Fallback copy to clipboard
                try
                {
                    var top = TopLevel.GetTopLevel(this);
                    if (top?.Clipboard != null)
                    {
                        await top.Clipboard.SetTextAsync(phone);
                    }
                }
                catch { /* ignore */ }
            }
        }

        // Bridge: support XAML PointerPressed binding
        public void PortfolioLink_OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            OnPortfolioClick(sender, new RoutedEventArgs());
        }

        public void PhoneLink_OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            OnPhoneClick(sender, new RoutedEventArgs());
        }
    }
}
