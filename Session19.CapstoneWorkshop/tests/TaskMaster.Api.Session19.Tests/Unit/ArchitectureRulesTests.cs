namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Session 19 (slide 5): "Keep dependencies flowing in one direction. Do not place database code directly inside
/// controllers." A rule that only lives in a slide is forgotten by the third pull request, so these tests read the source
/// files and turn the rule into a red build.
///
///     Api  --->  Application  --->  Domain          Infrastructure  --->  Application  --->  Domain
///
///   Domain          depends on nothing (no EF Core, no ASP.NET Core, no other layer)
///   Application     depends on Domain only (the rules do not know SQL Server or HTTP)
///   Infrastructure  implements the Application interfaces with EF Core; never knows controllers or middleware
///   Api/Controllers never touch EF Core, the DbContext or Infrastructure
///   Api (the rest)  only two files may know the database, and each says why (the list below)
///
/// No database and no host: it only reads the .cs files of the API project.
/// </summary>
[Trait("Category", "Unit")]
public class ArchitectureRulesTests
{
    private static readonly Lazy<string> ProjectDirectory = new(FindApiProjectDirectory);

    /// <summary>The two deliberate exceptions in the API layer (see docs/gap-analysis.md): each translates a persistence concern.</summary>
    private static readonly string[] ApiFilesAllowedToKnowThePersistence =
    {
        Path.Combine("Api", "Errors", "ApiErrorMapper.cs"),      // maps DbUpdateException / DbUpdateConcurrencyException to HTTP
        Path.Combine("Api", "Health", "DatabaseHealthCheck.cs"), // the readiness probe asks the DbContext "can you connect?"
    };

    private static string FindApiProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !directory.GetFiles("*.slnx").Any() && !directory.GetFiles("*.sln").Any())
            directory = directory.Parent;

        Assert.True(directory is not null, "The solution file was not found above " + AppContext.BaseDirectory);
        return Path.Combine(directory!.FullName, "src", "TaskMaster.Api.Session19");
    }

    /// <summary>Every .cs file of a folder with the namespaces it imports. Generated code (bin, obj, Migrations) is not reviewed.</summary>
    private static IEnumerable<(string File, IReadOnlyList<string> Usings)> Sources(string folder)
    {
        var root = Path.Combine(ProjectDirectory.Value, folder);
        Assert.True(Directory.Exists(root), $"{folder} does not exist in the API project.");

        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(ProjectDirectory.Value, path);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Migrations"))
                continue;

            var usings = File.ReadLines(path)
                .Select(line => line.Trim())
                .Where(line => line.StartsWith("using ", StringComparison.Ordinal) && line.EndsWith(';'))
                .Select(line => line["using ".Length..^1].Trim())
                .ToList();
            yield return (relative, usings);
        }
    }

    private static void AssertNoneImport(string folder, string[] forbiddenNamespaces, params string[] exceptFiles)
    {
        var violations = Sources(folder)
            .Where(source => !exceptFiles.Contains(source.File))
            .SelectMany(source => source.Usings
                .Where(u => forbiddenNamespaces.Any(f => u == f || u.StartsWith(f + ".", StringComparison.Ordinal)))
                .Select(u => $"{source.File}: using {u};"))
            .ToList();

        Assert.True(violations.Count == 0,
            "A layer depends on something it must not know:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    // ------------------------------------------------------------------ the layers

    [Fact]
    public void Domain_DependsOnNothing()
    {
        AssertNoneImport("Domain", new[]
        {
            "TaskMaster.Api.Application", "TaskMaster.Api.Infrastructure", "TaskMaster.Api.Controllers",
            "TaskMaster.Api.Middleware", "TaskMaster.Api.Errors", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore"
        });
    }

    [Fact]
    public void Application_KnowsTheDomain_ButNeitherTheDatabaseNorHttp()
    {
        AssertNoneImport("Application", new[]
        {
            "TaskMaster.Api.Infrastructure", "TaskMaster.Api.Controllers", "TaskMaster.Api.Middleware", "TaskMaster.Api.Errors",
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore"
        });
    }

    [Fact]
    public void Infrastructure_ImplementsTheInterfaces_ButNeverKnowsTheApiLayer()
    {
        AssertNoneImport("Infrastructure", new[]
        {
            "TaskMaster.Api.Controllers", "TaskMaster.Api.Middleware", "TaskMaster.Api.Errors", "TaskMaster.Api.Documentation",
            "Microsoft.AspNetCore.Mvc"
        });
    }

    [Fact]
    public void Controllers_NeverTouchEfCoreTheDbContextOrInfrastructure()
    {
        // The slide's rule, literally: "Do not place database code directly inside controllers."
        AssertNoneImport("Api/Controllers".Replace('/', Path.DirectorySeparatorChar), new[]
        {
            "TaskMaster.Api.Infrastructure", "Microsoft.EntityFrameworkCore"
        });

        var mentions = Sources("Api/Controllers".Replace('/', Path.DirectorySeparatorChar))
            .Select(source => source.File)
            .Where(file => File.ReadAllText(Path.Combine(ProjectDirectory.Value, file)).Contains("DbContext", StringComparison.Ordinal))
            .ToList();
        Assert.True(mentions.Count == 0, "A controller mentions a DbContext: " + string.Join(", ", mentions));
    }

    [Fact]
    public void TheApiLayer_KnowsThePersistenceInExactlyTwoPlaces()
    {
        // Not a loophole, a list: adding a third file means a decision someone has to write down here and in docs/gap-analysis.md.
        AssertNoneImport("Api", new[] { "TaskMaster.Api.Infrastructure", "Microsoft.EntityFrameworkCore" },
            ApiFilesAllowedToKnowThePersistence);

        foreach (var allowed in ApiFilesAllowedToKnowThePersistence)
            Assert.True(File.Exists(Path.Combine(ProjectDirectory.Value, allowed)),
                $"{allowed} is listed as an exception but no longer exists: remove it from the list.");
    }

    // ------------------------------------------------------------------ controllers stay thin (slide 10)

    [Fact]
    public void EveryController_DependsOnlyOnServicesAndInfrastructureFreeInterfaces()
    {
        var controllerTypes = typeof(Program).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Controller", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(controllerTypes);

        foreach (var controller in controllerTypes)
        {
            foreach (var parameter in controller.GetConstructors().SelectMany(c => c.GetParameters()))
            {
                var dependency = parameter.ParameterType;
                Assert.False(dependency.Namespace?.StartsWith("TaskMaster.Api.Infrastructure", StringComparison.Ordinal) == true,
                    $"{controller.Name} takes {dependency.Name} from the Infrastructure layer.");
                Assert.False(dependency.Namespace?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true,
                    $"{controller.Name} takes {dependency.Name} from EF Core.");
            }
        }
    }

    [Fact]
    public void EveryServiceAndRepository_IsUsedThroughAnInterface()
    {
        // "Interfaces where useful": each concrete service/repository has exactly the interface the rest of the code depends on.
        var assembly = typeof(Program).Assembly;
        var concrete = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } &&
                        (t.Name.EndsWith("Service", StringComparison.Ordinal) || t.Name.EndsWith("Repository", StringComparison.Ordinal)))
            .ToList();

        Assert.NotEmpty(concrete);
        foreach (var type in concrete)
            Assert.Contains(type.GetInterfaces(), i => i.Name == "I" + type.Name);
    }
}
