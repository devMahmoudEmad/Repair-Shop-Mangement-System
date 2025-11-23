using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Dapper;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Repositories;

/// <summary>
/// Base repository with common database operations and health monitoring
/// </summary>
public abstract class BaseRepository : IBaseRepository
{
    protected readonly DatabaseService _databaseService;
    private bool _disposed = false;

    protected BaseRepository(DatabaseService databaseService)
    {
        _databaseService = databaseService ?? throw new ArgumentNullException(nameof(databaseService));
    }

    /// <summary>
    /// Get database connection
    /// </summary>
    public async Task<SqliteConnection> GetConnectionAsync()
    {
        return await _databaseService.GetConnectionAsync();
    }

    /// <summary>
    /// Execute operation in transaction with return value
    /// </summary>
    public async Task<T> ExecuteInTransactionAsync<T>(Func<SqliteConnection, SqliteTransaction, Task<T>> operation)
    {
        using var connection = await GetConnectionAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            var result = await operation(connection, transaction);
            transaction.Commit();
            return result;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Execute operation in transaction without return value
    /// </summary>
    public async Task ExecuteInTransactionAsync(Func<SqliteConnection, SqliteTransaction, Task> operation)
    {
        using var connection = await GetConnectionAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            await operation(connection, transaction);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Test database connection
    /// </summary>
    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();
            await connection.QueryFirstOrDefaultAsync<int>("SELECT 1");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database connection test failed");
            return false;
        }
    }

    /// <summary>
    /// Get database health information - using interface type
    /// </summary>
    public async Task<Interfaces.DatabaseHealthInfo> GetDatabaseHealthAsync()
    {
        var startTime = DateTime.Now;

        try
        {
            using var connection = await GetConnectionAsync();

            var healthInfo = new Interfaces.DatabaseHealthInfo
            {
                IsConnected = true,
                DatabaseVersion = "SQLite 3.x"
            };

            // Test basic connectivity
            var result = await connection.QueryFirstOrDefaultAsync<int>("SELECT 1");
            healthInfo.IsConnected = result == 1;

            // Calculate connection time
            healthInfo.ConnectionTime = DateTime.Now - startTime;

            // Get database file size
            try
            {
                var pragma = await connection.QueryFirstOrDefaultAsync<long>("PRAGMA page_count");
                var pageSize = await connection.QueryFirstOrDefaultAsync<long>("PRAGMA page_size");
                healthInfo.DatabaseSizeBytes = pragma * pageSize;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not determine database size");
            }

            // Get table row counts
            try
            {
                var tableNames = new[] { "Devices", "Users", "SimplifiedArchive" };
                foreach (var tableName in tableNames)
                {
                    try
                    {
                        var count = await connection.QueryFirstOrDefaultAsync<int>($"SELECT COUNT(*) FROM {tableName}");
                        healthInfo.TableRowCounts[tableName] = count;
                    }
                    catch
                    {
                        healthInfo.TableRowCounts[tableName] = 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not get table row counts");
            }

            return healthInfo;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database health check failed");
            return new Interfaces.DatabaseHealthInfo
            {
                IsConnected = false,
                ConnectionTime = DateTime.Now - startTime,
                DatabaseVersion = "Unknown"
            };
        }
    }

    /// <summary>
    /// Execute database optimization
    /// </summary>
    public async Task OptimizeDatabaseAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();

            // Analyze tables
            await connection.ExecuteAsync("ANALYZE");

            // Vacuum database
            await connection.ExecuteAsync("VACUUM");

            Log.Information("Database optimization completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database optimization failed");
            throw;
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                // Dispose managed resources
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}