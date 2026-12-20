using System.Reflection;
using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Common.Localization;

namespace SciFiLarpNetwork.Backend.Tests.Host;

/// <summary>
/// Every error code the API declares is also the key of a text. The web client shows these same texts, so no refusal a
/// player can get falls back to a general message (WEBFORM-34).
/// </summary>
public sealed class ErrorCodeTextsTests
{
    private static readonly LocalizationCatalog Catalog = new();

    public static TheoryData<string> Codes() =>
    [
        .. typeof(ApiErrorCodes).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("Errors", StringComparison.Ordinal) || type == typeof(ApiErrorCodes))
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Where(value => value.StartsWith("errors.", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal)
    ];

    [Theory]
    [MemberData(nameof(Codes))]
    public void CodeHasAnEnglishAndAnItalianText(string code) =>
        Assert.Equal((true, true), (Catalog.TryGetText(code, "en", out _), Catalog.TryGetText(code, "it", out _)));
}
