using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;

/// <summary>A character action like the ones later screens add, so the session check is tested apart from its first user.</summary>
[ApiController]
[Route("api/v1/contract-test/character-action")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
public sealed class CharacterSessionProbeController : ControllerBase
{
    [HttpPost]
    [RequireCharacterSession]
    public ActionResult<SirenEntity<CharacterSession>> Act() =>
        Ok(new SirenEntity<CharacterSession>
        {
            Class = ["character-action"],
            Properties = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session
        });

    [HttpPost("skilled")]
    [RequireGameFlag(SampleCharacterFeatures.RequiredFlag)]
    [RequireCharacterSession]
    public ActionResult<SirenEntity<CharacterSession>> ActWithASkill() => Act();
}
