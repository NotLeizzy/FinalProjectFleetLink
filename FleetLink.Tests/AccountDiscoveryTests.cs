using FinalProjectFleetLink.Models;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class AccountDiscoveryTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.FleetManager)]
    [InlineData(Role.Dispatcher)]
    [InlineData(Role.MaintenanceOfficer)]
    [InlineData(Role.FuelFinanceClerk)]
    public async Task RealAccounts_CanLoginWithConfiguredPasswords(Role role)
    {
        var user = await SessionHelper.LoginAsAsync(role);
        Assert.Equal(role, user.Role);
    }
}
