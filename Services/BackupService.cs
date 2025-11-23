using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Provides backup and restore operations for the SQLite database (WAL mode aware).
/// </summary>
public class BackupService
{
    private readonly DatabaseService _databaseService;
    private const string DbFileName = "repair_shop.db";

    public BackupService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    private string GetAppVersion()
    {
        try
        {
            return typeof(BackupService).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        }
        catch { return "1.0.0"; }
    }

    /// <summary>
    /// Creates a timestamped backup folder inside the selected base directory.
    /// </summary>
    /// <param name="baseFolder">Base folder chosen by user.</param>
    public async Task<(bool Success, string? Folder, string? Error, int FileCount)> CreateBackupAsync(string baseFolder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(baseFolder) || !Directory.Exists(baseFolder))
                return (false, null, "المجلد غير صالح", 0);

            // Run integrity check first
            var integrity = await RunIntegrityCheckAsync();
            if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            {
                return (false, null, "فشل فحص سلامة قاعدة البيانات: " + integrity, 0);
            }

            // WAL checkpoint to flush recent changes
            await RunCheckpointAsync();

            var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            var backupFolder = Path.Combine(baseFolder, $"Backup_{stamp}");
            Directory.CreateDirectory(backupFolder);

            var appDir = AppContext.BaseDirectory;
            var mainDbPath = Path.Combine(appDir, DbFileName);
            if (!File.Exists(mainDbPath))
                return (false, null, "قاعدة البيانات غير موجودة", 0);

            int copied = 0;

            // Copy main DB
            var targetMain = Path.Combine(backupFolder, DbFileName);
            File.Copy(mainDbPath, targetMain, true); copied++;

            // Copy sidecars if present
            var wal = mainDbPath + "-wal";
            var shm = mainDbPath + "-shm";
            if (File.Exists(wal)) { File.Copy(wal, Path.Combine(backupFolder, DbFileName + "-wal"), true); copied++; }
            if (File.Exists(shm)) { File.Copy(shm, Path.Combine(backupFolder, DbFileName + "-shm"), true); copied++; }

            // metadata.json
            var metadata = new
            {
                backupDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm"),
                appVersion = GetAppVersion(),
                notes = "Manual backup by admin"
            };
            var metadataPath = Path.Combine(backupFolder, "metadata.json");
            await File.WriteAllTextAsync(metadataPath, JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }));
            copied++;

            Log.Information("Backup created at {Folder} with {Files} files", backupFolder, copied);
            return (true, backupFolder, null, copied);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Backup failed");
            return (false, null, ex.Message, 0);
        }
    }

    /// <summary>
    /// Restores database from a previously created backup folder.
    /// </summary>
    public async Task<(bool Success, string? Error)> RestoreBackupAsync(string backupFolder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(backupFolder) || !Directory.Exists(backupFolder))
                return (false, "المجلد غير صالح");

            var backupMain = Path.Combine(backupFolder, DbFileName);
            var metadata = Path.Combine(backupFolder, "metadata.json");
            if (!File.Exists(backupMain) || !File.Exists(metadata))
                return (false, "النسخة الاحتياطية غير مكتملة (ملفات مفقودة)");

            // 1. Verify backup integrity BEFORE touching current DB
            var tempConnString = new SqliteConnectionStringBuilder { DataSource = backupMain, Mode = SqliteOpenMode.ReadOnly }.ToString();
            await using (var tempConn = new SqliteConnection(tempConnString))
            {
                await tempConn.OpenAsync();
                await using var cmd = tempConn.CreateCommand();
                cmd.CommandText = "PRAGMA integrity_check;";
                var res = (string?)await cmd.ExecuteScalarAsync();
                if (!string.Equals(res, "ok", StringComparison.OrdinalIgnoreCase))
                    return (false, "فشل فحص سلامة الملف الاحتياطي: " + res);
            }

            // 2. Force checkpoint & close any transient connection to release WAL mapping
            try
            {
                await using (var conn = await _databaseService.GetConnectionAsync())
                {
                    await using var chk = conn.CreateCommand();
                    chk.CommandText = "PRAGMA wal_checkpoint(FULL);";
                    await chk.ExecuteNonQueryAsync();
                    await using var modeCmd = conn.CreateCommand();
                    modeCmd.CommandText = "PRAGMA journal_mode=DELETE;";
                    try { await modeCmd.ExecuteScalarAsync(); } catch { /* ignore */ }
                }
                // After disposing all connections force GC + clear pools to release OS file mapping
                try
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    SqliteConnection.ClearAllPools();
                }
                catch (Exception gcEx)
                {
                    Log.Debug(gcEx, "GC / ClearAllPools during restore");
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to checkpoint before restore (continuing)");
            }

            // 3. Prepare current paths
            var appDir = AppContext.BaseDirectory;
            var currentMain = Path.Combine(appDir, DbFileName);
            var currentWal = currentMain + "-wal";
            var currentShm = currentMain + "-shm";

            // 4. Safety copy of existing main db
            if (File.Exists(currentMain))
            {
                try
                {
                    var safety = currentMain + ".before_restore_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".bak";
                    File.Copy(currentMain, safety, true);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to create safety backup of current DB");
                }
            }

            // 5. Delete sidecars to reduce mapping conflicts
            void SafeDelete(string path)
            {
                try { if (File.Exists(path)) File.Delete(path); } catch (Exception ex) { Log.Warning(ex, "Failed deleting sidecar {Sidecar}", path); }
            }
            SafeDelete(currentWal);
            SafeDelete(currentShm);

            // 6. Copy main database file from backup (core restore step)
            File.Copy(backupMain, currentMain, true);

            // 7. Attempt to copy sidecars (not strictly required after checkpointed backup)
            // If they fail due to mapping issues, we log and continue – SQLite will rebuild new ones.
            void TryCopySidecar(string src, string dest)
            {
                try
                {
                    if (File.Exists(src)) File.Copy(src, dest, true);
                }
                catch (IOException ioEx)
                {
                    Log.Warning(ioEx, "Skipping sidecar copy due to IO (likely mapping) for {File}", src);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Skipping sidecar copy for {File}", src);
                }
            }
            TryCopySidecar(backupMain + "-wal", currentWal);
            TryCopySidecar(backupMain + "-shm", currentShm);

            // 8. Re-enable WAL mode (so app continues with expected settings)
            try
            {
                await using var reconnect = await _databaseService.GetConnectionAsync();
                await using var walCmd = reconnect.CreateCommand();
                walCmd.CommandText = "PRAGMA journal_mode=WAL;";
                try { await walCmd.ExecuteScalarAsync(); } catch { /* ignore */ }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to re-enable WAL after restore");
            }

            // 9. Post-restore integrity check
            var post = await RunIntegrityCheckAsync();
            if (!string.Equals(post, "ok", StringComparison.OrdinalIgnoreCase))
                return (false, "فشل فحص سلامة قاعدة البيانات بعد الاستعادة: " + post);

            Log.Information("Database restored from {Folder} (sidecars optional)", backupFolder);
            return (true, null);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Restore failed");
            return (false, ex.Message);
        }
    }

    private async Task RunCheckpointAsync()
    {
        try
        {
            await using var conn = await _databaseService.GetConnectionAsync();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(FULL);";
            await cmd.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Checkpoint failed (continuing)");
        }
    }

    private async Task<string> RunIntegrityCheckAsync()
    {
        try
        {
            await using var conn = await _databaseService.GetConnectionAsync();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = (string?)await cmd.ExecuteScalarAsync();
            return result ?? "unknown";
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Integrity check failed");
            return "error";
        }
    }
}
