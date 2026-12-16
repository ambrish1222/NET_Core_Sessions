namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Session 20 (slide 18): "README complete" is a checklist item like any other, so it gets a test. If somebody trims the README
/// the day before the demo, the build says which required section disappeared. (scripts/final-check.py checks the same list.)
/// No database, no host: it reads README.md and the files it points to.
/// </summary>
[Trait("Category", "Unit")]
public class ReadmeCompletenessTests
{
    private static readonly Lazy<string> RepositoryRoot = new(FindRepositoryRoot);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !directory.GetFiles("*.slnx").Any() && !directory.GetFiles("*.sln").Any())
            directory = directory.Parent;

        Assert.True(directory is not null, "The solution file was not found above " + AppContext.BaseDirectory);
        return directory!.FullName;
    }

    private static string Readme => File.ReadAllText(Path.Combine(RepositoryRoot.Value, "README.md"));

    /// <summary>The sections the final project asks for: purpose, stack, setup, database, run, authentication, docs, Angular, tests, limits.</summary>
    [Theory]
    [InlineData("## Project purpose")]
    [InlineData("## Technology stack")]
    [InlineData("## Prerequisites")]
    [InlineData("## Configure the application")]
    [InlineData("## Create / update the database")]
    [InlineData("## Run the API")]
    [InlineData("## Authentication details")]
    [InlineData("## API documentation location")]
    [InlineData("## Run Angular")]
    [InlineData("## Run the tests")]
    [InlineData("## Known limitations")]
    public void TheReadme_HasTheRequiredSection(string heading)
    {
        Assert.Contains(heading, Readme);
    }

    [Fact]
    public void TheReadme_StatesTheDemoUsers_BecauseTheDemoNeedsThem()
    {
        foreach (var user in new[] { "asha", "rohan", "meera" })
            Assert.Contains(user, Readme);
    }

    [Theory]
    [InlineData("docs/final-demo.md")]
    [InlineData("docs/interview-qa.md")]
    [InlineData("docs/feedback-and-next-steps.md")]
    [InlineData("docs/debugging-playbook.md")]
    [InlineData("docs/deployment.md")]
    [InlineData("docs/code-review.md")]
    [InlineData("assessment/tasks.md")]
    [InlineData("assessment/rubric.md")]
    [InlineData("postman/TaskMaster.postman_collection.json")]
    public void EveryFileTheReadmePointsAt_Exists(string relativePath)
    {
        Assert.Contains(relativePath, Readme);
        Assert.True(File.Exists(Path.Combine(RepositoryRoot.Value, relativePath.Replace('/', Path.DirectorySeparatorChar))),
            $"README.md mentions {relativePath}, but the file does not exist.");
    }

    [Fact]
    public void TheReadme_DoesNotContainASecret()
    {
        Assert.DoesNotContain("Password=", Readme.Replace("Password=<SQL_SA_PASSWORD>", ""), StringComparison.OrdinalIgnoreCase);
    }
}
