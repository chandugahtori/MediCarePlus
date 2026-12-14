using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;
using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Services;

public class PreAuthService : IPreAuthService
{
    private static readonly HashSet<PreAuthStatus> Decisionable = new() { PreAuthStatus.Pending, PreAuthStatus.Draft };

    private readonly AppDbContext _db;
    private readonly ILogger<PreAuthService> _logger;

    public PreAuthService(AppDbContext db, ILogger<PreAuthService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<int?> FindPatientIdByEmailAsync(string email)
    {
        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Email == email);
        return patient?.PatientId;
    }

    public async Task<PreAuthResponseDto> CreateDraftAsync(PreAuthCreateDto dto, string createdBy)
    {
        var patient = await _db.Patients.FindAsync(dto.PatientId)
            ?? throw new NotFoundException($"Patient {dto.PatientId} not found. Create the patient first.");

        var preAuth = new PreAuthorization
        {
            PatientId = dto.PatientId,
            InsuranceProvider = string.IsNullOrWhiteSpace(dto.InsuranceProvider)
                ? patient.InsuranceProvider ?? "Unknown"
                : dto.InsuranceProvider.Trim(),
            PolicyNumber = dto.PolicyNumber ?? patient.InsuranceNumber,
            RequestedProcedure = dto.RequestedProcedure.Trim(),
            DiagnosisCode = dto.DiagnosisCode.Trim(),
            EstimatedCost = dto.EstimatedCost,
            DoctorName = dto.DoctorName.Trim(),
            RequestDate = DateTime.Now,
            Status = PreAuthStatus.Draft,
            Notes = dto.Notes,
            DocumentRefs = dto.DocumentRefs,
            CreatedAt = DateTime.Now
        };

        _db.PreAuthorizations.Add(preAuth);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Pre-auth {Id} drafted for patient {PatientId} by {User}.",
            preAuth.Id, dto.PatientId, createdBy);
        return await GetByIdAsync(preAuth.Id);
    }

    public async Task<PreAuthResponseDto> SubmitAsync(int id, string submittedBy)
    {
        var preAuth = await _db.PreAuthorizations.FindAsync(id)
            ?? throw new NotFoundException($"Pre-authorization {id} not found.");

        if (preAuth.Status != PreAuthStatus.Draft)
            throw new ConflictException($"Only Draft pre-authorizations can be submitted; this one is {preAuth.Status}.");

        preAuth.Status = PreAuthStatus.Pending;
        preAuth.RequestDate = DateTime.Now;
        await _db.SaveChangesAsync();

        _logger.LogInformation("Pre-auth {Id} submitted by {User}.", id, submittedBy);
        return await GetByIdAsync(id);
    }

    public async Task<PreAuthResponseDto> ApproveAsync(int id, string decidedBy, PreAuthDecisionDto? decision)
    {
        var preAuth = await GetDecisionableAsync(id);

        preAuth.Status = PreAuthStatus.Approved;
        preAuth.DecidedBy = decidedBy;
        preAuth.DecidedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(decision?.Reason))
            preAuth.Notes = (string.IsNullOrWhiteSpace(preAuth.Notes) ? "" : preAuth.Notes + " ") + decision.Reason;

        await _db.SaveChangesAsync();
        _logger.LogInformation("Pre-auth {Id} approved by {User}.", id, decidedBy);
        return await GetByIdAsync(id);
    }

    public async Task<PreAuthResponseDto> RejectAsync(int id, string decidedBy, PreAuthDecisionDto decision)
    {
        if (string.IsNullOrWhiteSpace(decision.Reason))
            throw new BadRequestException("A rejection reason is required.");

        var preAuth = await GetDecisionableAsync(id);

        preAuth.Status = PreAuthStatus.Rejected;
        preAuth.DecidedBy = decidedBy;
        preAuth.DecidedAt = DateTime.Now;
        preAuth.Notes = (string.IsNullOrWhiteSpace(preAuth.Notes) ? "" : preAuth.Notes + " ") + "Rejected: " + decision.Reason.Trim();

        await _db.SaveChangesAsync();
        _logger.LogInformation("Pre-auth {Id} rejected by {User}.", id, decidedBy);
        return await GetByIdAsync(id);
    }

    public async Task<PreAuthResponseDto> GetByIdAsync(int id)
    {
        var pa = await _db.PreAuthorizations
            .AsNoTracking()
            .Include(x => x.Patient)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new NotFoundException($"Pre-authorization {id} not found.");
        return Map(pa);
    }

    public async Task<PagedResult<PreAuthResponseDto>> ListAsync(PreAuthQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var query = _db.PreAuthorizations
            .AsNoTracking()
            .Include(x => x.Patient)
            .AsQueryable();

        if (q.PatientId.HasValue)
            query = query.Where(x => x.PatientId == q.PatientId);

        if (!string.IsNullOrWhiteSpace(q.Status) && Enum.TryParse<PreAuthStatus>(q.Status, true, out var status))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(x =>
                x.Patient.MRN.Contains(term) ||
                (x.Patient.FirstName + " " + x.Patient.LastName).Contains(term) ||
                x.RequestedProcedure.Contains(term) ||
                x.InsuranceProvider.Contains(term) ||
                x.DiagnosisCode.Contains(term));
        }

        query = query.OrderByDescending(x => x.CreatedAt);

        var total = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<PreAuthResponseDto>
        {
            Items = items.Select(Map).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    private async Task<PreAuthorization> GetDecisionableAsync(int id)
    {
        var preAuth = await _db.PreAuthorizations.FindAsync(id)
            ?? throw new NotFoundException($"Pre-authorization {id} not found.");

        if (!Decisionable.Contains(preAuth.Status))
            throw new ConflictException($"Pre-authorization {id} is already {preAuth.Status} and cannot be re-decided.");

        return preAuth;
    }

    internal static PreAuthResponseDto Map(PreAuthorization pa) => new()
    {
        Id = pa.Id,
        PatientId = pa.PatientId,
        PatientName = pa.Patient is null ? "" : $"{pa.Patient.FirstName} {pa.Patient.LastName}",
        MRN = pa.Patient?.MRN ?? "",
        InsuranceProvider = pa.InsuranceProvider,
        PolicyNumber = pa.PolicyNumber,
        RequestedProcedure = pa.RequestedProcedure,
        DiagnosisCode = pa.DiagnosisCode,
        EstimatedCost = pa.EstimatedCost,
        DoctorName = pa.DoctorName,
        RequestDate = pa.RequestDate,
        Status = pa.Status.ToString(),
        Notes = pa.Notes,
        DocumentRefs = pa.DocumentRefs,
        DecidedBy = pa.DecidedBy,
        DecidedAt = pa.DecidedAt,
        CreatedAt = pa.CreatedAt
    };
}
