using System.ComponentModel.DataAnnotations;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.DTOs;

public class PatientCreateDto
{
    [Required, MaxLength(80)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    public DateTime DOB { get; set; }

    public int? Age { get; set; }

    [Required]
    public Gender Gender { get; set; }

    [MaxLength(8)]
    public string? BloodGroup { get; set; }

    [Required, MaxLength(32)]
    public string? Phone { get; set; }

    [EmailAddress, MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [Required, MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(80)]
    public string? State { get; set; }

    [MaxLength(16)]
    public string? Zip { get; set; }

    [MaxLength(120)]
    public string? EmergencyContactName { get; set; }

    [MaxLength(32)]
    public string? EmergencyContactPhone { get; set; }

    [MaxLength(160)]
    public string? InsuranceProvider { get; set; }

    [MaxLength(64)]
    public string? InsuranceNumber { get; set; }

    public PatientStatus Status { get; set; } = PatientStatus.Active;
}

public class PatientUpdateDto
{
    [Required, MaxLength(80)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    public DateTime DOB { get; set; }

    public int? Age { get; set; }

    [Required]
    public Gender Gender { get; set; }

    [MaxLength(8)]
    public string? BloodGroup { get; set; }

    [Required, MaxLength(32)]
    public string? Phone { get; set; }

    [EmailAddress, MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [Required, MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(80)]
    public string? State { get; set; }

    [MaxLength(16)]
    public string? Zip { get; set; }

    [MaxLength(120)]
    public string? EmergencyContactName { get; set; }

    [MaxLength(32)]
    public string? EmergencyContactPhone { get; set; }

    [MaxLength(160)]
    public string? InsuranceProvider { get; set; }

    [MaxLength(64)]
    public string? InsuranceNumber { get; set; }

    public PatientStatus Status { get; set; } = PatientStatus.Active;
}

public class PatientResponseDto
{
    public int PatientId { get; set; }
    public string MRN { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime DOB { get; set; }
    public int Age { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string? BloodGroup { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Zip { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? InsuranceProvider { get; set; }
    public string? InsuranceNumber { get; set; }
    public string? RegisteredByName { get; set; }
    public DateTime RegistrationDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public int PreAuthCount { get; set; }
}
