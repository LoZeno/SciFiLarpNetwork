using SciFiLarpNetwork.Management.Settings;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

internal sealed class NullSettingsStore : IManagementSettingsStore
{
    public ManagementSettings Load() => new();

    public void Save(ManagementSettings settings)
    {
    }
}
