using FinalProjectFleetLink.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public sealed record AuthResult(
    bool Success,
    string? ErrorMessage = null,
    LoggedInUser? User = null);

public sealed class AuthService
{
    public async Task<AuthResult> LoginAsync(string? email, string? password)
    {
        var normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(password))
        {
            return new AuthResult(false, "Enter your email and password.");
        }

        await using var db = DbContextFactory.Create();
        var user = await db.UserAccounts
            .Include(account => account.Branch)
            .SingleOrDefaultAsync(account => account.Email.ToLower() == normalizedEmail);

        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
        {
            return new AuthResult(false, "Invalid email or password");
        }

        if (!user.IsActive)
        {
            return new AuthResult(false, "This account is deactivated");
        }

        Session.Login(user, password);
        return new AuthResult(true, User: Session.CurrentUser);
    }
}
