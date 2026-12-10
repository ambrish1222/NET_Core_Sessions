using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Infrastructure.Data;
using TaskMaster.Api.Infrastructure.Repositories;
using TaskMaster.Api.Infrastructure.Security;
using TaskMaster.Api.Middleware;
using TaskMaster.Api.Security;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddEndpointsApiExplorer();

// Adds an "Authorize" button to Swagger UI (paste the accessToken from POST /api/auth/login).
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the accessToken from POST /api/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// ---- Database ----
var connectionString = builder.Configuration.GetConnectionString("TaskDb")
    ?? throw new InvalidOperationException(
        "Connection string 'TaskDb' was not found. Check ConnectionStrings:TaskDb in appsettings.json, " +
        "or set the environment variable ConnectionStrings__TaskDb.");

builder.Services.AddDbContext<TaskDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---- JWT settings (Session 13) ----
// The signing KEY comes from User Secrets / an environment variable (Jwt__Key). Development gets a throw-away key.
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

if (string.IsNullOrWhiteSpace(jwt.Key) || Encoding.UTF8.GetByteCount(jwt.Key) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key is missing or too short (use at least 32 characters). " +
        "Set it with:  dotnet user-secrets set \"Jwt:Key\" \"<a long random value>\"   or the environment variable Jwt__Key.");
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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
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
              .WithExposedHeaders("Location", "Retry-After")        // headers Angular may read from responses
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

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many requests. Please wait and try again." }, cancellationToken);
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

if (!app.Environment.IsDevelopment() && allowedOrigins.Length == 0)
{
    app.Logger.LogWarning(
        "Cors:AllowedOrigins is empty: browsers on other origins (for example your Angular app) will be blocked.");
}

// ---- Pipeline: ORDER MATTERS ----
app.UseMiddleware<SecurityHeadersMiddleware>();       // first, so even error responses carry the headers
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();                                    // slide 14: tell browsers to use HTTPS only
}
app.UseHttpsRedirection();                            // http -> https (needs an https port; see README)

if (app.Environment.IsDevelopment())
{
    // Swagger lists every endpoint: do not expose it in production by default.
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(SecurityPolicyNames.Cors);                // BEFORE authentication: a browser's preflight (OPTIONS) request carries no token
app.UseRateLimiter();                                 // before authentication: reject floods and password guessing early
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Public on purpose (no [Authorize]): lets you check the database connection without a token.
app.MapGet("/health/db", async (TaskDbContext db, CancellationToken cancellationToken) =>
{
    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { database = "reachable" })
        : Results.Problem("Cannot connect to the database. Check the connection string and that SQL Server is running.");
});

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:Enabled"))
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
