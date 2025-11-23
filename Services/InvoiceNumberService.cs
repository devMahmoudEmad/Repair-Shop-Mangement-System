using System.Threading.Tasks;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Helper service to create immutable, globally-unique invoice IDs by inserting into DB and returning rowid.
/// </summary>
public class InvoiceNumberService
{
    private readonly DatabaseService _db;
    public InvoiceNumberService(DatabaseService db) { _db = db; }

    public async Task<long> CreateInvoiceAsync(int deviceId, int? customerId, decimal totalAmount)
    {
        await using var conn = await _db.GetConnectionAsync();
        await using var tx = conn.BeginTransaction();
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO Invoices (DeviceId, CustomerId, DateIssued, TotalAmount) VALUES (@d, @c, @date, @t); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("@d", deviceId);
        cmd.Parameters.AddWithValue("@c", (object?)customerId ?? System.DBNull.Value);
        cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.Parameters.AddWithValue("@t", totalAmount);
        var idObj = await cmd.ExecuteScalarAsync();
        await tx.CommitAsync();
        return (long)(idObj ?? 0L);
    }
}
