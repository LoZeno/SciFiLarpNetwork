using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Turns a device error into a Siren error result instead of an exception. The exception handler clears the response
/// headers, so a response that must also clear or renew the device cookie returns the error as a result.
/// </summary>
internal static class DeviceErrorResults
{
    public static ObjectResult Create(HttpContext context, ApiException error) =>
        new(context.RequestServices.GetRequiredService<IApiErrorResponseFactory>()
            .Create(context, error.StatusCode, error.Code, error.MessageKey, error.Errors,
                messageArguments: error.MessageArguments))
        {
            StatusCode = error.StatusCode,
            ContentTypes = { SirenMediaTypes.Json }
        };
}
