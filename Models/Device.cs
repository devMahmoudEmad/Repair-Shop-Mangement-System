namespace AbuEishaRepairShop.Desktop.Models;

public class Device
{
    public int Id { get; set; }
    // New reusable staff-facing number
    public string TicketNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public string ReportedIssue { get; set; } = string.Empty;
    public string DeviceNotes { get; set; } = string.Empty;
    public string WorkInProgressNotes { get; set; } = string.Empty;
    public string FinalNotes { get; set; } = string.Empty;
    public decimal Cost { get; set; } = 0;
    public decimal PaidAmount { get; set; } = 0;
    public decimal RemainingAmount { get; set; } = 0; // mapped to DB column
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;
    public DeviceStatus Status { get; set; } = DeviceStatus.Pending;
    public int AssignedTechnicianId { get; set; }
    public string AssignedTechnicianName { get; set; } = string.Empty;
    public DateTime ReceivedDate { get; set; } = DateTime.Now;
    public DateTime? UpdatedDate { get; set; }
    public DateTime? DeliveredDate { get; set; }
    public int CreatedByUserId { get; set; }
    public string CreatedByUserName { get; set; } = string.Empty;

    // Related immutable invoice number (if delivered / printed)
    public long? InvoiceId { get; set; }

    // Derived helpers
    public bool IsFullyPaid => PaymentStatus == PaymentStatus.FullyPaid || PaidAmount >= Cost;
    public bool IsPartiallyPaid => PaymentStatus == PaymentStatus.PartiallyPaid;
    public string DisplayTicketOrId => !string.IsNullOrWhiteSpace(TicketNumber) ? TicketNumber : Id.ToString();
    public string PaymentStatusDisplay => PaymentStatus switch
    {
        PaymentStatus.FullyPaid => "مدفوع بالكامل / Fully Paid",
        PaymentStatus.PartiallyPaid => $"مدفوع جزئياً / Partially Paid ({PaidAmount:C} من / of {Cost:C})",
        _ => "غير مدفوع / Unpaid"
    };
}

public enum DeviceStatus
{
    Pending = 1,
    InProgress = 2,
    Ready = 3,
    Delivered = 4
}

public enum PaymentStatus
{
    Unpaid = 1,
    PartiallyPaid = 2,
    FullyPaid = 3
}
