namespace SciFiLarpNetwork.Backend.Api.DatapadReaders;

/// <param name="MaximumCodeLength">The most characters a code has: a QR code is longer than any access code.</param>
public sealed record DatapadReaderProperties(int MaximumCodeLength);
