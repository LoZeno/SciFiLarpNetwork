namespace SciFiLarpNetwork.Backend.Api.About;

/// <param name="Version">The release version, followed by <c>+</c> and the 7-character commit when the build knew it.</param>
/// <param name="License">The SPDX licence expression.</param>
public sealed record AboutProperties(string ProductName, string Version, string Copyright, string License);
