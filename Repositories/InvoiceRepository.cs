using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;
using Serilog;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;

namespace AbuEishaRepairShop.Desktop.Repositories;

public class InvoiceRepository : BaseRepository, IInvoiceRepository
{
    public InvoiceRepository(DatabaseService databaseService) : base(databaseService) { }

    public async Task<long> CreateAsync(Invoice invoice)
    {
        const string sql = @"INSERT INTO Invoices (DeviceId, CustomerId, DateIssued, TotalAmount) VALUES (@DeviceId, @CustomerId, @DateIssued, @TotalAmount); SELECT last_insert_rowid();";
        try
        {
            using var connection = await GetConnectionAsync();
            var id = await connection.ExecuteScalarAsync<long>(sql, new
            {
                invoice.DeviceId,
                invoice.CustomerId,
                DateIssued = invoice.DateIssued.ToString("yyyy-MM-dd HH:mm:ss"),
                invoice.TotalAmount
            });
            return id;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating invoice for device {DeviceId}", invoice.DeviceId);
            throw;
        }
    }

    public async Task<Invoice?> GetByIdAsync(long invoiceId)
    {
        const string sql = @"SELECT InvoiceId, DeviceId, CustomerId, DateIssued, TotalAmount FROM Invoices WHERE InvoiceId = @InvoiceId";
        using var connection = await GetConnectionAsync();
        var row = await connection.QueryFirstOrDefaultAsync(sql, new { InvoiceId = invoiceId });
        if (row == null) return null;
        return new Invoice
        {
            InvoiceId = (long)row.InvoiceId,
            DeviceId = (int)row.DeviceId,
            CustomerId = row.CustomerId == null ? (int?)null : (int)row.CustomerId,
            DateIssued = row.DateIssued is DateTime dt ? dt : DateTime.Parse(Convert.ToString(row.DateIssued) ?? DateTime.MinValue.ToString("s")),
            TotalAmount = row.TotalAmount is decimal dec ? dec : Convert.ToDecimal(row.TotalAmount)
        };
    }

    public async Task<IEnumerable<Invoice>> GetAllAsync()
    {
        const string sql = @"SELECT InvoiceId, DeviceId, CustomerId, DateIssued, TotalAmount FROM Invoices ORDER BY DateIssued DESC";
        using var connection = await GetConnectionAsync();
        var rows = await connection.QueryAsync(sql);
        return rows.Select(r => new Invoice
        {
            InvoiceId = (long)r.InvoiceId,
            DeviceId = (int)r.DeviceId,
            CustomerId = r.CustomerId == null ? (int?)null : (int)r.CustomerId,
            DateIssued = r.DateIssued is DateTime dt ? dt : DateTime.Parse(Convert.ToString(r.DateIssued) ?? DateTime.MinValue.ToString("s")),
            TotalAmount = r.TotalAmount is decimal dec ? dec : Convert.ToDecimal(r.TotalAmount)
        }).ToList();
    }

    public async Task<IEnumerable<Invoice>> SearchAsync(long? invoiceId, DateTime? from, DateTime? to, string? customerName = null)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();
        if (invoiceId.HasValue) { conditions.Add("i.InvoiceId = @InvoiceId"); parameters.Add("InvoiceId", invoiceId.Value); }
        if (from.HasValue) { conditions.Add("DATE(i.DateIssued) >= DATE(@From)"); parameters.Add("From", from.Value.ToString("yyyy-MM-dd")); }
        if (to.HasValue) { conditions.Add("DATE(i.DateIssued) <= DATE(@To)"); parameters.Add("To", to.Value.ToString("yyyy-MM-dd")); }
        if (!string.IsNullOrWhiteSpace(customerName)) { conditions.Add("d.CustomerName LIKE @Customer"); parameters.Add("Customer", $"%{customerName}%"); }
        var where = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : string.Empty;

        var sql = $"SELECT i.InvoiceId, i.DeviceId, i.CustomerId, i.DateIssued, i.TotalAmount FROM Invoices i LEFT JOIN Devices d ON d.Id = i.DeviceId {where} ORDER BY i.DateIssued DESC";
        using var connection = await GetConnectionAsync();
        var rows = await connection.QueryAsync(sql, parameters);
        return rows.Select(r => new Invoice
        {
            InvoiceId = (long)r.InvoiceId,
            DeviceId = (int)r.DeviceId,
            CustomerId = r.CustomerId == null ? (int?)null : (int)r.CustomerId,
            DateIssued = r.DateIssued is DateTime dt ? dt : DateTime.Parse(Convert.ToString(r.DateIssued) ?? DateTime.MinValue.ToString("s")),
            TotalAmount = r.TotalAmount is decimal dec ? dec : Convert.ToDecimal(r.TotalAmount)
        }).ToList();
    }
}
