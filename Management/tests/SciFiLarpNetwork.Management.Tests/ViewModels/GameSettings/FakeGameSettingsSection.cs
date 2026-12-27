using System.Text.Json.Nodes;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

/// <summary>One section's stored values in <see cref="FakeGameSettingsApi"/>.</summary>
internal sealed class FakeGameSettingsSection(string path, string titleKey, JsonObject defaults, JsonObject? limits = null)
{
    public string Href { get; } = $"{FakeGameSettingsApi.SettingsHref}/{path}";

    public string TitleKey { get; } = titleKey;

    public JsonObject Defaults { get; } = defaults;

    public JsonObject? Limits { get; } = limits;

    public JsonObject Values { get; private set; } = defaults.DeepClone().AsObject();

    public long Version { get; private set; }

    public void Save(JsonObject values)
    {
        Values = values;
        Version++;
    }

    /// <summary>What another administrator does: one changed setting, saved.</summary>
    public void ChangeElsewhere(string setting, JsonNode value)
    {
        var values = Values.DeepClone().AsObject();
        values[setting] = value;
        Save(values);
    }
}
