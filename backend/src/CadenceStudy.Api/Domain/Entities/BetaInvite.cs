namespace CadenceStudy.Api.Domain.Entities;

public class BetaInvite
{
    public const int MaxEmailLength = 320;

    public Guid Id { get; set; }
    public string NormalizedEmail { get; set; } = string.Empty;
    public InviteStatus Status { get; set; } = InviteStatus.Pending;
    public Guid? InvitedByUserId { get; set; }
    public Guid? AcceptedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
