using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.DatapadReaders;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>
/// <b>Encrypt a datapad</b> on the Computer screen (SPEC-67), for characters with Access Cybersecurity. It never gives the
/// text of a file. The encryption is fiction: only a level is saved.
/// </summary>
[ApiController]
[Route("api/v1/device/computer/datapads-to-encrypt")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.AccessCybersecurity)]
public sealed class ComputerDatapadEncryptionController(
    IDatapadReaderService datapads,
    IDatapadEncryptionService encryption,
    IApplicationText text) : ControllerBase
{
    private ComputerResources Resources => new(text, Request.PathBase);

    private DatapadReader Reader
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new DatapadReader(current.Session.SessionId, current.Session.CharacterId, current.Network.NetworkId,
                current.Device.DeviceId);
        }
    }

    [HttpPost]
    public async Task<ActionResult<SirenEntity<HackedDatapadProperties>>> Open(
        [FromBody] DatapadOpenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await datapads.OpenAsync(Reader, request.AccessCode, cancellationToken);
        await AccessCodeGuessing.RecordAsync(HttpContext, result.RetryAfter, cancellationToken);
        return result.Value is { } opened
            ? Created(Resources.DatapadToEncryptPath(opened.OpeningId), Resources.DatapadToEncrypt(opened))
            : Refused(result.Outcome);
    }

    [HttpGet("{openingId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<HackedDatapadProperties>>> GetOpened(
        Guid openingId,
        CancellationToken cancellationToken)
    {
        var result = await datapads.GetOpenedAsync(Reader, openingId, cancellationToken);
        return result.Value is { } opened ? Ok(Resources.DatapadToEncrypt(opened)) : Refused(result.Outcome);
    }

    /// <summary>The levels the character can choose for the datapad itself, or for a folder or file in it.</summary>
    [HttpGet("{openingId:guid}/items/{itemId:guid}/levels")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<DatapadEncryptionLevelsProperties>>> GetLevels(
        Guid openingId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var result = await encryption.GetLevelsAsync(Reader, openingId, itemId, cancellationToken);
        return result.Value is { } levels ? Ok(Resources.EncryptionLevels(levels)) : Refused(result.Outcome);
    }

    /// <summary>
    /// Starts the game, or goes on with the one already started for the item as it is. The time counts from its start.
    /// </summary>
    [HttpPost("{openingId:guid}/items/{itemId:guid}/encryption-start")]
    public async Task<ActionResult<SirenEntity<DatapadEncryptionLevelsProperties>>> Start(
        Guid openingId,
        Guid itemId,
        [FromBody] DatapadEncryptionStartRequest request,
        CancellationToken cancellationToken)
    {
        var result = await encryption.StartAsync(Reader, openingId, itemId, request.Version,
            TimeSpan.FromSeconds(request.PlayedSeconds), cancellationToken);
        return result.Value is { } levels ? Ok(Resources.EncryptionLevels(levels)) : Refused(result.Outcome);
    }

    [HttpPost("{openingId:guid}/items/{itemId:guid}/encryption")]
    public async Task<ActionResult<SirenEntity<EncryptedDatapadItemProperties>>> Encrypt(
        Guid openingId,
        Guid itemId,
        [FromBody] DatapadEncryptionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await encryption.EncryptAsync(Reader,
            new DatapadEncryption(request.RequestId, openingId, itemId, request.Level, request.Version), cancellationToken);
        return result.Value is { } encrypted ? Ok(Resources.Encrypted(openingId, encrypted)) : Refused(result.Outcome);
    }

    private ObjectResult Refused(DatapadReaderOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, DatapadReaderErrors.ToApiException(outcome));
}
