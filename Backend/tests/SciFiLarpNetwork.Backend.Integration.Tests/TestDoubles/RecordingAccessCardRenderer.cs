using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.AccessCards;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>
/// Wraps the registered <see cref="IAccessCardRenderer"/>, so a test that needs only the printed access codes can skip
/// Typst. A printed code is never stored, so without this the code has to be read back from a rendered PDF.
/// </summary>
public sealed class RecordingAccessCardRenderer
{
    private static readonly byte[] NoPdf = "%PDF-not-rendered"u8.ToArray();

    private volatile bool rendering = true;
    private IReadOnlyList<AccessCard> recorded = [];

    public void Decorate(IServiceCollection services)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IAccessCardRenderer));
        services.Remove(registered);
        services.AddSingleton<IAccessCardRenderer>(provider => new Recorder(
            (IAccessCardRenderer)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), this));
    }

    /// <summary>Runs <paramref name="print"/> without Typst and returns the cards it asked to render.</summary>
    public async Task<IReadOnlyList<AccessCard>> CardsWithoutRenderingAsync(Func<Task> print)
    {
        recorded = [];
        rendering = false;
        try
        {
            await print();
        }
        finally
        {
            rendering = true;
        }

        return recorded;
    }

    private sealed class Recorder(IAccessCardRenderer inner, RecordingAccessCardRenderer owner) : IAccessCardRenderer
    {
        public Task<byte[]> RenderAsync(AccessCardDocument document, byte[] templateSource,
            CancellationToken cancellationToken = default)
        {
            if (owner.rendering)
            {
                return inner.RenderAsync(document, templateSource, cancellationToken);
            }

            owner.recorded = document.Cards;
            return Task.FromResult(NoPdf);
        }
    }
}
