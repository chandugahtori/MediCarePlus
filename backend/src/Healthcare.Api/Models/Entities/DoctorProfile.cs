using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.Models.Entities;

public class DoctorProfile
{
    public int Id { get; set; }

    /// <summary>FK to Users.Id — one profile per doctor account.</summary>
    public int UserId { get; set; }

    [Required, MaxLength(120)]
    public string Specialty { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string LicenseNumber { get; set; } = string.Empty;

    [Range(0, 100_000)]
    public decimal ConsultationFee { get; set; }

    // Navigation
    public User User { get; set; } = null!;
}
