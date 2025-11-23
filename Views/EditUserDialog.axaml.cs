using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class EditUserDialog : UserControl
{
    public EditUserDialog()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}