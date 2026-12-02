using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Infrastructure.Data;
using TaskMaster.Api.Infrastructure.Repositories;
using TaskMaster.Api.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // "High" or 3 both work in JSON, and Swagger shows names.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- Database (Session 10) ----
var connectionString = builder.Configuration.GetConnectionString("TaskDb")
    ?? throw new InvalidOperationException(
        "Connection string 'TaskDb' was not found. Check ConnectionStrings:TaskDb in appsettings.json, " +
        "or set the environment variable ConnectionStrings__TaskDb.");

builder.Services.AddDbContext<TaskDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---- The whole chain (slide 3) ----
//   TasksController -> ITaskService -> ITaskRepository -> TaskDbContext -> SQL Server
// Everything is Scoped: one instance of each per request, all sharing the same DbContext.
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IUserService, UserService>();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

// Troubleshooting (slide 23): can the app reach SQL Server at all?
app.MapGet("/health/db", async (TaskDbContext db, CancellationToken cancellationToken) =>
{
    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { database = "reachable" })
        : Results.Problem("Cannot connect to the database. Check the connection string and that SQL Server is running.");
});

app.Run();
