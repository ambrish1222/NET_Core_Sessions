using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Data;
using TaskMaster.Api.Middleware;
using TaskMaster.Api.Repositories;
using TaskMaster.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers(options =>
    {
        // Lets CreatedAtAction(nameof(GetByIdAsync), ...) work with the Async method names used in the slides.
        options.SuppressAsyncSuffixInActionNames = false;
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = builder.Configuration.GetConnectionString("TaskDb")
    ?? throw new InvalidOperationException(
        "Connection string 'TaskDb' was not found. Check ConnectionStrings:TaskDb in appsettings.json, " +
        "or set the environment variable ConnectionStrings__TaskDb.");

builder.Services.AddDbContext<TaskDbContext>(options =>
    options.UseSqlServer(connectionString));

// Everything that touches TaskDbContext is Scoped (one instance per request, shared by all of them).
builder.Services.AddScoped<ITaskRepository, TaskRepository>();   // writes
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<ITaskQueryService, TaskQueryService>();   // reads: filter, sort, paginate, project
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.MapGet("/health/db", async (TaskDbContext db, CancellationToken cancellationToken) =>
{
    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { database = "reachable" })
        : Results.Problem("Cannot connect to the database. Check the connection string and that SQL Server is running.");
});

app.Run();
