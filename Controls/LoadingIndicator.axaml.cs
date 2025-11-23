using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Controls;

/// <summary>
/// Loading indicator control with animated spinner and progress tracking
/// </summary>
public partial class LoadingIndicator : UserControl
{
    public LoadingIndicator()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}