using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

/// <param name="Code">What a helper types or scans on the Computer screen.</param>
/// <param name="SecondsLeft">The rest of its time by the server's clock; 0 once it is over.</param>
/// <param name="Level">The level the helper gave; <see langword="null"/> until it is approved.</param>
/// <param name="OwnLevel">The level the owner would give, when they may approve the request themselves.</param>
/// <param name="Comparison">What the approved level does to the folder or file; <see langword="null"/> for a message.</param>
public sealed record EncryptionRequestProperties(
    Guid EncryptionRequestId,
    string Code,
    EncryptedItemKind ItemKind,
    EncryptionRequestState State,
    int SecondsLeft,
    int? Level,
    int? OwnLevel,
    EncryptionComparison? Comparison);
