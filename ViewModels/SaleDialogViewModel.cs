using System;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Repositories; // for fallback creation
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class SaleDialogViewModel : ViewModelBase
{
    private readonly SalesService _salesService;

    public event Action<bool>? CloseRequested; // true=save, false=cancel

    public SaleDialogViewModel() : this(CreateFallbackService()) { }

    private static SalesService CreateFallbackService()
    {
        try
        {
            var db = App.GetService<DatabaseService>();
            var repo = new SaleRepository(db);
            return new SalesService(repo);
        }
        catch
        {
            return new SalesService(new SaleRepository(new DatabaseService()));
        }
    }

    public SaleDialogViewModel(SalesService salesService)
    {
        _salesService = salesService;
        SaveCommand = new RelayCommand(Save, CanSave);
        CancelCommand = new RelayCommand(Cancel);
    }

    public string[] SaleTypes { get; } = { "قطعة غيار", "خدمة شحن", "أخرى" };

    private string _saleType = "قطعة غيار";
    public string SaleType { get => _saleType; set { SetProperty(ref _saleType, value); (SaveCommand as RelayCommand)?.RaiseCanExecuteChanged(); } }

    private string _description = string.Empty;
    public string Description { get => _description; set { SetProperty(ref _description, value); (SaveCommand as RelayCommand)?.RaiseCanExecuteChanged(); } }

    private decimal _price;
    public decimal Price { get => _price; set { SetProperty(ref _price, value); (SaveCommand as RelayCommand)?.RaiseCanExecuteChanged(); } }

    public bool DialogResult { get; private set; }

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private bool _isSaving; public bool IsSaving { get => _isSaving; set => SetProperty(ref _isSaving, value); }

    private async void Save()
    {
        if (!CanSave()) return;
        try
        {
            IsSaving = true;
            var id = await _salesService.AddSaleAsync(SaleType, Description, Price);
            DialogResult = id > 0;
            CloseRequested?.Invoke(DialogResult);
        }
        finally { IsSaving = false; }
    }

    private bool CanSave() => !string.IsNullOrWhiteSpace(SaleType) && !string.IsNullOrWhiteSpace(Description) && Price > 0 && !IsSaving;

    private void Cancel()
    {
        DialogResult = false;
        CloseRequested?.Invoke(false);
    }
}
