using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Repositories.Interfaces;

/// <summary>
/// Interface for user repository operations
/// Provides comprehensive user management with security considerations
/// </summary>
public interface IUserRepository : IBaseRepository
{
    // Basic CRUD Operations
    Task<User?> GetByIdAsync(int id);
    Task<User?> GetByUsernameAsync(string username);
    Task<IEnumerable<User>> GetAllAsync();
    Task<int> CreateAsync(User user);
    Task<bool> UpdateAsync(User user);
    Task<bool> DeleteAsync(int id);

    // Authentication Operations
    Task<User?> AuthenticateAsync(string username, string password);
    Task<bool> ChangePasswordAsync(int userId, string newPasswordHash);
    Task<bool> ValidatePasswordAsync(int userId, string password);

    // User Management
    Task<bool> UpdateLastLoginAsync(int userId, DateTime loginTime);
    Task<bool> UpdateUserRoleAsync(int userId, UserRole newRole);
    Task<bool> DeactivateUserAsync(int userId);
    Task<bool> ActivateUserAsync(int userId);

    // User Statistics and Queries
    Task<IEnumerable<User>> GetUsersByRoleAsync(UserRole role);
    Task<IEnumerable<User>> GetActiveUsersAsync();
    Task<bool> IsUsernameAvailableAsync(string username);
    Task<int> GetTotalUsersCountAsync();
    Task<int> GetActiveUsersCountAsync();

    // User Activity and Audit
    Task<DateTime?> GetLastLoginAsync(int userId);
    Task<IEnumerable<UserActivity>> GetUserActivityAsync(int userId, DateTime? fromDate = null, DateTime? toDate = null);
    Task LogUserActivityAsync(int userId, string activity, string? details = null);

    // Security Operations
    Task<bool> IsUserLockedAsync(int userId);
    Task<bool> LockUserAsync(int userId, string reason);
    Task<bool> UnlockUserAsync(int userId);
    Task<int> GetFailedLoginAttemptsAsync(int userId);
    Task<bool> RecordFailedLoginAttemptAsync(int userId);
    Task<bool> ResetFailedLoginAttemptsAsync(int userId);

    // Advanced User Management
    Task<IEnumerable<User>> SearchUsersAsync(UserSearchCriteria criteria);
    Task<bool> BulkUpdateUsersAsync(IEnumerable<int> userIds, UserBulkUpdateOptions options);
    Task<UserStatistics> GetUserStatisticsAsync();
}

/// <summary>
/// User search criteria for filtering operations
/// </summary>
public class UserSearchCriteria
{
    public string? Username { get; set; }
    public string? FullName { get; set; }
    public UserRole? Role { get; set; }
    public bool? IsActive { get; set; }
    public DateTime? CreatedAfter { get; set; }
    public DateTime? CreatedBefore { get; set; }
    public DateTime? LastLoginAfter { get; set; }
    public DateTime? LastLoginBefore { get; set; }
}

/// <summary>
/// Bulk update options for user management
/// </summary>
public class UserBulkUpdateOptions
{
    public UserRole? NewRole { get; set; }
    public bool? IsActive { get; set; }
    public bool ResetPasswords { get; set; }
    public bool SendNotification { get; set; }
}

/// <summary>
/// User activity record for audit trail
/// </summary>
public class UserActivity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Activity { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime ActivityDate { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

/// <summary>
/// User statistics for reporting
/// </summary>
public class UserStatistics
{
    public int TotalUsers { get; set; }
    public int ActiveUsers { get; set; }
    public int AdminUsers { get; set; }
    public int RegularUsers { get; set; }
    public int LockedUsers { get; set; }
    public DateTime? MostRecentLogin { get; set; }
    public int UsersLoggedInToday { get; set; }
    public int UsersLoggedInThisWeek { get; set; }
    public double AverageSessionDuration { get; set; }
}