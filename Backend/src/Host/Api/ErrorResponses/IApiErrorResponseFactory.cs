using Microsoft.AspNetCore.Mvc.ModelBinding;
using SciFiLarpNetwork.Backend.Application.Players.Refusals;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.ErrorResponses;

public interface IApiErrorResponseFactory
{
    SirenEntity<ApiErrorProperties> Create(
        HttpContext context,
        int statusCode,
        string code,
        string messageKey,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? errors = null,
        IReadOnlyList<AffectedEntry>? affectedEntries = null,
        IReadOnlyList<string>? messageArguments = null);

    SirenEntity<ApiErrorProperties> CreateFromModelState(
        HttpContext context,
        ModelStateDictionary modelState);
}
