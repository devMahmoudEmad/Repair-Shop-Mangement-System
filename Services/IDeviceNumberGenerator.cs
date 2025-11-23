using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Models;
using Dapper;
using Microsoft.Data.Sqlite;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

public interface IDeviceNumberGenerator
{
    Task<string> GenerateNextDeviceNumberAsync();
    Task<IEnumerable<string>> GetAvailableNumbersAsync(int count = 10);
    Task RecycleDeliveredNumberAsync(string ticketNumber);
    Task<bool> IsNumberAvailableAsync(string ticketNumber);
    Task CleanupDeliveredDeviceNumbersAsync();
    Task<NumberGenerationStatistics> GetNumberStatisticsAsync();
}

public class DeviceNumberGenerator : IDeviceNumberGenerator
{
    private readonly DatabaseService _databaseService;
    private const int MIN_DEVICE_NUMBER = 1;
    private const int MAX_DEVICE_NUMBER = 99999;
    private const int RECYCLING_DELAY_HOURS = 1;

    public DeviceNumberGenerator(DatabaseService databaseService)
    {
        _databaseService = databaseService ?? throw new ArgumentNullException(nameof(databaseService));
    }

    public async Task<string> GenerateNextDeviceNumberAsync()
    {
        try { return await GenerateNextDeviceNumberInternalAsync(); }
        catch (Exception ex)
        {
            Log.Error(ex, "Error generating ticket number, using fallback");
            var timestamp = DateTimeOffset.Now.ToUnixTimeSeconds();
            return $"{timestamp % 99999}";
        }
    }

    public async Task<IEnumerable<string>> GetAvailableNumbersAsync(int count = 10)
    {
        var availableNumbers = new List<string>();
        for (int i = 0; i < count; i++)
            availableNumbers.Add(await GenerateNextDeviceNumberAsync());
        return availableNumbers;
    }

    public async Task RecycleDeliveredNumberAsync(string ticketNumber)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ticketNumber)) return;
            using var connection = await _databaseService.GetConnectionAsync();
            var sql = "SELECT Status, Id FROM Devices WHERE TicketNumber = @TicketNumber ORDER BY Id DESC LIMIT 1";
            var row = await connection.QueryFirstOrDefaultAsync<(int Status, int Id)>(sql, new { TicketNumber = ticketNumber });
            if (row.Id == 0 || row.Status != (int)DeviceStatus.Delivered) return;
            var insertSql = "INSERT OR REPLACE INTO RecycledDeviceNumbers (DeviceNumber, RecycledDate, OriginalDeviceId) VALUES (@TicketNumber, @RecycledDate, @OriginalDeviceId)";
            await connection.ExecuteAsync(insertSql, new { TicketNumber = ticketNumber, RecycledDate = DateTime.Now, OriginalDeviceId = row.Id });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error recycling ticket number {TicketNumber}", ticketNumber);
            throw;
        }
    }

    public async Task<bool> IsNumberAvailableAsync(string ticketNumber)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ticketNumber)) return false;
            using var connection = await _databaseService.GetConnectionAsync();
            var sql = "SELECT COUNT(*) FROM Devices WHERE TicketNumber = @TicketNumber AND Status != @Delivered";
            var count = await connection.QueryFirstAsync<int>(sql, new { TicketNumber = ticketNumber, Delivered = (int)DeviceStatus.Delivered });
            return count == 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error checking ticket availability for {TicketNumber}", ticketNumber);
            return false;
        }
    }

    public async Task CleanupDeliveredDeviceNumbersAsync()
    {
        using var connection = await _databaseService.GetConnectionAsync();
        var cutoffTime = DateTime.Now.AddHours(-RECYCLING_DELAY_HOURS);
        var deliveredNumbersSql = @"
            SELECT TicketNumber FROM Devices 
            WHERE Status = @DeliveredStatus AND DeliveredDate < @CutoffTime
            AND TicketNumber NOT IN (SELECT DeviceNumber FROM RecycledDeviceNumbers)";
        var deliveredNumbers = await connection.QueryAsync<string>(deliveredNumbersSql, new { DeliveredStatus = (int)DeviceStatus.Delivered, CutoffTime = cutoffTime });
        foreach (var n in deliveredNumbers)
            await RecycleDeliveredNumberAsync(n);
    }

    public async Task<NumberGenerationStatistics> GetNumberStatisticsAsync()
    {
        using var connection = await _databaseService.GetConnectionAsync();
        var statistics = new NumberGenerationStatistics();
        var activeCountSql = "SELECT COUNT(*) FROM Devices WHERE Status != @DeliveredStatus";
        statistics.ActiveNumbersCount = await connection.QueryFirstAsync<int>(activeCountSql, new { DeliveredStatus = (int)DeviceStatus.Delivered });
        var recycledCountSql = "SELECT COUNT(*) FROM RecycledDeviceNumbers";
        statistics.RecycledNumbersCount = await connection.QueryFirstAsync<int>(recycledCountSql);
        var deliveredCountSql = "SELECT COUNT(*) FROM Devices WHERE Status = @DeliveredStatus";
        statistics.DeliveredNumbersCount = await connection.QueryFirstAsync<int>(deliveredCountSql, new { DeliveredStatus = (int)DeviceStatus.Delivered });
        var highestNumberSql = @"SELECT MAX(CASE WHEN TicketNumber GLOB '[0-9]*' THEN CAST(TicketNumber AS INTEGER) END) FROM Devices WHERE Status != @DeliveredStatus";
        var highestNumber = await connection.QueryFirstOrDefaultAsync<int?>(highestNumberSql, new { DeliveredStatus = (int)DeviceStatus.Delivered });
        statistics.HighestNumberUsed = highestNumber ?? 0;
        statistics.AvailableNumbersCount = MAX_DEVICE_NUMBER - statistics.ActiveNumbersCount;
        statistics.TotalNumbersUsed = statistics.ActiveNumbersCount + statistics.DeliveredNumbersCount;
        statistics.RecyclingEfficiency = statistics.DeliveredNumbersCount > 0 ? (double)statistics.RecycledNumbersCount / statistics.DeliveredNumbersCount * 100 : 0;
        statistics.NumberUtilization = (double)statistics.TotalNumbersUsed / MAX_DEVICE_NUMBER * 100;
        statistics.GeneratedAt = DateTime.Now;
        return statistics;
    }

    private async Task<string> GenerateNextDeviceNumberInternalAsync()
    {
        using var connection = await _databaseService.GetConnectionAsync();
        var highestSql = @"SELECT MAX(CASE WHEN TicketNumber GLOB '[0-9]*' THEN CAST(TicketNumber AS INTEGER) END) FROM Devices WHERE Status != @Delivered";
        var highest = await connection.QueryFirstOrDefaultAsync<int?>(highestSql, new { Delivered = (int)DeviceStatus.Delivered }) ?? 0;
        var candidate = Math.Max(MIN_DEVICE_NUMBER, highest + 1);
        int attempts = 0;
        while (attempts < 3 && candidate <= MAX_DEVICE_NUMBER)
        {
            var available = await IsNumberAvailableAsync(candidate.ToString());
            if (available) return candidate.ToString();
            candidate++; attempts++;
        }
        for (int number = MIN_DEVICE_NUMBER; number <= MAX_DEVICE_NUMBER; number++)
        {
            var available = await IsNumberAvailableAsync(number.ToString());
            if (available) return number.ToString();
        }
        var timestamp = DateTimeOffset.Now.ToUnixTimeSeconds();
        return $"{timestamp % 99999}";
    }
}

public class NumberGenerationStatistics
{
    public int ActiveNumbersCount { get; set; }
    public int RecycledNumbersCount { get; set; }
    public int DeliveredNumbersCount { get; set; }
    public int HighestNumberUsed { get; set; }
    public int AvailableNumbersCount { get; set; }
    public int TotalNumbersUsed { get; set; }
    public double RecyclingEfficiency { get; set; }
    public double NumberUtilization { get; set; }
    public DateTime GeneratedAt { get; set; }
}