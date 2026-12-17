using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

/// <summary>Counts password checks, around the registered <see cref="IPasswordHasher{TUser}"/>.</summary>
public sealed class CountingPasswordHasher
{
    private int verifications;

    public int Verifications => Volatile.Read(ref verifications);

    public void Decorate(IServiceCollection services)
    {
        var registered = services.Last(descriptor => descriptor.ServiceType == typeof(IPasswordHasher<object>));
        services.Remove(registered);
        services.AddSingleton<IPasswordHasher<object>>(provider => new Counter(
            (IPasswordHasher<object>)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), this));
    }

    private sealed class Counter(IPasswordHasher<object> inner, CountingPasswordHasher counts) : IPasswordHasher<object>
    {
        public string HashPassword(object user, string password) => inner.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(object user, string hashedPassword, string providedPassword)
        {
            Interlocked.Increment(ref counts.verifications);
            return inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
