using System.Buffers.Binary;
using Marten;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using SciFiLarpNetwork.Backend.Application.EventSourcing;
using SciFiLarpNetwork.Backend.Infrastructure;

namespace SciFiLarpNetwork.Backend.Tests.Infrastructure;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void DocumentStoreIsRegisteredAsSingleton()
    {
        using var provider = CreateProvider();

        var documentStore = provider.GetRequiredService<IDocumentStore>();
        var secondResolution = provider.GetRequiredService<IDocumentStore>();

        Assert.Same(documentStore, secondResolution);
    }

    [Fact]
    public void DefaultEventActorContextIsSystemOriginated()
    {
        using var provider = CreateProvider();

        var actorContext = provider.GetRequiredService<IEventActorContext>();

        Assert.Equal(
            new { RequiresAuthenticatedActor = false, ActorId = (string?)null },
            new { actorContext.RequiresAuthenticatedActor, actorContext.ActorId });
    }

    /// <remarks>The integration tests hash at a lower strength, so they would not notice a weaker one here. A stored hash
    /// holds its iteration count in the four bytes after the format and the algorithm.</remarks>
    [Fact]
    public void PasswordsAreHashedWithAHundredThousandIterations()
    {
        using var provider = CreateProvider();

        var hash = provider.GetRequiredService<IPasswordHasher<object>>().HashPassword(new object(), "local-password-1");

        Assert.Equal(100_000u, BinaryPrimitives.ReadUInt32BigEndian(Convert.FromBase64String(hash).AsSpan(5, 4)));
    }

    private static ServiceProvider CreateProvider()
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:EventStore"] = // NOSONAR S2068: local throwaway test database default
                "Host=localhost;Port=5432;Database=scifilarnetwork_tests;Username=postgres;Password=postgres"
        };
        var services = new ServiceCollection();
        services.AddEventStore(configuration, new HostingEnvironment { EnvironmentName = Environments.Development });
        return services.BuildServiceProvider();
    }
}
