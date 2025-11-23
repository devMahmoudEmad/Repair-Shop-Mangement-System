using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

public interface IDailyReportRepository : IBaseRepository
{
    Task<bool> GenerateForDateAsync(DateTime date);
    Task<IEnumerable<DailyFinancialReport>> GetAllAsync();
    Task<DailyFinancialReport?> GetByDateAsync(DateTime date);
}