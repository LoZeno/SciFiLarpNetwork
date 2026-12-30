using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

/// <summary>The two Siren actions of everything a player encrypts in place: asking for a helper, and confirming.</summary>
internal sealed class EncryptionActions(IApplicationText text)
{
    private const string JsonType = "application/json";

    /// <param name="itemName">What is encrypted, as the action names call it.</param>
    /// <param name="href">The address of what is encrypted.</param>
    public SirenAction[] For(string itemName, string href) =>
    [
        new SirenAction
        {
            Name = $"request-{itemName}-encryption",
            Href = $"{href}/encryption-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.encrypt")
        },
        new SirenAction
        {
            Name = $"encrypt-{itemName}",
            Href = $"{href}/encryption",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.confirm"),
            Fields =
            [
                new SirenField { Name = "requestId", Type = "hidden" },
                new SirenField { Name = "encryptionRequestId", Type = "hidden" },
                new SirenField { Name = "version", Type = "hidden" },
                new SirenField { Name = "levelBefore", Type = "hidden" },
                new SirenField { Name = "levelAfter", Type = "hidden" }
            ]
        }
    ];
}
