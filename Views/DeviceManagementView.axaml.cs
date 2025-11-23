using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Views
{
    public partial class DeviceManagementView : UserControl
    {
        public DeviceManagementView()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}
