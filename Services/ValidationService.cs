using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Services;

/// <summary>
/// Provides input validation services for the application
/// </summary>
public class ValidationService
{
    // Regular expressions for validation
    private static readonly Regex PhoneRegex = new(@"^[\d\+\-\s\(\)]{7,20}$", RegexOptions.Compiled);
    private static readonly Regex UsernameRegex = new(@"^[a-zA-Z0-9_]{3,20}$", RegexOptions.Compiled);
    private static readonly Regex DeviceNumberRegex = new(@"^[A-Z0-9]{3,10}$", RegexOptions.Compiled);

    /// <summary>
    /// Validates login credentials
    /// </summary>
    public ValidationResult ValidateLogin(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username))
            return ValidationResult.Failure("لازم تكتب اسم المستخدم");

        if (string.IsNullOrWhiteSpace(password))
            return ValidationResult.Failure("لازم تكتب كلمة المرور");

        var usernameValidation = ValidateUsername(username);
        if (!usernameValidation.IsValid)
            return usernameValidation;

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a device entity
    /// </summary>
    public async Task<DeviceValidationResult> ValidateDeviceAsync(Device device)
    {
        var result = new DeviceValidationResult();

        var nameValidation = ValidateCustomerName(device.CustomerName);
        if (!nameValidation.IsValid)
            result.Errors.Add(nameValidation.ErrorMessage!);

        var phoneValidation = ValidateCustomerPhone(device.CustomerPhone);
        if (!phoneValidation.IsValid)
            result.Errors.Add(phoneValidation.ErrorMessage!);

        var issueValidation = ValidateReportedIssue(device.ReportedIssue);
        if (!issueValidation.IsValid)
            result.Errors.Add(issueValidation.ErrorMessage!);

        return await Task.FromResult(result);
    }

    /// <summary>
    /// Validates a customer name
    /// </summary>
    /// <param name="name">Customer name to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateCustomerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ValidationResult.Failure("لازم تكتب اسم العميل");

        if (name.Length < 2)
            return ValidationResult.Failure("اسم العميل لازم يكون حرفين على الأقل");

        if (name.Length > 100)
            return ValidationResult.Failure("اسم العميل طويل أوي (100 حرف بالكتير)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a customer phone number
    /// </summary>
    /// <param name="phone">Phone number to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateCustomerPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return ValidationResult.Failure("لازم تكتب رقم التليفون");

        if (!PhoneRegex.IsMatch(phone))
            return ValidationResult.Failure("رقم التليفون مش صحيح");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a reported issue description
    /// </summary>
    /// <param name="issue">Issue description to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateReportedIssue(string? issue)
    {
        if (string.IsNullOrWhiteSpace(issue))
            return ValidationResult.Failure("لازم تكتب المشكلة");

        if (issue.Length < 5)
            return ValidationResult.Failure("وصف المشكلة قصير أوي (5 حروف على الأقل)");

        if (issue.Length > 500)
            return ValidationResult.Failure("وصف المشكلة طويل أوي (500 حرف بالكتير)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a device cost
    /// </summary>
    /// <param name="cost">Cost to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateDeviceCost(decimal cost)
    {
        if (cost < 0)
            return ValidationResult.Failure("التكلفة ميقدرش تكون بالسالب");

        if (cost > 999999.99m)
            return ValidationResult.Failure("التكلفة كبيرة أوي (999,999.99 جنيه بالكتير)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a payment amount
    /// </summary>
    /// <param name="amount">Payment amount to validate</param>
    /// <param name="maxAmount">Maximum allowed amount</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidatePaymentAmount(decimal amount, decimal? maxAmount = null)
    {
        if (amount <= 0)
            return ValidationResult.Failure("مبلغ الدفع لازم يكون موجب");

        if (maxAmount.HasValue && amount > maxAmount.Value)
            return ValidationResult.Failure($"مبلغ الدفع ميقدرش يزيد عن {maxAmount:N2} جنيه");

        if (amount > 999999.99m)
            return ValidationResult.Failure("مبلغ الدفع كبير أوي");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a username
    /// </summary>
    /// <param name="username">Username to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
            return ValidationResult.Failure("لازم تكتب اسم المستخدم");

        if (!UsernameRegex.IsMatch(username))
            return ValidationResult.Failure("اسم المستخدم لازم يكون 3-20 حرف (حروف وأرقام وشرطة فقط)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a password
    /// </summary>
    /// <param name="password">Password to validate</param>
    /// <param name="requireStrong">Whether to enforce strong password requirements</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidatePassword(string? password, bool requireStrong = false)
    {
        if (string.IsNullOrWhiteSpace(password))
            return ValidationResult.Failure("لازم تكتب كلمة المرور");

        if (password.Length < 6)
            return ValidationResult.Failure("كلمة المرور لازم تكون 6 حروف على الأقل");

        if (requireStrong)
        {
            if (password.Length < 8)
                return ValidationResult.Failure("كلمة المرور القوية لازم تكون 8 حروف على الأقل");

            if (!password.Any(char.IsUpper))
                return ValidationResult.Failure("كلمة المرور لازم تحتوي على حرف كبير");

            if (!password.Any(char.IsLower))
                return ValidationResult.Failure("كلمة المرور لازم تحتوي على حرف صغير");

            if (!password.Any(char.IsDigit))
                return ValidationResult.Failure("كلمة المرور لازم تحتوي على رقم");
        }

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a full name
    /// </summary>
    /// <param name="fullName">Full name to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateFullName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return ValidationResult.Failure("لازم تكتب الاسم الكامل");

        if (fullName.Length < 2)
            return ValidationResult.Failure("الاسم الكامل لازم يكون حرفين على الأقل");

        if (fullName.Length > 100)
            return ValidationResult.Failure("الاسم الكامل طويل أوي (100 حرف بالكتير)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates work notes
    /// </summary>
    /// <param name="notes">Notes to validate</param>
    /// <param name="required">Whether notes are required</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateWorkNotes(string? notes, bool required = false)
    {
        if (required && string.IsNullOrWhiteSpace(notes))
            return ValidationResult.Failure("لازم تكتب ملاحظات الشغل");

        if (!string.IsNullOrWhiteSpace(notes) && notes.Length > 1000)
            return ValidationResult.Failure("الملاحظات طويلة أوي (1000 حرف بالكتير)");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Validates a device number format
    /// </summary>
    /// <param name="deviceNumber">Device number to validate</param>
    /// <returns>Validation result</returns>
    public ValidationResult ValidateDeviceNumber(string? deviceNumber)
    {
        if (string.IsNullOrWhiteSpace(deviceNumber))
            return ValidationResult.Failure("لازم تكتب رقم الجهاز");

        if (!DeviceNumberRegex.IsMatch(deviceNumber))
            return ValidationResult.Failure("رقم الجهاز مش صحيح");

        return ValidationResult.Success();
    }
}

/// <summary>
/// Device validation result with collected errors
/// </summary>
public class DeviceValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<string> Errors { get; set; } = new();
}

/// <summary>
/// Represents the result of a validation operation
/// </summary>
public class ValidationResult
{
    /// <summary>
    /// Gets whether the validation was successful
    /// </summary>
    public bool IsValid { get; private set; }

    /// <summary>
    /// Gets the error message if validation failed
    /// </summary>
    public string? ErrorMessage { get; private set; }

    private ValidationResult(bool isValid, string? errorMessage = null)
    {
        IsValid = isValid;
        ErrorMessage = errorMessage;
    }

    /// <summary>
    /// Creates a successful validation result
    /// </summary>
    /// <returns>Success validation result</returns>
    public static ValidationResult Success() => new(true);

    /// <summary>
    /// Creates a failed validation result
    /// </summary>
    /// <param name="errorMessage">Error message</param>
    /// <returns>Failure validation result</returns>
    public static ValidationResult Failure(string errorMessage) => new(false, errorMessage);

    /// <summary>
    /// Implicitly converts to boolean for easy checking
    /// </summary>
    public static implicit operator bool(ValidationResult result) => result.IsValid;
}