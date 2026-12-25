using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>Everything an ingredient card or a substance card can print about one copy of a substance.</summary>
/// <param name="QrCode">The copy's QR code, or a sample code for a preview.</param>
/// <param name="IsArchived">Whether the substance is archived; reprints of archived substances are allowed.</param>
public sealed record SubstanceCard(
    string SubstanceType,
    string Name,
    SubstanceRole Role,
    string QrCode,
    SubstanceUseMode UseMode,
    string? Description,
    string? Effect,
    int Efficacy,
    DateOnly? ExpiresOn,
    bool IsArchived);
