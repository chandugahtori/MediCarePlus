using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public record PatientQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? Status = null,
    string? City = null,
    string? SortBy = null,   // Name | MRN | RegistrationDate (default)
    bool Descending = false);

public interface IPatientService
{
    Task<PagedResult<PatientResponseDto>> SearchAsync(PatientQuery query);
    Task<PatientResponseDto> GetByIdAsync(int patientId);
    Task<PatientResponseDto> CreateAsync(PatientCreateDto dto, int registeredByUserId);
    Task<PatientResponseDto> UpdateAsync(int patientId, PatientUpdateDto dto);
    Task DeleteAsync(int patientId);
    Task<int> CountAsync();
}
