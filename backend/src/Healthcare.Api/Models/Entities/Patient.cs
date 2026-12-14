using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.Models.Entities;

public class Patient
{
    public int PatientId { get; set; }

    /// <summary>Medical Record Number, e.g. MRN000101. Unique.</summary>
    [Required, MaxLength(20)]
    public string MRN { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; set; } = string.Empty;

    public DateTime DOB { get; set; }

    public int Age { get; set; }

    public Gender Gender { get; set; } = Gender.Unknown;

    [MaxLength(8)]
    public string? BloodGroup { get; set; }

    [MaxLength(32)]
    public string? Phone { get; set; }

    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(80)]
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

    /// <summary>FK to Users.Id — the front-desk/admin account that registered this patient.</summary>
    public int? RegisteredBy { get; set; }

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;

    public PatientStatus Status { get; set; } = PatientStatus.Active;

    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public User? RegisteredByUser { get; set; }
    public ICollection<PreAuthorization> PreAuthorizations { get; set; } = new List<PreAuthorization>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
