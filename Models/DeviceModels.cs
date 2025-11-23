using System;
using System.Collections.Generic;

namespace AbuEishaRepairShop.Desktop.Models;

/// <summary>
/// Device statistics model
/// </summary>
public class DeviceStatistics
{
    public int TotalDevices { get; set; }
    public int PendingCount { get; set; }
    public int InProgressCount { get; set; }
    public int ReadyCount { get; set; }
    public int DeliveredCount { get; set; }
    public decimal AverageCost { get; set; }
    public decimal TotalRevenue { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.Now;
    public Dictionary<string, int> StatusBreakdown { get; set; } = new();
    public Dictionary<string, decimal> RevenueBreakdown { get; set; } = new();
}

/// <summary>
/// Device report criteria model
/// </summary>
public class DeviceReportCriteria
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Status { get; set; }
    public string? DeviceType { get; set; }
    public string? CustomerName { get; set; }
    public decimal? MinCost { get; set; }
    public decimal? MaxCost { get; set; }
    public bool IncludeArchived { get; set; } = false;
    public string? SortBy { get; set; } = "CreatedAt";
    public string? SortDirection { get; set; } = "DESC";
    public int? Limit { get; set; }
}

/// <summary>
/// Device search criteria model
/// </summary>
public class DeviceSearchCriteria
{
    public string? DeviceNumber { get; set; }
    public string? CustomerName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? DeviceType { get; set; }
    public string? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public decimal? MinCost { get; set; }
    public decimal? MaxCost { get; set; }
    public string? ReportedIssue { get; set; }
    public bool IncludeArchived { get; set; } = false;
}