using System;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AbuEishaRepairShop.Desktop.ViewModels;
using Avalonia.Markup.Xaml;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class CreateUserDialog : UserControl
{
    public CreateUserDialog()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is CreateUserDialogViewModel viewModel)
        {
            viewModel.CloseDialogRequested += OnCloseDialogRequested;
        }
    }

    private void OnCloseDialogRequested()
    {
        // Find the parent window and close it
        var window = this.FindAncestorOfType<Window>();
        window?.Close(true);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}