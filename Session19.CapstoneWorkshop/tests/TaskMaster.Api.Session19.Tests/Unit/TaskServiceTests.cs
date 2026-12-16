using Moq;
using TaskMaster.Api.Tests.Support;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Exercise 1 (slide 24). Unit tests for TaskService: no SQL Server, no HTTP, no EF Core (slides 9-13).
/// The three dependencies are replaced by Moq test doubles; each test follows Arrange - Act - Assert (slide 7).
/// Names follow slide 21: Method_ExpectedOutcome_WhenCondition.
/// </summary>
[Trait("Category", "Unit")]
public class TaskServiceTests
{
    private const int CallerId = 7;

    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestLogger<TaskService> _logger = new();

    public TaskServiceTests()
    {
        // Defaults for every test: the caller is user 7 with no special permission, and users 7 and 8 exist.
        // A test that needs something else overrides it in its own Arrange step.
        _currentUser.SetupGet(c => c.UserId).Returns(CallerId);
        _currentUser.Setup(c => c.HasPermission(It.IsAny<string>())).Returns(false);
        _users.Setup(u => u.ExistsAsync(CallerId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _users.Setup(u => u.ExistsAsync(8, It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private TaskService CreateService() => new(_tasks.Object, _users.Object, _currentUser.Object, _logger);

    private void CallerHasPermission(string permission) =>
        _currentUser.Setup(c => c.HasPermission(permission)).Returns(true);

    private static TaskItem ExistingTask(int id = 10, int ownerId = CallerId, TaskItemStatus status = TaskItemStatus.Pending) => new()
    {
        Id = id,
        Title = "Write the report",
        Status = status,
        Priority = TaskPriority.Medium,
        UserId = ownerId,
        CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private static UpdateTaskRequest ValidUpdate(int? userId = null, TaskItemStatus status = TaskItemStatus.InProgress) => new()
    {
        Title = "  Edited title  ",
        Priority = TaskPriority.High,
        Status = status,
        UserId = userId
    };

    // ------------------------------------------------------------------ GetById (slides 10, 12, 13)

    [Fact]
    public async Task GetById_ReturnsTask_WhenTaskExists()
    {
        // Arrange
        var task = ExistingTask(id: 10);
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        var service = CreateService();

        // Act
        var result = await service.GetByIdAsync(10, CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(10, result!.Id);
        Assert.Equal("Write the report", result.Title);
        Assert.Equal("Pending", result.Status);
    }

    [Fact]
    public async Task GetById_ReturnsNull_WhenTaskDoesNotExist()
    {
        _tasks.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((TaskItem?)null);
        var service = CreateService();

        var result = await service.GetByIdAsync(99, CancellationToken.None);

        Assert.Null(result);   // the CONTROLLER turns null into 404; the service knows nothing about HTTP
    }

    [Fact]
    public async Task GetById_ReturnsStringStatus_NotTheStoredNumber()
    {
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
              .ReturnsAsync(ExistingTask(status: TaskItemStatus.Completed));

        var result = await CreateService().GetByIdAsync(10, CancellationToken.None);

        Assert.Equal("Completed", result!.Status);
    }

    // ------------------------------------------------------------------ GetAll / GetByUser

    [Fact]
    public async Task GetAll_PassesTheQueryToTheRepository_AndReturnsItsPage()
    {
        var query = new TaskListQuery { Status = TaskItemStatus.Pending, PageNumber = 2, PageSize = 5 };
        var page = new PagedResult<TaskResponse>(Array.Empty<TaskResponse>(), 2, 5, 0, 0);
        _tasks.Setup(r => r.GetPagedAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(page);

        var result = await CreateService().GetAllAsync(query, CancellationToken.None);

        Assert.Same(page, result);
        _tasks.Verify(r => r.GetPagedAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetByUser_ReturnsNull_AndSkipsTheTaskQuery_WhenUserDoesNotExist()
    {
        _users.Setup(u => u.ExistsAsync(500, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateService().GetByUserAsync(500, CancellationToken.None);

        Assert.Null(result);
        _tasks.Verify(r => r.GetByUserAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetByUser_ReturnsTheUsersTasks_WhenUserExists()
    {
        IReadOnlyList<TaskResponse> tasks = new[] { new TaskResponse { Id = 1, Title = "A" } };
        _tasks.Setup(r => r.GetByUserAsync(CallerId, It.IsAny<CancellationToken>())).ReturnsAsync(tasks);

        var result = await CreateService().GetByUserAsync(CallerId, CancellationToken.None);

        Assert.Single(result!);
    }

    // ------------------------------------------------------------------ Create (slide 13)

    [Fact]
    public async Task Create_BuildsAPendingTaskOwnedByTheCaller_WhenRequestIsValid()
    {
        // Arrange: capture the entity the service hands to the repository ("Create -> entity is built correctly")
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);
        var request = new CreateTaskRequest { Title = "Prepare demo", Priority = TaskPriority.High };

        // Act
        var result = await CreateService().CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.NotNull(saved);
        Assert.Equal("Prepare demo", saved!.Title);
        Assert.Equal(TaskItemStatus.Pending, saved.Status);
        Assert.Equal(TaskPriority.High, saved.Priority);
        Assert.Equal(CallerId, saved.UserId);
        Assert.NotEqual(default, saved.CreatedAt);
        Assert.Equal("Prepare demo", result.Title);
        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_TrimsTheTitle()
    {
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "   spaced   " }, CancellationToken.None);

        Assert.Equal("spaced", saved!.Title);
    }

    [Fact]
    public async Task Create_IgnoresAnyStatusTheClientWouldLikeToChoose_NewTasksAlwaysStartPending()
    {
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "x" }, CancellationToken.None);

        Assert.Equal(TaskItemStatus.Pending, saved!.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_RejectsEmptyTitle(string title)
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateAsync(new CreateTaskRequest { Title = title }, CancellationToken.None));

        Assert.Contains("Title", exception.Message);
        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_RejectsDueDateInThePast()
    {
        var request = new CreateTaskRequest { Title = "Late", DueDate = DateTime.UtcNow.AddDays(-1) };

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService().CreateAsync(request, CancellationToken.None));

        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_ThrowsForbidden_WhenCreatingForAnotherUserWithoutPermission()
    {
        var request = new CreateTaskRequest { Title = "For someone else", UserId = 8 };

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateService().CreateAsync(request, CancellationToken.None));

        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_AssignsTheOtherUser_WhenCallerHasUpdateAnyPermission()
    {
        CallerHasPermission(Permissions.TasksUpdateAny);
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "Delegated", UserId = 8 }, CancellationToken.None);

        Assert.Equal(8, saved!.UserId);
    }

    [Fact]
    public async Task Create_ThrowsArgumentException_WhenTheOwnerDoesNotExist()
    {
        CallerHasPermission(Permissions.TasksUpdateAny);
        _users.Setup(u => u.ExistsAsync(404, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().CreateAsync(new CreateTaskRequest { Title = "x", UserId = 404 }, CancellationToken.None));
    }

    [Fact]
    public async Task Create_PropagatesTheException_WhenTheRepositoryFails()
    {
        // slide 13: "Repository failure -> expected error behavior". The service must not swallow it.
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .ThrowsAsync(new InvalidOperationException("database is down"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().CreateAsync(new CreateTaskRequest { Title = "x" }, CancellationToken.None));
    }

    // ------------------------------------------------------------------ Update (slide 13: "correct fields change")

    [Fact]
    public async Task Update_ChangesTheFields_WhenTheOwnerUpdates()
    {
        var task = ExistingTask(ownerId: CallerId);
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var updated = await CreateService().UpdateAsync(10, ValidUpdate(), CancellationToken.None);

        Assert.True(updated);
        Assert.Equal("Edited title", task.Title);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
        Assert.Equal(TaskPriority.High, task.Priority);
        _tasks.Verify(r => r.UpdateAsync(task, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_ReturnsFalse_WhenTaskDoesNotExist()
    {
        _tasks.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((TaskItem?)null);

        var updated = await CreateService().UpdateAsync(99, ValidUpdate(), CancellationToken.None);

        Assert.False(updated);
        _tasks.Verify(r => r.UpdateAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_ThrowsForbidden_WhenCallerIsNotTheOwnerAndHasNoPermission()
    {
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(ExistingTask(ownerId: 8));

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService().UpdateAsync(10, ValidUpdate(), CancellationToken.None));

        _tasks.Verify(r => r.UpdateAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_AllowsAnyTask_WhenCallerHasUpdateAnyPermission()
    {
        CallerHasPermission(Permissions.TasksUpdateAny);
        var task = ExistingTask(ownerId: 8);
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var updated = await CreateService().UpdateAsync(10, ValidUpdate(userId: CallerId), CancellationToken.None);

        Assert.True(updated);
        Assert.Equal(CallerId, task.UserId);       // a privileged caller may reassign
    }

    [Fact]
    public async Task Update_KeepsTheCurrentOwner_WhenANormalUserOmitsUserId()
    {
        var task = ExistingTask(ownerId: CallerId);
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await CreateService().UpdateAsync(10, ValidUpdate(userId: null), CancellationToken.None);

        Assert.Equal(CallerId, task.UserId);
    }

    [Fact]
    public async Task Update_ThrowsForbidden_WhenANormalUserTriesToReassignTheirTask()
    {
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(ExistingTask(ownerId: CallerId));

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService().UpdateAsync(10, ValidUpdate(userId: 8), CancellationToken.None));
    }

    [Fact]
    public async Task Update_Throws_WhenACompletedTaskIsMovedBackToPending()
    {
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
              .ReturnsAsync(ExistingTask(status: TaskItemStatus.Completed));

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().UpdateAsync(10, ValidUpdate(status: TaskItemStatus.Pending), CancellationToken.None));
    }

    [Fact]
    public async Task Update_RejectsEmptyTitle()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().UpdateAsync(10, new UpdateTaskRequest { Title = " " }, CancellationToken.None));

        _tasks.Verify(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_PropagatesTheConflict_WhenTheRowVersionIsStale()
    {
        var task = ExistingTask();
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>()))
              .ThrowsAsync(new ConcurrencyConflictException("changed by someone else"));

        await Assert.ThrowsAsync<ConcurrencyConflictException>(
            () => CreateService().UpdateAsync(10, ValidUpdate(), CancellationToken.None));
    }

    // ------------------------------------------------------------------ Delete (slide 13: "correct repository operation occurs")

    [Fact]
    public async Task Delete_ReturnsTrue_AndCallsTheRepositoryOnce_WhenTaskExists()
    {
        _tasks.Setup(r => r.DeleteAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var deleted = await CreateService().DeleteAsync(10, CancellationToken.None);

        Assert.True(deleted);
        _tasks.Verify(r => r.DeleteAsync(10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_ReturnsFalse_WhenTaskDoesNotExist()
    {
        _tasks.Setup(r => r.DeleteAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var deleted = await CreateService().DeleteAsync(99, CancellationToken.None);

        Assert.False(deleted);
    }
}
