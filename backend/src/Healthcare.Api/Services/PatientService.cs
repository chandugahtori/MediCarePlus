using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Exceptions;
using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Services;

public class PatientService : IPatientService
{
    private readonly AppDbContext _db;
    private readonly ILogger<PatientService> _logger;

    public PatientService(AppDbContext db, ILogger<PatientService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<PatientResponseDto>> SearchAsync(PatientQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var query = _db.Patients
            .Include(p => p.RegisteredByUser)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(p =>
                (p.FirstName + " " + p.LastName).Contains(term) ||
                p.MRN.Contains(term) ||
                (p.Phone != null && p.Phone.Contains(term)) ||
                (p.Email != null && p.Email.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(q.Status) && Enum.TryParse<PatientStatus>(q.Status, true, out var status))
            query = query.Where(p => p.Status == status);

        if (!string.IsNullOrWhiteSpace(q.City))
            query = query.Where(p => p.City != null && p.City.Contains(q.City));

        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("name", false) => query.OrderBy(p => p.FirstName).ThenBy(p => p.LastName),
            ("name", true) => query.OrderByDescending(p => p.FirstName).ThenByDescending(p => p.LastName),
            ("mrn", false) => query.OrderBy(p => p.MRN),
            ("mrn", true) => query.OrderByDescending(p => p.MRN),
            (_, false) => query.OrderByDescending(p => p.RegistrationDate),
            _ => query.OrderByDescending(p => p.RegistrationDate)
        };

        var total = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var ids = items.Select(p => p.PatientId).ToList();
        var preAuthCounts = await _db.PreAuthorizations
            .Where(pa => ids.Contains(pa.PatientId))
            .GroupBy(pa => pa.PatientId)
            .ToDictionaryAsync(g => g.Key, g => g.Count());

        return new PagedResult<PatientResponseDto>
        {
            Items = items.Select(p => Map(p, preAuthCounts.GetValueOrDefault(p.PatientId))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<PatientResponseDto> GetByIdAsync(int patientId)
    {
        var patient = await _db.Patients
            .Include(p => p.RegisteredByUser)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == patientId)
            ?? throw new NotFoundException($"Patient {patientId} not found.");

        var preAuthCount = await _db.PreAuthorizations.CountAsync(pa => pa.PatientId == patientId);
        return Map(patient, preAuthCount);
    }

    public async Task<PatientResponseDto> CreateAsync(PatientCreateDto dto, int registeredByUserId)
    {
        var mrn = await NextMrnAsync();

        var patient = new Patient
        {
            MRN = mrn,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            DOB = dto.DOB,
            Age = dto.Age ?? CalculateAge(dto.DOB),
            Gender = dto.Gender,
            BloodGroup = dto.BloodGroup,
            Phone = dto.Phone,
            Email = dto.Email,
            Address = dto.Address,
            City = dto.City,
            State = dto.State,
            Zip = dto.Zip,
            EmergencyContactName = dto.EmergencyContactName,
            EmergencyContactPhone = dto.EmergencyContactPhone,
            InsuranceProvider = dto.InsuranceProvider,
            InsuranceNumber = dto.InsuranceNumber,
            RegisteredBy = registeredByUserId,
            RegistrationDate = DateTime.Now,
            Status = dto.Status
        };

        if (patient.DOB > DateTime.Now)
            throw new BadRequestException("Date of birth cannot be in the future.");
        if (patient.DOB < new DateTime(1900, 1, 1))
            throw new BadRequestException("Date of birth must be after 1900-01-01.");

        _db.Patients.Add(patient);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Patient {MRN} registered by user {UserId}.", patient.MRN, registeredByUserId);
        return await GetByIdAsync(patient.PatientId);
    }

    public async Task<PatientResponseDto> UpdateAsync(int patientId, PatientUpdateDto dto)
    {
        var patient = await _db.Patients.FindAsync(patientId)
            ?? throw new NotFoundException($"Patient {patientId} not found.");

        if (dto.DOB > DateTime.Now)
            throw new BadRequestException("Date of birth cannot be in the future.");

        patient.FirstName = dto.FirstName.Trim();
        patient.LastName = dto.LastName.Trim();
        patient.DOB = dto.DOB;
        patient.Age = dto.Age ?? CalculateAge(dto.DOB);
        patient.Gender = dto.Gender;
        patient.BloodGroup = dto.BloodGroup;
        patient.Phone = dto.Phone;
        patient.Email = dto.Email;
        patient.Address = dto.Address;
        patient.City = dto.City;
        patient.State = dto.State;
        patient.Zip = dto.Zip;
        patient.EmergencyContactName = dto.EmergencyContactName;
        patient.EmergencyContactPhone = dto.EmergencyContactPhone;
        patient.InsuranceProvider = dto.InsuranceProvider;
        patient.InsuranceNumber = dto.InsuranceNumber;
        patient.Status = dto.Status;
        patient.UpdatedAt = DateTime.Now;

        await _db.SaveChangesAsync();
        return await GetByIdAsync(patientId);
    }

    public async Task DeleteAsync(int patientId)
    {
        var patient = await _db.Patients.FindAsync(patientId)
            ?? throw new NotFoundException($"Patient {patientId} not found.");

        _db.Patients.Remove(patient);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Patient {MRN} deleted.", patient.MRN);
    }

    public Task<int> CountAsync() => _db.Patients.CountAsync();

    /// <summary>Generates the next sequential MRN (MRN000106 style) from the current max.</summary>
    private async Task<string> NextMrnAsync()
    {
        var maxMrn = await _db.Patients
            .OrderByDescending(p => p.PatientId)
            .Select(p => p.MRN)
            .FirstOrDefaultAsync();

        var next = 101;
        if (maxMrn is not null && maxMrn.StartsWith("MRN") && int.TryParse(maxMrn[3..], out var n))
            next = n + 1;
        return $"MRN{next:D6}";
    }

    internal static int CalculateAge(DateTime dob)
    {
        var today = DateTime.Today;
        var age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age)) age--;
        return age;
    }

    internal static PatientResponseDto Map(Patient p, int preAuthCount = 0) => new()
    {
        PatientId = p.PatientId,
        MRN = p.MRN,
        FirstName = p.FirstName,
        LastName = p.LastName,
        DOB = p.DOB,
        Age = p.Age,
        Gender = p.Gender.ToString(),
        BloodGroup = p.BloodGroup,
        Phone = p.Phone,
        Email = p.Email,
        Address = p.Address,
        City = p.City,
        State = p.State,
        Zip = p.Zip,
        EmergencyContactName = p.EmergencyContactName,
        EmergencyContactPhone = p.EmergencyContactPhone,
        InsuranceProvider = p.InsuranceProvider,
        InsuranceNumber = p.InsuranceNumber,
        RegisteredByName = p.RegisteredByUser?.FullName,
        RegistrationDate = p.RegistrationDate,
        Status = p.Status.ToString(),
        PreAuthCount = preAuthCount
    };
}
