using System.ComponentModel.DataAnnotations;
using DigiBallot.Web.Models.Common;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DigiBallot.Web.Models;

/// <summary>Voter registration form (F-23, F-24).</summary>
public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Full name must be 3 to 100 characters.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(254)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must contain at least one letter and one digit.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter a sample CNIC.")]
    [RegularExpression(@"^\d{5}-\d{7}-\d$", ErrorMessage = "Use the format 12345-1234567-1.")]
    [Display(Name = "Sample CNIC")]
    public string SampleCnic { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your union council.")]
    [StringLength(60)]
    [Display(Name = "Union council")]
    public string UnionCouncil { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your polling station number.")]
    [StringLength(20)]
    [Display(Name = "Polling station no.")]
    public string PollingStationNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select your province.")]
    [Display(Name = "Province")]
    public int? ProvinceId { get; set; }

    [Required(ErrorMessage = "Please select your city.")]
    [Display(Name = "City")]
    public int? CityId { get; set; }

    [Required(ErrorMessage = "Please select your National Assembly constituency.")]
    [Display(Name = "NA constituency")]
    public int? NaConstituencyId { get; set; }

    [Required(ErrorMessage = "Please select your Provincial Assembly constituency.")]
    [Display(Name = "PA constituency")]
    public int? PaConstituencyId { get; set; }

    [BindNever, ValidateNever]
    public List<LookupItem> Provinces { get; set; } = [];
}

/// <summary>Login form (F-25).</summary>
public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

/// <summary>Email OTP verification form (F-28 to F-31).</summary>
public sealed class VerifyOtpViewModel
{
    [Required(ErrorMessage = "Please enter the 6-digit code.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "The code is exactly 6 digits.")]
    [Display(Name = "Verification code")]
    public string Code { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Forgot password, step 1: the voter types the registered email.</summary>
public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(254)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Forgot password, step 2: the emailed code and the new password.</summary>
public sealed class ResetPasswordViewModel
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(254)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the 6-digit code.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "The code is exactly 6 digits.")]
    [Display(Name = "Code from your email")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a new password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must contain at least one letter and one digit.")]
    [DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your new password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "The two passwords do not match.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
