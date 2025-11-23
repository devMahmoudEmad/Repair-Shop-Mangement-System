using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

public interface ISaleRepository : IBaseRepository
{
    Task<int> AddAsync(Sale sale);
    Task<IEnumerable<Sale>> GetRecentAsync(int count = 5);
    Task<IEnumerable<Sale>> GetByDateRangeAsync(DateTime from, DateTime to);
    Task<Dictionary<string, decimal>> GetRevenueGroupedAsync(DateTime from, DateTime to);
}
