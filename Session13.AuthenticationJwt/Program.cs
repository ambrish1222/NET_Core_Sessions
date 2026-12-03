using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();

// Adds an "Authorize" button to Swagger UI: log in, paste the token (without the word "Bearer"), call protected endpoints.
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

// ---- Database (Session 10) ----
var connectionString = builder.Configuration.GetConnectionString("TaskDb")
    ?? throw new InvalidOperationException(
        "Connection string 'TaskDb' was not found. Check ConnectionStrings:TaskDb in appsettings.json, " +
        "or set the environment variable ConnectionStrings__TaskDb.");

builder.Services.AddDbContext<TaskDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---- JWT settings (slide 9) ----
// Issuer, Audience and lifetime live in appsettings.json. The signing KEY must come from User Secrets or an
// environment variable (Jwt__Key). Development gets a throw-away key from appsettings.Development.json.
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

// ---- Authentication: validate the Bearer token on every request (slides 9-10) ----
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)      // the scheme name is "Bearer"
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        // Keep claim names exactly as they are in the token ("sub", "role"), instead of renaming them to long
        // Microsoft URIs. This is what makes User.FindFirst("sub") (slide 15) work.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,

            ValidateAudience = true,
            ValidAudience = jwt.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },   // refuse tokens signed with any other algorithm

            ValidateLifetime = true,                  // expired tokens are rejected (slide 19)
            ClockSkew = TimeSpan.Zero,                // default is 5 MINUTES of grace; zero makes expiry exact

            // Which claims mean "the user's name" and "the user's role" (IsInRole and [Authorize(Roles=...)] use these).
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

// ---- Authorization: policies (slide 17) ----
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin));
});

// ---- The chain from Session 12, plus security ----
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

// ---- Pipeline: ORDER MATTERS (slides 11-12) ----
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    // Slide 20: tokens must only travel over HTTPS in real deployments.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();     // 1. who are you?  Reads the token and builds HttpContext.User (a ClaimsPrincipal)
app.UseAuthorization();      // 2. are you allowed?  Checks [Authorize] against that user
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
