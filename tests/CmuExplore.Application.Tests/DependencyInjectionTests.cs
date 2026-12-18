using Microsoft.Extensions.DependencyInjection;

namespace CmuExplore.Application.Tests;

/// <summary>Smoke test: the Application layer registers and resolves without the API or a database.</summary>
public class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_RegistersTheSystemClock()
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider();

        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }
}
