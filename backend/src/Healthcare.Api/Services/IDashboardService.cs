using Healthcare.Api.DTOs;

namespace Healthcare.Api.Services;

public interface IDashboardService
{
    /// <summary>Aggregated front-desk stats: totals, today/this-week registrations, pre-auth pipeline, gender split, recent and 7-day trend.</summary>
    Task<DashboardStatsDto> GetStatsAsync();
}
