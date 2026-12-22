using System.Text.Json;
using JasperFx.Events;
using Microsoft.AspNetCore.Http;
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

    private static string? Code(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var json = JsonDocument.Parse(context.Response.Body);
        return json.RootElement.GetProperty("properties").GetProperty("code").GetString();
    }
}
