using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SciFiLarpNetwork.Backend.Api;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Tests.Host;

public sealed class ApiExceptionHandlerTests
{
    [Fact]
    public async Task LockThatWaitedTooLongAsksToSaveAgain()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var handler = new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance,
            new ApiErrorResponseFactory(new ApplicationText()));

        await handler.TryHandleAsync(context, LockTimeout(), TestContext.Current.CancellationToken);

        Assert.Equal((StatusCodes.Status409Conflict, "errors.concurrentChange"),
            (context.Response.StatusCode, Code(context)));
    }

    [Fact]
    public async Task LockThatWaitedTooLongIsLoggedAsAWarningWithTheException()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var logger = new RecordingLogger();
        var locked = LockTimeout();
        var handler = new ApiExceptionHandler(logger, new ApiErrorResponseFactory(new ApplicationText()));

        await handler.TryHandleAsync(context, locked, TestContext.Current.CancellationToken);

        Assert.Equal([(LogLevel.Warning, locked)], logger.Entries);
    }

    private sealed class RecordingLogger : ILogger<ApiExceptionHandler>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception));
    }

    [Fact]
    public async Task OtherFailureOfTheSessionIsAnInternalError()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var handler = new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance,
            new ApiErrorResponseFactory(new ApplicationText()));

        await handler.TryHandleAsync(context, new InvalidOperationException("The session cannot be used.",
            new PostgresException("canceling statement due to statement timeout", "ERROR", "ERROR",
                PostgresErrorCodes.QueryCanceled)), TestContext.Current.CancellationToken);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
    }

    /// <summary>
    /// PostgreSQL's <c>55P03</c>, which Marten wraps in its own exception when a statement of a session's transaction
    /// waited too long for a lock.
    /// </summary>
    private static InvalidOperationException LockTimeout() =>
        new("The session cannot be used.", new PostgresException("canceling statement due to lock timeout", "ERROR",
            "ERROR", PostgresErrorCodes.LockNotAvailable));

    private static string? Code(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var json = JsonDocument.Parse(context.Response.Body);
        return json.RootElement.GetProperty("properties").GetProperty("code").GetString();
    }
}
