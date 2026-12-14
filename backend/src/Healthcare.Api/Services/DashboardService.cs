using Healthcare.Api.Data;
using Healthcare.Api.DTOs;
using Healthcare.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Healthcare.Api.Services;

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;

    public DashboardService(AppDbContext db) => _db = db;

    public async Task<DashboardStatsDto> GetStatsAsync()
    {
        var today = DateTime.Today;
        var weekStart = today.AddDays(-((int)today.DayOfWeek + 6) % 7); // Monday of this week
        var trendStart = today.AddDays(-6);

        var totalPatients = await _db.Patients.CountAsync();
        var activePatients = await _db.Patients.CountAsync(p => p.Status == PatientStatus.Active);
        var registrationsToday = await _db.Patients.CountAsync(p => p.RegistrationDate >= today && p.RegistrationDate < today.AddDays(1));
        var registrationsThisWeek = await _db.Patients.CountAsync(p => p.RegistrationDate >= weekStart);

        var pending = await _db.PreAuthorizations.CountAsync(pa => pa.Status == PreAuthStatus.Pending);
        var approved = await _db.PreAuthorizations.CountAsync(pa => pa.Status == PreAuthStatus.Approved);
        var rejected = await _db.PreAuthorizations.CountAsync(pa => pa.Status == PreAuthStatus.Rejected);
        var drafts = await _db.PreAuthorizations.CountAsync(pa => pa.Status == PreAuthStatus.Draft);
        var pendingValue = await _db.PreAuthorizations
            .Where(pa => pa.Status == PreAuthStatus.Pending)
            .SumAsync(pa => (decimal?)pa.EstimatedCost) ?? 0m;

        var genderGroups = await _db.Patients
            .GroupBy(p => p.Gender)
            .Select(g => new { Gender = g.Key, Count = g.Count() })
            .ToListAsync();

        var genderSplit = genderGroups
            .Select(g => new GenderSplitDto
            {
                Gender = g.Gender.ToString(),
                Count = g.Count,
                Percentage = totalPatients == 0 ? 0 : Math.Round(g.Count * 100m / totalPatients, 1)
            })
            .OrderByDescending(x => x.Count)
            .ToList();

        var recent = await _db.Patients
            .AsNoTracking()
            .Include(p => p.RegisteredByUser)
            .OrderByDescending(p => p.RegistrationDate)
            .Take(10)
            .Select(p => new RecentRegistrationDto
            {
                PatientId = p.PatientId,
                MRN = p.MRN,
                FullName = p.FirstName + " " + p.LastName,
                Phone = p.Phone,
                City = p.City,
                RegistrationDate = p.RegistrationDate,
                Status = p.Status == PatientStatus.Active ? "Active"
                       : p.Status == PatientStatus.Inactive ? "Inactive" : "Deceased",
                RegisteredByName = p.RegisteredByUser != null ? p.RegisteredByUser.FullName : null
            })
            .ToListAsync();

        // 7-day registration trend, day-by-day, gap-filled.
        var rawTrend = await _db.Patients
            .Where(p => p.RegistrationDate >= trendStart)
            .GroupBy(p => p.RegistrationDate.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count);

        var trend = Enumerable.Range(0, 7)
            .Select(i =>
            {
                var d = trendStart.AddDays(i);
                return new RegistrationTrendPointDto { Date = d, Count = rawTrend.GetValueOrDefault(d) };
            })
            .ToList();

        return new DashboardStatsDto
        {
            TotalPatients = totalPatients,
            ActivePatients = activePatients,
            RegistrationsToday = registrationsToday,
            RegistrationsThisWeek = registrationsThisWeek,
            PendingPreAuths = pending,
            ApprovedPreAuths = approved,
            RejectedPreAuths = rejected,
            DraftPreAuths = drafts,
            PendingPreAuthValue = pendingValue,
            GenderSplit = genderSplit,
            RecentRegistrations = recent,
            RegistrationTrend7Days = trend
        };
    }
}
