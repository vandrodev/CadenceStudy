using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.StudyPlans.DeleteStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;
using CadenceStudy.Api.Features.StudyPlans.UpdateStudyPlan;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class StudyPlansOwnerIsolationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public StudyPlansOwnerIsolationTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero));

        using var context = new AppDbContext(_options);
        context.Database.Migrate();
    }

    [Fact]
    public async Task OwnerIsolation_OtherUserCannotReadUpdateOrDeletePlan()
    {
        var owner = await SeedUserAsync("owner@example.com");
        var other = await SeedUserAsync("other@example.com");
        var (planId, c1Id, _) = await SeedPlanWithTwoConceptsAsync(owner.Id);

        await using var context = new AppDbContext(_options);
        var listHandler = new ListStudyPlansHandler(context, _timeProvider);
        var getHandler = new GetStudyPlanHandler(context);
        var updateHandler = new UpdateStudyPlanHandler(context, getHandler, _timeProvider);
        var deleteHandler = new DeleteStudyPlanHandler(context);

        Assert.Empty((await listHandler.HandleAsync(other.Id)).Items);
        Assert.Single((await listHandler.HandleAsync(owner.Id)).Items);

        Assert.Null(await getHandler.HandleAsync(other.Id, planId, CancellationToken.None));
        Assert.NotNull(await getHandler.HandleAsync(owner.Id, planId, CancellationToken.None));

        var updateResult = await updateHandler.HandleAsync(
            other.Id,
            planId,
            new UpdateStudyPlanRequest("Hijacked", "Goal", 30, [new UpdateStudyConceptRequest(c1Id, "C1", "Desc", 1, 15, [])]),
            CancellationToken.None);
        Assert.Equal(UpdateStudyPlanStatus.NotFound, updateResult.Status);

        Assert.False(await deleteHandler.HandleAsync(other.Id, planId, CancellationToken.None));
        Assert.True(await deleteHandler.HandleAsync(owner.Id, planId, CancellationToken.None));
        Assert.Empty(await context.StudyConcepts.ToListAsync());
    }

    [Fact]
    public async Task UpdateStudyPlan_PreservesRetainedConceptProgressAndLesson()
    {
        var owner = await SeedUserAsync("learner@example.com");
        var (planId, c1Id, c2Id) = await SeedPlanWithTwoConceptsAsync(owner.Id);

        await using (var setup = new AppDbContext(_options))
        {
            var c1 = await setup.StudyConcepts.SingleAsync(c => c.Id == c1Id);
            c1.MasteryProbability = 0.92;
            c1.Repetitions = 3;
            c1.IntervalDays = 14;
            c1.EaseFactor = 2.65;
            c1.NextReviewDate = new DateOnly(2027, 1, 10);
            c1.LastReviewedAt = _timeProvider.GetUtcNow();

            setup.ConceptLessons.Add(new ConceptLesson
            {
                Id = Guid.NewGuid(),
                StudyConceptId = c1Id,
                Version = 2,
                Explanation = "Saved explanation",
                Example = "Saved example",
                CommonMistakes = ["A", "B"],
                Summary = "Saved summary",
                ModelUsed = "gpt-4o-mini",
                GeneratedAt = _timeProvider.GetUtcNow()
            });
            await setup.SaveChangesAsync();
        }

        await using var context = new AppDbContext(_options);
        var getHandler = new GetStudyPlanHandler(context);
        var updateHandler = new UpdateStudyPlanHandler(context, getHandler, _timeProvider);

        var result = await updateHandler.HandleAsync(
            owner.Id,
            planId,
            new UpdateStudyPlanRequest(
                "Updated Plan Title",
                "Updated Goal",
                45,
                [
                    new UpdateStudyConceptRequest(c1Id, "Renamed C1", "Updated desc", 1, 20, []),
                    new UpdateStudyConceptRequest(c2Id, "Concept 2", "Desc 2", 2, 15, [c1Id]),
                    new UpdateStudyConceptRequest(null, "New C3", "Brand new", 3, 15, [c2Id])
                ]),
            CancellationToken.None);

        Assert.Equal(UpdateStudyPlanStatus.Updated, result.Status);
        var plan = result.Plan!;
        Assert.Equal("Updated Plan Title", plan.Title);
        Assert.Equal(45, plan.DailyMinutes);
        Assert.Equal(3, plan.Concepts.Count);

        var c1After = plan.Concepts.Single(c => c.Id == c1Id);
        Assert.Equal("Renamed C1", c1After.Title);
        Assert.Equal(0.92, c1After.MasteryProbability);
        Assert.Equal(3, c1After.Repetitions);
        Assert.Equal(14, c1After.IntervalDays);
        Assert.True(c1After.HasLesson);
        Assert.Equal(2, c1After.LessonVersion);

        var c3After = plan.Concepts.Single(c => c.OrderIndex == 3);
        Assert.Equal(StudyConcept.DefaultInitialMastery, c3After.MasteryProbability);
        Assert.Null(c3After.NextReviewDate);
    }

    [Fact]
    public async Task UpdateStudyPlan_RejectsRemovingReferencedPrerequisite()
    {
        var owner = await SeedUserAsync("dag@example.com");
        var (planId, c1Id, c2Id) = await SeedPlanWithTwoConceptsAsync(owner.Id);

        await using var context = new AppDbContext(_options);
        var handler = new UpdateStudyPlanHandler(context, new GetStudyPlanHandler(context), _timeProvider);

        var result = await handler.HandleAsync(
            owner.Id,
            planId,
            new UpdateStudyPlanRequest(
                "Plan",
                "Goal",
                30,
                [new UpdateStudyConceptRequest(c2Id, "Concept 2", "Still references C1", 1, 15, [c1Id])]),
            CancellationToken.None);

        Assert.Equal(UpdateStudyPlanStatus.ValidationFailed, result.Status);
        Assert.NotNull(result.Errors);
        Assert.True(result.Errors!.ContainsKey("Concepts"));
    }

    [Fact]
    public async Task DeleteUser_CascadesOwnedStudyPlansAndConcepts()
    {
        var owner = await SeedUserAsync("cascade@example.com");
        await SeedPlanWithTwoConceptsAsync(owner.Id);

        await using (var context = new AppDbContext(_options))
        {
            var user = await context.Users.SingleAsync(u => u.Id == owner.Id);
            context.Users.Remove(user);
            await context.SaveChangesAsync();
        }

        await using (var verify = new AppDbContext(_options))
        {
            Assert.Empty(await verify.StudyPlans.ToListAsync());
            Assert.Empty(await verify.StudyConcepts.ToListAsync());
            Assert.Empty(await verify.ConceptPrerequisites.ToListAsync());
        }
    }

    private async Task<User> SeedUserAsync(string email)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = $"sub-{Guid.NewGuid():N}",
            Email = email,
            EmailVerified = true,
            DisplayName = email,
            Role = UserRole.Learner,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<(Guid PlanId, Guid C1Id, Guid C2Id)> SeedPlanWithTwoConceptsAsync(Guid ownerId)
    {
        var now = _timeProvider.GetUtcNow();
        var planId = Guid.NewGuid();
        var c1Id = Guid.NewGuid();
        var c2Id = Guid.NewGuid();

        await using var context = new AppDbContext(_options);
        context.StudyPlans.Add(new StudyPlan
        {
            Id = planId,
            UserId = ownerId,
            Title = "Original Plan",
            Subject = "SQL",
            Goal = "Master joins",
            DailyMinutes = 30,
            SubjectPrompt = "SQL",
            TargetDeadline = DateOnly.FromDateTime(now.UtcDateTime).AddDays(30),
            CreatedAt = now,
            UpdatedAt = now
        });

        context.StudyConcepts.AddRange(
            new StudyConcept
            {
                Id = c1Id,
                StudyPlanId = planId,
                Title = "Concept 1",
                Description = "Desc 1",
                OrderIndex = 1,
                EstimatedMinutes = 15
            },
            new StudyConcept
            {
                Id = c2Id,
                StudyPlanId = planId,
                Title = "Concept 2",
                Description = "Desc 2",
                OrderIndex = 2,
                EstimatedMinutes = 15,
                Prerequisites = [new ConceptPrerequisite { ConceptId = c2Id, PrerequisiteConceptId = c1Id }]
            });

        await context.SaveChangesAsync();
        return (planId, c1Id, c2Id);
    }

    public void Dispose() => _connection.Dispose();
}
