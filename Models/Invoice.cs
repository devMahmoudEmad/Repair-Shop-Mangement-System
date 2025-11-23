namespace AbuEishaRepairShop.Desktop.Models;

public class Invoice
{
    public long InvoiceId { get; set; }
    public int DeviceId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime DateIssued { get; set; }
    public decimal TotalAmount { get; set; }
}
