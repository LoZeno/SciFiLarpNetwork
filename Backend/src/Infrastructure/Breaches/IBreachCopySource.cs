using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A feature whose content a hacker can copy to a datapad. There is one for each kind.</summary>
public interface IBreachCopySource
{
    HackingTarget Kind { get; }

    /// <returns>The title and text to copy; <see langword="null"/> when the source is not open in the breach.</returns>
    /// <remarks>The text must follow the datapad file body rules, with only media still in the library.</remarks>
    Task<BreachCopy?> FindAsync(IQuerySession session, OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken);
}
