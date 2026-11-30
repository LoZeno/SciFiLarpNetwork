namespace SciFiLarpNetwork.Backend.Application.Substances;

public sealed record SubstanceImage(Guid ImageId, string MediaType, byte[] Content);
