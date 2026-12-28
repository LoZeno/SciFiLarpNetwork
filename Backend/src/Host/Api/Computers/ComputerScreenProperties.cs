namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <param name="RequestCodeLength">How many characters a request code has.</param>
/// <param name="MaximumDatapadCodeLength">The most characters a datapad's code has: its QR code is longer than any access
/// code.</param>
public sealed record ComputerScreenProperties(int RequestCodeLength, int MaximumDatapadCodeLength);
