using SciFiLarpNetwork.Backend.Api.Computers;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Encryption;

/// <summary>Builds the Siren representations of an encryption request for its owner (WEBFORM-22).</summary>
internal sealed class EncryptionRequestResources(IApplicationText text, string pathBase)
{
    public string RequestPath(Guid encryptionRequestId) =>
        $"{pathBase}/api/v1/device/encryption-requests/{encryptionRequestId:D}";

    public SirenEntity<EncryptionRequestProperties> Request(EncryptionRequest request) =>
        new()
        {
            Class = ["encryption-request"],
            Properties = new EncryptionRequestProperties(request.EncryptionRequestId, request.Code, request.ItemKind,
                request.State, request.SecondsLeft, request.Level, request.OwnLevel, request.Comparison),
            Links = [new SirenLink { Rel = ["self"], Href = RequestPath(request.EncryptionRequestId) }],
            Actions =
            [
                new SirenAction
                {
                    Name = "cancel-encryption-request",
                    Href = RequestPath(request.EncryptionRequestId),
                    Method = "DELETE",
                    Type = "application/json",
                    Title = text.GetLocalizedText("common.close")
                },
                .. request.OwnLevel is null
                    ? Array.Empty<SirenAction>()
                    : [new ComputerResources(text, pathBase).ApproveAction(request.EncryptionRequestId, "encryption.approveMyself")]
            ]
        };
}
