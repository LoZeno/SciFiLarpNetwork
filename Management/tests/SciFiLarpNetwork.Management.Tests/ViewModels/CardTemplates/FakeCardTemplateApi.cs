using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;

/// <summary>In-memory templates of every card kind, that answer with the same Siren shape as the backend.</summary>
internal sealed class FakeCardTemplateApi : IManagementApiClient
{
    public const string TemplatesHref = "/api/v1/card-templates";
    public const string TemplateHref = TemplatesHref + "/character";
    public static readonly byte[] PreviewPdf = "%PDF-preview"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool CanWrite { get; init; } = true;

    /// <summary>The templates in the order the API lists them: character, item, ingredient, substance, datapad, access, then plug cards.</summary>
    public IReadOnlyList<FakeCardTemplate> Templates { get; } =
    [
        new("character", "Character cards", "default character template"u8.ToArray()),
        new("item", "Item cards", "default item template"u8.ToArray()),
        new("ingredient", "Ingredient cards", "default ingredient template"u8.ToArray()),
        new("substance", "Substance cards", "default substance template"u8.ToArray()),
        new("datapad", "Datapad cards", "default datapad template"u8.ToArray()),
        new("access", "Access cards", "default access template"u8.ToArray()),
        new("plug", "Hacking plug cards", "default plug template"u8.ToArray())
    ];

    /// <summary>Every submission or action download, with the kind of template it was sent to.</summary>
    public List<(string Kind, Submission Submission)> Requests { get; } = [];

    public IEnumerable<Submission> Submissions => Requests.Select(request => request.Submission);

    /// <summary>One-shot failures for the next submission or download of the named action on any template.</summary>
    public Dictionary<string, Exception> Failures { get; } = [];

    public FakeCardTemplate Template(string kind) => Templates.Single(template => template.Kind == kind);

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default)
    {
        if (href == TemplatesHref)
        {
            return Task.FromResult(new SirenEntity
            {
                Class = ["card-template-collection"],
                Properties = Json(new { title = "Card templates", description = "" }),
                Entities = [.. Templates.Select(template => new SirenSubEntity { Rel = ["item"], Href = template.Href, Properties = Properties(template) })]
            });
        }

        if (Templates.SingleOrDefault(template => template.Href == href) is { } found)
        {
            found.Loads++;
            return Task.FromResult(Entity(found));
        }

        return Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));
    }

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Templates.SingleOrDefault(template => $"{template.Href}/source" == href) is { } found && mediaType == "text/plain"
            ? Task.FromResult(found.Source)
            : Task.FromException<byte[]>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType, string locale,
        CancellationToken cancellationToken = default)
    {
        Requests.Add((KindOf(action), new Submission(action.Name, body.GetRawText())));
        return Failures.Remove(action.Name, out var failure)
            ? Task.FromException<byte[]>(failure)
            : Task.FromResult(PreviewPdf);
    }

    public Task<SirenEntity> SubmitActionAsync(string apiBaseUrl, SirenAction action, JsonElement? body, string locale,
        CancellationToken cancellationToken = default)
    {
        var template = Template(KindOf(action));
        Requests.Add((template.Kind, new Submission(action.Name, body?.GetRawText())));
        if (Failures.Remove(action.Name, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        template.Version++;
        template.IsDefault = action.Name == "reset-card-template";
        template.UploadedBy = template.IsDefault ? null : "local-admin";
        template.UploadedAtUtc = template.IsDefault ? null : new DateTimeOffset(2026, 11, 20, 10, 30, 0, TimeSpan.Zero);
        return Task.FromResult(Entity(template));
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.CardTemplates], Href = TemplatesHref, Title = "Card templates" }]));

    private string KindOf(SirenAction action) =>
        Templates.Single(template => action.Href == template.Href || action.Href.StartsWith($"{template.Href}/", StringComparison.Ordinal)).Kind;

    private SirenEntity Entity(FakeCardTemplate template)
    {
        List<SirenAction> actions =
        [
            Action("upload-card-template", template.Href, "PUT"),
            Action("preview-card-template", $"{template.Href}/preview", "POST")
        ];
        if (!template.IsDefault)
        {
            actions.Add(Action("reset-card-template", $"{template.Href}/reset", "POST"));
        }

        return new SirenEntity
        {
            Class = ["card-template"],
            Properties = Properties(template),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = template.Href },
                new SirenLink { Rel = [SirenRelations.TemplateSource], Href = $"{template.Href}/source", Type = "text/plain" }
            ],
            Actions = CanWrite ? actions : null
        };
    }

    private static JsonElement Properties(FakeCardTemplate template) =>
        Json(new
        {
            kind = template.Kind,
            title = template.Title,
            isDefault = template.IsDefault,
            uploadedBy = template.UploadedBy,
            uploadedAtUtc = template.UploadedAtUtc,
            version = template.Version
        });

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

/// <summary>One kind's template state in <see cref="FakeCardTemplateApi"/>.</summary>
internal sealed class FakeCardTemplate(string kind, string title, byte[] source)
{
    public string Kind { get; } = kind;

    public string Title { get; } = title;

    public string Href => $"{FakeCardTemplateApi.TemplatesHref}/{Kind}";

    public byte[] Source { get; } = source;

    public bool IsDefault { get; set; } = true;

    public string? UploadedBy { get; set; }

    public DateTimeOffset? UploadedAtUtc { get; set; }

    public long Version { get; set; }

    public int Loads { get; set; }
}
