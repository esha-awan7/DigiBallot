using DigiBallot.Web.Models;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M8 (part 1): admin KPIs and chart data.</summary>
public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(int? electionId, CancellationToken cancellationToken = default);

    /// <summary>Approved / Pending / Rejected voters (approved vs registered, F-57).</summary>
    Task<ChartData> GetVoterStatusChartAsync(CancellationToken cancellationToken = default);

    /// <summary>Registered and approved voters per province (province-wise comparison, F-60).</summary>
    Task<ChartData> GetVotersByProvinceChartAsync(CancellationToken cancellationToken = default);

    /// <summary>Turnout % per province for one Closed election (province-wise comparison, F-60).</summary>
    Task<ChartData> GetProvinceTurnoutChartAsync(int electionId, CancellationToken cancellationToken = default);

    /// <summary>Seats per party for one Closed election (F-59).</summary>
    Task<ChartData> GetPartySeatsChartAsync(int electionId, CancellationToken cancellationToken = default);

    /// <summary>Issued vs successfully used OTPs (OTP success rate, F-58).</summary>
    Task<ChartData> GetOtpChartAsync(CancellationToken cancellationToken = default);
}
