using System;
using AbuEishaRepairShop.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class ReadyForDeliveryDialog : BaseDialogWithResult<ReadyForDeliveryDialogViewModel>
{
    public ReadyForDeliveryDialog()
    {
        InitializeComponent();
    }

    public ReadyForDeliveryDialog(ReadyForDeliveryDialogViewModel viewModel) : base()
    {
        InitializeComponent();
        SetViewModel(viewModel);
    }

    private void CostLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ReadyForDeliveryDialogViewModel vm && sender is TextBox tb)
        {
            vm.UpdateCostFromString(tb.Text);
        }
    }
}