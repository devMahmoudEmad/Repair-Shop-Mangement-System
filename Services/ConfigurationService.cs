using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Configuration service implementation with full persistence and validation
/// </summary>
public class ConfigurationService : IConfigurationService
{
    private readonly string _configFilePath;
    private readonly string _backupDirectory;
    private AppConfiguration? _cachedConfiguration;
    private readonly object _configLock = new();

    public event EventHandler<ConfigurationChangedEventArgs>? ConfigurationChanged;

    public ConfigurationService()
    {
        var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AbuEishaRepairShop");
        Directory.CreateDirectory(appDataPath);

        _configFilePath = Path.Combine(appDataPath, "appsettings.json");
        _backupDirectory = Path.Combine(appDataPath, "ConfigBackups");
        Directory.CreateDirectory(_backupDirectory);

        Log.Information("Configuration service initialized with path: {ConfigPath}", _configFilePath);
    }

    // Core interface methods
    public AppConfiguration GetConfiguration()
    {
        lock (_configLock)
        {
            if (_cachedConfiguration == null)
            {
                _cachedConfiguration = LoadConfigurationInternal();
            }
            return _cachedConfiguration;
        }
    }

    public Task<AppConfiguration> GetConfigurationAsync()
        => Task.FromResult(GetConfiguration());

    public async Task<bool> SaveConfigurationAsync(AppConfiguration configuration)
    {
        try
        {
            lock (_configLock)
            {
                var oldConfig = _cachedConfiguration;

                // Update metadata
                configuration.LastModified = DateTime.Now;

                // Serialize configuration
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };

                var json = JsonSerializer.Serialize(configuration, options);
                File.WriteAllText(_configFilePath, json);

                _cachedConfiguration = configuration;

                // Fire configuration changed event
                if (oldConfig != null)
                {
                    var changedSections = DetectChangedSections(oldConfig, configuration);
                    ConfigurationChanged?.Invoke(this, new ConfigurationChangedEventArgs
                    {
                        Section = "Configuration",
                        Key = "FullConfiguration",
                        OldValue = oldConfig,
                        NewValue = configuration,
                        ChangedAt = DateTime.Now
                    });
                }

                Log.Information("Configuration saved successfully");
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error saving configuration");
            return false;
        }
    }

    public async Task<bool> ResetToDefaultsAsync()
    {
        try
        {
            Log.Information("Resetting configuration to defaults");

            var defaultConfig = new AppConfiguration();
            var result = await SaveConfigurationAsync(defaultConfig);

            Log.Information("Configuration reset to defaults completed");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error resetting configuration to defaults");
            return false;
        }
    }

    // Configuration sections
    public async Task<DatabaseConfiguration> GetDatabaseConfigurationAsync()
    {
        var config = await GetConfigurationAsync();
        return config.Database;
    }

    public async Task<UIConfiguration> GetUIConfigurationAsync()
    {
        var config = await GetConfigurationAsync();
        return config.UI;
    }

    public async Task<SecurityConfiguration> GetSecurityConfigurationAsync()
    {
        var config = await GetConfigurationAsync();
        return config.Security;
    }

    public async Task<LoggingConfiguration> GetLoggingConfigurationAsync()
    {
        var config = await GetConfigurationAsync();
        return config.Logging;
    }

    // Validation
    public async Task<ConfigurationValidationResult> ValidateConfigurationAsync()
    {
        var result = new ConfigurationValidationResult { IsValid = true };

        try
        {
            var config = GetConfiguration();

            // Validate database configuration
            ValidateDatabaseConfig(config.Database, result);

            // Validate UI configuration
            ValidateUIConfig(config.UI, result);

            // Validate logging configuration
            ValidateLoggingConfig(config.Logging, result);

            // Validate security configuration
            ValidateSecurityConfig(config.Security, result);

            result.IsValid = result.Errors.Count == 0;

            Log.Information("Configuration validation completed: {IsValid}, {ErrorCount} errors, {WarningCount} warnings",
                result.IsValid, result.Errors.Count, result.Warnings.Count);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error validating configuration");
            result.IsValid = false;
            result.Errors.Add($"Validation error: {ex.Message}");
        }

        return result;
    }

    public async Task<bool> IsConfigurationValidAsync()
    {
        var result = await ValidateConfigurationAsync();
        return result.IsValid;
    }

    // Backup and restore
    public async Task<bool> BackupConfigurationAsync(string backupPath)
    {
        try
        {
            var config = GetConfiguration();
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(config, options);
            await File.WriteAllTextAsync(backupPath, json);

            Log.Information("Configuration backed up to {BackupPath}", backupPath);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error backing up configuration");
            return false;
        }
    }

    public async Task<bool> RestoreConfigurationAsync(string backupPath)
    {
        try
        {
            if (!File.Exists(backupPath))
            {
                Log.Warning("Backup file not found: {BackupPath}", backupPath);
                return false;
            }

            var json = await File.ReadAllTextAsync(backupPath);
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var restoredConfig = JsonSerializer.Deserialize<AppConfiguration>(json, options);
            if (restoredConfig != null)
            {
                var result = await SaveConfigurationAsync(restoredConfig);
                Log.Information("Configuration restored from {BackupPath}", backupPath);
                return result;
            }

            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error restoring configuration from {BackupPath}", backupPath);
            return false;
        }
    }

    // Environment configuration
    public async Task<AppConfiguration> GetEnvironmentConfigurationAsync(string environment)
    {
        try
        {
            var baseConfig = await GetConfigurationAsync();

            // Create environment-specific configuration
            var envConfig = new AppConfiguration
            {
                Version = baseConfig.Version,
                Environment = environment,
                LastModified = DateTime.Now,
                Database = baseConfig.Database,
                UI = baseConfig.UI,
                Security = baseConfig.Security,
                Logging = baseConfig.Logging,
                EnabledFeatures = baseConfig.EnabledFeatures,
                CustomSettings = baseConfig.CustomSettings
            };

            // Apply environment-specific overrides
            switch (environment.ToLower())
            {
                case "development":
                    envConfig.Logging.LogLevel = "Debug";
                    break;
                case "staging":
                    envConfig.Logging.LogLevel = "Information";
                    break;
                case "production":
                    envConfig.Logging.LogLevel = "Warning";
                    break;
            }

            Log.Information("Environment configuration loaded for {Environment}", environment);
            return envConfig;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error loading environment configuration for {Environment}", environment);
            return new AppConfiguration { Environment = environment };
        }
    }

    // Monitoring
    

    #region Private Methods

    private AppConfiguration LoadConfigurationInternal()
    {
        try
        {
            if (File.Exists(_configFilePath))
            {
                var json = File.ReadAllText(_configFilePath);
                var options = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };

                var config = JsonSerializer.Deserialize<AppConfiguration>(json, options);
                if (config != null)
                {
                    Log.Information("Configuration loaded from {ConfigPath}", _configFilePath);
                    return config;
                }
            }

            // Create default configuration
            Log.Information("Creating default configuration");
            var defaultConfig = new AppConfiguration();

            // Save default configuration
            Task.Run(async () => await SaveConfigurationAsync(defaultConfig));

            return defaultConfig;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error loading configuration, using defaults");
            return new AppConfiguration();
        }
    }

    private List<string> DetectChangedSections(AppConfiguration oldConfig, AppConfiguration newConfig)
    {
        var changedSections = new List<string>();

        // Compare each configuration section
        if (!JsonSerializer.Serialize(oldConfig.Database).Equals(JsonSerializer.Serialize(newConfig.Database)))
            changedSections.Add("Database");

        if (!JsonSerializer.Serialize(oldConfig.UI).Equals(JsonSerializer.Serialize(newConfig.UI)))
            changedSections.Add("UI");

        if (!JsonSerializer.Serialize(oldConfig.Logging).Equals(JsonSerializer.Serialize(newConfig.Logging)))
            changedSections.Add("Logging");

        if (!JsonSerializer.Serialize(oldConfig.Security).Equals(JsonSerializer.Serialize(newConfig.Security)))
            changedSections.Add("Security");

        return changedSections;
    }

    private void ValidateDatabaseConfig(DatabaseConfiguration config, ConfigurationValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(config.ConnectionString))
            result.Errors.Add("Database connection string cannot be empty");

        if (config.CommandTimeout < 5)
            result.Warnings.Add("Command timeout is very low (< 5 seconds)");

        if (config.BackupRetentionDays < 1)
            result.Warnings.Add("Backup retention days should be at least 1");
    }

    private void ValidateUIConfig(UIConfiguration config, ConfigurationValidationResult result)
    {
        if (!new[] { "Light", "Dark", "Auto" }.Contains(config.Theme))
            result.Warnings.Add($"Unknown theme: {config.Theme}");

        if (config.WindowWidth < 800 || config.WindowHeight < 600)
            result.Warnings.Add("Window size might be too small");
    }

    private void ValidateLoggingConfig(LoggingConfiguration config, ConfigurationValidationResult result)
    {
        var validLevels = new[] { "Verbose", "Debug", "Information", "Warning", "Error", "Fatal" };
        if (!validLevels.Contains(config.LogLevel))
            result.Errors.Add($"Invalid log level: {config.LogLevel}");

        if (config.LogRetentionDays < 1)
            result.Warnings.Add("Log retention days should be at least 1");

        if (config.MaxLogFileSizeMB < 1)
            result.Warnings.Add("Max log file size is very small (< 1MB)");
    }

    private void ValidateSecurityConfig(SecurityConfiguration config, ConfigurationValidationResult result)
    {
        if (config.MinPasswordLength < 4)
            result.Warnings.Add("Password minimum length is very weak (< 4 characters)");

        if (config.MaxFailedLoginAttempts < 3)
            result.Warnings.Add("Max login attempts is very low (< 3)");
    }

    #endregion
}