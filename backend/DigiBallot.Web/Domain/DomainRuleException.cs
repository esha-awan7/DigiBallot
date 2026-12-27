namespace DigiBallot.Web.Domain;

/// <summary>
/// Thrown by an entity when a business rule forbids a state change
/// (for example closing an election that is still Upcoming).
/// Services catch it and turn the message into a friendly error for the user.
/// </summary>
public sealed class DomainRuleException(string message) : InvalidOperationException(message);
