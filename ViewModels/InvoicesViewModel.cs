using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;

namespace AbuEishaRepairShop.Desktop.ViewModels;

public class InvoicesViewModel : ResponsiveViewModelBase, INavigationAware
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IDeviceRepository _deviceRepository;
    private readonly InvoiceService _invoiceService;

    public InvoicesViewModel(IInvoiceRepository invoiceRepository, IDeviceRepository deviceRepository, InvoiceService invoiceService)
    {
        _invoiceRepository = invoiceRepository;
        _deviceRepository = deviceRepository;
        _invoiceService = invoiceService;
        Invoices = new ObservableCollection<InvoiceListItem>();
        SearchCommand = new ResponsiveAsyncCommand(this, LoadAsync);
        ReprintCommand = new AsyncRelayCommand<object?>(async p => await ReprintAsync(p as InvoiceListItem ?? SelectedInvoice), _ => true);
        // Load on creation to populate immediately
        _ = LoadAsync();
    }

    public ObservableCollection<InvoiceListItem> Invoices { get; }

    private string _invoiceSearch = string.Empty; public string InvoiceSearch { get => _invoiceSearch; set { if (SetProperty(ref _invoiceSearch, value)) _ = LoadAsync(); } }
    private DateTime? _fromDate; public DateTime? FromDate { get => _fromDate; set { if (SetProperty(ref _fromDate, value)) _ = LoadAsync(); } }
    private DateTime? _toDate; public DateTime? ToDate { get => _toDate; set { if (SetProperty(ref _toDate, value)) _ = LoadAsync(); } }
    private string _customerFilter = string.Empty; public string CustomerFilter { get => _customerFilter; set { if (SetProperty(ref _customerFilter, value)) _ = LoadAsync(); } }

    public ICommand SearchCommand { get; }
    public ICommand ReprintCommand { get; }

    private InvoiceListItem? _selectedInvoice;
    public InvoiceListItem? SelectedInvoice { get => _selectedInvoice; set { if (SetProperty(ref _selectedInvoice, value)) (ReprintCommand as ResponsiveAsyncCommand)?.RaiseCanExecuteChanged(); } }

    public async Task OnNavigatedToAsync(object? parameter = null)
    {
        await LoadAsync();
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;

    private async Task LoadAsync()
    {
        long? id = null;
        if (long.TryParse(InvoiceSearch, out var parsed)) id = parsed;
        var rows = await _invoiceRepository.SearchAsync(id, FromDate, ToDate, string.IsNullOrWhiteSpace(CustomerFilter) ? null : CustomerFilter);
        Invoices.Clear();
        foreach (var inv in rows)
        {
            // load device for ticket and customer
            var device = await _deviceRepository.GetByIdAsync(inv.DeviceId);
            Invoices.Add(new InvoiceListItem
            {
                InvoiceId = inv.InvoiceId,
                DeviceNumber = device?.TicketNumber ?? inv.DeviceId.ToString(),
                Customer = device?.CustomerName ?? string.Empty,
                DateIssued = inv.DateIssued,
                TotalAmount = inv.TotalAmount,
                Status = device?.Status.ToString() ?? string.Empty
            });
        }
    }

    private async Task ReprintAsync(InvoiceListItem? row)
    {
        if (row == null) return;
        // Find device by TicketNumber if possible, otherwise by DeviceId via repository
        // We already have row.DeviceNumber and must map to DeviceId; fetch the invoice to get DeviceId
        var invoice = await _invoiceRepository.GetByIdAsync(row.InvoiceId);
        if (invoice == null) return;
        await _invoiceService.GenerateAndOpenAsync(invoice.DeviceId, row.InvoiceId);
    }
}
