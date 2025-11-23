using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        private async void Phone_OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            try
            {
                var top = TopLevel.GetTopLevel(this);
                if (top?.Clipboard is { } clipboard)
                {
                    await clipboard.SetTextAsync("01270880911");
                }
            }
            catch { }
        }

        private void Portfolio_OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://devmahmoudemad.github.io/Mahmoud-NET/",
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }
}
