using AbuEishaRepairShop.Desktop.ViewModels;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class WorkProgressDialog : BaseDialogWithResult<WorkProgressDialogViewModel>
{
    public WorkProgressDialog()
    {
        InitializeComponent();
    }

    public WorkProgressDialog(WorkProgressDialogViewModel viewModel) : base()
    {
        InitializeComponent();
        SetViewModel(viewModel);
    }
}