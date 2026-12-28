using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;
using CadenceStudy.Api.Features.Reviews.GetDailyQueue;
using CadenceStudy.Api.Features.Reviews.SubmitReview;
using CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

const string angularCorsPolicy = "AngularFrontend";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=cadencestudy.db";

builder.Services.AddSingleton<SqlitePragmaInterceptor>();
builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
    options.UseSqlite(connectionString)
        .AddInterceptors(serviceProvider.GetRequiredService<SqlitePragmaInterceptor>()));

builder.Services.Configure<AiProviderOptions>(
    builder.Configuration.GetSection(AiProviderOptions.SectionName));

builder.Services.AddHttpClient(OpenAiCompatibleStudyProvider.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

builder.Services.AddScoped<AiRequestContext>();
builder.Services.AddSingleton<MockAiStudyProvider>();
builder.Services.AddScoped<OpenAiCompatibleStudyProvider>();
builder.Services.AddScoped<IAiStudyProvider, RoutingAiStudyProvider>();

builder.Services.AddScoped<CreateStudyPlanHandler>();
builder.Services.AddScoped<ListStudyPlansHandler>();
builder.Services.AddScoped<GetDailyQueueHandler>();
builder.Services.AddScoped<GenerateTopicQuizHandler>();
builder.Services.AddScoped<SubmitReviewHandler>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(angularCorsPolicy, policy =>
    {
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders(
                AiRequestContext.ApiKeyHeader,
                AiRequestContext.BaseUrlHeader,
                AiRequestContext.ModelHeader);
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseCors(angularCorsPolicy);

app.MapCreateStudyPlan();
app.MapListStudyPlans();
app.MapGetDailyQueue();
app.MapGenerateTopicQuiz();
app.MapSubmitReview();

app.Run();
