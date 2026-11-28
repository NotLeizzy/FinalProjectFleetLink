using FinalProjectFleetLink.Models;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class SmokeTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Fact]
    [Trait("TestId", "SMOKE")]
    public async Task ResetAndSeedIsIdempotent_AllRolesCanLogin()
    {
        // Run ResetAndSeed twice to prove idempotency
        await fixture.ResetAndSeedAsync();
        await fixture.ResetAndSeedAsync();

        // Log in as each of the five real accounts
        var roles = new[]
        {
            Role.Administrator,
            Role.FleetManager,
            Role.Dispatcher,
            Role.MaintenanceOfficer,
            Role.FuelFinanceClerk
        };

        foreach (var role in roles)
        {
            var user = await SessionHelper.LoginAsAsync(role);
            Assert.Equal(role, user.Role);
        }
    }
}
