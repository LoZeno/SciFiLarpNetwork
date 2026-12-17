using Microsoft.AspNetCore.Diagnostics;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api;

public sealed class ApiExceptionHandler(
    ILogger<ApiExceptionHandler> logger,
    IApiErrorResponseFactory responseFactory) : IExceptionHandler
{
    private static readonly Action<ILogger, string, Exception?> ResponseAlreadyStartedLog =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(1, nameof(ResponseAlreadyStartedLog)),
            "An API exception occurred after the response started. TraceId: {TraceId}.");

    private static readonly Action<ILogger, string, string, Exception?> ApiRequestFailedLog =
        LoggerMessage.Define<string, string>(
            LogLevel.Information,
            new EventId(2, nameof(ApiRequestFailedLog)),
            "API request failed with {ErrorCode}. TraceId: {TraceId}.");

    private static readonly Action<ILogger, string, Exception?> UnhandledExceptionLog =
        LoggerMessage.Define<string>(
            LogLevel.Error,
            new EventId(3, nameof(UnhandledExceptionLog)),
            "An unhandled API exception occurred. TraceId: {TraceId}.");

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
        {
            ResponseAlreadyStartedLog(logger, httpContext.TraceIdentifier, exception);
            return false;
        }

        var (statusCode, code, messageKey, errors) = exception is ApiException apiException
            ? (apiException.StatusCode, apiException.Code, apiException.MessageKey, apiException.Errors)
            : (StatusCodes.Status500InternalServerError,
                ApiErrorCodes.InternalServerError,
                ApiErrorCodes.InternalServerError,
                (IReadOnlyDictionary<string, IReadOnlyList<string>>?)null);

        if (exception is ApiException)
        {
            ApiRequestFailedLog(logger, code, httpContext.TraceIdentifier, null);
        }
        else
        {
            UnhandledExceptionLog(logger, httpContext.TraceIdentifier, exception);
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = SirenMediaTypes.Json;
        var response = responseFactory.Create(httpContext, statusCode, code, messageKey, errors,
            (exception as ApiException)?.AffectedEntries);
        await SirenJson.SerializeAsync(httpContext.Response.Body, response, cancellationToken);

        return true;
    }
}
