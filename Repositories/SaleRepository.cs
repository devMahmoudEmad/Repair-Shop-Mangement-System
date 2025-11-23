using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;
using Dapper;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Repositories;

public class SaleRepository : BaseRepository, ISaleRepository
{
    public SaleRepository(DatabaseService databaseService) : base(databaseService) { }

    public async Task<int> AddAsync(Sale sale)
    {
        const string sql = @"INSERT INTO Sales (SaleType, Description, Price, CreatedAt) VALUES (@SaleType, @Description, @Price, @CreatedAt); SELECT last_insert_rowid();";
        try
        {
            using var connection = await GetConnectionAsync();
            var id = await connection.ExecuteScalarAsync<long>(sql, new { sale.SaleType, sale.Description, sale.Price, CreatedAt = sale.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss") });
            return (int)id;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error adding sale");
            return 0;
        }
    }

    public async Task<IEnumerable<Sale>> GetRecentAsync(int count = 5)
    {
        const string sql = @"SELECT Id, SaleType, Description, Price, CreatedAt FROM Sales ORDER BY CreatedAt DESC LIMIT @Count";
        try
        {
            using var connection = await GetConnectionAsync();
            var rows = await connection.QueryAsync<Sale>(sql, new { Count = count });
            return rows.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting recent sales");
            return Enumerable.Empty<Sale>();
        }
    }

    public async Task<IEnumerable<Sale>> GetByDateRangeAsync(DateTime from, DateTime to)
    {
        const string sql = @"SELECT Id, SaleType, Description, Price, CreatedAt FROM Sales WHERE CreatedAt >= @From AND CreatedAt < @To ORDER BY CreatedAt DESC";
        try
        {
            using var connection = await GetConnectionAsync();
            var rows = await connection.QueryAsync<Sale>(sql, new { From = from.ToString("yyyy-MM-dd HH:mm:ss"), To = to.ToString("yyyy-MM-dd HH:mm:ss") });
            return rows.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting sales by date range");
            return Enumerable.Empty<Sale>();
        }
    }

    public async Task<Dictionary<string, decimal>> GetRevenueGroupedAsync(DateTime from, DateTime to)
    {
        const string sql = @"SELECT SaleType, SUM(Price) AS Total FROM Sales WHERE CreatedAt >= @From AND CreatedAt < @To GROUP BY SaleType";
        try
        {
            using var connection = await GetConnectionAsync();
            var rows = await connection.QueryAsync(sql, new { From = from.ToString("yyyy-MM-dd HH:mm:ss"), To = to.ToString("yyyy-MM-dd HH:mm:ss") });
            return rows.ToDictionary(r => (string)r.SaleType, r => (decimal)r.Total);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error grouping sales revenue");
            return new Dictionary<string, decimal>();
        }
    }
}
