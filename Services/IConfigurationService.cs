using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Configuration service interface for application settings management
/// </summary>
public interface IConfigurationService
{
    // Core configuration operations
    Task<AppConfiguration> GetConfigurationAsync();
    AppConfiguration GetConfiguration();
    Task<bool> SaveConfigurationAsync(AppConfiguration configuration);
    Task<bool> ResetToDefaultsAsync();

    // Configuration sections
    Task<DatabaseConfiguration> GetDatabaseConfigurationAsync();
    Task<UIConfiguration> GetUIConfigurationAsync();
    Task<SecurityConfiguration> GetSecurityConfigurationAsync();
    Task<LoggingConfiguration> GetLoggingConfigurationAsync();

    // Configuration validation
    Task<ConfigurationValidationResult> ValidateConfigurationAsync();
    Task<bool> IsConfigurationValidAsync();

    // Configuration backup and restore
    Task<bool> BackupConfigurationAsync(string backupPath);
    Task<bool> RestoreConfigurationAsync(string backupPath);

    // Environment configuration
    Task<AppConfiguration> GetEnvironmentConfigurationAsync(string environment);

    // Configuration monitoring
    event EventHandler<ConfigurationChangedEventArgs>? ConfigurationChanged;
}

/// <summary>
/// Main application configuration container
/// </summary>
public class AppConfiguration
{
    public string Version { get; set; } = "1.0.0";
    public string Environment { get; set; } = "Production";
    public DateTime LastModified { get; set; } = DateTime.Now;
    public DatabaseConfiguration Database { get; set; } = new();
    public UIConfiguration UI { get; set; } = new();
    public SecurityConfiguration Security { get; set; } = new();
    public LoggingConfiguration Logging { get; set; } = new();
    public List<string> EnabledFeatures { get; set; } = new();
    public Dictionary<string, object> CustomSettings { get; set; } = new();
}

/// <summary>
/// Database configuration settings
/// </summary>
public class DatabaseConfiguration
{
    public string ConnectionString { get; set; } = "Data Source=repair_shop.db";
    public string DatabasePath { get; set; } = "repair_shop.db"; // Added missing property
    public int ConnectionTimeoutSeconds { get; set; } = 30; // Added missing property
    public bool EnableWALMode { get; set; } = true;
    public int CommandTimeout { get; set; } = 30;
    public bool EnableForeignKeys { get; set; } = true;
    public string BackupDirectory { get; set; } = "Backups";
    public int BackupRetentionDays { get; set; } = 30;
    public bool AutoBackup { get; set; } = true;
    public TimeSpan AutoBackupInterval { get; set; } = TimeSpan.FromHours(24);
}

/// <summary>
/// User interface configuration settings
/// </summary>
public class UIConfiguration
{
    public string Language { get; set; } = "ar";
    public string Theme { get; set; } = "Light";
    public int FontSize { get; set; } = 14; // Added missing property
    public bool EnableAnimations { get; set; } = true;
    public double WindowWidth { get; set; } = 1200;
    public double WindowHeight { get; set; } = 800;
    public bool RememberWindowSize { get; set; } = true;
    public string DateFormat { get; set; } = "yyyy/MM/dd";
    public string TimeFormat { get; set; } = "HH:mm";
    public bool ShowStatusBar { get; set; } = true;
}

/// <summary>
/// Security configuration settings
/// </summary>
public class SecurityConfiguration
{
    public bool EnablePasswordPolicy { get; set; } = true;
    public int MinPasswordLength { get; set; } = 6;
    public bool RequireUppercase { get; set; } = false;
    public bool RequireNumbers { get; set; } = false;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
    public TimeSpan SessionTimeout { get; set; } = TimeSpan.FromHours(8);
    public bool EnableAuditLog { get; set; } = true;
}

/// <summary>
/// Logging configuration settings
/// </summary>
public class LoggingConfiguration
{
    public string LogLevel { get; set; } = "Information";
    public bool EnableFileLogging { get; set; } = true;
    public bool EnableConsoleLogging { get; set; } = true;
    public string LogDirectory { get; set; } = "Logs";
    public int MaxLogFileSizeMB { get; set; } = 10;
    public int LogRetentionDays { get; set; } = 30;
    public string LogFormat { get; set; } = "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}";
}

/// <summary>
/// Configuration validation result
/// </summary>
public class ConfigurationValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public DateTime ValidatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// Configuration change event arguments
/// </summary>
public class ConfigurationChangedEventArgs : EventArgs
{
    public string Section { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public object? OldValue { get; set; }
    public object? NewValue { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.Now;
}