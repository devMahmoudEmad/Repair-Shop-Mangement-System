using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using System;

namespace AbuEishaRepairShop.Desktop;

/// <summary>
/// Simple test application to debug startup issues
/// </summary>
public class TestApp : Application
{
    public override void Initialize()
    {
        try
        {
            Console.WriteLine("TestApp: Initialize started");
            // Don't load XAML for test app to avoid potential issues
            // AvaloniaXamlLoader.Load(this);
            Console.WriteLine("TestApp: Initialize completed");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"TestApp: Initialize failed: {ex.Message}");
            throw;
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        try
        {
            Console.WriteLine("TestApp: OnFrameworkInitializationCompleted started");

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                Console.WriteLine("TestApp: Creating simple test window");

                // Create a simple test window without any ViewModels
                var testWindow = new Window
                {
                    Title = "Abu Eisha - Test Window",
                    Width = 800,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Content = new StackPanel
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = "Abu Eisha Repair Shop - Test Application",
                                FontSize = 18,
                                FontWeight = FontWeight.Bold,
                                HorizontalAlignment = HorizontalAlignment.Center,
                                Margin = new Thickness(0, 0, 0, 10)
                            },
                            new TextBlock
                            {
                                Text = "If you see this, the basic UI is working!",
                                FontSize = 14,
                                HorizontalAlignment = HorizontalAlignment.Center,
                                Margin = new Thickness(0, 0, 0, 10)
                            },
                            new TextBlock
                            {
                                Text = "Press Alt+F4 to close.",
                                FontSize = 12,
                                HorizontalAlignment = HorizontalAlignment.Center,
                                Foreground = Brushes.Gray
                            }
                        }
                    }
                };

                desktop.MainWindow = testWindow;
                Console.WriteLine("TestApp: Test window created successfully");
            }

            base.OnFrameworkInitializationCompleted();
            Console.WriteLine("TestApp: Framework initialization completed");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"TestApp: OnFrameworkInitializationCompleted failed: {ex.Message}");
            Console.WriteLine($"TestApp: Stack trace: {ex.StackTrace}");
            throw;
        }
    }
}