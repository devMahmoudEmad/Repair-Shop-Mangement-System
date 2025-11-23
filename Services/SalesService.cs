using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

public class SalesService
{
    private readonly ISaleRepository _saleRepository;

    public event System.Action<Sale>? SaleAdded; // notify dashboard

    public SalesService(ISaleRepository saleRepository)
    {
        _saleRepository = saleRepository;
    }

    public async Task<int> AddSaleAsync(string saleType, string description, decimal price)
    {
        var sale = new Sale
        {
            SaleType = saleType,
            Description = description,
            Price = price,
            CreatedAt = System.DateTime.Now
        };
        var id = await _saleRepository.AddAsync(sale);
        if (id > 0)
        {
            sale.Id = id;
            Log.Information("Sale added: {Type} {Desc} {Price}", saleType, description, price);
            SaleAdded?.Invoke(sale);
        }
        return id;
    }

    public Task<IEnumerable<Sale>> GetRecentSalesAsync(int count = 5) => _saleRepository.GetRecentAsync(count);

    public Task<IEnumerable<Sale>> GetAllSalesAsync(System.DateTime? from = null, System.DateTime? to = null)
    {
        if (from.HasValue && to.HasValue)
        {
            return _saleRepository.GetByDateRangeAsync(from.Value, to.Value);
        }
        else if (from.HasValue)
        {
            return _saleRepository.GetByDateRangeAsync(from.Value, System.DateTime.Now.AddYears(1));
        }
        else if (to.HasValue)
        {
            return _saleRepository.GetByDateRangeAsync(System.DateTime.MinValue, to.Value);
        }
        else
        {
            // Get all sales - use a very wide date range
            return _saleRepository.GetByDateRangeAsync(System.DateTime.MinValue, System.DateTime.MaxValue);
        }
    }

    // Revenue helpers
    public async Task<decimal> GetTotalSalesRevenueAsync(System.DateTime? from = null, System.DateTime? to = null)
    {
        // reuse repository recent fetch then filter in memory (small table expected)
        var all = await _saleRepository.GetRecentAsync(int.MaxValue);
        var query = all.AsEnumerable();
        if (from.HasValue) query = query.Where(s => s.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(s => s.CreatedAt < to.Value);
        return query.Sum(s => s.Price);
    }

    public async Task<Dictionary<string, decimal>> GetSalesRevenueGroupedAsync(System.DateTime from, System.DateTime to)
    {
        return await _saleRepository.GetRevenueGroupedAsync(from, to);
    }
}
