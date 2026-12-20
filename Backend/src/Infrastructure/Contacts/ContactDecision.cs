using SciFiLarpNetwork.Backend.Application.Contacts;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

/// <summary>What a contact command does with the current contacts.</summary>
/// <param name="Saved">The command's result; <see langword="null"/> when it is refused.</param>
/// <param name="Change">The event to append; <see langword="null"/> when nothing changes.</param>
internal sealed record ContactDecision(ContactOutcome Outcome, SavedContact? Saved, object? Change)
{
    public static ContactDecision Refused(ContactOutcome outcome) => new(outcome, null, null);

    public static ContactDecision Unchanged(SavedContact saved) => new(ContactOutcome.Succeeded, saved, null);

    public static ContactDecision Changed(SavedContact saved, object change) => new(ContactOutcome.Succeeded, saved, change);
}
