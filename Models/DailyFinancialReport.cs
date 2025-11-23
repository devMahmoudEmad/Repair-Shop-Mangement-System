using System;

namespace AbuEishaRepairShop.Desktop.Models;

public class DailyFinancialReport
{
    public DateTime ReportDate { get; set; } // date at midnight
    public decimal DeviceFixesTotal { get; set; }
    public int DeviceFixesCount { get; set; }
    public decimal PartsTotal { get; set; }
    public int PartsCount { get; set; }
    public decimal RechargeTotal { get; set; }
    public int RechargeCount { get; set; }
    public decimal OthersTotal { get; set; }
    public int OthersCount { get; set; }
    public decimal GrandTotal => DeviceFixesTotal + PartsTotal + RechargeTotal + OthersTotal;
}