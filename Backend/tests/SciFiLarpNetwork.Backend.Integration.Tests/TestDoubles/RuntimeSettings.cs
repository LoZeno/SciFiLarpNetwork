using Microsoft.Extensions.Configuration;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>
/// The last configuration source of the shared test host, so a test can change a setting while the host runs instead
/// of starting a second host on the same database. Only code that reads its setting when used sees the change.
/// </summary>
public sealed class RuntimeSettings : ConfigurationProvider, IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    public void Change(string key, string value)
    {
        Data[key] = value;
        OnReload();
    }

    public void Clear()
    {
        if (Data.Count == 0)
        {
            return;
        }

        Data.Clear();
        OnReload();
    }
}
