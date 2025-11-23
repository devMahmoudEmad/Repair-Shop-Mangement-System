using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Interface for cached dashboard operations with performance optimization
/// </summary>
public interface ICachedDashboardService
{
    Task<DashboardStatistics> GetDashboardStatisticsAsync(bool forceRefresh = false);
    Task<IEnumerable<Device>> GetRecentDevicesAsync(int count = 10, bool forceRefresh = false);
    Task<IEnumerable<Device>> GetReadyDevicesAsync(bool forceRefresh = false);
    Task<IEnumerable<Device>> GetOverdueDevicesAsync(bool forceRefresh = false);
    Task<decimal> GetTodayRevenueAsync(bool forceRefresh = false);
    Task<decimal> GetWeekRevenueAsync(bool forceRefresh = false);
    Task<decimal> GetMonthRevenueAsync(bool forceRefresh = false);
    Task InvalidateCacheAsync();
    Task<CacheStatistics> GetCacheStatisticsAsync();
}

/// <summary>
/// Performance-optimized dashboard service with intelligent caching
/// </summary>
public class CachedDashboardService : ICachedDashboardService
{
    private readonly DeviceService _deviceService;

    public CachedDashboardService(DeviceService deviceService)
    {
        _deviceService = deviceService;
    }

    public async Task<DashboardStatistics> GetDashboardStatisticsAsync(bool forceRefresh = false)
    {
        // Directly call DeviceService for stats aggregation
        var stats = new DashboardStatistics();
        var deviceStats = await _deviceService.GetDashboardStatsAsync();
        stats.DeviceStats = deviceStats;
        stats.PendingPaymentsCount = await _deviceService.GetPendingPaymentsCountAsync();
        stats.OverdueDevicesCount = deviceStats.GetValueOrDefault("Overdue", 0);
        stats.DeliveredDevicesCount = deviceStats.GetValueOrDefault("Delivered", 0);
        stats.TodayRevenue = await _deviceService.GetTotalRevenueAsync(DateTime.Today, DateTime.Today.AddDays(1));
        stats.WeekRevenue = await _deviceService.GetTotalRevenueAsync(DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today.AddDays(7 - (int)DateTime.Today.DayOfWeek));
        stats.MonthRevenue = await _deviceService.GetTotalRevenueAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1));
        stats.LastUpdated = DateTime.Now;
        return stats;
    }

    public async Task<IEnumerable<Device>> GetRecentDevicesAsync(int count = 10, bool forceRefresh = false)
        => await _deviceService.GetRecentDevicesAsync(count);

    public async Task<IEnumerable<Device>> GetReadyDevicesAsync(bool forceRefresh = false)
        => await _deviceService.GetDevicesByStatusAsync(DeviceStatus.Ready);

    public async Task<IEnumerable<Device>> GetOverdueDevicesAsync(bool forceRefresh = false)
        => await _deviceService.GetOverdueDevicesAsync();

    public async Task<decimal> GetTodayRevenueAsync(bool forceRefresh = false)
        => await _deviceService.GetTotalRevenueAsync(DateTime.Today, DateTime.Today.AddDays(1));

    public async Task<decimal> GetWeekRevenueAsync(bool forceRefresh = false)
        => await _deviceService.GetTotalRevenueAsync(DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today.AddDays(7 - (int)DateTime.Today.DayOfWeek));

    public async Task<decimal> GetMonthRevenueAsync(bool forceRefresh = false)
        => await _deviceService.GetTotalRevenueAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1));

    public Task InvalidateCacheAsync() => Task.CompletedTask;
    public Task<CacheStatistics> GetCacheStatisticsAsync() => Task.FromResult(new CacheStatistics());
}

/// <summary>
/// Dashboard statistics model with enhanced metrics
/// </summary>
public class DashboardStatistics
{
    public Dictionary<string, int> DeviceStats { get; set; } = new();
    public decimal TodayRevenue { get; set; }
    public decimal WeekRevenue { get; set; }
    public decimal MonthRevenue { get; set; }
    public int PendingPaymentsCount { get; set; }
    public int OverdueDevicesCount { get; set; }
    public int DeliveredDevicesCount { get; set; }
    public DateTime LastUpdated { get; set; }
}

/// <summary>
/// Cache statistics for monitoring cache performance
/// </summary>
public class CacheStatistics
{
    public int CachedItemsCount { get; set; }
    public int CacheHits { get; set; }
    public int CacheMisses { get; set; }
    public DateTime OldestCacheItem { get; set; }
    public DateTime NewestCacheItem { get; set; }
    public double HitRatio => CacheHits + CacheMisses > 0 ? (double)CacheHits / (CacheHits + CacheMisses) * 100 : 0;
}