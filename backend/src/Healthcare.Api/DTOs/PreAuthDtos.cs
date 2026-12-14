using System.ComponentModel.DataAnnotations;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.DTOs;

public class PreAuthCreateDto
{
    [Required]
    public int PatientId { get; set; }

    [Required, MaxLength(160)]
    public string InsuranceProvider { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? PolicyNumber { get; set; }

    [Required, MaxLength(200)]
    public string RequestedProcedure { get; set; } = string.Empty;

    /// <summary>ICD-10 code, e.g. "M54.5".</summary>
    [Required, MaxLength(16)]
    public string DiagnosisCode { get; set; } = string.Empty;

    [Range(0, 10_000_000)]
    public decimal EstimatedCost { get; set; }

    [Required, MaxLength(160)]
    public string DoctorName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Semicolon-separated document references, e.g. "lab-report.pdf;referral.pdf".</summary>
    [MaxLength(1000)]
    public string? DocumentRefs { get; set; }
}

public class PreAuthDecisionDto
{
    /// <summary>Required when rejecting: reason stored in Notes.</summary>
    [MaxLength(1000)]
    public string? Reason { get; set; }
}

public class PreAuthResponseDto
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string MRN { get; set; } = string.Empty;
    public string InsuranceProvider { get; set; } = string.Empty;
    public string? PolicyNumber { get; set; }
    public string RequestedProcedure { get; set; } = string.Empty;
    public string DiagnosisCode { get; set; } = string.Empty;
    public decimal EstimatedCost { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? DocumentRefs { get; set; }
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
