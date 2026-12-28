using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>
/// Wraps the registered <see cref="IPlugCardRenderer"/>, so a test that needs only the printed codes can skip Typst. A
/// printed code is never stored, so without this the code has to be read back from a rendered PDF.
/// </summary>
public sealed class RecordingPlugCardRenderer
{
    private static readonly byte[] NoPdf = "%PDF-not-rendered"u8.ToArray();

    private volatile bool rendering = true;
    private IReadOnlyList<PlugCard> recorded = [];

    public void Decorate(IServiceCollection services)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IPlugCardRenderer));
        services.Remove(registered);
        services.AddSingleton<IPlugCardRenderer>(provider => new Recorder(
            (IPlugCardRenderer)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), this));
    }

    /// <summary>Runs <paramref name="print"/> without Typst and returns the cards it asked to render.</summary>
    public async Task<IReadOnlyList<PlugCard>> CardsWithoutRenderingAsync(Func<Task> print)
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

    private sealed class Recorder(IPlugCardRenderer inner, RecordingPlugCardRenderer owner) : IPlugCardRenderer
    {
        public Task<byte[]> RenderAsync(PlugCardDocument document, byte[] templateSource,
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
