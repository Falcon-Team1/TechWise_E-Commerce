using Microsoft.Extensions.DependencyInjection;
using TechWise.Application;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Abstractions.Persistence;
using TechWise.Application.Persistence;
using TechWise.Infrastructure;

namespace TechWise.Api.Tests;

public sealed class PersistenceOptionsTests
{
    [Fact]
    public void Defaults_ToNoProvider()
    {
        var options = new PersistenceOptions();

        Assert.Equal(PersistenceOptions.None, options.Provider);
        Assert.Null(options.ConnectionString);
        Assert.False(options.IsProviderSelected);
        Assert.Empty(options.Validate());
    }

    [Fact]
    public void ConnectionString_WithoutProvider_IsRejected()
    {
        var errors = new PersistenceOptions
        {
            Provider = PersistenceOptions.None,
            ConnectionString = "Server=sentinel;Database=sentinel"
        }.Validate();

        var error = Assert.Single(errors);
        Assert.Contains("ConnectionString", error);
        Assert.DoesNotContain("sentinel", error);
    }

    [Fact]
    public void Provider_WithoutConnectionString_IsRejected()
    {
        var errors = new PersistenceOptions { Provider = "unregistered-provider" }.Validate();

        var error = Assert.Single(errors);
        Assert.Contains("ConnectionString", error);
        Assert.Contains("unregistered-provider", error);
    }

    [Fact]
    public void Provider_WithConnectionString_IsValid()
    {
        var options = new PersistenceOptions
        {
            Provider = "unregistered-provider",
            ConnectionString = "Server=sentinel"
        };

        Assert.True(options.IsProviderSelected);
        Assert.Empty(options.Validate());
    }

    [Fact]
    public void ToString_DoesNotLeakTheConnectionString()
    {
        var options = new PersistenceOptions
        {
            Provider = "unregistered-provider",
            ConnectionString = "Password=top-secret-sentinel"
        };

        Assert.DoesNotContain("top-secret-sentinel", options.ToString());
    }

    [Fact]
    public void Composition_RejectsProviderWithoutRegisteredAdapter()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddInfrastructure(new PersistenceOptions
            {
                Provider = "unregistered-provider",
                ConnectionString = "Server=sentinel"
            }));

        Assert.Contains("unregistered-provider", exception.Message);
        Assert.Contains("no persistence adapter is registered", exception.Message);
        Assert.Contains(PersistenceOptions.SqlServer, exception.Message);
        Assert.DoesNotContain("sentinel", exception.Message);
    }

    [Fact]
    public void Composition_RejectsSecretWhileNoProviderIsSelected()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddInfrastructure(new PersistenceOptions { ConnectionString = "Password=sentinel" }));

        Assert.Contains("ConnectionString", exception.Message);
        Assert.DoesNotContain("sentinel", exception.Message);
    }

    [Fact]
    public void Composition_RegistersUnconfiguredBoundaries()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(new PersistenceOptions());

        using var provider = services.BuildServiceProvider();

        Assert.False(provider.GetRequiredService<IPersistenceReadinessProbe>().Check().IsConfigured);
        Assert.False(provider.GetRequiredService<IIdentityReadinessProbe>().Check().IsConfigured);
        Assert.NotNull(provider.GetRequiredService<IAuditRecorder>());
        Assert.Null(provider.GetRequiredService<ICurrentUserAccessor>().GetCurrentUser());
    }
}
