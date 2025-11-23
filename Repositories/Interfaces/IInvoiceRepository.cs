using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

public interface IInvoiceRepository : IBaseRepository
{
    Task<long> CreateAsync(Invoice invoice);
    Task<Invoice?> GetByIdAsync(long invoiceId);
    Task<IEnumerable<Invoice>> GetAllAsync();
    Task<IEnumerable<Invoice>> SearchAsync(long? invoiceId, DateTime? from, DateTime? to, string? customerName = null);
}