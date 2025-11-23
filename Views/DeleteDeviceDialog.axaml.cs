using AbuEishaRepairShop.Desktop.ViewModels;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class DeleteDeviceDialog : BaseDialogWithResult<DeleteDeviceDialogViewModel>
{
    public DeleteDeviceDialog()
    {
        InitializeComponent();
    }

    public DeleteDeviceDialog(DeleteDeviceDialogViewModel viewModel) : base()
    {
        InitializeComponent();
        SetViewModel(viewModel);
    }
}