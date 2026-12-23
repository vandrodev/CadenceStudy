using CadenceStudy.Api.Domain.Providers;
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

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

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
    dbContext.Database.EnsureCreated();
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseCors(angularCorsPolicy);

app.Run();
