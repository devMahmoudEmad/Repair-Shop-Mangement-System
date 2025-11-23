using System.Collections.Generic;

namespace AbuEishaRepairShop.Desktop.Models;

public class PagedResult<T>
{
    public IEnumerable<T> Items { get; set; } = new List<T>();
    public int TotalCount { get; set; }
}
