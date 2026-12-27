using System.ComponentModel.DataAnnotations;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Models;

public sealed class ElectionFormViewModel : IValidatableObject
{
    public int ElectionId { get; set; }

    [Required(ErrorMessage = "Please enter a title.")]
    [StringLength(150, MinimumLength = 5, ErrorMessage = "Title must be 5 to 150 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select the election type.")]
    [Display(Name = "Election type")]
    public ElectionType? Type { get; set; }

    [Required(ErrorMessage = "Please enter the start date and time.")]
    [DataType(DataType.DateTime)]
    [Display(Name = "Starts (Pakistan time)")]
    public DateTime? StartDate { get; set; }

    [Required(ErrorMessage = "Please enter the end date and time.")]
    [DataType(DataType.DateTime)]
    [Display(Name = "Ends (Pakistan time)")]
    public DateTime? EndDate { get; set; }

    public bool IsEdit => ElectionId > 0;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate.HasValue && EndDate.HasValue && EndDate.Value <= StartDate.Value)
        {
            yield return new ValidationResult("The end must be after the start.", [nameof(EndDate)]);
        }
    }
}

public sealed record ElectionListItem(
    int ElectionId,
    string Title,
    ElectionType Type,
    DateTime StartDate,
    DateTime EndDate,
    ElectionStatus Status,
    int CandidateCount,
    int ApprovedCandidateCount,
    int EligibleCount,
    int VotesCast);

public sealed class ElectionDetailsViewModel
{
    public ElectionListItem Election { get; set; } = null!;
    public ConstituencyType RequiredType { get; set; }
    public int PendingCandidateCount { get; set; }
    public int RejectedCandidateCount { get; set; }
    public int ConstituenciesContested { get; set; }
    public bool IsEditable => Election.Status == ElectionStatus.Upcoming;
    public decimal TurnoutSoFar => Election.EligibleCount == 0 ? 0 : Math.Round(100m * Election.VotesCast / Election.EligibleCount, 2);
}

public sealed record EligibleVoterItem(int VoterId, string FullName, string SampleCnic, string? ConstituencyCode, bool HasVoted);

public sealed class EligibilityViewModel
{
    public int ElectionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public ElectionStatus Status { get; set; }
    public string? Search { get; set; }
    public int ApprovedNotEligibleCount { get; set; }
    public PagedList<EligibleVoterItem> Voters { get; set; } = new([], 1, PagedList<EligibleVoterItem>.DefaultPageSize, 0);
    public bool CanChange => Status != ElectionStatus.Closed;
}
