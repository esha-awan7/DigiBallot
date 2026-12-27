using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M4 (part 1): political parties.</summary>
public interface IPartyService
{
    Task<List<PartyListItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PartyFormViewModel?> GetAsync(int partyId, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveAsync(PartyFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteAsync(int partyId, CancellationToken cancellationToken = default);
    Task<List<LookupItem>> GetLookupAsync(CancellationToken cancellationToken = default);
}
