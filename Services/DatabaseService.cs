using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using AbuEishaRepairShop.Desktop.Models;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

public class DatabaseService
{
    private readonly string _connectionString;
    private const int CONNECTION_TIMEOUT = 30;

    public DatabaseService()
    {
        _connectionString = "Data Source=repair_shop.db";
    }

    public DatabaseService(string connectionString)
    {
        _connectionString = connectionString;
    }

    public void InitializeDatabase()
    {
        try
        {
            Log.Information("Initializing database...");
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using (var walCommand = new SqliteCommand("PRAGMA journal_mode=WAL;", connection))
                walCommand.ExecuteNonQuery();
            using (var foreignKeysCommand = new SqliteCommand("PRAGMA foreign_keys=ON;", connection))
                foreignKeysCommand.ExecuteNonQuery();

            CreateOrMigrateTables(connection);
            CreateIndexes(connection);

            EnsureDevicesSchema(connection);
            EnsureSalesSchema(connection); // NEW: verify sales schema

            SeedDefaultData(connection);
            PostMigrations(connection);

            Log.Information("Database initialized successfully");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to initialize database");
            throw;
        }
    }

    public async Task<SqliteConnection> GetConnectionAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    public SqliteConnection GetConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public async Task<bool> CheckDatabaseHealthAsync()
    {
        try
        {
            using var connection = await GetConnectionAsync();
            using var command = new SqliteCommand("SELECT 1", connection);
            var result = await command.ExecuteScalarAsync();
            return result != null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database health check failed");
            return false;
        }
    }

    public async Task OptimizeDatabaseAsync()
    {
        try
        {
            Log.Information("Starting database optimization...");
            using var connection = await GetConnectionAsync();
            using (var analyzeCommand = new SqliteCommand("ANALYZE;", connection))
                await analyzeCommand.ExecuteNonQueryAsync();
            using (var vacuumCommand = new SqliteCommand("VACUUM;", connection))
                await vacuumCommand.ExecuteNonQueryAsync();
            Log.Information("Database optimization completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Database optimization failed");
            throw;
        }
    }

    private void CreateOrMigrateTables(SqliteConnection connection)
    {
        var createUsersTable = @"
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT UNIQUE NOT NULL,
                PasswordHash TEXT NOT NULL,
                FullName TEXT NOT NULL,
                Role INTEGER NOT NULL,
                CreatedAt TEXT NOT NULL,
                IsActive INTEGER DEFAULT 1
            );";

        // Customers master data table (minimal until expanded later)
        var createCustomersTable = @"
            CREATE TABLE IF NOT EXISTS Customers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Phone TEXT,
                UNIQUE(Name, Phone)
            );";

        var createDevicesTable = @"
            CREATE TABLE IF NOT EXISTS Devices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TicketNumber TEXT,
                CustomerName TEXT NOT NULL,
                CustomerPhone TEXT NOT NULL,
                DeviceType TEXT NOT NULL,
                Brand TEXT,
                Model TEXT,
                ReportedIssue TEXT NOT NULL,
                DeviceNotes TEXT,
                Status INTEGER NOT NULL,
                Cost REAL DEFAULT 0,
                PaidAmount REAL DEFAULT 0,
                RemainingAmount REAL DEFAULT 0,
                PaymentStatus INTEGER DEFAULT 1,
                IsDiscounted INTEGER DEFAULT 0,
                ReceivedDate TEXT NOT NULL,
                DeliveredDate TEXT,
                EstimatedCompletionDate TEXT,
                AssignedTechnicianId INTEGER,
                AssignedTechnicianName TEXT,
                WorkInProgressNotes TEXT,
                FinalNotes TEXT,
                CreatedByUserId INTEGER NOT NULL,
                CreatedByUserName TEXT NOT NULL,
                UpdatedDate TEXT,
                LastModifiedDate TEXT,
                FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id),
                FOREIGN KEY (AssignedTechnicianId) REFERENCES Users(Id)
            );";

        var createDeviceStatusHistoryTable = @"
            CREATE TABLE IF NOT EXISTS DeviceStatusHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                OldStatus INTEGER,
                NewStatus INTEGER NOT NULL,
                Notes TEXT,
                ChangedByUserName TEXT NOT NULL,
                ChangeDate TEXT NOT NULL,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id)
            );";

        var createRecycledNumbersTable = @"
            CREATE TABLE IF NOT EXISTS RecycledDeviceNumbers (
                DeviceNumber TEXT PRIMARY KEY,
                RecycledDate TEXT NOT NULL,
                OriginalDeviceId INTEGER,
                FOREIGN KEY (OriginalDeviceId) REFERENCES Devices(Id)
            );";

        // NEW: sales table (generic sales/service operations)
        var createSalesTable = @"
            CREATE TABLE IF NOT EXISTS Sales (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SaleType TEXT NOT NULL, -- Part / Recharge / Other
                Description TEXT NOT NULL,
                Price REAL NOT NULL,
                CreatedAt TEXT NOT NULL
            );";

        // Invoices table with immutable, globally-unique InvoiceId (autoincrement)
        var createInvoicesTable = @"
            CREATE TABLE IF NOT EXISTS Invoices (
                InvoiceId INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                CustomerId INTEGER,
                DateIssued TEXT NOT NULL,
                TotalAmount REAL NOT NULL,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id),
                FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
            );";

        var createDailyReportsTable = @"
            CREATE TABLE IF NOT EXISTS DailyReports (
                ReportDate TEXT PRIMARY KEY,
                DeviceFixesTotal REAL NOT NULL DEFAULT 0,
                DeviceFixesCount INTEGER NOT NULL DEFAULT 0,
                PartsTotal REAL NOT NULL DEFAULT 0,
                PartsCount INTEGER NOT NULL DEFAULT 0,
                RechargeTotal REAL NOT NULL DEFAULT 0,
                RechargeCount INTEGER NOT NULL DEFAULT 0,
                OthersTotal REAL NOT NULL DEFAULT 0,
                OthersCount INTEGER NOT NULL DEFAULT 0
            );";

        // NEW: device payments ledger to track each payment event accurately for revenue
        var createDevicePaymentsTable = @"
            CREATE TABLE IF NOT EXISTS DevicePayments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                Amount REAL NOT NULL,
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id)
            );";

        using var command = new SqliteCommand(createUsersTable, connection);
        command.ExecuteNonQuery();
        command.CommandText = createCustomersTable; command.ExecuteNonQuery();
        command.CommandText = createDevicesTable; command.ExecuteNonQuery();
        command.CommandText = createDeviceStatusHistoryTable; command.ExecuteNonQuery();
        command.CommandText = createRecycledNumbersTable; command.ExecuteNonQuery();
        command.CommandText = createSalesTable; command.ExecuteNonQuery(); // ensure sales table
        command.CommandText = createInvoicesTable; command.ExecuteNonQuery();
        command.CommandText = createDailyReportsTable; command.ExecuteNonQuery();
        command.CommandText = createDevicePaymentsTable; command.ExecuteNonQuery();

        try
        {
            using var pragmaCmd = new SqliteCommand("PRAGMA table_info(Devices);", connection);
            using var reader = pragmaCmd.ExecuteReader();
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }

            void AddColumnIfMissing(string name, string ddl)
            {
                if (!columns.Contains(name))
                {
                    Log.Warning("Devices table missing column '{Column}'. Applying migration to add it.", name);
                    using var alter = new SqliteCommand($"ALTER TABLE Devices ADD COLUMN {ddl};", connection);
                    alter.ExecuteNonQuery();
                    columns.Add(name);
                }
            }

            AddColumnIfMissing("RemainingAmount", "RemainingAmount REAL DEFAULT 0");
            AddColumnIfMissing("CreatedByUserName", "CreatedByUserName TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing("DeviceType", "DeviceType TEXT NOT NULL DEFAULT ''");
            AddColumnIfMissing("IsDiscounted", "IsDiscounted INTEGER NOT NULL DEFAULT 0");
            AddColumnIfMissing("DeviceNotes", "DeviceNotes TEXT DEFAULT ''");
            AddColumnIfMissing("UpdatedDate", "UpdatedDate TEXT");
            AddColumnIfMissing("TicketNumber", "TicketNumber TEXT");

            if (columns.Contains("DeviceNumber"))
            {
                Log.Warning("Legacy schema detected: dropping DeviceNumber by rebuilding Devices table");
                RebuildDevicesTableWithoutDeviceNumber(connection);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to inspect/migrate Devices table columns");
        }
    }

    private void CreateIndexes(SqliteConnection connection)
    {
        var indexes = new[]
        {
            "CREATE INDEX IF NOT EXISTS idx_devices_ticket ON Devices(TicketNumber);",
            "CREATE UNIQUE INDEX IF NOT EXISTS idx_devices_ticket_active_unique ON Devices(TicketNumber) WHERE Status != 4 AND TicketNumber IS NOT NULL AND TicketNumber != '';",
            "CREATE INDEX IF NOT EXISTS idx_devices_status ON Devices(Status);",
            "CREATE INDEX IF NOT EXISTS idx_devices_customer ON Devices(CustomerName);",
            "CREATE INDEX IF NOT EXISTS idx_devices_received_date ON Devices(ReceivedDate);",
            "CREATE INDEX IF NOT EXISTS idx_devices_status_received ON Devices(Status, ReceivedDate);",
            "CREATE INDEX IF NOT EXISTS idx_devices_status_delivered ON Devices(Status, DeliveredDate);",
            "CREATE INDEX IF NOT EXISTS idx_device_history_device_id ON DeviceStatusHistory(DeviceId);",
            "CREATE INDEX IF NOT EXISTS idx_recycled_date ON RecycledDeviceNumbers(RecycledDate);",
            // NEW sales indexes
            "CREATE INDEX IF NOT EXISTS idx_sales_created ON Sales(CreatedAt);",
            "CREATE INDEX IF NOT EXISTS idx_sales_type ON Sales(SaleType);",
            // Customers
            "CREATE INDEX IF NOT EXISTS idx_customers_name ON Customers(Name);",
            "CREATE INDEX IF NOT EXISTS idx_customers_phone ON Customers(Phone);",
            // Invoices
            "CREATE INDEX IF NOT EXISTS idx_invoices_date ON Invoices(DateIssued);",
            "CREATE INDEX IF NOT EXISTS idx_invoices_device ON Invoices(DeviceId);"
        };

        // Indexes for DevicePayments
        var paymentIndexes = new[]
        {
            "CREATE INDEX IF NOT EXISTS idx_devicepayments_created ON DevicePayments(CreatedAt);",
            "CREATE INDEX IF NOT EXISTS idx_devicepayments_device ON DevicePayments(DeviceId);"
        };

        foreach (var sql in indexes)
        {
            using var command = new SqliteCommand(sql, connection);
            command.ExecuteNonQuery();
        }

        foreach (var sql in paymentIndexes)
        {
            using var command = new SqliteCommand(sql, connection);
            command.ExecuteNonQuery();
        }
    }

    private void EnsureDevicesSchema(SqliteConnection connection)
    {
        try
        {
            using var pragmaCmd = new SqliteCommand("PRAGMA table_info(Devices);", connection);
            using var reader = pragmaCmd.ExecuteReader();
            var columns = new List<string>();
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }
            Log.Information("Devices columns: {Columns}", string.Join(", ", columns));

            if (columns.Contains("DeviceNumber"))
            {
                Log.Warning("Detected legacy column 'DeviceNumber' after creation. Rebuilding Devices table now.");
                RebuildDevicesTableWithoutDeviceNumber(connection);
                CreateIndexes(connection);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to verify Devices schema");
        }
    }

    // NEW: ensure sales table columns (future migrations placeholder)
    private void EnsureSalesSchema(SqliteConnection connection)
    {
        try
        {
            using var pragmaCmd = new SqliteCommand("PRAGMA table_info(Sales);", connection);
            using var reader = pragmaCmd.ExecuteReader();
            var hasPrice = false;
            while (reader.Read())
            {
                var col = reader.GetString(1);
                if (col.Equals("Price", StringComparison.OrdinalIgnoreCase)) hasPrice = true;
            }
            if (!hasPrice)
            {
                Log.Warning("Sales table seems corrupt or missing Price column");
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to verify Sales schema");
        }
    }

    private void RebuildDevicesTableWithoutDeviceNumber(SqliteConnection connection)
    {
        // Temporarily disable foreign key enforcement to allow schema swap
        using var disableFk = new SqliteCommand("PRAGMA foreign_keys=OFF;", connection);
        disableFk.ExecuteNonQuery();

        using var tx = connection.BeginTransaction();
        try
        {
            using var rebuild = new SqliteCommand(@"
                CREATE TABLE IF NOT EXISTS Devices_new (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    TicketNumber TEXT,
                    CustomerName TEXT NOT NULL,
                    CustomerPhone TEXT NOT NULL,
                    DeviceType TEXT NOT NULL,
                    Brand TEXT,
                    Model TEXT,
                    ReportedIssue TEXT NOT NULL,
                    DeviceNotes TEXT,
                    Status INTEGER NOT NULL,
                    Cost REAL DEFAULT 0,
                    PaidAmount REAL DEFAULT 0,
                    RemainingAmount REAL DEFAULT 0,
                    PaymentStatus INTEGER DEFAULT 1,
                    IsDiscounted INTEGER DEFAULT 0,
                    ReceivedDate TEXT NOT NULL,
                    DeliveredDate TEXT,
                    EstimatedCompletionDate TEXT,
                    AssignedTechnicianId INTEGER,
                    AssignedTechnicianName TEXT,
                    WorkInProgressNotes TEXT,
                    FinalNotes TEXT,
                    CreatedByUserId INTEGER NOT NULL,
                    CreatedByUserName TEXT NOT NULL,
                    UpdatedDate TEXT,
                    LastModifiedDate TEXT,
                    FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id),
                    FOREIGN KEY (AssignedTechnicianId) REFERENCES Users(Id)
                );

                INSERT INTO Devices_new (
                    Id, TicketNumber, CustomerName, CustomerPhone, DeviceType, Brand, Model, ReportedIssue, DeviceNotes,
                    Status, Cost, PaidAmount, RemainingAmount, PaymentStatus, IsDiscounted, ReceivedDate, DeliveredDate,
                    EstimatedCompletionDate, AssignedTechnicianId, AssignedTechnicianName, WorkInProgressNotes, FinalNotes,
                    CreatedByUserId, CreatedByUserName, UpdatedDate, LastModifiedDate
                )
                SELECT 
                    Id,
                    CASE WHEN (TicketNumber IS NULL OR TicketNumber = '') THEN DeviceNumber ELSE TicketNumber END AS TicketNumber,
                    CustomerName, CustomerPhone, DeviceType, Brand, Model, ReportedIssue, DeviceNotes,
                    Status, Cost, PaidAmount, RemainingAmount, PaymentStatus, IsDiscounted, ReceivedDate, DeliveredDate,
                    EstimatedCompletionDate, AssignedTechnicianId, AssignedTechnicianName, WorkInProgressNotes, FinalNotes,
                    CreatedByUserId, CreatedByUserName, UpdatedDate, LastModifiedDate
                FROM Devices;

                DROP TABLE Devices;
                ALTER TABLE Devices_new RENAME TO Devices;", connection, tx);
            rebuild.ExecuteNonQuery();
            tx.Commit();
            Log.Information("Devices table rebuilt without DeviceNumber");
        }
        catch (Exception ex)
        {
            tx.Rollback();
            Log.Error(ex, "Failed to rebuild Devices table without DeviceNumber");
            throw;
        }
        finally
        {
            using var enableFk = new SqliteCommand("PRAGMA foreign_keys=ON;", connection);
            enableFk.ExecuteNonQuery();

            try
            {
                using var checkFk = new SqliteCommand("PRAGMA foreign_key_check;", connection);
                using var r = checkFk.ExecuteReader();
                if (r.Read())
                {
                    Log.Warning("foreign_key_check reported issues during rebuild - table={Table} rowid={RowId} parent={Parent}", r.GetString(0), r.GetInt64(1), r.GetString(2));
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to run foreign_key_check after rebuild");
            }
        }
    }

    private void PostMigrations(SqliteConnection connection)
    {
        try
        {
            using var fixCmd = new SqliteCommand("UPDATE Devices SET PaymentStatus = 1 WHERE PaymentStatus = 0;", connection);
            var affected = fixCmd.ExecuteNonQuery();
            if (affected > 0) Log.Information("Normalized {Count} device rows with invalid PaymentStatus 0", affected);

            // Ensure immutability triggers for invoices (no delete, no update on InvoiceId)
            using var trg1 = new SqliteCommand(@"
                CREATE TRIGGER IF NOT EXISTS trg_invoices_prevent_delete
                BEFORE DELETE ON Invoices
                BEGIN
                    SELECT RAISE(FAIL, 'Invoices are immutable and cannot be deleted');
                END;", connection);
            trg1.ExecuteNonQuery();

            using var trg2 = new SqliteCommand(@"
                CREATE TRIGGER IF NOT EXISTS trg_invoices_prevent_update
                BEFORE UPDATE ON Invoices
                BEGIN
                    SELECT RAISE(FAIL, 'Invoices are immutable and cannot be updated');
                END;", connection);
            trg2.ExecuteNonQuery();

            // Immutability for daily reports
            using var trg3 = new SqliteCommand(@"
                CREATE TRIGGER IF NOT EXISTS trg_dailyreports_prevent_update
                BEFORE UPDATE ON DailyReports
                BEGIN
                    SELECT RAISE(FAIL, 'Daily reports are immutable and cannot be updated');
                END;", connection);
            trg3.ExecuteNonQuery();
            using var trg4 = new SqliteCommand(@"
                CREATE TRIGGER IF NOT EXISTS trg_dailyreports_prevent_delete
                BEFORE DELETE ON DailyReports
                BEGIN
                    SELECT RAISE(FAIL, 'Daily reports are immutable and cannot be deleted');
                END;", connection);
            trg4.ExecuteNonQuery();
            using var trg5 = new SqliteCommand(@"
                CREATE TRIGGER IF NOT EXISTS trg_dailyreports_prevent_replace
                BEFORE INSERT ON DailyReports
                WHEN EXISTS(SELECT 1 FROM DailyReports WHERE ReportDate = NEW.ReportDate)
                BEGIN
                    SELECT RAISE(FAIL, 'Daily report for this date already exists');
                END;", connection);
            trg5.ExecuteNonQuery();

            // Backfill invoices for already-delivered devices that don't have an invoice yet
            using var backfill = new SqliteCommand(@"
                INSERT INTO Invoices (DeviceId, CustomerId, DateIssued, TotalAmount)
                SELECT d.Id, NULL, COALESCE(d.DeliveredDate, d.UpdatedDate, d.ReceivedDate), COALESCE(d.Cost, 0)
                FROM Devices d
                LEFT JOIN Invoices i ON i.DeviceId = d.Id
                WHERE d.Status = 4 AND i.InvoiceId IS NULL;", connection);
            var backfilled = backfill.ExecuteNonQuery();
            if (backfilled > 0)
                Log.Information("Backfilled {Count} invoices for delivered devices without invoices", backfilled);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to normalize PaymentStatus values");
        }
    }

    private void SeedDefaultData(SqliteConnection connection)
    {
        using var checkCommand = new SqliteCommand("SELECT COUNT(*) FROM Users WHERE Username = @Username", connection);
        checkCommand.Parameters.AddWithValue("@Username", "admin");
        var userExists = Convert.ToInt32(checkCommand.ExecuteScalar()) > 0;

        if (!userExists)
        {
            var passwordHash = BCrypt.Net.BCrypt.HashPassword("admin123");
            using var insertCommand = new SqliteCommand(@"
                INSERT INTO Users (Username, PasswordHash, FullName, Role, CreatedAt)
                VALUES (@Username, @PasswordHash, @FullName, @Role, @CreatedAt)", connection);
            insertCommand.Parameters.AddWithValue("@Username", "admin");
            insertCommand.Parameters.AddWithValue("@PasswordHash", passwordHash);
            insertCommand.Parameters.AddWithValue("@FullName", "مدير النظام");
            insertCommand.Parameters.AddWithValue("@Role", (int)UserRole.Admin);
            insertCommand.Parameters.AddWithValue("@CreatedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            insertCommand.ExecuteNonQuery();
            Log.Information("Default admin user created");
        }
    }
}
