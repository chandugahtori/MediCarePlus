using System.ComponentModel.DataAnnotations;

namespace Healthcare.Api.Models.Entities;

public class PreAuthorization
{
    public int Id { get; set; }

    public int PatientId { get; set; }

    [Required, MaxLength(160)]
    public string InsuranceProvider { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? PolicyNumber { get; set; }

    [Required, MaxLength(200)]
    public string RequestedProcedure { get; set; } = string.Empty;

    /// <summary>ICD-10 diagnosis code, e.g. M54.5.</summary>
    [Required, MaxLength(16)]
    public string DiagnosisCode { get; set; } = string.Empty;

    [Range(0, 10_000_000)]
    public decimal EstimatedCost { get; set; }

    [Required, MaxLength(160)]
    public string DoctorName { get; set; } = string.Empty;

    public DateTime RequestDate { get; set; } = DateTime.UtcNow;

    public PreAuthStatus Status { get; set; } = PreAuthStatus.Draft;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Semicolon-separated references to uploaded documents, e.g. "doc-1.pdf;lab-2.pdf".</summary>
    [MaxLength(1000)]
    public string? DocumentRefs { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    // Navigation
    public Patient Patient { get; set; } = null!;
}
