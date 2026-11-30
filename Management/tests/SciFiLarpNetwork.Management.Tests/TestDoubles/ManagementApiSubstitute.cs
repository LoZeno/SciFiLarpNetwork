using NSubstitute;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

internal static class ManagementApiSubstitute
{
    /// <summary>
    /// Creates a substitute whose file members fail, so a test that reaches them by mistake fails instead of
    /// silently receiving an empty file.
    /// </summary>
    public static IManagementApiClient Create()
    {
        var api = Substitute.For<IManagementApiClient>();
        api.DownloadActionAsync(default!, default!, default, default!, default!)
            .ReturnsForAnyArgs(Task.FromException<byte[]>(new NotSupportedException("This substitute prints no files.")));
        api.GetFileAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromException<byte[]>(new NotSupportedException("This substitute serves no files.")));
        return api;
    }
}
