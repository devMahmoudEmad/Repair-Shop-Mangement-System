using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using AbuEishaRepairShop.Desktop.ViewModels;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Views;

public partial class PaymentDialog : BaseDialogWithResult<PaymentDialogViewModel>
{
    public PaymentDialog()
    {
        try
        {
            Log.Information("PaymentDialog() constructor called");
            InitializeComponent();
            Log.Information("PaymentDialog() constructor completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in PaymentDialog() constructor");
            throw;
        }
    }

    public PaymentDialog(PaymentDialogViewModel viewModel) : base()
    {
        try
        {
            Log.Information("PaymentDialog(viewModel) constructor called");

            if (viewModel == null)
            {
                Log.Error("PaymentDialog constructor called with null viewModel");
                throw new ArgumentNullException(nameof(viewModel));
            }

            Log.Information("Initializing PaymentDialog component...");
            InitializeComponent();
            Log.Information("PaymentDialog component initialized, setting ViewModel...");

            SetViewModel(viewModel);
            Log.Information("PaymentDialog(viewModel) constructor completed successfully");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in PaymentDialog(viewModel) constructor");
            throw;
        }
    }

    private void PaymentLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is PaymentDialogViewModel vm && sender is TextBox tb)
        {
            if (!decimal.TryParse(tb.Text, out var amt))
            {
                tb.Text = vm.PaymentAmount.ToString("F2");
            }
            else
            {
                vm.PaymentAmount = amt;
                tb.Text = vm.PaymentAmount.ToString("F2");
            }
        }
    }

    private void DiscountLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is PaymentDialogViewModel vm && sender is TextBox tb)
        {
            if (!decimal.TryParse(tb.Text, out var amt))
            {
                tb.Text = vm.DiscountAmount.ToString("F2");
            }
            else
            {
                vm.DiscountAmount = amt;
                tb.Text = vm.DiscountAmount.ToString("F2");
            }
        }
    }
}