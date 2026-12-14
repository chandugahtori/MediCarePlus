using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.Models.Entities;

public class Appointment
{
    public int Id { get; set; }

    public int PatientId { get; set; }

    /// <summary>FK to Users.Id of the doctor.</summary>
    public int DoctorId { get; set; }

    public DateTime Date { get; set; }

    /// <summary>e.g. "09:00-09:30".</summary>
    [Required, MaxLength(20)]
    public string TimeSlot { get; set; } = string.Empty;

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;

    [MaxLength(500)]
    public string? Reason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Patient Patient { get; set; } = null!;
    public User Doctor { get; set; } = null!;
}
