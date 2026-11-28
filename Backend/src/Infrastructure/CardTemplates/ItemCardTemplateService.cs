using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardTemplates;

internal sealed class ItemCardTemplateService(CardTemplateStore store, IItemCardRenderer renderer)
    : IItemCardTemplateService
{
    private static readonly CardTemplateKind Kind = CardTemplateKind.Item;

    public Task<CardTemplateSummary> GetTemplateAsync(CancellationToken cancellationToken = default) =>
        store.GetTemplateAsync(Kind, cancellationToken);

    public Task<byte[]> GetSourceAsync(CancellationToken cancellationToken = default) =>
        store.GetSourceAsync(Kind, cancellationToken);

    public Task<CardTemplateResult> UploadAsync(long expectedVersion, byte[] templateSource, ItemCardDocument sample,
        CancellationToken cancellationToken = default) =>
        store.UploadAsync(Kind, expectedVersion, templateSource, Render(sample), cancellationToken);

    public Task<CardTemplateResult> ResetAsync(long expectedVersion, CancellationToken cancellationToken = default) =>
        store.ResetAsync(Kind, expectedVersion, cancellationToken);

    public Task<CardTemplatePreview> PreviewAsync(byte[] templateSource, ItemCardDocument sample,
        CancellationToken cancellationToken = default) =>
        CardTemplateStore.PreviewAsync(templateSource, Render(sample), cancellationToken);

    private Func<byte[], CancellationToken, Task<byte[]>> Render(ItemCardDocument sample) =>
        (source, cancellationToken) => renderer.RenderAsync(sample, source, cancellationToken);
}
