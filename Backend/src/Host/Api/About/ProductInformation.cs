using System.Reflection;

namespace SciFiLarpNetwork.Backend.Api.About;

/// <summary>
/// The product information the build stamps on the server assembly from <c>Directory.Build.props</c>, and nothing
/// about the machine it runs on.
/// </summary>
internal sealed record ProductInformation(
    string ProductName,
    string Version,
    string Copyright,
    string License,
    string RepositoryUrl)
{
    private const int ShortCommitLength = 7;

    public static ProductInformation Server { get; } = Of(typeof(ProductInformation).Assembly);

    private static ProductInformation Of(Assembly assembly) =>
        new(
            assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? string.Empty,
            ShortVersion(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty),
            assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty,
            Metadata(assembly, "License"),
            Metadata(assembly, "RepositoryUrl"));

    /// <summary>The SDK appends the full commit after <c>+</c>; the short form is the one Git and the web client show.</summary>
    private static string ShortVersion(string informationalVersion)
    {
        var parts = informationalVersion.Split('+', 2);
        return parts.Length == 1 || parts[1].Length <= ShortCommitLength
            ? informationalVersion
            : $"{parts[0]}+{parts[1][..ShortCommitLength]}";
    }

    private static string Metadata(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == key)?.Value ?? string.Empty;
}
