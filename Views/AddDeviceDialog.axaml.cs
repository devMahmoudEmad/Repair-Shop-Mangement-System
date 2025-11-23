using System.ComponentModel;
using AbuEishaRepairShop.Desktop.ViewModels;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class AddDeviceDialog : BaseDialog<AddDeviceDialogViewModel>
{
    public AddDeviceDialog()
    {
        InitializeComponent();
    }

    public AddDeviceDialog(AddDeviceDialogViewModel viewModel) : base()
    {
        InitializeComponent();
        SetViewModel(viewModel);
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        base.OnViewModelPropertyChanged(sender, e);
        if (e.PropertyName == nameof(AddDeviceDialogViewModel.DialogResult) && ViewModel?.DialogResult.HasValue == true)
        {
            Close(ViewModel.DialogResult.Value);
        }
    }
}
