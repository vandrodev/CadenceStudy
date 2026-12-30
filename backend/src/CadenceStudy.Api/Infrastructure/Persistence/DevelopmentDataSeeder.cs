using System.Net;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Auth.DevAuth;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Infrastructure.Persistence;

/// <summary>
/// Development-only idempotent seeder that provisions a local Admin user (when requested by dev-login)
/// and realistic sample data so all authenticated screens can be explored immediately.
/// Never invoked in Production.
/// </summary>
public static class DevelopmentDataSeeder
{
    public const string DevAdminIssuer = "dev-local";
    public const string DevAdminSubject = "dev-admin-local";
    public const string DevAdminEmail = "dev-admin@cadencestudy.local";
    public const string DevAdminDisplayName = "Dev Admin";

    private const string SampleLearnerIssuer = "dev-local";
    private const string SampleLearnerSubject = "sample-learner-maria";
    private const string SampleLearnerEmail = "maria.learner@example.com";
    private const string SampleLearnerDisplayName = "Maria Silva";
    private const string PendingInviteEmail = "new.learner@example.com";

    public static bool ShouldSeedOnGoogleAdminLogin(
        bool isDevelopment,
        bool devLoginConfigured,
        IPAddress? remoteIp,
        UserRole role) =>
        role == UserRole.Admin &&
        DevAuthEndpoints.IsDevLoginEnabledForRequest(isDevelopment, devLoginConfigured, remoteIp);

    public static async Task<User> EnsureDevAdminAndSeedAsync(
        AppDbContext dbContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var admin = await dbContext.Users
            .SingleOrDefaultAsync(
                u => u.OidcIssuer == DevAdminIssuer && u.OidcSubject == DevAdminSubject,
                cancellationToken);

        if (admin is null)
        {
            admin = new User
            {
                Id = Guid.NewGuid(),
                OidcIssuer = DevAdminIssuer,
                OidcSubject = DevAdminSubject,
                Email = DevAdminEmail,
                EmailVerified = true,
                DisplayName = DevAdminDisplayName,
                Role = UserRole.Admin,
                IsBlocked = false,
                SessionVersion = 1,
                CreatedAt = now.AddDays(-7),
                LastLoginAt = now
            };
            dbContext.Users.Add(admin);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            admin.Role = UserRole.Admin;
            admin.IsBlocked = false;
            admin.LastLoginAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await EnsureSampleDataAsync(dbContext, admin.Id, timeProvider, cancellationToken);
        return admin;
    }

    public static async Task EnsureSampleDataAsync(
        AppDbContext dbContext,
        Guid adminUserId,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var changed = false;

        var learner = await dbContext.Users
            .SingleOrDefaultAsync(
                u => u.OidcIssuer == SampleLearnerIssuer && u.OidcSubject == SampleLearnerSubject,
                cancellationToken);

        if (learner is null)
        {
            learner = new User
            {
                Id = Guid.NewGuid(),
                OidcIssuer = SampleLearnerIssuer,
                OidcSubject = SampleLearnerSubject,
                Email = SampleLearnerEmail,
                EmailVerified = true,
                DisplayName = SampleLearnerDisplayName,
                Role = UserRole.Learner,
                IsBlocked = false,
                SessionVersion = 1,
                CreatedAt = now.AddDays(-5),
                LastLoginAt = now.AddHours(-6)
            };
            dbContext.Users.Add(learner);
            changed = true;
        }

        if (!await dbContext.BetaInvites.AnyAsync(i => i.NormalizedEmail == PendingInviteEmail, cancellationToken))
        {
            dbContext.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = PendingInviteEmail,
                Status = InviteStatus.Pending,
                InvitedByUserId = adminUserId,
                CreatedAt = now.AddDays(-2)
            });
            changed = true;
        }

        if (!await dbContext.BetaInvites.AnyAsync(i => i.NormalizedEmail == SampleLearnerEmail, cancellationToken))
        {
            dbContext.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = SampleLearnerEmail,
                Status = InviteStatus.Accepted,
                InvitedByUserId = adminUserId,
                AcceptedByUserId = learner.Id,
                CreatedAt = now.AddDays(-6),
                AcceptedAt = now.AddDays(-5)
            });
            changed = true;
        }

        if (!await dbContext.StudyPlans.AnyAsync(p => p.UserId == adminUserId, cancellationToken))
        {
            var distributedPlanId = Guid.NewGuid();
            var tsPlanId = Guid.NewGuid();

            dbContext.StudyPlans.AddRange(
                new StudyPlan
                {
                    Id = distributedPlanId,
                    UserId = adminUserId,
                    Title = "Distributed Systems Fundamentals",
                    Subject = "Distributed Systems",
                    Goal = "Understand consensus, consistency trade-offs, and reliable message delivery.",
                    DailyMinutes = 30,
                    CreatedAt = now.AddDays(-7),
                    UpdatedAt = now.AddDays(-1)
                },
                new StudyPlan
                {
                    Id = tsPlanId,
                    UserId = adminUserId,
                    Title = "TypeScript Generics",
                    Subject = "TypeScript",
                    Goal = "Master reusable generic functions, constraints, and conditional types.",
                    DailyMinutes = 20,
                    CreatedAt = now.AddDays(-3),
                    UpdatedAt = now.AddDays(-1)
                });

            var capId = Guid.NewGuid();
            var raftId = Guid.NewGuid();
            var idempotencyId = Guid.NewGuid();
            var genericsId = Guid.NewGuid();
            var conditionalId = Guid.NewGuid();

            dbContext.StudyConcepts.AddRange(
                new StudyConcept
                {
                    Id = capId,
                    StudyPlanId = distributedPlanId,
                    Title = "CAP Theorem",
                    Description = "Trade-offs between Consistency, Availability, and Partition Tolerance in distributed stores.",
                    OrderIndex = 1,
                    EstimatedMinutes = 10,
                    MasteryProbability = 0.96,
                    IsMastered = true,
                    MasteredAt = now.AddDays(-3),
                    Repetitions = 3,
                    IntervalDays = 6,
                    EaseFactor = 2.6,
                    NextReviewDate = today,
                    LastReviewedAt = now.AddDays(-6)
                },
                new StudyConcept
                {
                    Id = raftId,
                    StudyPlanId = distributedPlanId,
                    Title = "Raft Consensus",
                    Description = "Leader election, log replication, and safety guarantees across replicated state machines.",
                    OrderIndex = 2,
                    EstimatedMinutes = 12,
                    MasteryProbability = 0.68,
                    IsMastered = false,
                    Repetitions = 1,
                    IntervalDays = 2,
                    EaseFactor = 2.3,
                    NextReviewDate = today,
                    LastReviewedAt = now.AddDays(-2)
                },
                new StudyConcept
                {
                    Id = idempotencyId,
                    StudyPlanId = distributedPlanId,
                    Title = "Idempotency Keys",
                    Description = "Ensuring retries on unreliable networks never apply duplicate side effects.",
                    OrderIndex = 3,
                    EstimatedMinutes = 8,
                    MasteryProbability = StudyConcept.DefaultInitialMastery,
                    IsMastered = false,
                    EaseFactor = StudyConcept.DefaultEaseFactor
                },
                new StudyConcept
                {
                    Id = genericsId,
                    StudyPlanId = tsPlanId,
                    Title = "Generic Functions",
                    Description = "Writing strongly-typed reusable functions with type parameters and constraints.",
                    OrderIndex = 1,
                    EstimatedMinutes = 10,
                    MasteryProbability = StudyConcept.DefaultInitialMastery,
                    IsMastered = false,
                    EaseFactor = StudyConcept.DefaultEaseFactor
                },
                new StudyConcept
                {
                    Id = conditionalId,
                    StudyPlanId = tsPlanId,
                    Title = "Conditional Types",
                    Description = "Selecting output types dynamically using extends checks and infer.",
                    OrderIndex = 2,
                    EstimatedMinutes = 12,
                    MasteryProbability = StudyConcept.DefaultInitialMastery,
                    IsMastered = false,
                    EaseFactor = StudyConcept.DefaultEaseFactor
                });

            dbContext.ConceptPrerequisites.AddRange(
                new ConceptPrerequisite { ConceptId = raftId, PrerequisiteConceptId = capId },
                new ConceptPrerequisite { ConceptId = conditionalId, PrerequisiteConceptId = genericsId });

            dbContext.ConceptLessons.AddRange(
                new ConceptLesson
                {
                    Id = Guid.NewGuid(),
                    StudyConceptId = capId,
                    Version = 1,
                    Explanation = "When a network partition occurs in a distributed data store, the system must choose between returning consistent data (CP) by rejecting some requests, or staying available (AP) by returning potentially stale data.",
                    Example = "A payment ledger usually chooses CP during a split-brain event so two branches cannot both spend the same balance. A social feed cache often chooses AP so users still see recent posts.",
                    CommonMistakes =
                    [
                        "Assuming you can pick only two guarantees even when no network partition exists.",
                        "Confusing high availability with low latency."
                    ],
                    Summary = "Network partitions are inevitable; CAP frames whether you degrade consistency or availability when they happen.",
                    ModelUsed = "seed-sample-v1",
                    GeneratedAt = now.AddDays(-6)
                },
                new ConceptLesson
                {
                    Id = Guid.NewGuid(),
                    StudyConceptId = raftId,
                    Version = 1,
                    Explanation = "Raft splits consensus into leader election and log replication. Nodes elect a single leader per term using randomized timeouts, and the leader commits entries once a majority quorum acknowledges them.",
                    Example = "In a 5-node cluster, a write succeeds after the leader and at least 2 followers persist it (quorum of 3). If the leader crashes, a follower with an up-to-date log wins the next term.",
                    CommonMistakes =
                    [
                        "Using an even number of voting nodes and increasing split-vote ties.",
                        "Allowing stale leaders to serve linearizable reads without a quorum check."
                    ],
                    Summary = "Raft guarantees safety through majority quorums, monotonically increasing terms, and log matching.",
                    ModelUsed = "seed-sample-v1",
                    GeneratedAt = now.AddDays(-2)
                },
                new ConceptLesson
                {
                    Id = Guid.NewGuid(),
                    StudyConceptId = idempotencyId,
                    Version = 1,
                    Explanation = "An idempotency key is a unique client-generated identifier attached to a mutating request. The server stores the result keyed by that ID so retries return the original response instead of repeating the operation.",
                    Example = "POST /payments includes Idempotency-Key: 9b1deb4d-... If the client times out and retries, the API finds the recorded charge and returns the same receipt.",
                    CommonMistakes =
                    [
                        "Generating a new key on each retry instead of reusing the original one.",
                        "Forgetting to scope keys by user or tenant."
                    ],
                    Summary = "Reuse client-generated idempotency keys across retries to turn at-least-once delivery into effectively-once processing.",
                    ModelUsed = "seed-sample-v1",
                    GeneratedAt = now.AddDays(-1)
                });

            changed = true;
        }

        if (!await dbContext.AiUsageLogs.AnyAsync(cancellationToken))
        {
            dbContext.AiUsageLogs.AddRange(
                new AiUsageLog
                {
                    Id = Guid.NewGuid(),
                    UserId = adminUserId,
                    Operation = AiOperationType.GeneratePlan,
                    Model = "mock-study-v1",
                    InputTokens = 420,
                    OutputTokens = 780,
                    EstimatedCostUsd = 0.0012m,
                    Status = AiCallStatus.Completed,
                    UtcDate = today,
                    CreatedAt = now.AddHours(-3),
                    CompletedAt = now.AddHours(-3).AddSeconds(2)
                },
                new AiUsageLog
                {
                    Id = Guid.NewGuid(),
                    UserId = learner.Id,
                    Operation = AiOperationType.GenerateLesson,
                    Model = "mock-study-v1",
                    InputTokens = 650,
                    OutputTokens = 1150,
                    EstimatedCostUsd = 0.0018m,
                    Status = AiCallStatus.Completed,
                    UtcDate = today,
                    CreatedAt = now.AddHours(-1),
                    CompletedAt = now.AddHours(-1).AddSeconds(3)
                });
            changed = true;
        }

        if (!await dbContext.AdminAuditLogs.AnyAsync(cancellationToken))
        {
            dbContext.AdminAuditLogs.AddRange(
                new AdminAuditLog
                {
                    Id = Guid.NewGuid(),
                    AdminUserId = adminUserId,
                    Action = AdminAuditActions.InviteCreated,
                    TargetType = "BetaInvite",
                    TargetId = SampleLearnerEmail,
                    DetailsJson = "{\"source\":\"dev-seed\"}",
                    CreatedAt = now.AddDays(-6)
                },
                new AdminAuditLog
                {
                    Id = Guid.NewGuid(),
                    AdminUserId = adminUserId,
                    Action = AdminAuditActions.InviteCreated,
                    TargetType = "BetaInvite",
                    TargetId = PendingInviteEmail,
                    DetailsJson = "{\"source\":\"dev-seed\"}",
                    CreatedAt = now.AddDays(-2)
                });
            changed = true;
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
