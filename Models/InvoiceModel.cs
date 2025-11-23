namespace AbuEishaRepairShop.Desktop.Models;

public class InvoiceModel
{
    public long InvoiceId { get; set; } // Unique invoice number
    public string DeviceNumber { get; set; } = string.Empty; // Ticket number (reusable)
    public DateTime IssueDate { get; set; } = DateTime.Now;

    // Shop info (could be moved to config later)
    public string ShopName { get; set; } = "مركز صيانة أبو عيشه";
    public string ShopPhone { get; set; } = "01029496589\n01280133006";
    public string LogoPath { get; set; } = string.Empty;

    // Cashier / user
    public string CashierName { get; set; } = string.Empty;

    // Customer / Device
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public string SerialOrImei { get; set; } = string.Empty; // optional
    public string ProblemDescription { get; set; } = string.Empty;
    public string FinalNotes { get; set; } = string.Empty;

    // Financials
    public List<InvoiceItem> Items { get; set; } = new();
    public decimal Discount { get; set; } = 0m;
    public decimal Paid { get; set; } = 0m;

    public decimal Subtotal => Items.Sum(i => i.Total);
    public decimal Total => Math.Max(0, Subtotal - Discount);
    public decimal Remaining => Math.Max(0, Total - Paid);

    public string FooterText { get; set; } = "الضمان 3 شهور من الاستلام";
}

public class InvoiceItem
{
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; } = 0m;
    public decimal Total => Quantity * UnitPrice;
}
