using System;

namespace AbuEishaRepairShop.Desktop.Models;

public class Sale
{
    public int Id { get; set; }
    public string SaleType { get; set; } = string.Empty; // Part / Recharge / Other
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
