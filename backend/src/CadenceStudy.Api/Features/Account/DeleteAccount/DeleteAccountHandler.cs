using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Account.DeleteAccount;

public sealed class DeleteAccountHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<bool> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return false;
        }

        // Revoke the user's Accepted invite (and clear AcceptedByUserId) so re-entry requires a new invite.
        await dbContext.BetaInvites
            .Where(i => i.AcceptedByUserId == userId && i.Status == InviteStatus.Accepted)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(i => i.Status, InviteStatus.Revoked)
                    .SetProperty(i => i.AcceptedByUserId, (Guid?)null)
                    .SetProperty(i => i.RevokedAt, now),
                cancellationToken);

        await dbContext.BetaInvites
            .Where(i => i.InvitedByUserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(i => i.InvitedByUserId, (Guid?)null),
                cancellationToken);

        // Detach aggregate governance/cost records without retaining PII or study content.
        await dbContext.AiUsageLogs
            .Where(l => l.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(l => l.UserId, (Guid?)null),
                cancellationToken);

        await dbContext.AdminAuditLogs
            .Where(l => l.AdminUserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(l => l.AdminUserId, (Guid?)null),
                cancellationToken);

        await dbContext.SystemSettings
            .Where(s => s.UpdatedByUserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(s => s.UpdatedByUserId, (Guid?)null),
                cancellationToken);

        // Delete user (cascades QuizSessions and QuizAttempts; StudyPlans will also cascade once UserId is added).
        dbContext.Users.Remove(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
