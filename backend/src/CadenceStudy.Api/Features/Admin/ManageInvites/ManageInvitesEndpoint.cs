using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.ManageInvites;

public sealed record CreateInviteRequest(string Email);

public sealed record InviteItem(
    Guid Id,
    string NormalizedEmail,
    string Status,
    Guid? InvitedByUserId,
    Guid? AcceptedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? RevokedAt);

public enum CreateInviteStatus { Created, Conflict, InvalidEmail }
public enum RevokeInviteStatus { Revoked, NotFound, AlreadyAccepted, AlreadyRevoked }

public sealed class ManageInvitesHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<InviteItem>> ListAsync(CancellationToken cancellationToken)
    {
        var invites = (await dbContext.BetaInvites
            .AsNoTracking()
            .ToListAsync(cancellationToken))
            .OrderByDescending(i => i.CreatedAt)
            .ToList();

        return invites.Select(ToItem).ToList();
    }

    public async Task<(CreateInviteStatus Status, InviteItem? Invite)> CreateAsync(
        Guid adminUserId,
        string email,
        CancellationToken cancellationToken)
    {
        var normalized = UserProvisioningService.NormalizeEmail(email);
        if (string.IsNullOrEmpty(normalized) ||
            normalized.Length > BetaInvite.MaxEmailLength ||
            !normalized.Contains('@', StringComparison.Ordinal))
        {
            return (CreateInviteStatus.InvalidEmail, null);
        }

        var activeExists = await dbContext.BetaInvites
            .AnyAsync(
                i => i.NormalizedEmail == normalized &&
                     (i.Status == InviteStatus.Pending || i.Status == InviteStatus.Accepted),
                cancellationToken);

        if (activeExists)
        {
            return (CreateInviteStatus.Conflict, null);
        }

        var now = timeProvider.GetUtcNow();
        var invite = new BetaInvite
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = normalized,
            Status = InviteStatus.Pending,
            InvitedByUserId = adminUserId,
            CreatedAt = now
        };

        dbContext.BetaInvites.Add(invite);
        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            AdminAuditActions.InviteCreated,
            "BetaInvite",
            invite.Id.ToString(),
            new { status = invite.Status.ToString() },
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return (CreateInviteStatus.Created, ToItem(invite));
    }

    public async Task<RevokeInviteStatus> RevokeAsync(
        Guid adminUserId,
        Guid inviteId,
        CancellationToken cancellationToken)
    {
        var invite = await dbContext.BetaInvites.SingleOrDefaultAsync(i => i.Id == inviteId, cancellationToken);
        if (invite is null)
        {
            return RevokeInviteStatus.NotFound;
        }

        if (invite.Status == InviteStatus.Accepted)
        {
            return RevokeInviteStatus.AlreadyAccepted;
        }

        if (invite.Status == InviteStatus.Revoked)
        {
            return RevokeInviteStatus.AlreadyRevoked;
        }

        var now = timeProvider.GetUtcNow();
        invite.Status = InviteStatus.Revoked;
        invite.RevokedAt = now;

        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            AdminAuditActions.InviteRevoked,
            "BetaInvite",
            invite.Id.ToString(),
            new { status = invite.Status.ToString() },
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return RevokeInviteStatus.Revoked;
    }

    private static InviteItem ToItem(BetaInvite i) => new(
        i.Id,
        i.NormalizedEmail,
        i.Status.ToString(),
        i.InvitedByUserId,
        i.AcceptedByUserId,
        i.CreatedAt,
        i.AcceptedAt,
        i.RevokedAt);
}

public static class ManageInvitesEndpoint
{
    public static IEndpointRouteBuilder MapManageInvites(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/invites", async (
            ManageInvitesHandler handler,
            CancellationToken cancellationToken) =>
            Results.Ok(await handler.ListAsync(cancellationToken)))
        .RequireAuthorization()
        .WithName("AdminListInvites")
        .WithTags("Admin")
        .Produces<IReadOnlyList<InviteItem>>(StatusCodes.Status200OK);

        app.MapPost("/api/admin/invites", async (
            [FromBody] CreateInviteRequest request,
            CurrentUserAccessor currentUserAccessor,
            ManageInvitesHandler handler,
            CancellationToken cancellationToken) =>
        {
            var admin = currentUserAccessor.GetRequiredUser();
            var (status, invite) = await handler.CreateAsync(admin.Id, request.Email, cancellationToken);
            return status switch
            {
                CreateInviteStatus.InvalidEmail => Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["email"] = ["A valid email address is required."]
                }),
                CreateInviteStatus.Conflict => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Invite already exists",
                    detail: "An active invite already exists for this email address."),
                _ => Results.Created($"/api/admin/invites/{invite!.Id}", invite)
            };
        })
        .RequireAuthorization()
        .WithName("AdminCreateInvite")
        .WithTags("Admin")
        .Produces<InviteItem>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status409Conflict);

        app.MapDelete("/api/admin/invites/{inviteId:guid}", async (
            Guid inviteId,
            CurrentUserAccessor currentUserAccessor,
            ManageInvitesHandler handler,
            CancellationToken cancellationToken) =>
        {
            var admin = currentUserAccessor.GetRequiredUser();
            var status = await handler.RevokeAsync(admin.Id, inviteId, cancellationToken);
            return status switch
            {
                RevokeInviteStatus.NotFound => Results.NotFound(),
                RevokeInviteStatus.AlreadyAccepted => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Cannot revoke accepted invite",
                    detail: "Accepted invites cannot be revoked; block the user account instead."),
                _ => Results.NoContent()
            };
        })
        .RequireAuthorization()
        .WithName("AdminRevokeInvite")
        .WithTags("Admin")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }
}
