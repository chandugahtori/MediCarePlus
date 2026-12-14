using Healthcare.Api.DTOs;
using Healthcare.Api.Models.Entities;

namespace Healthcare.Api.Services;

public record PreAuthQuery(
    int Page = 1,
    int PageSize = 10,
    string? Status = null,
    int? PatientId = null,
    string? Search = null);

public interface IPreAuthService
{
    /// <summary>FrontDesk/Admin initiates a new pre-auth in Draft state.</summary>
    Task<PreAuthResponseDto> CreateDraftAsync(PreAuthCreateDto dto, string createdBy);

    /// <summary>Resolves the PatientId whose email matches the given user email (Patient role "mine" scope).</summary>
    Task<int?> FindPatientIdByEmailAsync(string email);

    /// <summary>Moves a Draft pre-auth to Pending (submitted to insurer).</summary>
    Task<PreAuthResponseDto> SubmitAsync(int id, string submittedBy);

    /// <summary>Admin approves a Pending pre-auth.</summary>
    Task<PreAuthResponseDto> ApproveAsync(int id, string decidedBy, PreAuthDecisionDto? decision);

    /// <summary>Admin rejects a Pending pre-auth; reason required.</summary>
    Task<PreAuthResponseDto> RejectAsync(int id, string decidedBy, PreAuthDecisionDto decision);

    Task<PreAuthResponseDto> GetByIdAsync(int id);
    Task<PagedResult<PreAuthResponseDto>> ListAsync(PreAuthQuery query);
}
