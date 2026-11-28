using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;

namespace FleetLink.Tests;

public static class SessionHelper
{
    public static async Task<LoggedInUser> LoginAsAsync(string email, string password)
    {
        TestConfig.EnsureInitialized();
        Session.Logout();
        var auth = new AuthService();
        var result = await auth.LoginAsync(email, password);
        if (!result.Success || result.User is null)
        {
            throw new InvalidOperationException($"Login failed for {email}: {result.ErrorMessage}");
        }
        return result.User;
    }

    public static async Task<LoggedInUser> LoginAsAsync(Role role)
    {
        var cred = TestConfig.GetAccount(role);
        return await LoginAsAsync(cred.Email, cred.Password);
    }

    public static void Clear() => Session.Logout();
}
