using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Configuration;
using TaskMaster.Api.Diagnostics;
using TaskMaster.Api.Documentation;
using TaskMaster.Api.Errors;
using TaskMaster.Api.Health;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Infrastructure.Data;
using TaskMaster.Api.Infrastructure.Repositories;
using TaskMaster.Api.Infrastructure.Security;
using TaskMaster.Api.Middleware;
using TaskMaster.Api.Security;

var builder = WebApplication.CreateBuilder(args);

// Session 18 (slides 13-14, 18): check the configuration of THIS environment before anything else.
// A missing secret or a wrong origin becomes one readable startup error instead of a failure on the first request.
var configurationCheck = StartupConfigurationValidator.Validate(builder.Configuration, builder.Environment.EnvironmentName);
if (!configurationCheck.IsValid)
    throw new InvalidOperationException(configurationCheck.ToErrorMessage(builder.Environment.EnvironmentName));

// ---- Kestrel hardening ----
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;                    // do not announce "Server: Kestrel"
    options.Limits.MaxRequestBodySize = 100 * 1024;     // 100 KB: a task is a few hundred bytes (slide 18: limit input)
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Session 17 (slides 5 and 6): Swagger / OpenAPI is a DELIBERATE decision, not an accident.
// OpenApi:Enabled is true in Development and Testing, false everywhere else (see the appsettings files).
// The document lists every endpoint, which is a gift to an attacker: switch it on in production only on purpose.
var openApiEnabled = builder.Configuration.GetValue<bool>(SwaggerSetup.OpenApiConfigKey);
if (openApiEnabled)
    builder.Services.AddTaskMasterSwagger();             // Api/Documentation/SwaggerSetup.cs

// ---- Database ----
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Connection string 'Default' was not found. Check ConnectionStrings:Default in appsettings.json, " +
        "or set the environment variable ConnectionStrings__Default.");

// Slide 21: "configure database connection resilience". A short network blip or a failover should not become a 500:
// EF Core retries transient SQL Server errors with a growing delay. (UnitOfWork wraps its transaction in an
// execution strategy, which this setting requires.) Switched off in appsettings.Testing.json so tests fail fast.
var retryOnFailure = builder.Configuration.GetValue("Database:EnableRetryOnFailure", true);

builder.Services.AddDbContext<TaskDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
    {
        if (retryOnFailure)
            sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
    }));

// ---- JWT settings (Session 13) ----
// The signing KEY comes from User Secrets / an environment variable (Jwt__SigningKey). Development gets a throw-away key.
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

if (string.IsNullOrWhiteSpace(jwt.SigningKey) || Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey is missing or too short (use at least 32 characters). " +
        "Set it with:  dotnet user-secrets set \"Jwt:SigningKey\" \"<a long random value>\"   or the environment variable Jwt__SigningKey.");
}

if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience))
    throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be set in appsettings.json.");

builder.Services.AddSingleton(jwt);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.MapInboundClaims = false;       // keep "sub", "role", "permission" exactly as in the token

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

// ---- Authorization: roles -> permissions -> policies (slides 4-10) ----
// Which permissions does each role grant? Read from appsettings.json (Security:RolePermissions).
var rolePermissions = builder.Configuration
    .GetSection("Security:RolePermissions")
    .Get<Dictionary<string, string[]>>();
builder.Services.AddSingleton<IPermissionCatalog>(new ConfigPermissionCatalog(rolePermissions));

// Slide 7 versus slide 10: the SAME policy name, defined two ways. The controller never changes.
var deleteByRole = string.Equals(
    builder.Configuration["Security:DeletePolicyMode"], "Role", StringComparison.OrdinalIgnoreCase);

builder.Services.AddAuthorization(options =>
{
    // Exercise 1: AdminOnly (a role rule)
    options.AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin));

    // Exercise 1: CanDeleteTask
    options.AddPolicy(Policies.CanDeleteTask, policy =>
    {
        if (deleteByRole)
            policy.RequireRole(Roles.Admin);                                          // slide 7
        else
            policy.RequireClaim(Permissions.ClaimType, Permissions.TasksDelete);      // slide 10 (the default)
    });

    // Another claims-based policy, used for creating users
    options.AddPolicy(Policies.CanManageUsers, policy =>
        policy.RequireClaim(Permissions.ClaimType, Permissions.UsersManage));
});

// ---- Error handling (Session 16, slides 6-11) ----
var errorHandling = builder.Configuration.GetSection(ErrorHandlingOptions.SectionName).Get<ErrorHandlingOptions>()
                    ?? new ErrorHandlingOptions();

var useBuiltInHandler = string.Equals(errorHandling.Mode, ErrorHandlingOptions.BuiltInMode, StringComparison.OrdinalIgnoreCase);
if (!useBuiltInHandler && !string.Equals(errorHandling.Mode, ErrorHandlingOptions.MiddlewareMode, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException(
        $"ErrorHandling:Mode must be '{ErrorHandlingOptions.MiddlewareMode}' or '{ErrorHandlingOptions.BuiltInMode}', not '{errorHandling.Mode}'.");

builder.Services.Configure<ErrorHandlingOptions>(builder.Configuration.GetSection(ErrorHandlingOptions.SectionName));
builder.Services.AddSingleton<ErrorResponder>();            // logs the exception and writes the ProblemDetails response
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();   // used only by UseExceptionHandler() in "BuiltIn" mode

// Slides 8-9: ProblemDetails is the one error format. This also makes status-code pages (401, 403, 404 without a body)
// and UseExceptionHandler() produce application/problem+json. Every problem carries the same "traceId" (slide 17).
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = TraceIds.Get(context.HttpContext));

// Slide 21: monitor health. "live" = the process answers. "ready" = it can also reach its database.
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });

// ---- CORS (slides 11-13, Exercise 2) ----
// Allowed origins are CONFIGURATION: they differ per environment (Development: the Angular dev server).
var allowedOrigins = (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
    .Select(o => o.Trim().TrimEnd('/'))
    .Where(o => o.Length > 0)
    .ToArray();

foreach (var origin in allowedOrigins)
{
    // An origin is scheme + host + port, with no path. "*" is exactly what slide 13 says to avoid.
    if (origin == "*" || !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.AbsolutePath != "/")
        throw new InvalidOperationException(
            $"Cors:AllowedOrigins contains '{origin}'. Use exact origins such as 'http://localhost:4200' (no '*', no path).");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(SecurityPolicyNames.Cors, policy =>
    {
        policy.WithOrigins(allowedOrigins)                          // only the trusted frontend(s)
              .WithMethods("GET", "POST", "PUT", "DELETE")          // only what the API uses (slide 22)
              .WithHeaders("Authorization", "Content-Type")         // only what the frontend sends
              .WithExposedHeaders("Location", "Retry-After", "X-Trace-Id")   // headers Angular may read (the trace id, to show in an error dialog)
              .SetPreflightMaxAge(TimeSpan.FromMinutes(10));        // browsers may cache the OPTIONS answer
        // No AllowCredentials(): we use a Bearer header, not cookies.
    });
});

// ---- Rate limiting (slide 17) ----
var rateSection = builder.Configuration.GetSection("RateLimiting");
var loginLimit = rateSection.GetValue("LoginPermitLimit", 5);
var loginWindow = TimeSpan.FromSeconds(rateSection.GetValue("LoginWindowSeconds", 60));
var globalLimit = rateSection.GetValue("GlobalPermitLimit", 100);
var globalWindow = TimeSpan.FromSeconds(rateSection.GetValue("GlobalWindowSeconds", 60));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers["Retry-After"] =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        // Same error format as everything else (slide 8): a client needs only ONE error parser.
        var problem = ProblemResponse.Create(
            context.HttpContext, StatusCodes.Status429TooManyRequests,
            "Too many requests", "Please wait and try again.", "too-many-requests");
        await ProblemResponse.WriteAsync(context.HttpContext, problem, cancellationToken);
    };

    // Strict limit for login: a handful of attempts per minute per client address.
    options.AddPolicy(SecurityPolicyNames.LoginRateLimit, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            ClientKey(httpContext),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginLimit,
                Window = loginWindow,
                QueueLimit = 0                  // reject immediately instead of queueing
            }));

    // Generous limit for everything else, so one client cannot flood the API.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            ClientKey(httpContext),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = globalLimit,
                Window = globalWindow,
                QueueLimit = 0
            }));
});

// ---- The chain from Session 12/13 ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IUserService, UserService>();

var app = builder.Build();

// Slide 21: one line that says how this instance is configured. No secrets, no connection string.
app.Logger.LogInformation(
    "Starting TaskMaster API. Environment: {Environment}; error handling: {ErrorMode}; exception details in responses: {IncludeDetails}; database retry: {Retry}; Swagger/OpenAPI: {OpenApi}",
    app.Environment.EnvironmentName,
    useBuiltInHandler ? ErrorHandlingOptions.BuiltInMode : ErrorHandlingOptions.MiddlewareMode,
    errorHandling.IncludeExceptionDetails && app.Environment.IsDevelopment(),
    retryOnFailure,
    openApiEnabled);

if (openApiEnabled && !app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.Logger.LogWarning(
        "Swagger/OpenAPI is enabled in the {Environment} environment. It publishes the list of all endpoints: is that intended?",
        app.Environment.EnvironmentName);
}

if (!app.Environment.IsDevelopment() && errorHandling.IncludeExceptionDetails)
{
    app.Logger.LogWarning("ErrorHandling:IncludeExceptionDetails is true, but it is ignored outside Development.");
}

foreach (var warning in configurationCheck.Warnings)
    app.Logger.LogWarning("Configuration warning: {Warning}", warning);

if (!app.Environment.IsDevelopment() && allowedOrigins.Length == 0)
{
    app.Logger.LogWarning(
        "Cors:AllowedOrigins is empty: browsers on other origins (for example your Angular app) will be blocked.");
}

// ---- Pipeline: ORDER MATTERS ----
app.UseMiddleware<RequestContextMiddleware>();        // first: the trace id header, the {TraceId} log scope, one line per request
app.UseMiddleware<SecurityHeadersMiddleware>();       // next, so even error responses carry the headers

// Slides 6-11: ONE central place for exceptions. Never UseDeveloperExceptionPage(): it prints stack traces and source code.
if (useBuiltInHandler)
    app.UseExceptionHandler();                        // slide 7: with IExceptionHandler + ProblemDetails registered above
else
    app.UseMiddleware<ExceptionHandlingMiddleware>(); // slides 10-11: our own try/catch around the rest of the pipeline

app.UseStatusCodePages();                             // 401, 403, 404 and 5xx that have no body also become ProblemDetails

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();                                    // slide 14: tell browsers to use HTTPS only
}
// Session 18: behind a reverse proxy or load balancer that terminates TLS (the usual container setup) the API itself
// only sees http. Hosting:HttpsRedirection=false switches the redirect off there; the proxy does the redirect and
// ASPNETCORE_FORWARDEDHEADERS_ENABLED=true lets the API see the client's real address and scheme (see docs/deployment.md).
if (app.Configuration.GetValue("Hosting:HttpsRedirection", true))
    app.UseHttpsRedirection();                        // http -> https (needs an https port; see README)

if (openApiEnabled)
{
    app.UseTaskMasterSwagger();                       // /swagger (the page) and /swagger/v1/swagger.json (the OpenAPI document)
}

app.UseCors(SecurityPolicyNames.Cors);                // BEFORE authentication: a browser's preflight (OPTIONS) request carries no token
app.UseRateLimiter();                                 // before authentication: reject floods and password guessing early
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Slide 21: monitoring. Public on purpose; they answer only "Healthy" or "Unhealthy", never details.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });                       // the process is up
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });   // and the database answers

// Exercise 3: deliberate failures for practice. Only mapped in Development with Diagnostics:EnableFailureEndpoints=true.
FailureEndpoints.Map(app);

// Session 10-15 health check (kept): public on purpose (no [Authorize]). Lets you check the database connection without a token.
app.MapGet("/health/db", async (TaskDbContext db, CancellationToken cancellationToken) =>
{
    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { database = "reachable" })
        : Results.Problem("Cannot connect to the database. Check the connection string and that SQL Server is running.");
}).ExcludeFromDescription();   // Session 17: operational endpoints are not part of the documented /api contract

// Session 18 (slide 15): "apply database migrations using a controlled deployment process".
// Database:MigrateOnStartup is for a developer's laptop and the docker compose demo ONLY. The startup validator
// refuses it in Production, where scripts/apply-migrations.sh (an EF Core migration bundle) is the controlled step.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();
    app.Logger.LogInformation("Applying pending database migrations (Database:MigrateOnStartup is true)");
    await db.Database.MigrateAsync();
}

// Slide 5: "keep a backup demo dataset". Demo users and tasks may be seeded in Development and Staging (the demo/UAT
// environment) when Seed:Enabled is true. Never in Production (the validator refuses it).
if ((app.Environment.IsDevelopment() || app.Environment.IsStaging()) && app.Configuration.GetValue<bool>("Seed:Enabled"))
{
    await DevelopmentDataSeeder.SeedAsync(app.Services);
}

app.Run();

// Who is the client? (Behind a reverse proxy this is the proxy's address unless forwarded headers are configured.)
static string ClientKey(HttpContext httpContext) =>
    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

// Session 15 (slide 16): Program is generated as an internal class by the top-level statements above.
// WebApplicationFactory<Program> in the test project needs to see it, so we make it public (and partial).
public partial class Program { }
