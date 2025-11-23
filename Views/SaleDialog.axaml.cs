using Avalonia.Controls;
using AbuEishaRepairShop.Desktop.ViewModels;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class SaleDialog : Window
{
    public SaleDialog() : this(null) { }
    public SaleDialog(SaleDialogViewModel? vm)
    {
        InitializeComponent(); // use generated method to load XAML content
        DataContext = vm ?? new SaleDialogViewModel();
        if (DataContext is SaleDialogViewModel svm)
        {
            svm.CloseRequested += _ => Close(svm.DialogResult);
        }
    }
}
