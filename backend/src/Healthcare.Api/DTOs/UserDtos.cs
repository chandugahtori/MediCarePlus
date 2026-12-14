using System.ComponentModel.DataAnnotations;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.DTOs;

public class CreateUserDto
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6), MaxLength(128)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [AllowedRoles]
    public string Role { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Phone { get; set; }

    // Optional doctor profile fields (required when Role == Doctor)
    public string? Specialty { get; set; }
    public string? LicenseNumber { get; set; }
    public decimal? ConsultationFee { get; set; }
}

public class UpdateUserDto
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
}

public class ResetPasswordDto
{
    [Required, MinLength(6), MaxLength(128)]
    public string NewPassword { get; set; } = string.Empty;
}

public class UserResponseDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DoctorProfileDto? DoctorProfile { get; set; }
}

public class DoctorProfileDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Specialty { get; set; } = string.Empty;
    public string LicenseNumber { get; set; } = string.Empty;
    public decimal ConsultationFee { get; set; }
}

/// <summary>Validates that Role is one of the known application roles.</summary>
public class AllowedRolesAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var role = value as string;
        if (string.IsNullOrWhiteSpace(role) || !UserRoles.All.Contains(role))
            return new ValidationResult($"Role must be one of: {string.Join(", ", UserRoles.All)}.");
        return ValidationResult.Success;
    }
}
