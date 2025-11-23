using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

/// <summary>
/// Simple status history model for tracking device status changes
/// </summary>
public class StatusHistoryEntry
{
    public int Id { get; set; }
    public int DeviceId { get; set; }
    public DeviceStatus FromStatus { get; set; }
    public DeviceStatus ToStatus { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; } = DateTime.Now;
    public string? Notes { get; set; }
}

/// <summary>
/// Repository interface for device-related database operations
/// </summary>
public interface IDeviceRepository : IBaseRepository
{
    // Basic CRUD operations
    Task<Device?> GetByIdAsync(int id);
    Task<IEnumerable<Device>> GetAllActiveAsync();
    Task<IEnumerable<Device>> GetAllAsync(); // For admin views
    Task<int> CreateAsync(Device device, SqliteConnection? connection = null, SqliteTransaction? transaction = null);
    Task<bool> UpdateAsync(Device device);
    Task<bool> DeleteAsync(int id);

    // New paged methods
    Task<PagedResult<Device>> GetActivePagedAsync(int pageIndex, int pageSize);
    Task<PagedResult<Device>> GetByStatusPagedAsync(DeviceStatus status, int pageIndex, int pageSize);
    Task<PagedResult<Device>> SearchPagedAsync(DeviceSearchCriteria criteria, int pageIndex, int pageSize);

    // Search and filtering
    Task<IEnumerable<Device>> SearchAsync(DeviceSearchCriteria criteria);
    Task<IEnumerable<Device>> GetByStatusAsync(DeviceStatus status);
    Task<IEnumerable<Device>> GetByTechnicianAsync(int technicianId);
    Task<IEnumerable<Device>> GetReadyDevicesAsync();
    Task<IEnumerable<Device>> GetDevicesForDeliveryAsync(); // Ready + Paid devices

    // Status management - Updated to use StatusHistoryEntry
    Task<bool> UpdateStatusAsync(int deviceId, DeviceStatus newStatus, string changedByUserName, string? notes = null);
    Task<IEnumerable<StatusHistoryEntry>> GetStatusHistoryAsync(int deviceId);
    Task<bool> AddStatusHistoryAsync(int deviceId, DeviceStatus fromStatus, DeviceStatus toStatus, string changedByUserName, string? notes = null, SqliteConnection? connection = null, SqliteTransaction? transaction = null);

    // Payment operations
    Task<bool> UpdatePaymentAsync(int deviceId, decimal paidAmount, bool isDiscounted, decimal discountAmount);
    Task<IEnumerable<Device>> GetDevicesWithPendingPaymentsAsync();

    // Statistics and reporting (prepared for print functionality)
    Task<Dictionary<string, int>> GetDashboardStatsAsync();
    Task<DeviceStatistics> GetDeviceStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null);
    Task<IEnumerable<Device>> GetDevicesForReportAsync(DeviceReportCriteria criteria);
    Task<decimal> GetTotalRevenueAsync(DateTime? fromDate = null, DateTime? toDate = null);

    // Delivery helpers
    Task<bool> MarkAsDeliveredAsync(int deviceId, string deliveredByUserName);
    Task<IEnumerable<Device>> GetDeliveredDevicesAsync(DateTime? fromDate = null, DateTime? toDate = null);

    // Maintenance operations
    Task<bool> CleanupDeviceNumbersAsync();
    Task<bool> OptimizeDeviceDataAsync(); // For database maintenance
}

/// <summary>
/// Search criteria for device queries
/// </summary>
public class DeviceSearchCriteria
{
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? DeviceNumber { get; set; } // Interpreted as TicketNumber for compatibility
    public long? InvoiceId { get; set; } // Search by immutable invoice number
    public string? ReportedIssue { get; set; }
    public DeviceStatus? Status { get; set; }
    public PaymentStatus? PaymentStatus { get; set; }
    public int? TechnicianId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public decimal? MinCost { get; set; }
    public decimal? MaxCost { get; set; }
    public bool IncludeDelivered { get; set; } = false;
}

/// <summary>
/// Report criteria for printing functionality
/// </summary>
public class DeviceReportCriteria
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public DeviceStatus? Status { get; set; }
    public int? TechnicianId { get; set; }
    public bool IncludeFinancialData { get; set; } = true;
    public bool IncludeStatusHistory { get; set; } = false;
    public ReportGroupBy GroupBy { get; set; } = ReportGroupBy.Date;
    public ReportSortBy SortBy { get; set; } = ReportSortBy.Date;
}

/// <summary>
/// Device statistics for dashboard and reporting
/// </summary>
public class DeviceStatistics
{
    public int TotalDevices { get; set; }
    public int ActiveDevices { get; set; }
    public int PendingDevices { get; set; }
    public int InProgressDevices { get; set; }
    public int ReadyDevices { get; set; }
    public int DeliveredDevices { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal AverageRepairCost { get; set; }
    public Dictionary<DeviceStatus, int> DevicesByStatus { get; set; } = new();
    public Dictionary<PaymentStatus, int> DevicesByPaymentStatus { get; set; } = new();
    public Dictionary<string, int> DevicesByTechnician { get; set; } = new();
    public Dictionary<DateTime, int> DevicesByDate { get; set; } = new();
}

public enum ReportGroupBy
{
    Date,
    Status,
    Technician,
    PaymentStatus
}

public enum ReportSortBy
{
    Date,
    CustomerName,
    Cost,
    Status
}