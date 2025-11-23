namespace AbuEishaRepairShop.Desktop.Models;

public class InvoiceListItem
{
    public long InvoiceId { get; set; }
    public string DeviceNumber { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public DateTime DateIssued { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}
