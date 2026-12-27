using System.ComponentModel.DataAnnotations;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models.Common;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DigiBallot.Web.Models;

/* ---------------------------------------------------------------- Voters (admin) */

public sealed record VoterListItem(
    int VoterId,
    string FullName,
    string Email,
    string SampleCnic,
    ReviewStatus ApprovalStatus,
    bool IsEmailVerified,
    string? NaCode,
    string? PaCode,
    DateTime? EmailVerifiedAt);

public sealed class VoterIndexViewModel
{
    public PagedList<VoterListItem> Voters { get; set; } = new([], 1, PagedList<VoterListItem>.DefaultPageSize, 0);
    public string? Search { get; set; }
    public ReviewStatus? Status { get; set; }
    public int PendingCount { get; set; }
    public int ApprovedCount { get; set; }
    public int RejectedCount { get; set; }

    /// <summary>The current approval rule, so the list can show when a Pending voter will be approved automatically.</summary>
    public ApprovalSettings Approval { get; set; } = ApprovalSettings.Default;

    /// <summary>When a Pending, verified voter will be approved automatically (UTC), or null when that does not apply.</summary>
    public DateTime? AutoApproveAtUtc(VoterListItem voter) =>
        Approval.Mode == ApprovalMode.Delayed
        && voter.ApprovalStatus == ReviewStatus.Pending
        && voter.IsEmailVerified
        && voter.EmailVerifiedAt.HasValue
            ? voter.EmailVerifiedAt.Value.AddMinutes(Approval.DelayMinutes)
            : null;
}

/// <summary>Participation of one voter in one election (whether they voted, never whom they voted for).</summary>
public sealed record VoterElectionStatus(
    int ElectionId,
    string Title,
    ElectionType Type,
    ElectionStatus Status,
    bool HasVoted);

public sealed class VoterDetailsViewModel
{
    public int VoterId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SampleCnic { get; set; } = string.Empty;
    public string UnionCouncil { get; set; } = string.Empty;
    public string PollingStationNo { get; set; } = string.Empty;
    public ReviewStatus ApprovalStatus { get; set; }
    public bool IsEmailVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ProvinceName { get; set; }
    public string? NaCode { get; set; }
    public string? NaCity { get; set; }
    public string? PaCode { get; set; }
    public string? PaCity { get; set; }
    public List<VoterElectionStatus> Elections { get; set; } = [];
}

public sealed class VoterEditViewModel
{
    public int VoterId { get; set; }

    [BindNever, ValidateNever]
    public string FullName { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public string Email { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public string SampleCnic { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the union council.")]
    [StringLength(60)]
    [Display(Name = "Union council")]
    public string UnionCouncil { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the polling station number.")]
    [StringLength(20)]
    [Display(Name = "Polling station no.")]
    public string PollingStationNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select the NA constituency.")]
    [Display(Name = "NA constituency")]
    public int? NaConstituencyId { get; set; }

    [Required(ErrorMessage = "Please select the PA constituency.")]
    [Display(Name = "PA constituency")]
    public int? PaConstituencyId { get; set; }

    [BindNever, ValidateNever]
    public List<LookupItem> NaOptions { get; set; } = [];

    [BindNever, ValidateNever]
    public List<LookupItem> PaOptions { get; set; } = [];
}

/* ---------------------------------------------------------------- Parties */

public sealed class PartyFormViewModel
{
    public int PartyId { get; set; }

    [Required(ErrorMessage = "Please enter the party name.")]
    [StringLength(100, ErrorMessage = "Party name can be at most 100 characters.")]
    [Display(Name = "Party name")]
    public string PartyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the symbol name.")]
    [StringLength(50, ErrorMessage = "Symbol can be at most 50 characters.")]
    [Display(Name = "Election symbol")]
    public string Symbol { get; set; } = string.Empty;

    public bool IsEdit => PartyId > 0;
}

public sealed record PartyListItem(int PartyId, string PartyName, string Symbol, int CandidateCount);

/* ---------------------------------------------------------------- Candidates */

public sealed class CandidateFormViewModel
{
    public int CandidateId { get; set; }

    public int ElectionId { get; set; }

    [BindNever, ValidateNever]
    public string ElectionTitle { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public ConstituencyType RequiredType { get; set; }

    [Required(ErrorMessage = "Please select the constituency.")]
    [Display(Name = "Constituency")]
    public int? ConstituencyId { get; set; }

    [Display(Name = "Party (leave empty for an independent)")]
    public int? PartyId { get; set; }

    [Required(ErrorMessage = "Please enter the candidate's name.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Name must be 3 to 100 characters.")]
    [Display(Name = "Candidate name")]
    public string FullName { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public List<LookupItem> Constituencies { get; set; } = [];

    [BindNever, ValidateNever]
    public List<LookupItem> Parties { get; set; } = [];

    public bool IsEdit => CandidateId > 0;
}

public sealed record CandidateListItem(
    int CandidateId,
    string FullName,
    string PartyName,
    string? Symbol,
    string ConstituencyCode,
    string CityName,
    int ElectionId,
    string ElectionTitle,
    ElectionStatus ElectionStatus,
    ReviewStatus ScrutinyStatus);

public sealed class CandidateIndexViewModel
{
    public int? ElectionId { get; set; }
    public ReviewStatus? Status { get; set; }
    public List<LookupItem> Elections { get; set; } = [];
    public string? SelectedElectionTitle { get; set; }
    public bool SelectedElectionIsEditable { get; set; }
    public List<CandidateListItem> Candidates { get; set; } = [];
}
