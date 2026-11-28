using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class AccountTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private readonly AuthService authService = new();
    private readonly UserService userService = new();

    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    [Fact]
    [Trait("TestId", "A1")]
    public async Task A1_LoginSucceedsWithCorrectEmailAndPassword()
    {
        var cred = TestConfig.GetAccount(Role.Administrator);
        var result = await authService.LoginAsync(cred.Email, cred.Password);

        Assert.True(result.Success);
        Assert.NotNull(Session.CurrentUser);
        Assert.Equal(Role.Administrator, Session.CurrentUser!.Role);
    }

    [Fact]
    [Trait("TestId", "A2")]
    public async Task A2_LoginWorksWithDifferentEmailCase()
    {
        var cred = TestConfig.GetAccount(Role.FleetManager);
        var mixedCase = cred.Email.ToUpperInvariant();

        var result = await authService.LoginAsync(mixedCase, cred.Password);

        Assert.True(result.Success);
        Assert.Equal(Role.FleetManager, Session.CurrentUser?.Role);
    }

    [Fact]
    [Trait("TestId", "A3")]
    [Trait("TestId", "A4")]
    public async Task A3_A4_WrongPasswordAndUnknownEmailGiveSameGenericFailure()
    {
        var cred = TestConfig.GetAccount(Role.Dispatcher);

        var wrongPass = await authService.LoginAsync(cred.Email, "WrongPassword123");
        SessionHelper.Clear();
        var unknownEmail = await authService.LoginAsync("nonexistent.user@fleetlink.local", "AnyPass123");

        Assert.False(wrongPass.Success);
        Assert.False(unknownEmail.Success);
        Assert.Equal("Invalid email or password", wrongPass.ErrorMessage);
        Assert.Equal(wrongPass.ErrorMessage, unknownEmail.ErrorMessage);
        Assert.Null(Session.CurrentUser);
    }

    [Fact(Skip = "Manual-only: 5-attempt 30-second lockout timer is implemented in LoginForm UI.")]
    [Trait("TestId", "A5")]
    public void A5_FiveFailedAttemptsLockForThirtySeconds_ManualOnly()
    {
    }

    [Fact]
    [Trait("TestId", "A6")]
    public async Task A6_DeactivatedUserCannotLogIn()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var users = await userService.GetUsersAsync("disp.br2@test.com", null, null, includeInactive: true);
        var target = Assert.Single(users);
        await userService.SetActiveAsync(target.UserId, false);
        SessionHelper.Clear();

        var result = await authService.LoginAsync("disp.br2@test.com", "Test@1234");

        Assert.False(result.Success);
        Assert.Contains("deactivated", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Null(Session.CurrentUser);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("user@localhost")]
    [InlineData("")]
    [Trait("TestId", "A7")]
    public async Task A7_InvalidEmailFormatRejected(string invalidEmail)
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            userService.CreateAsync(new UserRequest(
                invalidEmail,
                "Test User",
                Role.Dispatcher,
                fixture.Br1Id,
                "Valid1234",
                "Valid1234")));
    }

    [Fact]
    [Trait("TestId", "A8")]
    public async Task A8_DuplicateEmailDifferentCaseRejected()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            userService.CreateAsync(new UserRequest(
                "DISP.BR2@TEST.COM",
                "Duplicate User",
                Role.Dispatcher,
                fixture.Br2Id,
                "Valid1234",
                "Valid1234")));
    }

    [Theory]
    [InlineData("short1A")]
    [InlineData("onlyletters")]
    [InlineData("12345678")]
    [Trait("TestId", "A9")]
    public async Task A9_WeakPasswordRejected(string weakPassword)
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            userService.CreateAsync(new UserRequest(
                "weakpass@test.com",
                "Weak Pass",
                Role.Dispatcher,
                fixture.Br1Id,
                weakPassword,
                weakPassword)));
    }

    [Fact]
    [Trait("TestId", "A10")]
    public async Task A10_EmailCannotBeChangedOnEdit()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var target = Assert.Single(await userService.GetUsersAsync("disp.br2@test.com", null, null, true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            userService.UpdateAsync(target.UserId, new UserRequest(
                "changed.email@test.com",
                target.FullName,
                target.Role,
                target.BranchId,
                null,
                null)));

        Assert.Contains("Email cannot be changed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "A11")]
    public async Task A11_AdminCannotDeactivateSelf()
    {
        var admin = await SessionHelper.LoginAsAsync(Role.Administrator);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            userService.SetActiveAsync(admin.UserId, false));

        Assert.Contains("own account", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "A12")]
    public async Task A12_AdminCannotChangeOwnRole()
    {
        var admin = await SessionHelper.LoginAsAsync(Role.Administrator);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            userService.UpdateAsync(admin.UserId, new UserRequest(
                admin.Email,
                admin.FullName,
                Role.FleetManager,
                admin.BranchId,
                null,
                null)));

        Assert.Contains("own role", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("TestId", "A13")]
    public async Task A13_AdminBCanDeactivateAdminAWhileBStaysActive()
    {
        var adminA = await SessionHelper.LoginAsAsync(Role.Administrator);
        var adminBId = await userService.CreateAsync(new UserRequest(
            "admin.b@test.com",
            "Admin B",
            Role.Administrator,
            null,
            "AdminB123",
            "AdminB123"));

        await SessionHelper.LoginAsAsync("admin.b@test.com", "AdminB123");
        await userService.SetActiveAsync(adminA.UserId, false);

        await using var db = DbContextFactory.Create();
        var reloadedA = await db.UserAccounts.SingleAsync(u => u.UserId == adminA.UserId);
        var reloadedB = await db.UserAccounts.SingleAsync(u => u.UserId == adminBId);
        Assert.False(reloadedA.IsActive);
        Assert.True(reloadedB.IsActive);
    }

    [Fact]
    [Trait("TestId", "A14")]
    public async Task A14_PasswordResetWorksAndNewPasswordLogsIn()
    {
        await SessionHelper.LoginAsAsync(Role.Administrator);
        var target = Assert.Single(await userService.GetUsersAsync("disp.br2@test.com", null, null, true));

        await userService.ResetPasswordAsync(target.UserId, "NewPass123", "NewPass123");
        SessionHelper.Clear();

        var oldLogin = await authService.LoginAsync("disp.br2@test.com", "Test@1234");
        Assert.False(oldLogin.Success);

        var newLogin = await authService.LoginAsync("disp.br2@test.com", "NewPass123");
        Assert.True(newLogin.Success);
        Assert.Equal(target.UserId, newLogin.User?.UserId);
    }
}
