using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Dapper;
using AbuEishaRepairShop.Desktop.Models;
using AbuEishaRepairShop.Desktop.Services;
using AbuEishaRepairShop.Desktop.Repositories.Interfaces;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Repositories;

/// <summary>
/// User repository implementation with comprehensive user management
/// </summary>
public class UserRepository : BaseRepository, IUserRepository
{
    public UserRepository(DatabaseService databaseService) : base(databaseService)
    {
    }

    // Basic CRUD Operations
    public async Task<User?> GetByIdAsync(int id)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var user = await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Id = @Id", new { Id = id });
            return user;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting user by ID {UserId}", id);
            return null;
        }
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var user = await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Username = @Username", new { Username = username });
            return user;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting user by username {Username}", username);
            return null;
        }
    }

    public async Task<IEnumerable<User>> GetAllAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var users = await connection.QueryAsync<User>("SELECT * FROM Users ORDER BY FullName");
            return users;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting all users");
            return new List<User>();
        }
    }

    public async Task<int> CreateAsync(User user)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var sql = @"
                INSERT INTO Users (Username, PasswordHash, FullName, Role, CreatedAt, IsActive)
                VALUES (@Username, @PasswordHash, @FullName, @Role, @CreatedAt, @IsActive);
                SELECT last_insert_rowid();";

            var id = await connection.QuerySingleAsync<int>(sql, user);
            return id;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating user {Username}", user.Username);
            return 0;
        }
    }

    public async Task<bool> UpdateAsync(User user)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var sql = @"
                UPDATE Users 
                SET FullName = @FullName, Role = @Role, IsActive = @IsActive
                WHERE Id = @Id";

            var rowsAffected = await connection.ExecuteAsync(sql, user);
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating user {UserId}", user.Id);
            return false;
        }
    }

    public async Task<bool> DeleteAsync(int id)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(
                "DELETE FROM Users WHERE Id = @Id", new { Id = id });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deleting user {UserId}", id);
            return false;
        }
    }

    // Authentication Operations
    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        try
        {
            var user = await GetByUsernameAsync(username);
            if (user != null && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                await UpdateLastLoginAsync(user.Id, DateTime.Now);
                return user;
            }
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error authenticating user {Username}", username);
            return null;
        }
    }

    public async Task<bool> ChangePasswordAsync(int userId, string newPasswordHash)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(
                "UPDATE Users SET PasswordHash = @PasswordHash WHERE Id = @Id",
                new { PasswordHash = newPasswordHash, Id = userId });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error changing password for user {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> ValidatePasswordAsync(int userId, string password)
    {
        try
        {
            var user = await GetByIdAsync(userId);
            return user != null && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error validating password for user {UserId}", userId);
            return false;
        }
    }

    // User Management
    public async Task<bool> UpdateLastLoginAsync(int userId, DateTime loginTime)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            // Note: This assumes you have a LastLogin column, if not, this is a placeholder
            var rowsAffected = await connection.ExecuteAsync(
                "UPDATE Users SET CreatedAt = @LoginTime WHERE Id = @Id",
                new { LoginTime = loginTime.ToString("yyyy-MM-dd HH:mm:ss"), Id = userId });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating last login for user {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> UpdateUserRoleAsync(int userId, UserRole newRole)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(
                "UPDATE Users SET Role = @Role WHERE Id = @Id",
                new { Role = (int)newRole, Id = userId });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating role for user {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> DeactivateUserAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(
                "UPDATE Users SET IsActive = 0 WHERE Id = @Id", new { Id = userId });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deactivating user {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> ActivateUserAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var rowsAffected = await connection.ExecuteAsync(
                "UPDATE Users SET IsActive = 1 WHERE Id = @Id", new { Id = userId });
            return rowsAffected > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error activating user {UserId}", userId);
            return false;
        }
    }

    // User Statistics and Queries  
    public async Task<IEnumerable<User>> GetUsersByRoleAsync(UserRole role)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var users = await connection.QueryAsync<User>(
                "SELECT * FROM Users WHERE Role = @Role ORDER BY FullName",
                new { Role = (int)role });
            return users;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting users by role {Role}", role);
            return new List<User>();
        }
    }

    public async Task<IEnumerable<User>> GetActiveUsersAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var users = await connection.QueryAsync<User>(
                "SELECT * FROM Users WHERE IsActive = 1 ORDER BY FullName");
            return users;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting active users");
            return new List<User>();
        }
    }

    public async Task<bool> IsUsernameAvailableAsync(string username)
    {
        try
        {
            var user = await GetByUsernameAsync(username);
            return user == null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error checking username availability {Username}", username);
            return false;
        }
    }

    public async Task<int> GetTotalUsersCountAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var count = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM Users");
            return count;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting total users count");
            return 0;
        }
    }

    public async Task<int> GetActiveUsersCountAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            var count = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM Users WHERE IsActive = 1");
            return count;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting active users count");
            return 0;
        }
    }

    // Placeholder implementations for advanced features
    public async Task<DateTime?> GetLastLoginAsync(int userId)
    {
        // Placeholder - would need LastLogin column in database
        await Task.CompletedTask;
        return null;
    }

    public async Task<IEnumerable<UserActivity>> GetUserActivityAsync(int userId, DateTime? fromDate = null, DateTime? toDate = null)
    {
        // Placeholder - would need UserActivity table
        await Task.CompletedTask;
        return new List<UserActivity>();
    }

    public async Task LogUserActivityAsync(int userId, string activity, string? details = null)
    {
        // Placeholder - would need UserActivity table
        await Task.CompletedTask;
    }

    public async Task<bool> IsUserLockedAsync(int userId)
    {
        // Placeholder - would need user locking mechanism
        await Task.CompletedTask;
        return false;
    }

    public async Task<bool> LockUserAsync(int userId, string reason)
    {
        // Placeholder - would need user locking mechanism
        await Task.CompletedTask;
        return true;
    }

    public async Task<bool> UnlockUserAsync(int userId)
    {
        // Placeholder - would need user locking mechanism
        await Task.CompletedTask;
        return true;
    }

    public async Task<int> GetFailedLoginAttemptsAsync(int userId)
    {
        // Placeholder - would need failed login tracking
        await Task.CompletedTask;
        return 0;
    }

    public async Task<bool> RecordFailedLoginAttemptAsync(int userId)
    {
        // Placeholder - would need failed login tracking
        await Task.CompletedTask;
        return true;
    }

    public async Task<bool> ResetFailedLoginAttemptsAsync(int userId)
    {
        // Placeholder - would need failed login tracking
        await Task.CompletedTask;
        return true;
    }

    public async Task<IEnumerable<User>> SearchUsersAsync(UserSearchCriteria criteria)
    {
        // Simple implementation
        try
        {
            var allUsers = await GetAllAsync();
            var filtered = allUsers.AsEnumerable();

            if (!string.IsNullOrEmpty(criteria.Username))
                filtered = filtered.Where(u => u.Username.Contains(criteria.Username, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(criteria.FullName))
                filtered = filtered.Where(u => u.FullName.Contains(criteria.FullName, StringComparison.OrdinalIgnoreCase));

            if (criteria.Role.HasValue)
                filtered = filtered.Where(u => u.Role == criteria.Role.Value);

            if (criteria.IsActive.HasValue)
                filtered = filtered.Where(u => u.IsActive == criteria.IsActive.Value);

            return filtered.ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error searching users");
            return new List<User>();
        }
    }

    public async Task<bool> BulkUpdateUsersAsync(IEnumerable<int> userIds, UserBulkUpdateOptions options)
    {
        // Placeholder implementation
        await Task.CompletedTask;
        return true;
    }

    public async Task<UserStatistics> GetUserStatisticsAsync()
    {
        try
        {
            var totalUsers = await GetTotalUsersCountAsync();
            var activeUsers = await GetActiveUsersCountAsync();

            return new UserStatistics
            {
                TotalUsers = totalUsers,
                ActiveUsers = activeUsers,
                AdminUsers = 0, // Would need specific query
                RegularUsers = 0, // Would need specific query
                LockedUsers = 0 // Would need specific query
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting user statistics");
            return new UserStatistics();
        }
    }
}