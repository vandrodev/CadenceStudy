using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<StudyPlan> StudyPlans => Set<StudyPlan>();
    public DbSet<StudyTopic> StudyTopics => Set<StudyTopic>();
    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
