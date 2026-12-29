using System.Security.Claims;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.Account.DeleteAccount;
using CadenceStudy.Api.Features.Admin.GetUsageSummary;
using CadenceStudy.Api.Features.Admin.ListAuditLogs;
using CadenceStudy.Api.Features.Admin.ListUsers;
using CadenceStudy.Api.Features.Admin.ManageInvites;
using CadenceStudy.Api.Features.Admin.SetAiGenerationStatus;
using CadenceStudy.Api.Features.Admin.SetUserBlockStatus;
using CadenceStudy.Api.Features.Admin.UpdateGlobalLimits;
using CadenceStudy.Api.Features.Admin.UpdateUserLimits;
using CadenceStudy.Api.Features.Auth.DevAuth;
using CadenceStudy.Api.Features.Auth.GetCurrentUser;
using CadenceStudy.Api.Features.Auth.LoginGoogle;
using CadenceStudy.Api.Features.Auth.Logout;
using CadenceStudy.Api.Features.Lessons.GenerateConceptLesson;
using CadenceStudy.Api.Features.Lessons.GetConceptLesson;
using CadenceStudy.Api.Features.Quizzes.CompleteQuizSession;
using CadenceStudy.Api.Features.Quizzes.GenerateConceptQuiz;
using CadenceStudy.Api.Features.Quizzes.SubmitQuizAnswer;
using CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;
using CadenceStudy.Api.Features.Reviews.GetDailyQueue;
using CadenceStudy.Api.Features.Reviews.SubmitReview;
using CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.DeleteStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;
using CadenceStudy.Api.Features.StudyPlans.UpdateStudyPlan;
using CadenceStudy.Api.Features.Today.GetTodayQueue;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Scalar.AspNetCore;

const string angularCorsPolicy = "AngularFrontend";
const long maxRequestBodySizeBytes = 64 * 1024;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestBodySizeBytes;
});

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

builder.Services.Configure<AuthOptions>(
    builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<AiProviderOptions>(
    builder.Configuration.GetSection(AiProviderOptions.SectionName));

var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
var isDevelopment = builder.Environment.IsDevelopment();
var isDevLoginEnabled = isDevelopment && authOptions.DevLoginEnabled;

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = AuthConstants.XsrfHeaderName;
    options.Cookie.Name = "CadenceStudy.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});

var authBuilder = builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = AuthConstants.CookieScheme;
    options.DefaultChallengeScheme = AuthConstants.CookieScheme;
})
.AddCookie(AuthConstants.CookieScheme, options =>
{
    options.Cookie.Name = AuthConstants.SessionCookieName;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(Math.Max(1, authOptions.Session.SlidingExpirationHours));

    options.Events = new CookieAuthenticationEvents
    {
        OnRedirectToLogin = context =>
            ProblemDetailsWriter.WriteAsync(
                context.HttpContext,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Authentication is required."),
        OnRedirectToAccessDenied = context =>
            ProblemDetailsWriter.WriteAsync(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "You do not have permission to access this resource.")
    };
});

if (!string.IsNullOrWhiteSpace(authOptions.Google.ClientId) &&
    !string.IsNullOrWhiteSpace(authOptions.Google.ClientSecret))
{
    authBuilder.AddOpenIdConnect(AuthConstants.GoogleOidcScheme, options =>
    {
        options.Authority = GoogleAuthOptions.DefaultAuthority;
        options.ClientId = authOptions.Google.ClientId;
        options.ClientSecret = authOptions.Google.ClientSecret;
        options.CallbackPath = GoogleAuthOptions.CallbackPath;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.SaveTokens = false;
        options.MapInboundClaims = false;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.Scope.Add("profile");
        options.SignInScheme = AuthConstants.CookieScheme;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        options.Events = new OpenIdConnectEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var issuer = principal?.FindFirst("iss")?.Value ?? GoogleAuthOptions.DefaultAuthority;
                var subject = principal?.FindFirst("sub")?.Value ?? string.Empty;
                var email = principal?.FindFirst("email")?.Value ?? string.Empty;
                var emailVerifiedClaim = principal?.FindFirst("email_verified")?.Value;
                var emailVerified = string.Equals(emailVerifiedClaim, "true", StringComparison.OrdinalIgnoreCase);
                var displayName = principal?.FindFirst("name")?.Value ?? email;

                var provisioning = context.HttpContext.RequestServices.GetRequiredService<UserProvisioningService>();
                var timeProvider = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();

                var result = await provisioning.ProvisionOrUpdateAsync(
                    new OidcIdentityInput(issuer, subject, email, emailVerified, displayName),
                    context.HttpContext.RequestAborted);

                if (!result.Succeeded || result.User is null)
                {
                    var error = result.ErrorCode ?? AuthErrorCodes.AuthFailed;
                    context.Response.Redirect($"/login?error={Uri.EscapeDataString(error)}");
                    context.HandleResponse();
                    return;
                }

                if (isDevLoginEnabled && result.User.Role == UserRole.Admin)
                {
                    var dbContext = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                    await DevelopmentDataSeeder.EnsureSampleDataAsync(
                        dbContext,
                        result.User.Id,
                        timeProvider,
                        context.HttpContext.RequestAborted);
                }

                var issuedAtUnix = timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString();
                var claims = new[]
                {
                    new Claim(AuthConstants.UserIdClaim, result.User.Id.ToString()),
                    new Claim(AuthConstants.SessionVersionClaim, result.User.SessionVersion.ToString()),
                    new Claim(AuthConstants.RoleClaim, result.User.Role.ToString()),
                    new Claim(AuthConstants.IssuedAtUnixClaim, issuedAtUnix)
                };

                var identity = new ClaimsIdentity(claims, AuthConstants.CookieScheme);
                context.Principal = new ClaimsPrincipal(identity);
                if (context.Properties is not null)
                {
                    context.Properties.IsPersistent = true;
                    context.Properties.RedirectUri = ReturnUrlValidator.Sanitize(context.Properties.RedirectUri);
                }
            },
            OnRemoteFailure = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("GoogleOidc");
                logger.LogWarning(
                    "Google OIDC remote authentication failed: {FailureMessage}",
                    context.Failure?.Message ?? "Unknown error");

                context.Response.Redirect($"/login?error={AuthErrorCodes.AuthFailed}");
                context.HandleResponse();
                return Task.CompletedTask;
            }
        };
    });
}

builder.Services.AddAuthorization();
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<UserProvisioningService>();
builder.Services.AddScoped<DeleteAccountHandler>();

builder.Services.AddHttpClient(OpenAiCompatibleStudyProvider.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

builder.Services.AddScoped<AiRequestContext>();
builder.Services.AddSingleton<MockAiStudyProvider>();
builder.Services.AddScoped<OpenAiCompatibleStudyProvider>();
builder.Services.AddScoped<IAiStudyProvider, RoutingAiStudyProvider>();

builder.Services.AddScoped<AiQuotaService>();
builder.Services.AddScoped<CreateStudyPlanHandler>();
builder.Services.AddScoped<ListStudyPlansHandler>();
builder.Services.AddScoped<GetStudyPlanHandler>();
builder.Services.AddScoped<UpdateStudyPlanHandler>();
builder.Services.AddScoped<DeleteStudyPlanHandler>();
builder.Services.AddScoped<GetTodayQueueHandler>();
builder.Services.AddScoped<GetConceptLessonHandler>();
builder.Services.AddScoped<GenerateConceptLessonHandler>();
builder.Services.AddScoped<GenerateConceptQuizHandler>();
builder.Services.AddScoped<SubmitQuizAnswerHandler>();
builder.Services.AddScoped<CompleteQuizSessionHandler>();
builder.Services.AddScoped<GetDailyQueueHandler>();
builder.Services.AddScoped<GenerateTopicQuizHandler>();
builder.Services.AddScoped<SubmitReviewHandler>();
builder.Services.AddScoped<ListUsersHandler>();
builder.Services.AddScoped<SetUserBlockStatusHandler>();
builder.Services.AddScoped<UpdateUserLimitsHandler>();
builder.Services.AddScoped<ManageInvitesHandler>();
builder.Services.AddScoped<GetUsageSummaryHandler>();
builder.Services.AddScoped<UpdateGlobalLimitsHandler>();
builder.Services.AddScoped<SetAiGenerationStatusHandler>();
builder.Services.AddScoped<ListAuditLogsHandler>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? (isDevelopment
        ? ["https://localhost:4200", "http://localhost:4200"]
        : ["https://localhost:4200"]);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    ForwardedHeadersConfigurator.Configure(options, builder.Configuration);
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(angularCorsPolicy, policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowCredentials()
            .AllowAnyMethod()
            .WithHeaders("Content-Type", AuthConstants.XsrfHeaderName);
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(angularCorsPolicy);
app.UseMiddleware<ForbiddenAiOverrideMiddleware>();
app.UseAuthentication();
app.UseMiddleware<SessionStateValidationMiddleware>();
app.UseMiddleware<CsrfValidationMiddleware>();
app.UseAuthorization();

app.MapAuthConfig();
if (isDevLoginEnabled)
{
    app.MapDevLogin();
}
app.MapLoginGoogle();
app.MapGetCurrentUser();
app.MapLogout();
app.MapDeleteAccount();

app.MapListAdminUsers();
app.MapSetUserBlockStatus();
app.MapUpdateUserLimits();
app.MapManageInvites();
app.MapGetUsageSummary();
app.MapUpdateGlobalLimits();
app.MapSetAiGenerationStatus();
app.MapListAuditLogs();

app.MapCreateStudyPlan();
app.MapListStudyPlans();
app.MapGetStudyPlan();
app.MapUpdateStudyPlan();
app.MapDeleteStudyPlan();
app.MapGetTodayQueue();
app.MapGetConceptLesson();
app.MapGenerateConceptLesson();
app.MapGenerateConceptQuiz();
app.MapSubmitQuizAnswer();
app.MapCompleteQuizSession();
app.MapGetDailyQueue();
app.MapGenerateTopicQuiz();
app.MapSubmitReview();

app.Run();
