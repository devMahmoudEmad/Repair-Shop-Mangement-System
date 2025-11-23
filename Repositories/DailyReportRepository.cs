using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;
using Dapper;

namespace AbuEishaRepairShop.Desktop.Repositories;

public class DailyReportRepository : BaseRepository, IDailyReportRepository
{
    public DailyReportRepository(DatabaseService databaseService) : base(databaseService) { }

    public async Task<bool> GenerateForDateAsync(DateTime date)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);
        const string sql = @"
            INSERT OR IGNORE INTO DailyReports (
                ReportDate, DeviceFixesTotal, DeviceFixesCount,
                PartsTotal, PartsCount, RechargeTotal, RechargeCount,
                OthersTotal, OthersCount
            )
            SELECT @ReportDate,
                   -- Only finalized device fixes: invoices issued on this day (created at delivery)
                   (SELECT COALESCE(SUM(TotalAmount),0) FROM Invoices WHERE DateIssued>=@Start AND DateIssued<@End) AS DeviceFixesTotal,
                   (SELECT COUNT(*) FROM Invoices WHERE DateIssued>=@Start AND DateIssued<@End) AS DeviceFixesCount,
                   (SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='قطعة غيار' AND CreatedAt>=@Start AND CreatedAt<@End) AS PartsTotal,
                   (SELECT COUNT(*) FROM Sales WHERE SaleType='قطعة غيار' AND CreatedAt>=@Start AND CreatedAt<@End) AS PartsCount,
                   (SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='خدمة شحن' AND CreatedAt>=@Start AND CreatedAt<@End) AS RechargeTotal,
                   (SELECT COUNT(*) FROM Sales WHERE SaleType='خدمة شحن' AND CreatedAt>=@Start AND CreatedAt<@End) AS RechargeCount,
                   (SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='أخرى' AND CreatedAt>=@Start AND CreatedAt<@End) AS OthersTotal,
                   (SELECT COUNT(*) FROM Sales WHERE SaleType='أخرى' AND CreatedAt>=@Start AND CreatedAt<@End) AS OthersCount;";
        using var conn = await GetConnectionAsync();
        var rows = await conn.ExecuteAsync(sql, new { ReportDate = dayStart.ToString("yyyy-MM-dd"), Start = dayStart.ToString("yyyy-MM-dd HH:mm:ss"), End = dayEnd.ToString("yyyy-MM-dd HH:mm:ss") });
        return rows > 0;
    }

    public async Task<IEnumerable<DailyFinancialReport>> GetAllAsync()
    {
        using var conn = await GetConnectionAsync();

        // 1) Load persisted reports for previous days only (immutable snapshots)
        const string persistedSql = @"SELECT 
                ReportDate as ReportDate,
                DeviceFixesTotal as DeviceFixesTotal,
                DeviceFixesCount as DeviceFixesCount,
                PartsTotal as PartsTotal,
                PartsCount as PartsCount,
                RechargeTotal as RechargeTotal,
                RechargeCount as RechargeCount,
                OthersTotal as OthersTotal,
                OthersCount as OthersCount
            FROM DailyReports 
            WHERE DATE(ReportDate) < DATE('now','localtime')
            ORDER BY ReportDate DESC";

        var list = (await conn.QueryAsync<DailyFinancialReport>(persistedSql)).ToList();

        // 2) Compute live row for today from ledger/sales so it reflects new payments without persisting
        var start = DateTime.Today;
        var end = start.AddDays(1);

        // Device fixes total: prefer payments ledger if exists, else fallback to invoices
        var hasLedger = await conn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='DevicePayments'") > 0;
        decimal deviceFixesTotal;
        if (hasLedger)
        {
            deviceFixesTotal = await conn.ExecuteScalarAsync<decimal>(
                "SELECT COALESCE(SUM(Amount),0) FROM DevicePayments WHERE CreatedAt>=@Start AND CreatedAt<@End",
                new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });
        }
        else
        {
            deviceFixesTotal = await conn.ExecuteScalarAsync<decimal>(
                "SELECT COALESCE(SUM(TotalAmount),0) FROM Invoices WHERE DateIssued>=@Start AND DateIssued<@End",
                new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });
        }

        // Device fixes count: number of invoices issued today (delivered devices)
        var deviceFixesCount = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Invoices WHERE DateIssued>=@Start AND DateIssued<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });

        // Parts / Recharge / Others
        var partsTotal = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='قطعة غيار' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });
        var partsCount = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Sales WHERE SaleType='قطعة غيار' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });

        var rechargeTotal = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='خدمة شحن' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });
        var rechargeCount = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Sales WHERE SaleType='خدمة شحن' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });

        var othersTotal = await conn.ExecuteScalarAsync<decimal>(
            "SELECT COALESCE(SUM(Price),0) FROM Sales WHERE SaleType='أخرى' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });
        var othersCount = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM Sales WHERE SaleType='أخرى' AND CreatedAt>=@Start AND CreatedAt<@End",
            new { Start = start.ToString("yyyy-MM-dd HH:mm:ss"), End = end.ToString("yyyy-MM-dd HH:mm:ss") });

        var todayRow = new DailyFinancialReport
        {
            ReportDate = start,
            DeviceFixesTotal = deviceFixesTotal,
            DeviceFixesCount = (int)deviceFixesCount,
            PartsTotal = partsTotal,
            PartsCount = (int)partsCount,
            RechargeTotal = rechargeTotal,
            RechargeCount = (int)rechargeCount,
            OthersTotal = othersTotal,
            OthersCount = (int)othersCount
        };

        // Prepend today's row
        list.Insert(0, todayRow);
        return list;
    }

    public async Task<DailyFinancialReport?> GetByDateAsync(DateTime date)
    {
        const string sql = @"SELECT 
                ReportDate as ReportDate,
                DeviceFixesTotal as DeviceFixesTotal,
                DeviceFixesCount as DeviceFixesCount,
                PartsTotal as PartsTotal,
                PartsCount as PartsCount,
                RechargeTotal as RechargeTotal,
                RechargeCount as RechargeCount,
                OthersTotal as OthersTotal,
                OthersCount as OthersCount
            FROM DailyReports 
            WHERE ReportDate = DATE(@Date)";
        using var conn = await GetConnectionAsync();
        var r = await conn.QueryFirstOrDefaultAsync<DailyFinancialReport>(sql, new { Date = date.ToString("yyyy-MM-dd") });
        return r;
    }
}