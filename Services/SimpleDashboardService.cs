using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Minimal, no-cache implementation of ICachedDashboardService for stability.
/// It directly calls DeviceService without caching.
/// </summary>
public class SimpleDashboardService : ICachedDashboardService
{
    private readonly DeviceService _deviceService;

    public SimpleDashboardService(DeviceService deviceService)
    {
        _deviceService = deviceService;
    }

    public async Task<DashboardStatistics> GetDashboardStatisticsAsync(bool forceRefresh = false)
    {
        var stats = new DashboardStatistics();

        // Gather stats sequentially for simplicity; it's fast enough for local use
        stats.DeviceStats = await _deviceService.GetDashboardStatsAsync();
        stats.PendingPaymentsCount = await _deviceService.GetPendingPaymentsCountAsync();
        stats.OverdueDevicesCount = (await GetOverdueDevicesAsync()).Count();
        stats.DeliveredDevicesCount = (await GetDeliveredDevicesAsync()).Count();
        stats.TodayRevenue = await GetTodayRevenueAsync();
        stats.WeekRevenue = await GetWeekRevenueAsync();
        stats.MonthRevenue = await GetMonthRevenueAsync();
        stats.LastUpdated = DateTime.Now;

        return stats;
    }

    public async Task<IEnumerable<Device>> GetRecentDevicesAsync(int count = 10, bool forceRefresh = false)
        => await _deviceService.GetRecentDevicesAsync(count);

    public async Task<IEnumerable<Device>> GetReadyDevicesAsync(bool forceRefresh = false)
        => await _deviceService.GetDevicesByStatusAsync(DeviceStatus.Ready);

    public async Task<IEnumerable<Device>> GetOverdueDevicesAsync(bool forceRefresh = false)
        => await _deviceService.GetOverdueDevicesAsync();

    public async Task<IEnumerable<Device>> GetDeliveredDevicesAsync(bool forceRefresh = false)
        => await _deviceService.GetDeliveredDevicesAsync();

    public async Task<decimal> GetTodayRevenueAsync(bool forceRefresh = false)
        => await _deviceService.GetTotalRevenueAsync(DateTime.Today, DateTime.Today.AddDays(1));

    public async Task<decimal> GetWeekRevenueAsync(bool forceRefresh = false)
    {
        var weekStart = DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);
        var weekEnd = weekStart.AddDays(7);
        return await _deviceService.GetTotalRevenueAsync(weekStart, weekEnd);
    }

    public async Task<decimal> GetMonthRevenueAsync(bool forceRefresh = false)
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        return await _deviceService.GetTotalRevenueAsync(monthStart, monthEnd);
    }

    public Task InvalidateCacheAsync() => Task.CompletedTask;

    public Task<CacheStatistics> GetCacheStatisticsAsync()
        => Task.FromResult(new CacheStatistics());
}
