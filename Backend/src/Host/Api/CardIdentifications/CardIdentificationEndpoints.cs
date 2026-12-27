using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.CardIdentifications;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardIdentifications;

/// <summary>
/// Answers the requests of one identification screen. The character and the session come from the character session only,
/// and the result is sent only after the wait.
/// </summary>
internal sealed class CardIdentificationEndpoints(
    ICardIdentificationService identifications,
    IApplicationText text,
    HttpContext context,
    IdentifiableCardKind cards)
{
    private CardIdentificationResources Resources => new(text, context.Request.PathBase, cards);

    private CharacterSession Session => context.Features.GetRequiredFeature<CurrentCharacterSession>().Session;

    private IdentifyingCharacter Character => new(Session.SessionId, Session.CharacterId);

    public OkObjectResult GetScreen() => new(Resources.Screen());

    public async Task<ActionResult<SirenEntity<CardIdentificationProperties>>> StartAsync(
        CardIdentificationStartRequest request, CancellationToken cancellationToken)
    {
        var answer = await identifications.StartAsync(
            Character, cards.Kind, request.RequestId, request.Code, cancellationToken);
        if (answer.RetryAfter is { } retryAfter)
        {
            await RecordTooManyStartsAsync(retryAfter, cancellationToken);
        }

        return answer.Identification is { } started
            ? new CreatedResult(Resources.IdentificationPath(started.IdentificationId), Resources.Identification(started))
            : Refused(answer.Outcome);
    }

    public async Task<ActionResult<SirenEntity<CardIdentificationProperties>>> GetAsync(
        Guid identificationId, CancellationToken cancellationToken)
    {
        var answer = await identifications.GetAsync(Character, cards.Kind, identificationId, cancellationToken);
        return answer.Identification is { } identification
            ? new OkObjectResult(Resources.Identification(identification))
            : Refused(answer.Outcome);
    }

    public async Task<IActionResult> StopAsync(Guid identificationId, CancellationToken cancellationToken)
    {
        await identifications.StopAsync(Character, cards.Kind, identificationId, cancellationToken);
        return new NoContentResult();
    }

    /// <summary>Names the character in the warning, so game masters can tell who sends so many starts.</summary>
    private ValueTask RecordTooManyStartsAsync(TimeSpan retryAfter, CancellationToken cancellationToken)
    {
        var source = $"character \"{Session.Name}\" ({Session.CharacterId}) at {RateLimitRejections.ClientAddress(context)}";
        return RateLimitRejections.RecordAsync(context, CharacterStartLimit.Window, retryAfter,
            "card identification", Session.CharacterId.ToString("D"), _ => Task.FromResult(source), cancellationToken);
    }

    private ObjectResult Refused(CardIdentificationOutcome outcome) =>
        DeviceErrorResults.Create(context, CardIdentificationErrors.ToApiException(outcome, cards.WrongKindCode));
}
