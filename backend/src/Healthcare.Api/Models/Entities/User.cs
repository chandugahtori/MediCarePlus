using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.Models.Entities;

public class User
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>One of UserRoles: Admin, Doctor, Patient, FrontDesk.</summary>
    [Required, MaxLength(32)]
    public string Role { get; set; } = UserRoles.Patient;

    [MaxLength(32)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public DoctorProfile? DoctorProfile { get; set; }
    public ICollection<Patient> RegisteredPatients { get; set; } = new List<Patient>();
}
