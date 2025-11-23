using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AbuEishaRepairShop.Desktop.Models;
using Dapper;
using Serilog;

namespace AbuEishaRepairShop.Desktop.Services;

public class UserService
{
    private readonly DatabaseService _databaseService;
    private User? _currentUser;

    public UserService(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    public event EventHandler<User?>? CurrentUserChanged;

    public User? CurrentUser
    {
        get => _currentUser;
        private set
        {
            if (_currentUser != value)
            {
                _currentUser = value;
                CurrentUserChanged?.Invoke(this, value);
            }
        }
    }

    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            var user = await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Username = @Username",
                new { Username = username });

            if (user != null && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                Log.Information("User {Username} authenticated successfully", username);
                return user;
            }

            Log.Warning("Authentication failed for user {Username}", username);
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during authentication for user {Username}", username);
            throw;
        }
    }

    public async Task<IEnumerable<User>> GetAllUsersAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            return await connection.QueryAsync<User>("SELECT * FROM Users ORDER BY FullName");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error retrieving users");
            throw;
        }
    }

    public async Task<User?> GetUserByIdAsync(int id)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            return await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Id = @Id",
                new { Id = id });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error retrieving user {UserId}", id);
            throw;
        }
    }

    public async Task<User?> GetUserByUsernameAsync(string username)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            return await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Username = @Username",
                new { Username = username });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error retrieving user by username {Username}", username);
            throw;
        }
    }

    public async Task<bool> CreateUserAsync(User user, string password)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            // Check if username already exists
            var existingUser = await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Username = @Username",
                new { Username = user.Username });

            if (existingUser != null)
            {
                return false; // Username already exists
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            user.CreatedAt = DateTime.Now;

            var sql = @"
                INSERT INTO Users (Username, PasswordHash, FullName, Role, CreatedAt)
                VALUES (@Username, @PasswordHash, @FullName, @Role, @CreatedAt)";

            var result = await connection.ExecuteAsync(sql, new
            {
                user.Username,
                user.PasswordHash,
                user.FullName,
                Role = (int)user.Role,
                CreatedAt = user.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
            });

            Log.Information("User {Username} created successfully", user.Username);
            return result > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error creating user {Username}", user.Username);
            throw;
        }
    }

    public async Task<bool> UpdateUserAsync(User user)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            var sql = @"
                UPDATE Users 
                SET FullName = @FullName, Role = @Role
                WHERE Id = @Id";

            var result = await connection.ExecuteAsync(sql, new
            {
                user.FullName,
                Role = (int)user.Role,
                user.Id
            });

            Log.Information("User {UserId} updated successfully", user.Id);
            return result > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error updating user {UserId}", user.Id);
            throw;
        }
    }

    public async Task<bool> ChangePasswordAsync(int userId, string newPassword)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            var sql = "UPDATE Users SET PasswordHash = @PasswordHash WHERE Id = @Id";

            var result = await connection.ExecuteAsync(sql, new
            {
                PasswordHash = passwordHash,
                Id = userId
            });

            Log.Information("Password changed for user {UserId}", userId);
            return result > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error changing password for user {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> DeleteUserAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            // Check if user has associated devices (foreign key constraint)
            var deviceCount = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Devices WHERE CreatedByUserId = @UserId OR AssignedTechnicianId = @UserId",
                new { UserId = userId });

            if (deviceCount > 0)
            {
                Log.Warning("Cannot delete user {UserId} - has {DeviceCount} associated devices", userId, deviceCount);
                return false; // Cannot delete user with associated devices
            }

            var sql = "DELETE FROM Users WHERE Id = @Id";
            var result = await connection.ExecuteAsync(sql, new { Id = userId });

            Log.Information("User {UserId} deleted permanently", userId);
            return result > 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deleting user {UserId}", userId);
            return false; // Return false instead of throwing to handle gracefully
        }
    }

    /// <summary>
    /// Check if a user can be safely deleted (no foreign key constraints)
    /// </summary>
    public async Task<(bool CanDelete, string Reason)> CanDeleteUserAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            // Check devices created by this user
            var createdDevicesCount = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Devices WHERE CreatedByUserId = @UserId",
                new { UserId = userId });

            // Check devices assigned to this user
            var assignedDevicesCount = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Devices WHERE AssignedTechnicianId = @UserId",
                new { UserId = userId });

            var totalDevices = createdDevicesCount + assignedDevicesCount;

            if (totalDevices > 0)
            {
                return (false, $"المستخدم مرتبط بـ {totalDevices} جهاز. يجب حذف أو تعديل هذه الأجهزة أولاً");
            }

            return (true, "يمكن حذف المستخدم");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error checking if user {UserId} can be deleted", userId);
            return (false, "خطأ في التحقق من إمكانية الحذف");
        }
    }

    /// <summary>
    /// Get count of admin users
    /// </summary>
    public async Task<int> GetAdminCountAsync()
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            return await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Users WHERE Role = @Role AND IsActive = 1",
                new { Role = (int)UserRole.Admin });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting admin count");
            return 0;
        }
    }

    /// <summary>
    /// Sets the current user
    /// </summary>
    public void SetCurrentUser(User? user)
    {
        CurrentUser = user;
        if (user != null)
        {
            Log.Information("Current user set to {Username} (ID: {UserId})", user.Username, user.Id);
        }
        else
        {
            Log.Information("Current user cleared");
        }
    }

    /// <summary>
    /// Clears the current user (logout)
    /// </summary>
    public void ClearCurrentUser()
    {
        SetCurrentUser(null);
    }

    /// <summary>
    /// Delete user and reassign their devices to admin if needed
    /// </summary>
    public async Task<bool> DeleteUserWithReassignmentAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Get the first available admin to reassign devices to
                var adminUser = await connection.QueryFirstOrDefaultAsync<User>(
                    "SELECT * FROM Users WHERE Role = @Role AND IsActive = 1 AND Id != @UserId ORDER BY Id LIMIT 1",
                    new { Role = (int)UserRole.Admin, UserId = userId }, transaction);

                if (adminUser == null)
                {
                    Log.Error("No admin user available for device reassignment");
                    return false;
                }

                // Reassign created devices to admin
                var createdDevicesUpdated = await connection.ExecuteAsync(
                    "UPDATE Devices SET CreatedByUserId = @AdminId, CreatedByUserName = @AdminName WHERE CreatedByUserId = @UserId",
                    new { AdminId = adminUser.Id, AdminName = adminUser.FullName, UserId = userId }, transaction);

                // Reassign assigned devices to admin
                var assignedDevicesUpdated = await connection.ExecuteAsync(
                    "UPDATE Devices SET AssignedTechnicianId = @AdminId, AssignedTechnicianName = @AdminName WHERE AssignedTechnicianId = @UserId",
                    new { AdminId = adminUser.Id, AdminName = adminUser.FullName, UserId = userId }, transaction);

                // Delete the user
                var userDeleted = await connection.ExecuteAsync(
                    "DELETE FROM Users WHERE Id = @Id",
                    new { Id = userId }, transaction);

                transaction.Commit();

                Log.Information("User {UserId} deleted with {CreatedDevices} created devices and {AssignedDevices} assigned devices reassigned to admin {AdminId}",
                    userId, createdDevicesUpdated, assignedDevicesUpdated, adminUser.Id);

                return userDeleted > 0;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error deleting user with reassignment {UserId}", userId);
            return false;
        }
    }

    /// <summary>
    /// Get detailed information about user's device associations
    /// </summary>
    public async Task<(int CreatedDevices, int AssignedDevices, string[] DeviceDetails)> GetUserDeviceAssociationsAsync(int userId)
    {
        try
        {
            using var connection = await _databaseService.GetConnectionAsync();

            var createdDevices = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Devices WHERE CreatedByUserId = @UserId",
                new { UserId = userId });

            var assignedDevices = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM Devices WHERE AssignedTechnicianId = @UserId",
                new { UserId = userId });

            var deviceDetails = await connection.QueryAsync<string>(
                @"SELECT CASE 
                    WHEN TicketNumber IS NOT NULL AND TicketNumber != '' THEN TicketNumber
                    ELSE '#' || Id
                  END || ' - ' || CustomerName || ' (' || DeviceType || ')'
                  FROM Devices 
                  WHERE CreatedByUserId = @UserId OR AssignedTechnicianId = @UserId
                  ORDER BY ReceivedDate DESC
                  LIMIT 10",
                new { UserId = userId });

            return (createdDevices, assignedDevices, deviceDetails.ToArray());
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting user device associations {UserId}", userId);
            return (0, 0, Array.Empty<string>());
        }
    }
}
