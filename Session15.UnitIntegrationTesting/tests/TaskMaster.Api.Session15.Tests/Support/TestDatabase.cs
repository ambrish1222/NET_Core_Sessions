using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Tests.Support;

/// <summary>
/// Slide 19: integration tests use a DEDICATED SQL Server database, never the development one.
/// Connection string: environment variable TASKMASTER_TEST_DB, otherwise SQL Server LocalDB (Windows).
///   Docker / Mac / Linux:  export TASKMASTER_TEST_DB="Server=localhost,1433;Database=TaskDbSession15Tests;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;"
/// The database name MUST contain "Test": the tests delete and recreate it, and refuse to touch any other database.
/// </summary>
public static class TestDatabase
{
    public const string EnvironmentVariable = "TASKMASTER_TEST_DB";

    private const string DefaultConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=TaskDbSession15Tests;Trusted_Connection=True;TrustServerCertificate=True;";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } value ? value : DefaultConnectionString;

    private static readonly Lazy<string?> Reason = new(Probe);

    /// <summary>null when SQL Server answers; otherwise why the integration tests are skipped.</summary>
    public static string? SkipReason => Reason.Value;

    private static string? Probe()
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master", ConnectTimeout = 5 };
            using var connection = new SqlConnection(builder.ConnectionString);
            connection.Open();
            return null;
        }
        catch (Exception ex)
        {
            return $"SQL Server is not reachable ({ex.GetType().Name}). Start SQL Server (docker compose up -d) " +
                   $"and set {EnvironmentVariable}, or run only the unit tests: dotnet test --filter Category=Unit";
        }
    }

    /// <summary>Drops and recreates the test database from the EF Core model (slide 19: predictable, isolated state).</summary>
    public static async Task RecreateAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();

        var name = new SqlConnectionStringBuilder(db.Database.GetConnectionString()).InitialCatalog;
        if (!name.Contains("Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to delete database '{name}': its name does not contain 'Test'. " +
                $"The app did not pick up {EnvironmentVariable}. Check the test factory.");
        }

        SqlConnection.ClearAllPools();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
    }
}

/// <summary>[Fact] that is reported as Skipped (not Failed) when no SQL Server is available.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute() => Skip = TestDatabase.SkipReason;
}

public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute() => Skip = TestDatabase.SkipReason;
}
