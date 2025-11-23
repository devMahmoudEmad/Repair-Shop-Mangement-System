using Microsoft.Data.Sqlite;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

/// <summary>
/// Base repository interface with common database operations
/// </summary>
public interface IBaseRepository
{
    /// <summary>
    /// Gets a database connection
    /// </summary>
    Task<SqliteConnection> GetConnectionAsync();

    /// <summary>
    /// Executes an operation within a transaction
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<SqliteConnection, SqliteTransaction, Task<T>> operation);

    /// <summary>
    /// Executes an operation within a transaction (void return)
    /// </summary>
    Task ExecuteInTransactionAsync(Func<SqliteConnection, SqliteTransaction, Task> operation);

    /// <summary>
    /// Tests the database connection
    /// </summary>
    Task<bool> TestConnectionAsync();

    /// <summary>
    /// Gets database health information
    /// </summary>
    Task<DatabaseHealthInfo> GetDatabaseHealthAsync();
}

/// <summary>
/// Unit of work pattern for coordinating multiple repository operations
/// </summary>
public interface IUnitOfWork : IDisposable
{
    // Repository properties
    IDeviceRepository Devices { get; }
    IUserRepository Users { get; }

    // Transaction management
    Task BeginTransactionAsync();
    Task CommitAsync();
    Task RollbackAsync();

    // Bulk operations
    Task<bool> SaveChangesAsync();

    // Connection sharing
    SqliteConnection? SharedConnection { get; }
    SqliteTransaction? CurrentTransaction { get; }
}

/// <summary>
/// Database health information for monitoring
/// </summary>
public class DatabaseHealthInfo
{
    public bool IsConnected { get; set; }
    public TimeSpan ConnectionTime { get; set; }
    public long DatabaseSizeBytes { get; set; }
    public int ActiveConnections { get; set; }
    public Dictionary<string, int> TableRowCounts { get; set; } = new();
    public Dictionary<string, string> DatabaseSettings { get; set; } = new();
    public DateTime LastOptimization { get; set; }
    public bool NeedsOptimization { get; set; }
    public string DatabaseVersion { get; set; } = string.Empty;
}