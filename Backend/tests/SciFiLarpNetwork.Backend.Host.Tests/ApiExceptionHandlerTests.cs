using System.Text.Json;
using JasperFx.Events;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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

        await handler.TryHandleAsync(context, new StreamLockedException([Guid.NewGuid()], null),
            TestContext.Current.CancellationToken);

        Assert.Equal((StatusCodes.Status409Conflict, "errors.concurrentChange"),
            (context.Response.StatusCode, Code(context)));
    }

    [Fact]
    public async Task LockThatWaitedTooLongIsLoggedAsAWarningWithTheException()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var logger = new RecordingLogger();
        var locked = new StreamLockedException([Guid.NewGuid()], null);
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

    private static string? Code(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var json = JsonDocument.Parse(context.Response.Body);
        return json.RootElement.GetProperty("properties").GetProperty("code").GetString();
    }
}
