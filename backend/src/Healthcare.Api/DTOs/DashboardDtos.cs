namespace Healthcare.Api.DTOs;

public class DashboardStatsDto
{
    public int TotalPatients { get; set; }
    public int ActivePatients { get; set; }
    public int RegistrationsToday { get; set; }
    public int RegistrationsThisWeek { get; set; }
    public int PendingPreAuths { get; set; }
    public int ApprovedPreAuths { get; set; }
    public int RejectedPreAuths { get; set; }
    public int DraftPreAuths { get; set; }
    public decimal PendingPreAuthValue { get; set; }
    public List<GenderSplitDto> GenderSplit { get; set; } = new();
    public List<RecentRegistrationDto> RecentRegistrations { get; set; } = new();
    public List<RegistrationTrendPointDto> RegistrationTrend7Days { get; set; } = new();
}

public class GenderSplitDto
{
    public string Gender { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Percentage { get; set; }
}

public class RecentRegistrationDto
{
    public int PatientId { get; set; }
    public string MRN { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? City { get; set; }
    public DateTime RegistrationDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RegisteredByName { get; set; }
}

public class RegistrationTrendPointDto
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
}
