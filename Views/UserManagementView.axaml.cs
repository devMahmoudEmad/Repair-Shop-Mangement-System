using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Views
{
    public partial class UserManagementView : UserControl
    {
        public UserManagementView()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}
