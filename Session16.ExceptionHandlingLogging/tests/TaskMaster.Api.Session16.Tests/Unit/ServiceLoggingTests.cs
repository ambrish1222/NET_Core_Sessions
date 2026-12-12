using Microsoft.Extensions.Logging;
using Moq;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Exercise 2 (slide 24): what TaskService logs, and what it must not. The logger is a capturing test double,
/// so the tests can check the LEVEL and the named FIELDS (slide 16), not just the text.
/// </summary>
[Trait("Category", "Unit")]
public class ServiceLoggingTests
{
    private const int CallerId = 7;

    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestLogger<TaskService> _log = new();

    public ServiceLoggingTests()
    {
        _currentUser.SetupGet(c => c.UserId).Returns(CallerId);
        _currentUser.Setup(c => c.HasPermission(It.IsAny<string>())).Returns(false);
        _users.Setup(u => u.ExistsAsync(CallerId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private TaskService CreateService() => new(_tasks.Object, _users.Object, _currentUser.Object, _log);

    [Fact]
    public async Task Create_LogsInformation_WithTheTaskIdAndTheUserId_AsFields()
    {
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => task.Id = 42)     // SQL Server would assign the id
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "Prepare demo" }, CancellationToken.None);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(42, entry.Fields["TaskId"]);
        Assert.Equal(CallerId, entry.Fields["UserId"]);
    }

    [Fact]
    public async Task Create_DoesNotLogTheTitle_BecauseItIsUserContent()
    {
        await CreateService().CreateAsync(new CreateTaskRequest { Title = "TITLE-PROBE-private-content" }, CancellationToken.None);

        Assert.All(_log.Entries, e => Assert.DoesNotContain("TITLE-PROBE-private-content", e.EverythingAsText));
    }

    [Fact]
    public async Task GetById_LogsAWarning_WithTheTaskId_WhenTheTaskIsMissing()
    {
        _tasks.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((TaskItem?)null);

        await CreateService().GetByIdAsync(99, CancellationToken.None);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(99, entry.Fields["TaskId"]);
    }

    [Fact]
    public async Task GetById_LogsNothingAtWarningOrAbove_WhenTheTaskExists()
    {
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
              .ReturnsAsync(new TaskItem { Id = 10, Title = "x", UserId = CallerId });

        await CreateService().GetByIdAsync(10, CancellationToken.None);

        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Update_LogsInformation_WhenTheTaskWasUpdated()
    {
        var task = new TaskItem { Id = 10, Title = "x", UserId = CallerId, Status = TaskItemStatus.Pending };
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await CreateService().UpdateAsync(10, new UpdateTaskRequest { Title = "y" }, CancellationToken.None);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(10, entry.Fields["TaskId"]);
    }

    [Fact]
    public async Task Update_LogsAWarning_WhenTheTaskDoesNotExist()
    {
        _tasks.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((TaskItem?)null);

        await CreateService().UpdateAsync(99, new UpdateTaskRequest { Title = "y" }, CancellationToken.None);

        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
    }

    [Theory]
    [InlineData(true, LogLevel.Information)]
    [InlineData(false, LogLevel.Warning)]
    public async Task Delete_LogsInformationOrWarning_DependingOnWhetherTheTaskExisted(bool existed, LogLevel expected)
    {
        _tasks.Setup(r => r.DeleteAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(existed);

        await CreateService().DeleteAsync(10, CancellationToken.None);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(expected, entry.Level);
        Assert.Equal(10, entry.Fields["TaskId"]);
    }

    [Fact]
    public async Task Create_DoesNotLogTheRepositoryFailure_ItIsLoggedOnceByTheCentralHandler()
    {
        // "Log and throw" would write the same failure twice: here, and again in ErrorResponder. Log it where it is HANDLED.
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .ThrowsAsync(new InvalidOperationException("database is down"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().CreateAsync(new CreateTaskRequest { Title = "x" }, CancellationToken.None));

        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Error);
    }
}
