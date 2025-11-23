using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using Microsoft.Data.Sqlite;
using Serilog;
using PagedResultDevice = AbuEishaRepairShop.Desktop.Models.PagedResult<AbuEishaRepairShop.Desktop.Models.Device>;

namespace AbuEishaRepairShop.Desktop.Services;

public class DeviceService
{
    // Event-driven dashboard update support
    public event Action<int>? PaymentProcessed;
    public event Action<int, DeviceStatus>? DeviceStatusChanged;

    private readonly IDeviceRepository _deviceRepository;
    private readonly IDeviceNumberGenerator _deviceNumberGenerator;
    private readonly ValidationService _validationService;
    private readonly DatabaseService _databaseService;

    public DeviceService(
        IDeviceRepository deviceRepository,
        IDeviceNumberGenerator deviceNumberGenerator,
        ValidationService validationService,
        DatabaseService databaseService)
    {
        _deviceRepository = deviceRepository;
        _deviceNumberGenerator = deviceNumberGenerator;
        _validationService = validationService;
        _databaseService = databaseService;
    }

    private static async Task InvalidateDashboardCacheAsync()
    {
        try
        {
            var cacheSvc = App.GetService<ICachedDashboardService>();
            if (cacheSvc != null)
            {
                await cacheSvc.InvalidateCacheAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to invalidate dashboard cache");
        }
    }

    public async Task<DeviceCreationResult> CreateDeviceAsync(Device device)
    {
        try
        {
            Log.Information("Creating new device for customer {CustomerName}", device.CustomerName);

            // Validate device data
            var validationResult = await _validationService.ValidateDeviceAsync(device);
            if (!validationResult.IsValid)
            {
                return new DeviceCreationResult
                {
                    Success = false,
                    ErrorMessage = string.Join(", ", validationResult.Errors),
                    ValidationErrors = validationResult.Errors
                };
            }

            // TicketNumber policy: manual or auto among active
            if (string.IsNullOrWhiteSpace(device.TicketNumber))
            {
                device.TicketNumber = await _deviceNumberGenerator.GenerateNextDeviceNumberAsync();
            }
            else
            {
                // Check availability among active (non-delivered) devices
                var available = await _deviceNumberGenerator.IsNumberAvailableAsync(device.TicketNumber);
                if (!available)
                {
                    return new DeviceCreationResult
                    {
                        Success = false,
                        ErrorMessage = $"رقم التذكرة {device.TicketNumber} مستخدم حالياً",
                    };
                }
            }

            // Set initial values
            device.Status = DeviceStatus.Pending;
            device.ReceivedDate = DateTime.Now;

            // Ensure CreatedBy user info populated and valid for FK
            var userService = App.GetService<UserService>();
            var currentUser = userService?.CurrentUser;
            if (string.IsNullOrWhiteSpace(device.CreatedByUserName))
            {
                device.CreatedByUserName = currentUser?.FullName ?? "System";
            }

            if (device.CreatedByUserId <= 0)
            {
                var fallbackUser = await userService!.GetUserByIdAsync(1)
                                   ?? (await userService!.GetAllUsersAsync()).FirstOrDefault();
                if (fallbackUser != null)
                {
                    device.CreatedByUserId = fallbackUser.Id;
                    if (string.IsNullOrWhiteSpace(device.CreatedByUserName))
                        device.CreatedByUserName = fallbackUser.FullName;
                }
                else
                {
                    device.CreatedByUserId = 1;
                    device.CreatedByUserName = string.IsNullOrWhiteSpace(device.CreatedByUserName) ? "System" : device.CreatedByUserName;
                }
            }

            if (device.AssignedTechnicianId <= 0)
            {
                device.AssignedTechnicianId = device.CreatedByUserId;
                if (string.IsNullOrWhiteSpace(device.AssignedTechnicianName))
                    device.AssignedTechnicianName = device.CreatedByUserName;
            }

            // Create device
            var deviceId = await _deviceRepository.CreateAsync(device);

            if (deviceId > 0)
            {
                device.Id = deviceId;
                await _deviceRepository.AddStatusHistoryAsync(deviceId, DeviceStatus.Pending, DeviceStatus.Pending,
                    device.AssignedTechnicianName ?? "System", "جهاز جديد تم استلامه");

                Log.Information("Device ticket {Ticket} created successfully with ID {DeviceId}", device.TicketNumber, deviceId);

                await InvalidateDashboardCacheAsync();

                return new DeviceCreationResult
                {
                    Success = true,
                    DeviceId = deviceId,
                    DeviceNumber = device.TicketNumber,
                    Device = device
                };
            }

            return new DeviceCreationResult
            {
                Success = false,
                ErrorMessage = "فشل في إنشاء الجهاز في قاعدة البيانات"
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating device for customer {CustomerName}", device.CustomerName);
            return new DeviceCreationResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<bool> UpdateDeviceStatusAsync(int deviceId, DeviceStatus newStatus, int changedByUserId, string changedByUserName, string? notes = null)
    {
        try
        {
            Log.Information("Updating device {DeviceId} status to {NewStatus}", deviceId, newStatus);

            var device = await _deviceRepository.GetByIdAsync(deviceId);
            if (device == null)
            {
                Log.Warning("Device {DeviceId} not found for status update", deviceId);
                return false;
            }

            var oldStatus = device.Status;
            var success = await _deviceRepository.UpdateStatusAsync(deviceId, newStatus, changedByUserName, notes);
            if (success)
            {
                await _deviceRepository.AddStatusHistoryAsync(deviceId, oldStatus, newStatus, changedByUserName, notes);
                if (newStatus == DeviceStatus.Delivered)
                {
                    await _deviceNumberGenerator.RecycleDeliveredNumberAsync(device.TicketNumber);
                }
                Log.Information("Device {DeviceId} status updated from {OldStatus} to {NewStatus}", deviceId, oldStatus, newStatus);
                DeviceStatusChanged?.Invoke(deviceId, newStatus); // Fire event
                await InvalidateDashboardCacheAsync();
            }
            return success;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating device {DeviceId} status", deviceId);
            return false;
        }
    }

    public async Task<bool> UpdateToInProgressAsync(int deviceId, int changedByUserId, string changedByUserName, string workNotes)
    {
        try
        {
            Log.Information("Moving device {DeviceId} to in-progress status", deviceId);

            using var connection = await _databaseService.GetConnectionAsync();

            using var transaction = connection.BeginTransaction();

            try
            {
                // Update device status and work notes
                const string updateSql = @"
                    UPDATE Devices 
                    SET Status = @Status, 
                        WorkInProgressNotes = @WorkNotes,
                        AssignedTechnicianId = @TechnicianId,
                        AssignedTechnicianName = @TechnicianName,
                        LastModifiedDate = @ModifiedDate
                    WHERE Id = @DeviceId";

                using var command = new SqliteCommand(updateSql, connection, transaction);
                command.Parameters.AddWithValue("@Status", (int)DeviceStatus.InProgress);
                command.Parameters.AddWithValue("@WorkNotes", workNotes);
                command.Parameters.AddWithValue("@TechnicianId", changedByUserId);
                command.Parameters.AddWithValue("@TechnicianName", changedByUserName);
                command.Parameters.AddWithValue("@ModifiedDate", DateTime.Now);
                command.Parameters.AddWithValue("@DeviceId", deviceId);

                var updated = await command.ExecuteNonQueryAsync() > 0;

                if (updated)
                {
                    // Log status change using repository
                    await _deviceRepository.AddStatusHistoryAsync(deviceId, DeviceStatus.Pending, DeviceStatus.InProgress,
                        changedByUserName, workNotes, connection, transaction);

                    await transaction.CommitAsync();

                    Log.Information("Device {DeviceId} moved to in-progress successfully", deviceId);
                    await InvalidateDashboardCacheAsync();
                    return true;
                }

                await transaction.RollbackAsync();
                return false;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error moving device {DeviceId} to in-progress", deviceId);
            return false;
        }
    }

    public async Task<bool> UpdateToReadyAsync(int deviceId, int changedByUserId, string changedByUserName, decimal cost, string finalNotes)
    {
        try
        {
            if (cost <= 0)
            {
                Log.Warning("Rejected marking ready with non-positive cost for device {DeviceId}", deviceId);
                return false;
            }
            Log.Information("Moving device {DeviceId} to ready status with cost {Cost}", deviceId, cost);

            using var connection = await _databaseService.GetConnectionAsync();

            using var transaction = connection.BeginTransaction();

            try
            {
                // Load current device to compute remaining and payment status
                var current = await _deviceRepository.GetByIdAsync(deviceId);
                if (current == null)
                {
                    await transaction.RollbackAsync();
                    Log.Warning("Device {DeviceId} not found when marking ready", deviceId);
                    return false;
                }

                var paid = Math.Max(0, current.PaidAmount);
                var remaining = Math.Max(0, cost - paid);
                var paymentStatus = remaining <= 0 ? PaymentStatus.FullyPaid : (paid > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid);

                // Update device to ready status and persist remaining/payment status
                const string updateSql = @"
                    UPDATE Devices 
                    SET Status = @Status, 
                        Cost = @Cost,
                        FinalNotes = @FinalNotes,
                        PaymentStatus = @PaymentStatus,
                        RemainingAmount = @RemainingAmount,
                        LastModifiedDate = @ModifiedDate
                    WHERE Id = @DeviceId";

                using var command = new SqliteCommand(updateSql, connection, transaction);
                command.Parameters.AddWithValue("@Status", (int)DeviceStatus.Ready);
                command.Parameters.AddWithValue("@Cost", cost);
                command.Parameters.AddWithValue("@FinalNotes", finalNotes ?? string.Empty);
                command.Parameters.AddWithValue("@PaymentStatus", (int)paymentStatus);
                command.Parameters.AddWithValue("@RemainingAmount", remaining);
                command.Parameters.AddWithValue("@ModifiedDate", DateTime.Now);
                command.Parameters.AddWithValue("@DeviceId", deviceId);

                var updated = await command.ExecuteNonQueryAsync() > 0;

                if (updated)
                {
                    // Log status change using repository
                    await _deviceRepository.AddStatusHistoryAsync(deviceId, DeviceStatus.InProgress, DeviceStatus.Ready,
                        changedByUserName, $"انتهاء العمل - التكلفة: {cost:C} - {finalNotes}", connection, transaction);

                    await transaction.CommitAsync();

                    Log.Information("Device {DeviceId} moved to ready successfully with cost {Cost}", deviceId, cost);
                    await InvalidateDashboardCacheAsync();
                    return true;
                }

                await transaction.RollbackAsync();
                return false;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error marking device ready", deviceId);
            return false;
        }
    }

    #region Device Queries

    public async Task<IEnumerable<Device>> GetAllActiveDevicesAsync()
    {
        try
        {
            return await _deviceRepository.GetAllActiveAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting all active devices");
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<PagedResult<Device>> GetActiveDevicesPagedAsync(int pageIndex, int pageSize)
    {
        try { return await _deviceRepository.GetActivePagedAsync(pageIndex, pageSize); }
        catch (Exception ex) { Serilog.Log.Error(ex, "Error in GetActiveDevicesPagedAsync"); return new PagedResult<Device>(); }
    }

    public async Task<IEnumerable<Device>> SearchDevicesAsync(Repositories.Interfaces.DeviceSearchCriteria criteria)
    {
        try
        {
            return await _deviceRepository.SearchAsync(criteria);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error searching devices");
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<PagedResult<Device>> SearchDevicesPagedAsync(Repositories.Interfaces.DeviceSearchCriteria criteria, int pageIndex, int pageSize)
    {
        try { return await _deviceRepository.SearchPagedAsync(criteria, pageIndex, pageSize); }
        catch (Exception ex) { Serilog.Log.Error(ex, "Error in SearchDevicesPagedAsync"); return new PagedResult<Device>(); }
    }

    public async Task<Device?> GetDeviceByIdAsync(int id)
    {
        try
        {
            return await _deviceRepository.GetByIdAsync(id);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting device by ID {DeviceId}", id);
            return null;
        }
    }

    public async Task<Dictionary<string, int>> GetDashboardStatsAsync()
    {
        try
        {
            return await _deviceRepository.GetDashboardStatsAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting dashboard statistics");
            return new Dictionary<string, int>();
        }
    }

    public async Task<IEnumerable<Device>> GetDevicesByStatusAsync(DeviceStatus status)
    {
        try
        {
            return await _deviceRepository.GetByStatusAsync(status);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices by status {Status}", status);
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<PagedResult<Device>> GetDevicesByStatusPagedAsync(DeviceStatus status, int pageIndex, int pageSize)
    {
        try { return await _deviceRepository.GetByStatusPagedAsync(status, pageIndex, pageSize); }
        catch (Exception ex) { Serilog.Log.Error(ex, "Error in GetDevicesByStatusPagedAsync"); return new PagedResult<Device>(); }
    }

    public async Task<IEnumerable<Device>> GetRecentDevicesAsync(int count = 10)
    {
        try
        {
            // Get all devices and take the most recent ones
            var allDevices = await _deviceRepository.GetAllActiveAsync();
            return allDevices.OrderByDescending(d => d.ReceivedDate).Take(count);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting recent devices");
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetOverdueDevicesAsync()
    {
        try
        {
            // Get devices that are overdue (in progress for more than X days)
            var overdueDate = DateTime.Now.AddDays(-7); // Consider overdue after 7 days
            var criteria = new Repositories.Interfaces.DeviceSearchCriteria
            {
                Status = DeviceStatus.InProgress,
                ToDate = overdueDate
            };
            return await _deviceRepository.SearchAsync(criteria);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting overdue devices");
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<int> GetPendingPaymentsCountAsync()
    {
        try
        {
            var pendingDevices = await _deviceRepository.GetDevicesWithPendingPaymentsAsync();
            return pendingDevices.Count();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting pending payments count");
            return 0;
        }
    }

    public async Task<decimal> GetTotalRevenueAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            // Prefer the DevicePayments ledger which records payment time accurately
            await using (var connection = await _databaseService.GetConnectionAsync())
            {
                await using var existsCmd = connection.CreateCommand();
                existsCmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='DevicePayments' LIMIT 1";
                var exists = await existsCmd.ExecuteScalarAsync() != null;

                if (exists)
                {
                    var where = "";
                    await using var cmd = connection.CreateCommand();
                    if (fromDate.HasValue)
                    {
                        where += " AND CreatedAt >= @From";
                        cmd.Parameters.AddWithValue("@From", fromDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
                    }
                    if (toDate.HasValue)
                    {
                        where += " AND CreatedAt < @To";
                        cmd.Parameters.AddWithValue("@To", toDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
                    }
                    cmd.CommandText = $"SELECT COALESCE(SUM(Amount),0) FROM DevicePayments WHERE 1=1 {where}";
                    var result = await cmd.ExecuteScalarAsync();
                    var value = (result == null || result == DBNull.Value) ? 0m : Convert.ToDecimal(result);
                    Serilog.Log.Information("Computed revenue from ledger between {From} and {To}: {Value}", fromDate, toDate, value);
                    return value;
                }
            }

            // Fallback: repository implementation (sums PaidAmount which may be time-shifted)
            var fallback = await _deviceRepository.GetTotalRevenueAsync(fromDate, toDate);
            Serilog.Log.Information("Computed revenue from repository fallback between {From} and {To}: {Value}", fromDate, toDate, fallback);
            return fallback;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting total revenue from DeviceService");
            return 0;
        }
    }

    #endregion

    #region Device Number Management

    public async Task<string> GenerateDeviceNumberAsync()
    {
        return await _deviceNumberGenerator.GenerateNextDeviceNumberAsync();
    }

    public async Task<bool> IsDeviceNumberAvailableAsync(string deviceNumber)
    {
        return await _deviceNumberGenerator.IsNumberAvailableAsync(deviceNumber);
    }

    public async Task CleanupDeliveredDeviceNumbersAsync()
    {
        await _deviceNumberGenerator.CleanupDeliveredDeviceNumbersAsync();
    }

    public async Task<IEnumerable<string>> GetAvailableNumbersAsync(int count = 10)
    {
        return await _deviceNumberGenerator.GetAvailableNumbersAsync(count);
    }

    #endregion

    #region Payment Processing

    public async Task<bool> ProcessPaymentAsync(int deviceId, decimal paidAmount, bool isDiscounted = false, decimal discountAmount = 0, int changedByUserId = 0, string changedByUserName = "")
    {
        try
        {
            // Validation: prevent zero or negative payments
            if (paidAmount <= 0)
            {
                Log.Warning("Rejected zero/negative payment for device {DeviceId}", deviceId);
                return false;
            }

            Log.Information("Processing payment for device {DeviceId}: Amount={PaidAmount}, Discount={DiscountAmount}",
                deviceId, paidAmount, discountAmount);

            var device = await _deviceRepository.GetByIdAsync(deviceId);
            if (device == null)
            {
                Log.Warning("Device {DeviceId} not found for payment processing", deviceId);
                return false;
            }

            await using var connection = await _databaseService.GetConnectionAsync();
            await using var transaction = connection.BeginTransaction();

            try
            {
                var adjustedCost = isDiscounted ? Math.Max(0, device.Cost - discountAmount) : device.Cost;
                var totalPaid = Math.Max(0, device.PaidAmount + paidAmount);
                var remaining = Math.Max(0, adjustedCost - totalPaid);

                var paymentStatus = remaining <= 0 ? PaymentStatus.FullyPaid :
                                  totalPaid > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid;

                const string updateSql = @"
                    UPDATE Devices 
                    SET PaidAmount = @PaidAmount,
                        RemainingAmount = @RemainingAmount,
                        PaymentStatus = @PaymentStatus,
                        Cost = @Cost,
                        LastModifiedDate = @ModifiedDate
                    WHERE Id = @DeviceId";

                await using var command = new SqliteCommand(updateSql, connection, transaction);
                command.Parameters.AddWithValue("@PaidAmount", totalPaid);
                command.Parameters.AddWithValue("@RemainingAmount", remaining);
                command.Parameters.AddWithValue("@PaymentStatus", (int)paymentStatus);
                command.Parameters.AddWithValue("@Cost", adjustedCost);
                command.Parameters.AddWithValue("@ModifiedDate", DateTime.Now);
                command.Parameters.AddWithValue("@DeviceId", deviceId);

                var updated = await command.ExecuteNonQueryAsync() > 0;

                if (updated)
                {
                    // Record payment in ledger for accurate revenue calculations
                    const string insertPaymentSql = @"INSERT INTO DevicePayments (DeviceId, Amount, CreatedAt) VALUES (@DeviceId, @Amount, @CreatedAt)";
                    await using (var payCmd = new SqliteCommand(insertPaymentSql, connection, transaction))
                    {
                        payCmd.Parameters.AddWithValue("@DeviceId", deviceId);
                        payCmd.Parameters.AddWithValue("@Amount", paidAmount);
                        payCmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                        await payCmd.ExecuteNonQueryAsync();
                    }

                    var paymentNote = isDiscounted
                        ? $"دفع مبلغ {paidAmount:C} مع خصم {discountAmount:C} - المجموع المدفوع: {totalPaid:C}"
                        : $"دفع مبلغ {paidAmount:C} - المجموع المدفوع: {totalPaid:C}";

                    // Log payment change using repository
                    await _deviceRepository.AddStatusHistoryAsync(deviceId, device.Status, device.Status,
                        string.IsNullOrWhiteSpace(changedByUserName) ? "System" : changedByUserName, paymentNote, connection, transaction);

                    await transaction.CommitAsync();

                    Log.Information("Payment processed successfully for device {DeviceId}", deviceId);
                    PaymentProcessed?.Invoke(deviceId); // Fire event
                    await InvalidateDashboardCacheAsync();
                    return true;
                }

                await transaction.RollbackAsync();
                return false;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error processing payment for device {DeviceId}", deviceId);
            return false;
        }
    }

    #endregion

    #region Delivery Enforcement

    /// <summary>
    /// Deliver device only if payment status is FullyPaid. Returns (success, errorMessage)
    /// </summary>
    public async Task<(bool Success, string? Error)> DeliverIfFullyPaidAsync(int deviceId, int changedByUserId, string changedByUserName, string? notes = null)
    {
        try
        {
            var device = await _deviceRepository.GetByIdAsync(deviceId);
            if (device == null)
                return (false, "الجهاز غير موجود");

            if (device.PaymentStatus != PaymentStatus.FullyPaid)
                return (false, "لا يمكن تسليم الجهاز قبل سداد كامل المبلغ");

            var ok = await UpdateDeviceStatusAsync(deviceId, DeviceStatus.Delivered, changedByUserId, changedByUserName, notes ?? "تسليم الجهاز");
            return ok ? (true, null) : (false, "تعذر تحديث حالة الجهاز");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error DeliverIfFullyPaid for device {DeviceId}", deviceId);
            return (false, ex.Message);
        }
    }

    public async Task<IEnumerable<Device>> GetDeliveredDevicesAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            return await _deviceRepository.GetDeliveredDevicesAsync(fromDate, toDate);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting delivered devices");
            return Enumerable.Empty<Device>();
        }
    }

    public async Task<IEnumerable<Device>> GetDevicesReadyForDeliveryAsync()
    {
        try
        {
            var devices = await _deviceRepository.GetByStatusAsync(DeviceStatus.Ready);
            return devices.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting devices ready for delivery");
            return Enumerable.Empty<Device>();
        }
    }

    #endregion
}

/// <summary>
/// Result object for device creation operations
/// </summary>
public class DeviceCreationResult
{
    public bool Success { get; set; }
    public int DeviceId { get; set; }
    public string DeviceNumber { get; set; } = string.Empty;
    public Device? Device { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public List<string> ValidationErrors { get; set; } = new();
}

/// <summary>
/// Search criteria for device queries
/// </summary>
public class DeviceSearchCriteria
{
    public string? DeviceNumber { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public DeviceStatus? Status { get; set; }
    public PaymentStatus? PaymentStatus { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? TechnicianName { get; set; }
}
