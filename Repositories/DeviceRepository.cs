using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Dapper;
using Serilog;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Repositories;

/// <summary>
/// Enhanced DeviceRepository with complete interface implementation
/// </summary>
public partial class DeviceRepository : BaseRepository, IDeviceRepository
{
    public DeviceRepository(DatabaseService databaseService) : base(databaseService) { }

    #region Basic CRUD Operations

    public async Task<Device?> GetByIdAsync(int id)
    {
        const string sql = @"SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d WHERE d.Id = @Id";

        try
        {
            using var connection = await GetConnectionAsync();
            return await connection.QueryFirstOrDefaultAsync<Device>(sql, new { Id = id });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting device by ID {Id}", id);
            return null;
        }
    }

    public async Task<IEnumerable<Device>> GetAllActiveAsync()
    {
        const string sql = @"
            SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d 
            WHERE d.Status != 4
            ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql);
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting all active devices");
            return new List<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetAllAsync()
    {
        const string sql = @"
            SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d 
            ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql);
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting all devices");
            return new List<Device>();
        }
    }

    public async Task<int> CreateAsync(Device device, SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        const string sql = @"
            INSERT INTO Devices 
            (TicketNumber, CustomerName, CustomerPhone, DeviceType, ReportedIssue, DeviceNotes, 
             Status, ReceivedDate, Cost, PaidAmount, RemainingAmount, PaymentStatus, 
             CreatedByUserId, CreatedByUserName, AssignedTechnicianId, AssignedTechnicianName)
            VALUES 
            (@TicketNumber, @CustomerName, @CustomerPhone, @DeviceType, @ReportedIssue, @DeviceNotes, 
             @Status, @ReceivedDate, @Cost, @PaidAmount, @RemainingAmount, @PaymentStatus, 
             @CreatedByUserId, @CreatedByUserName, @AssignedTechnicianId, @AssignedTechnicianName);
            SELECT last_insert_rowid();";

        try
        {
            var useExternalConnection = connection != null;
            connection ??= await GetConnectionAsync();

            try
            {
                // Enforce TicketNumber uniqueness among active devices
                if (!string.IsNullOrWhiteSpace(device.TicketNumber))
                {
                    var activeCount = await connection.QueryFirstAsync<int>(
                        "SELECT COUNT(*) FROM Devices WHERE TicketNumber = @Ticket AND Status != 4",
                        new { Ticket = device.TicketNumber }, transaction);
                    if (activeCount > 0)
                    {
                        throw new InvalidOperationException($"رقم التذكرة {device.TicketNumber} مستخدم حالياً");
                    }
                }

                var id = await connection.QueryFirstAsync<int>(sql, device, transaction);
                return id;
            }
            finally
            {
                if (!useExternalConnection)
                {
                    connection.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating device {Ticket}", device.TicketNumber);
            throw;
        }
    }

    public async Task<bool> UpdateAsync(Device device)
    {
        const string sql = @"
            UPDATE Devices SET 
                TicketNumber = @TicketNumber,
                CustomerName = @CustomerName, 
                CustomerPhone = @CustomerPhone, 
                ReportedIssue = @ReportedIssue, 
                DeviceNotes = @DeviceNotes,
                Cost = @Cost,
                PaidAmount = @PaidAmount,
                PaymentStatus = @PaymentStatus,
                UpdatedDate = @UpdatedDate
            WHERE Id = @Id";

        device.UpdatedDate = DateTime.Now;

        try
        {
            using var connection = await GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(sql, device);
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating device {Id}", device.Id);
            return false;
        }
    }

    public async Task<bool> DeleteAsync(int id)
    {
        // Manually cascade delete dependent rows to satisfy FK constraints
        const string deleteHistorySql = "DELETE FROM DeviceStatusHistory WHERE DeviceId = @Id";
        const string deleteDeviceSql = "DELETE FROM Devices WHERE Id = @Id";

        try
        {
            using var connection = await GetConnectionAsync();
            using var transaction = connection.BeginTransaction();
            try
            {
                await connection.ExecuteAsync(deleteHistorySql, new { Id = id }, transaction);
                var rowsAffected = await connection.ExecuteAsync(deleteDeviceSql, new { Id = id }, transaction);
                await transaction.CommitAsync();
                return rowsAffected > 0;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Log.Error(ex, "Error deleting device {Id}", id);
                return false;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deleting device {Id}", id);
            return false;
        }
    }

    #endregion

    #region Search and Filtering

    public async Task<IEnumerable<Device>> SearchAsync(Interfaces.DeviceSearchCriteria criteria)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(criteria.DeviceNumber))
        {
            conditions.Add("TicketNumber LIKE @Ticket");
            parameters.Add("Ticket", $"%{criteria.DeviceNumber}%");
        }

        if (!string.IsNullOrWhiteSpace(criteria.CustomerName))
        {
            conditions.Add("CustomerName LIKE @CustomerName");
            parameters.Add("CustomerName", $"%{criteria.CustomerName}%");
        }

        if (!string.IsNullOrWhiteSpace(criteria.CustomerPhone))
        {
            conditions.Add("CustomerPhone LIKE @CustomerPhone");
            parameters.Add("CustomerPhone", $"%{criteria.CustomerPhone}%");
        }

        if (criteria.Status.HasValue)
        {
            conditions.Add("Status = @Status");
            parameters.Add("Status", (int)criteria.Status.Value);
        }

        if (criteria.PaymentStatus.HasValue)
        {
            conditions.Add("PaymentStatus = @PaymentStatus");
            parameters.Add("PaymentStatus", (int)criteria.PaymentStatus.Value);
        }

        if (criteria.InvoiceId.HasValue)
        {
            conditions.Add("Id IN (SELECT DeviceId FROM Invoices WHERE InvoiceId = @InvoiceId)");
            parameters.Add("InvoiceId", criteria.InvoiceId.Value);
        }

        if (criteria.FromDate.HasValue)
        {
            conditions.Add("DATE(ReceivedDate) >= DATE(@FromDate)");
            parameters.Add("FromDate", criteria.FromDate.Value.ToString("yyyy-MM-dd"));
        }

        if (criteria.ToDate.HasValue)
        {
            conditions.Add("DATE(ReceivedDate) <= DATE(@ToDate)");
            parameters.Add("ToDate", criteria.ToDate.Value.ToString("yyyy-MM-dd"));
        }

        var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
        var sql = $@"SELECT d.*, (SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1) AS InvoiceId
                     FROM Devices d {whereClause} ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, parameters);
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error searching devices");
            return new List<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetByStatusAsync(DeviceStatus status)
    {
        const string sql = @"
            SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d 
            WHERE d.Status = @Status 
            ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, new { Status = (int)status });
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices by status {Status}", status);
            return new List<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetByTechnicianAsync(int technicianId)
    {
        const string sql = @"
            SELECT * FROM Devices 
            WHERE CreatedByUserId = @TechnicianId 
            ORDER BY ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, new { TechnicianId = technicianId });
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices by technician {TechnicianId}", technicianId);
            return new List<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetReadyDevicesAsync()
    {
        const string sql = @"
            SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d 
            WHERE d.Status = @Status 
            ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, new { Status = (int)DeviceStatus.Ready });
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting ready devices");
            return new List<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetDevicesForDeliveryAsync()
    {
        const string sql = @"
            SELECT d.*, (
                SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1
            ) AS InvoiceId
            FROM Devices d 
            WHERE d.Status = @Status 
            ORDER BY d.ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, new { Status = (int)DeviceStatus.Ready });
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices for delivery");
            return new List<Device>();
        }
    }

    #endregion

    #region Status Management

    public async Task<bool> UpdateStatusAsync(int deviceId, DeviceStatus newStatus, string changedByUserName, string? notes = null)
    {
        const string updateSql = @"UPDATE Devices SET Status=@Status, UpdatedDate=@UpdatedDate, DeliveredDate = CASE WHEN @Status = 4 THEN @DeliveredDate ELSE DeliveredDate END WHERE Id=@Id";
        try
        {
            using var connection = await GetConnectionAsync();
            var device = await GetByIdAsync(deviceId);
            if (device == null) return false;
            var oldStatus = device.Status;
            var rows = await connection.ExecuteAsync(updateSql, new { Id = deviceId, Status = (int)newStatus, UpdatedDate = DateTime.Now, DeliveredDate = DateTime.Now });
            if (rows > 0)
            {
                await InsertStatusHistoryInternal(connection, deviceId, oldStatus, newStatus, changedByUserName, notes);
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating status for device {DeviceId}", deviceId);
            return false;
        }
    }

    public async Task<IEnumerable<StatusHistoryEntry>> GetStatusHistoryAsync(int deviceId)
    {
        const string sql = @"SELECT Id, DeviceId, OldStatus, NewStatus, ChangedByUserName, ChangeDate, Notes FROM DeviceStatusHistory WHERE DeviceId=@DeviceId ORDER BY Id";
        try
        {
            using var connection = await GetConnectionAsync();
            var rows = await connection.QueryAsync(sql, new { DeviceId = deviceId });
            var list = new List<StatusHistoryEntry>();
            foreach (var r in rows)
            {
                list.Add(new StatusHistoryEntry
                {
                    Id = (int)r.Id,
                    DeviceId = (int)r.DeviceId,
                    FromStatus = (DeviceStatus?)(r.OldStatus ?? 0) ?? DeviceStatus.Pending,
                    ToStatus = (DeviceStatus)r.NewStatus,
                    ChangedBy = (string)r.ChangedByUserName,
                    ChangedAt = DateTime.Parse((string)r.ChangeDate),
                    Notes = (string?)r.Notes
                });
            }
            return list;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting status history for device {DeviceId}", deviceId);
            return new List<StatusHistoryEntry>();
        }
    }

    public async Task<bool> AddStatusHistoryAsync(int deviceId, DeviceStatus fromStatus, DeviceStatus toStatus, string changedByUserName, string? notes = null, SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        try
        {
            var external = connection != null;
            connection ??= await GetConnectionAsync();
            await InsertStatusHistoryInternal(connection, deviceId, fromStatus, toStatus, changedByUserName, notes, transaction);
            if (!external) connection.Dispose();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error adding status history for device {DeviceId}", deviceId);
            return false;
        }
    }

    private async Task InsertStatusHistoryInternal(SqliteConnection connection, int deviceId, DeviceStatus fromStatus, DeviceStatus toStatus, string changedByUserName, string? notes, SqliteTransaction? transaction = null)
    {
        const string insertSql = @"INSERT INTO DeviceStatusHistory (DeviceId, OldStatus, NewStatus, Notes, ChangedByUserName, ChangeDate) VALUES (@DeviceId, @OldStatus, @NewStatus, @Notes, @ChangedByUserName, @ChangeDate)";
        await connection.ExecuteAsync(insertSql, new { DeviceId = deviceId, OldStatus = (int)fromStatus, NewStatus = (int)toStatus, Notes = notes, ChangedByUserName = changedByUserName, ChangeDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") }, transaction);
    }

    #endregion

    #region Payment Operations

    public async Task<bool> UpdatePaymentAsync(int deviceId, decimal paidAmount, bool isDiscounted, decimal discountAmount)
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var device = await GetByIdAsync(deviceId);
            if (device == null) return false;

            var newPaidAmount = device.PaidAmount + paidAmount;
            var adjustedCost = isDiscounted ? device.Cost - discountAmount : device.Cost;

            var sql = @"
                UPDATE Devices 
                SET PaidAmount = @PaidAmount, 
                    Cost = @Cost,
                    IsDiscounted = @IsDiscounted,
                    UpdatedDate = @UpdatedDate
                WHERE Id = @Id";

            var rowsAffected = await connection.ExecuteAsync(sql, new
            {
                PaidAmount = newPaidAmount,
                Cost = adjustedCost,
                IsDiscounted = isDiscounted,
                UpdatedDate = DateTime.Now,
                Id = deviceId
            });

            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating payment for device {DeviceId}", deviceId);
            return false;
        }
    }

    public async Task<IEnumerable<Device>> GetDevicesWithPendingPaymentsAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(
                "SELECT * FROM Devices WHERE RemainingAmount > 0 ORDER BY ReceivedDate DESC");
            return devices;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices with pending payments");
            return new List<Device>();
        }
    }

    #endregion

    #region Statistics and Reporting

    public async Task<Dictionary<string, int>> GetDashboardStatsAsync()
    {
        const string sql = @"
            SELECT 
                COUNT(CASE WHEN Status != 4 THEN 1 END) as TotalActive,
                COUNT(CASE WHEN Status = 1 THEN 1 END) as Pending,
                COUNT(CASE WHEN Status = 2 THEN 1 END) as InProgress,
                COUNT(CASE WHEN Status = 3 THEN 1 END) as Ready,
                COUNT(CASE WHEN Status = 4 THEN 1 END) as Delivered
            FROM Devices";

        try
        {
            using var connection = await GetConnectionAsync();
            var result = await connection.QueryFirstAsync(sql);

            return new Dictionary<string, int>
            {
                ["TotalActive"] = (int)result.TotalActive,
                ["Pending"] = (int)result.Pending,
                ["InProgress"] = (int)result.InProgress,
                ["Ready"] = (int)result.Ready,
                ["Delivered"] = (int)result.Delivered
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting dashboard stats");
            return new Dictionary<string, int>();
        }
    }

    public async Task<Interfaces.DeviceStatistics> GetDeviceStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var whereClause = "";
            var parameters = new DynamicParameters();

            if (fromDate.HasValue)
            {
                whereClause += " AND ReceivedDate >= @FromDate";
                parameters.Add("FromDate", fromDate.Value);
            }

            if (toDate.HasValue)
            {
                whereClause += " AND ReceivedDate <= @ToDate";
                parameters.Add("ToDate", toDate.Value);
            }

            var sql = $@"
                SELECT 
                    COUNT(*) as TotalDevices,
                    COUNT(CASE WHEN Status = 1 THEN 1 END) as PendingCount,
                    COUNT(CASE WHEN Status = 2 THEN 1 END) as InProgressCount,
                    COUNT(CASE WHEN Status = 3 THEN 1 END) as ReadyCount,
                    COUNT(CASE WHEN Status = 4 THEN 1 END) as DeliveredCount,
                    AVG(Cost) as AverageCost,
                    SUM(PaidAmount) as TotalRevenue
                FROM Devices 
                WHERE 1=1 {whereClause}";

            var result = await connection.QueryFirstOrDefaultAsync(sql, parameters);

            return new Interfaces.DeviceStatistics
            {
                TotalDevices = result?.TotalDevices ?? 0,
                ActiveDevices = (result?.PendingCount ?? 0) + (result?.InProgressCount ?? 0) + (result?.ReadyCount ?? 0),
                PendingDevices = result?.PendingCount ?? 0,
                InProgressDevices = result?.InProgressCount ?? 0,
                ReadyDevices = result?.ReadyCount ?? 0,
                DeliveredDevices = result?.DeliveredCount ?? 0,
                AverageRepairCost = result?.AverageCost ?? 0,
                TotalRevenue = result?.TotalRevenue ?? 0
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting device statistics");
            return new Interfaces.DeviceStatistics();
        }
    }

    public async Task<IEnumerable<Device>> GetDevicesForReportAsync(Interfaces.DeviceReportCriteria criteria)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (criteria.FromDate.HasValue)
        {
            conditions.Add("DATE(ReceivedDate) >= DATE(@FromDate)");
            parameters.Add("FromDate", criteria.FromDate.Value.ToString("yyyy-MM-dd"));
        }

        if (criteria.ToDate.HasValue)
        {
            conditions.Add("DATE(ReceivedDate) <= DATE(@ToDate)");
            parameters.Add("ToDate", criteria.ToDate.Value.ToString("yyyy-MM-dd"));
        }

        if (criteria.Status.HasValue)
        {
            conditions.Add("Status = @Status");
            parameters.Add("Status", (int)criteria.Status.Value);
        }

        var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
        var sql = $@"SELECT * FROM Devices {whereClause} ORDER BY ReceivedDate DESC";

        try
        {
            using var connection = await GetConnectionAsync();
            var devices = await connection.QueryAsync<Device>(sql, parameters);
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices for report");
            return new List<Device>();
        }
    }

    public async Task<decimal> GetTotalRevenueAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var whereClause = "";
            var parameters = new DynamicParameters();

            if (fromDate.HasValue)
            {
                whereClause += " AND ReceivedDate >= @FromDate";
                parameters.Add("FromDate", fromDate.Value);
            }

            if (toDate.HasValue)
            {
                whereClause += " AND ReceivedDate <= @ToDate";
                parameters.Add("ToDate", toDate.Value);
            }

            var sql = $"SELECT COALESCE(SUM(PaidAmount), 0) FROM Devices WHERE 1=1 {whereClause}";
            var revenue = await connection.QueryFirstOrDefaultAsync<decimal>(sql, parameters);

            return revenue;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting total revenue");
            return 0;
        }
    }

    #endregion

    #region Archive Support

    public async Task<bool> MarkAsDeliveredAsync(int deviceId, string deliveredByUserName)
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var sql = @"
                UPDATE Devices 
                SET Status = @Status, 
                    DeliveredDate = @DeliveredDate,
                    UpdatedDate = @UpdatedDate
                WHERE Id = @Id";

            var rowsAffected = await connection.ExecuteAsync(sql, new
            {
                Id = deviceId,
                Status = (int)DeviceStatus.Delivered,
                DeliveredDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            });

            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error marking device {DeviceId} as delivered", deviceId);
            return false;
        }
    }

    public async Task<IEnumerable<Device>> GetDeliveredDevicesAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var whereClause = "Status = @Status";
            var parameters = new DynamicParameters();
            parameters.Add("Status", (int)DeviceStatus.Delivered);

            if (fromDate.HasValue)
            {
                whereClause += " AND DeliveredDate >= @FromDate";
                parameters.Add("FromDate", fromDate.Value);
            }

            if (toDate.HasValue)
            {
                whereClause += " AND DeliveredDate <= @ToDate";
                parameters.Add("ToDate", toDate.Value);
            }

            var sql = $"SELECT * FROM Devices WHERE {whereClause} ORDER BY DeliveredDate DESC";
            var devices = await connection.QueryAsync<Device>(sql, parameters);

            return devices;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting delivered devices");
            return new List<Device>();
        }
    }

    #endregion

    #region Maintenance Operations

    public async Task<bool> CleanupDeviceNumbersAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();

            var sql = @"
                DELETE FROM Devices 
                WHERE Status = @Status 
                AND DeliveredDate < @CutoffDate";

            var cutoffDate = DateTime.Now.AddYears(-2);
            var rowsAffected = await connection.ExecuteAsync(sql, new
            {
                Status = (int)DeviceStatus.Delivered,
                CutoffDate = cutoffDate
            });

            Log.Information("Cleaned up {Count} old delivered devices", rowsAffected);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error cleaning up device numbers");
            return false;
        }
    }

    public async Task<bool> OptimizeDeviceDataAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();

            await connection.ExecuteAsync("REINDEX");
            await connection.ExecuteAsync("ANALYZE Devices");

            Log.Information("Device data optimization completed");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error optimizing device data");
            return false;
        }
    }

    #endregion
}
public partial class DeviceRepository
{
    public async Task<AbuEishaRepairShop.Desktop.Models.PagedResult<Device>> GetActivePagedAsync(int pageIndex, int pageSize)
    {
        var offset = Math.Max(0, pageIndex) * Math.Max(1, pageSize);
        const string dataSql = @"SELECT d.*, (SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1) AS InvoiceId 
                                 FROM Devices d WHERE d.Status != 4 ORDER BY d.ReceivedDate DESC LIMIT @PageSize OFFSET @Offset";
        const string countSql = @"SELECT COUNT(*) FROM Devices d WHERE d.Status != 4";
        try
        {
            using var connection = await GetConnectionAsync();
            var items = await connection.QueryAsync<Device>(dataSql, new { PageSize = pageSize, Offset = offset });
            var total = await connection.ExecuteScalarAsync<int>(countSql);
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device> { Items = items.ToList(), TotalCount = total };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting active devices paged");
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device>();
        }
    }

    public async Task<AbuEishaRepairShop.Desktop.Models.PagedResult<Device>> GetByStatusPagedAsync(DeviceStatus status, int pageIndex, int pageSize)
    {
        var offset = Math.Max(0, pageIndex) * Math.Max(1, pageSize);
        const string dataSql = @"SELECT d.*, (SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1) AS InvoiceId 
                                 FROM Devices d WHERE d.Status = @Status ORDER BY d.ReceivedDate DESC LIMIT @PageSize OFFSET @Offset";
        const string countSql = @"SELECT COUNT(*) FROM Devices d WHERE d.Status = @Status";
        try
        {
            using var connection = await GetConnectionAsync();
            var items = await connection.QueryAsync<Device>(dataSql, new { Status = (int)status, PageSize = pageSize, Offset = offset });
            var total = await connection.ExecuteScalarAsync<int>(countSql, new { Status = (int)status });
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device> { Items = items.ToList(), TotalCount = total };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices by status paged");
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device>();
        }
    }

    public async Task<AbuEishaRepairShop.Desktop.Models.PagedResult<Device>> SearchPagedAsync(AbuEishaRepairShop.Desktop.Repositories.Interfaces.DeviceSearchCriteria criteria, int pageIndex, int pageSize)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        // Handle unified search (OR logic for text fields when all three are the same value)
        bool isUnifiedSearch = !string.IsNullOrWhiteSpace(criteria.DeviceNumber) &&
                                criteria.DeviceNumber == criteria.CustomerName &&
                                criteria.DeviceNumber == criteria.CustomerPhone;

        if (isUnifiedSearch)
        {
            // Unified search with OR logic across multiple fields
            conditions.Add("(TicketNumber LIKE @SearchTerm OR CustomerName LIKE @SearchTerm OR CustomerPhone LIKE @SearchTerm OR DeviceType LIKE @SearchTerm OR ReportedIssue LIKE @SearchTerm)");
            parameters.Add("SearchTerm", $"%{criteria.DeviceNumber}%");
        }
        else
        {
            // Individual field search with AND logic
            if (!string.IsNullOrWhiteSpace(criteria.DeviceNumber))
            {
                conditions.Add("TicketNumber LIKE @Ticket");
                parameters.Add("Ticket", $"%{criteria.DeviceNumber}%");
            }
            if (!string.IsNullOrWhiteSpace(criteria.CustomerName))
            {
                conditions.Add("CustomerName LIKE @CustomerName");
                parameters.Add("CustomerName", $"%{criteria.CustomerName}%");
            }
            if (!string.IsNullOrWhiteSpace(criteria.CustomerPhone))
            {
                conditions.Add("CustomerPhone LIKE @CustomerPhone");
                parameters.Add("CustomerPhone", $"%{criteria.CustomerPhone}%");
            }
        }

        if (criteria.Status.HasValue)
        {
            conditions.Add("d.Status = @Status");
            parameters.Add("Status", (int)criteria.Status.Value);
        }
        if (criteria.PaymentStatus.HasValue)
        {
            conditions.Add("d.PaymentStatus = @PaymentStatus");
            parameters.Add("PaymentStatus", (int)criteria.PaymentStatus.Value);
        }
        if (criteria.InvoiceId.HasValue)
        {
            conditions.Add("EXISTS (SELECT 1 FROM Invoices i WHERE i.DeviceId = d.Id AND i.InvoiceId = @InvoiceId)");
            parameters.Add("InvoiceId", criteria.InvoiceId.Value);
        }
        if (criteria.FromDate.HasValue)
        {
            conditions.Add("DATE(d.ReceivedDate) >= DATE(@FromDate)");
            parameters.Add("FromDate", criteria.FromDate.Value.ToString("yyyy-MM-dd"));
        }
        if (criteria.ToDate.HasValue)
        {
            conditions.Add("DATE(d.ReceivedDate) <= DATE(@ToDate)");
            parameters.Add("ToDate", criteria.ToDate.Value.ToString("yyyy-MM-dd"));
        }

        var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
        var offset = Math.Max(0, pageIndex) * Math.Max(1, pageSize);
        var dataSql = $@"SELECT d.*, (SELECT i.InvoiceId FROM Invoices i WHERE i.DeviceId = d.Id ORDER BY i.InvoiceId DESC LIMIT 1) AS InvoiceId 
                           FROM Devices d {whereClause} ORDER BY d.ReceivedDate DESC LIMIT @PageSize OFFSET @Offset";
        var countSql = $@"SELECT COUNT(*) FROM Devices d {whereClause}";
        parameters.Add("PageSize", pageSize);
        parameters.Add("Offset", offset);

        try
        {
            using var connection = await GetConnectionAsync();
            var items = await connection.QueryAsync<Device>(dataSql, parameters);
            var total = await connection.ExecuteScalarAsync<int>(countSql, parameters);
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device> { Items = items.ToList(), TotalCount = total };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error searching devices paged");
            return new AbuEishaRepairShop.Desktop.Models.PagedResult<Device>();
        }
    }
}