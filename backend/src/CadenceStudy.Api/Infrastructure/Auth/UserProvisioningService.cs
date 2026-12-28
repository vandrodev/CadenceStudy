using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Infrastructure.Auth;

public static class AuthErrorCodes
{
    public const string InviteRequired = "invite_required";
    public const string EmailUnverified = "email_unverified";
    public const string AccountBlocked = "account_blocked";
    public const string AuthFailed = "auth_failed";
}

public sealed record OidcIdentityInput(
    string Issuer,
    string Subject,
    string Email,
    bool EmailVerified,
    string DisplayName);

public sealed record UserProvisioningResult(bool Succeeded, User? User, string? ErrorCode)
{
    public static UserProvisioningResult Success(User user) => new(true, user, null);
    public static UserProvisioningResult Fail(string errorCode) => new(false, null, errorCode);
}

public sealed class UserProvisioningService(
    AppDbContext dbContext,
    IOptions<AuthOptions> authOptions,
    TimeProvider timeProvider)
{
    public async Task<UserProvisioningResult> ProvisionOrUpdateAsync(
        OidcIdentityInput identity,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identity.Issuer) ||
            string.IsNullOrWhiteSpace(identity.Subject) ||
            string.IsNullOrWhiteSpace(identity.Email))
        {
            return UserProvisioningResult.Fail(AuthErrorCodes.AuthFailed);
        }

        if (!identity.EmailVerified)
        {
            return UserProvisioningResult.Fail(AuthErrorCodes.EmailUnverified);
        }

        var normalizedEmail = NormalizeEmail(identity.Email);
        var issuer = identity.Issuer.Trim();
        var subject = identity.Subject.Trim();
        var displayName = string.IsNullOrWhiteSpace(identity.DisplayName)
            ? normalizedEmail
            : identity.DisplayName.Trim();

        if (displayName.Length > User.MaxDisplayNameLength)
        {
            displayName = displayName[..User.MaxDisplayNameLength];
        }

        var now = timeProvider.GetUtcNow();

        var existingUser = await dbContext.Users
            .SingleOrDefaultAsync(
                u => u.OidcIssuer == issuer && u.OidcSubject == subject,
                cancellationToken);

        if (existingUser is not null)
        {
            if (existingUser.IsBlocked)
            {
                return UserProvisioningResult.Fail(AuthErrorCodes.AccountBlocked);
            }

            if (!string.Equals(existingUser.Email, normalizedEmail, StringComparison.Ordinal))
            {
                existingUser.Email = normalizedEmail;
            }

            existingUser.EmailVerified = true;
            existingUser.DisplayName = displayName;
            existingUser.LastLoginAt = now;

            await dbContext.SaveChangesAsync(cancellationToken);
            return UserProvisioningResult.Success(existingUser);
        }

        var initialAdminEmail = NormalizeEmail(authOptions.Value.InitialAdminEmail);
        var isInitialAdmin = !string.IsNullOrEmpty(initialAdminEmail) &&
                             string.Equals(normalizedEmail, initialAdminEmail, StringComparison.Ordinal);

        BetaInvite? pendingInvite = null;
        if (!isInitialAdmin)
        {
            pendingInvite = await dbContext.BetaInvites
                .SingleOrDefaultAsync(
                    i => i.NormalizedEmail == normalizedEmail &&
                         (i.Status == InviteStatus.Pending || i.Status == InviteStatus.Accepted),
                    cancellationToken);

            if (pendingInvite is null)
            {
                return UserProvisioningResult.Fail(AuthErrorCodes.InviteRequired);
            }
        }

        var newUser = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = issuer,
            OidcSubject = subject,
            Email = normalizedEmail,
            EmailVerified = true,
            DisplayName = displayName,
            Role = isInitialAdmin ? UserRole.Admin : UserRole.Learner,
            IsBlocked = false,
            SessionVersion = 1,
            CreatedAt = now,
            LastLoginAt = now
        };

        dbContext.Users.Add(newUser);

        if (pendingInvite is not null && pendingInvite.Status == InviteStatus.Pending)
        {
            pendingInvite.Status = InviteStatus.Accepted;
            pendingInvite.AcceptedByUserId = newUser.Id;
            pendingInvite.AcceptedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return UserProvisioningResult.Success(newUser);
    }

    public static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
}
