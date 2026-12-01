using SciFiLarpNetwork.Backend.Application.CardTemplates;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;

/// <summary>The template of one card kind, kept by the shared <see cref="CardTemplateStore"/>.</summary>
/// <param name="render">Prints the kind's card data with a template source.</param>
internal sealed class CardTemplateService<TDocument>(
    CardTemplateStore store,
    CardTemplateKind kind,
    Func<TDocument, byte[], CancellationToken, Task<byte[]>> render)
    : ICardTemplateService<TDocument>
{
    public Task<CardTemplateSummary> GetTemplateAsync(CancellationToken cancellationToken = default) =>
        store.GetTemplateAsync(kind, cancellationToken);

    public Task<byte[]> GetSourceAsync(CancellationToken cancellationToken = default) =>
        store.GetSourceAsync(kind, cancellationToken);

    public Task<CardTemplateResult> UploadAsync(long expectedVersion, byte[] templateSource, TDocument sample,
        CancellationToken cancellationToken = default) =>
        store.UploadAsync(kind, expectedVersion, templateSource, Sample(sample), cancellationToken);

    public Task<CardTemplateResult> ResetAsync(long expectedVersion, CancellationToken cancellationToken = default) =>
        store.ResetAsync(kind, expectedVersion, cancellationToken);

    public Task<CardTemplatePreview> PreviewAsync(byte[] templateSource, TDocument sample,
        CancellationToken cancellationToken = default) =>
        CardTemplateStore.PreviewAsync(templateSource, Sample(sample), cancellationToken);

    private Func<byte[], CancellationToken, Task<byte[]>> Sample(TDocument sample) =>
        (source, cancellationToken) => render(sample, source, cancellationToken);
}
