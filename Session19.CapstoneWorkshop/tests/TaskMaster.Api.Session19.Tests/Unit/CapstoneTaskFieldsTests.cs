using System.ComponentModel.DataAnnotations;
using Moq;
using TaskMaster.Api.Tests.Support;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Mapping;
using TaskMaster.Api.Application.Services;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Session 19 (slides 6, 13, 14 and the hands-on exercise): the worked example of "choose one weak area, implement the
/// improvement, write a test". The gap was in the capstone's own field list: Description, UpdatedAt and CreatedBy were
/// missing. The interesting rule is the third one: CreatedBy comes from the AUTHENTICATED IDENTITY, never from the request.
/// </summary>
[Trait("Category", "Unit")]
public class CapstoneTaskFieldsTests
{
    private const int CallerId = 7;
    private const int OtherUserId = 8;

    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestLogger<TaskService> _logger = new();

    public CapstoneTaskFieldsTests()
    {
        _currentUser.SetupGet(c => c.UserId).Returns(CallerId);
        _currentUser.Setup(c => c.HasPermission(It.IsAny<string>())).Returns(false);
        _users.Setup(u => u.ExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private TaskService CreateService() => new(_tasks.Object, _users.Object, _currentUser.Object, _logger);

    // ------------------------------------------------------------------ CreatedBy: identity from the token (slide 14)

    [Fact]
    public async Task Create_RecordsTheCallerAsCreator()
    {
        // Arrange
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        // Act
        var response = await CreateService().CreateAsync(new CreateTaskRequest { Title = "Capstone demo" }, CancellationToken.None);

        // Assert
        Assert.Equal(CallerId, saved!.CreatedByUserId);
        Assert.Equal(CallerId, response.CreatedByUserId);
    }

    [Fact]
    public async Task Create_ForAnotherUser_StillRecordsTheCallerAsCreator_NotTheOwner()
    {
        // A manager (tasks.update.any) assigns a task to user 8: the OWNER is 8, the CREATOR is still the manager.
        _currentUser.Setup(c => c.HasPermission(Permissions.TasksUpdateAny)).Returns(true);
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "Assigned", UserId = OtherUserId }, CancellationToken.None);

        Assert.Equal(OtherUserId, saved!.UserId);
        Assert.Equal(CallerId, saved.CreatedByUserId);
    }

    [Fact]
    public void NoRequestDto_CanCarryTheCreator()
    {
        // Structural guarantee: a client cannot send what the request type does not have.
        Assert.Null(typeof(CreateTaskRequest).GetProperty(nameof(TaskItem.CreatedByUserId)));
        Assert.Null(typeof(UpdateTaskRequest).GetProperty(nameof(TaskItem.CreatedByUserId)));
        Assert.Null(typeof(UpdateTaskRequest).GetProperty(nameof(TaskItem.UpdatedAt)));
    }

    [Fact]
    public async Task Update_DoesNotChangeTheCreator()
    {
        var task = new TaskItem { Id = 10, Title = "Old", UserId = CallerId, CreatedByUserId = OtherUserId, CreatedAt = DateTime.UtcNow };
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await CreateService().UpdateAsync(10, new UpdateTaskRequest { Title = "New", Status = TaskItemStatus.InProgress }, CancellationToken.None);

        Assert.Equal(OtherUserId, task.CreatedByUserId);
    }

    // ------------------------------------------------------------------ UpdatedAt: the server decides

    [Fact]
    public async Task Update_StampsUpdatedAt_AndNewTasksHaveNone()
    {
        var task = new TaskItem { Id = 10, Title = "Old", UserId = CallerId, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Null(task.UpdatedAt);

        var before = DateTime.UtcNow;
        await CreateService().UpdateAsync(10, new UpdateTaskRequest { Title = "New", Status = TaskItemStatus.InProgress }, CancellationToken.None);

        Assert.NotNull(task.UpdatedAt);
        Assert.InRange(task.UpdatedAt!.Value, before, DateTime.UtcNow);
    }

    [Fact]
    public async Task Create_LeavesUpdatedAtEmpty()
    {
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "Fresh" }, CancellationToken.None);

        Assert.Null(saved!.UpdatedAt);
    }

    // ------------------------------------------------------------------ Description

    [Theory]
    [InlineData("  Cover login and CRUD  ", "Cover login and CRUD")]     // trimmed
    [InlineData("   ", null)]                                             // blank means "none"
    [InlineData(null, null)]
    public async Task Create_StoresATrimmedDescription_OrNull(string? sent, string? stored)
    {
        TaskItem? saved = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
              .Callback<TaskItem, CancellationToken>((task, _) => saved = task)
              .Returns(Task.CompletedTask);

        await CreateService().CreateAsync(new CreateTaskRequest { Title = "x", Description = sent }, CancellationToken.None);

        Assert.Equal(stored, saved!.Description);
    }

    [Fact]
    public async Task Update_ReplacesTheDescription()
    {
        var task = new TaskItem { Id = 10, Title = "Old", Description = "old text", UserId = CallerId, CreatedAt = DateTime.UtcNow };
        _tasks.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await CreateService().UpdateAsync(10, new UpdateTaskRequest { Title = "New", Description = "new text" }, CancellationToken.None);

        Assert.Equal("new text", task.Description);
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void ADescriptionLongerThan2000Characters_FailsModelValidation_AsA400(int length, bool valid)
    {
        var request = new CreateTaskRequest { Title = "x", Description = new string('d', length) };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.Equal(valid, isValid);
        if (!valid)
            Assert.Contains(results, r => r.MemberNames.Contains(nameof(CreateTaskRequest.Description)));
    }

    // ------------------------------------------------------------------ the response contract

    [Fact]
    public void TheResponse_CarriesTheNewFields()
    {
        var task = new TaskItem
        {
            Id = 3, Title = "t", Description = "d", CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc), CreatedByUserId = CallerId, UserId = OtherUserId
        };

        var response = TaskMapping.ToResponse(task);

        Assert.Equal("d", response.Description);
        Assert.Equal(task.UpdatedAt, response.UpdatedAt);
        Assert.Equal(CallerId, response.CreatedByUserId);
        Assert.Equal(OtherUserId, response.UserId);
    }
}
