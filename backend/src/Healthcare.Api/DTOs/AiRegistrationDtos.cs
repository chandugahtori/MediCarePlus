using System.ComponentModel.DataAnnotations;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.DTOs;

/// <summary>Pre-filled patient form returned by the AI registration flow.</summary>
public class PatientPrefillDto
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public DateTime? DOB { get; set; }
    public int? Age { get; set; }
    public Gender Gender { get; set; } = Gender.Unknown;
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
}

/// <summary>Result of the AI extraction: pre-filled fields plus confidence/source metadata.</summary>
public class AiExtractionResultDto
{
    public PatientPrefillDto Prefill { get; set; } = new();
    public string Source { get; set; } = "Unknown";   // OpenAI | LocalParser | None
    public string? Model { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();
}

public class AiTextExtractionRequestDto
{
    [Required, MinLength(10), MaxLength(4000)]
    public string Text { get; set; } = string.Empty;
}
