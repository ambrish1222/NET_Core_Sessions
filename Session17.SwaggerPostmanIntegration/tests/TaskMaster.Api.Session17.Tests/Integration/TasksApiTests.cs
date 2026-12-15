using System.Net;
using System.Net.Http.Json;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Exercise 2 (slide 25). HTTP request -> routing -> authentication -> controller -> service -> EF Core -> SQL Server (slide 4).
/// Every test that changes data creates its OWN task first, so no test depends on another test or on execution order.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class TasksApiTests
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiFixture.Json;
    private readonly ApiFixture _api;

    public TasksApiTests(ApiFixture api) => _api = api;

    // ------------------------------------------------------------------ GET /api/tasks

    [SqlServerFact]
    public async Task GetTasks_ReturnsSuccess_WithAPagedBody()        // slide 18, made stricter
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync("/api/tasks");

        response.EnsureSuccessStatusCode();
        var page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponse>>(Json);
        Assert.NotNull(page);
        Assert.True(page!.TotalCount >= 3);              // the three seeded tasks (other tests may add more)
        Assert.NotEmpty(page.Items);
    }

    [SqlServerFact]
    public async Task GetTasks_FiltersByStatus()
    {
        using var client = _api.ClientFor(UserRole.User);

        var page = await client.GetFromJsonAsync<PagedResult<TaskResponse>>("/api/tasks?status=Completed&pageSize=50", Json);

        Assert.NotEmpty(page!.Items);
        Assert.All(page.Items, item => Assert.Equal("Completed", item.Status));
    }

    [SqlServerFact]
    public async Task GetTasks_RespectsThePageSize()
    {
        using var client = _api.ClientFor(UserRole.User);

        var page = await client.GetFromJsonAsync<PagedResult<TaskResponse>>("/api/tasks?pageNumber=1&pageSize=2", Json);

        Assert.Equal(2, page!.Items.Count);
        Assert.Equal(2, page.PageSize);
    }

    [SqlServerTheory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=51")]
    [InlineData("pageNumber=0")]
    [InlineData("status=NotAStatus")]
    public async Task GetTasks_ReturnsBadRequest_WhenTheQueryIsInvalid(string query)
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync($"/api/tasks?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ------------------------------------------------------------------ GET /api/tasks/{id}

    [SqlServerFact]
    public async Task GetById_ReturnsTheTask_WhenItExists()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync($"/api/tasks/{_api.Seed.UserTaskId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var task = await response.Content.ReadFromJsonAsync<TaskResponse>(Json);
        Assert.Equal(_api.Seed.UserTaskId, task!.Id);
        Assert.Equal("Meera's pending task", task.Title);
        Assert.Equal("Pending", task.Status);
        Assert.Equal(_api.Seed.UserId, task.UserId);
    }

    [SqlServerFact]
    public async Task GetById_ReturnsNotFound_WhenTheTaskDoesNotExist()      // Exercise 2: "a missing ID -> 404"
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync("/api/tasks/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetById_ReturnsNotFound_WhenTheIdIsNotANumber()
    {
        // The route constraint {id:int} means "/api/tasks/abc" matches no endpoint at all.
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync("/api/tasks/abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ------------------------------------------------------------------ POST /api/tasks

    [SqlServerFact]
    public async Task Create_ReturnsCreated_WithLocationHeader_AndTheTaskIsReadableAfterwards()
    {
        using var client = _api.ClientFor(UserRole.User);
        var request = new CreateTaskRequest
        {
            Title = "Created by an integration test",
            Priority = TaskPriority.High,
            DueDate = DateTime.UtcNow.AddDays(3)
        };

        var response = await client.PostAsJsonAsync("/api/tasks", request, Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TaskResponse>(Json);
        Assert.Equal("Pending", created!.Status);
        Assert.Equal("High", created.Priority);
        Assert.Equal(_api.Seed.UserId, created.UserId);        // owned by the caller, taken from the token
        Assert.NotNull(response.Headers.Location);
        Assert.EndsWith($"/api/Tasks/{created.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        var fetched = await client.GetFromJsonAsync<TaskResponse>(response.Headers.Location, Json);   // follow the Location header
        Assert.Equal(created.Id, fetched!.Id);
    }

    [SqlServerFact]
    public async Task Create_RejectsEmptyTitle_WithBadRequest()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_RejectsTitleLongerThan200Characters()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = new string('a', 201) }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_RejectsAPriorityThatIsNotInTheEnum()
    {
        using var client = _api.ClientFor(UserRole.User);
        var body = new StringContent("""{"title":"x","priority":99}""", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/tasks", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_RejectsDueDateInThePast()
    {
        using var client = _api.ClientFor(UserRole.User);
        var request = new CreateTaskRequest { Title = "late", DueDate = DateTime.UtcNow.AddDays(-2) };

        var response = await client.PostAsJsonAsync("/api/tasks", request, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);       // ArgumentException -> 400 via the middleware
    }

    [SqlServerFact]
    public async Task Create_RejectsAnOwnerThatDoesNotExist()
    {
        using var client = _api.ClientFor(UserRole.Admin);

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "x", UserId = 999999 }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_ReturnsForbidden_WhenANormalUserCreatesATaskForSomeoneElse()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "x", UserId = _api.Seed.AdminId }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_ForAnotherUser_Succeeds_ForAManager()
    {
        using var client = _api.ClientFor(UserRole.Manager);

        var response = await client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest { Title = "Delegated by a manager", UserId = _api.Seed.UserId }, Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TaskResponse>(Json);
        Assert.Equal(_api.Seed.UserId, created!.UserId);
    }

    // ------------------------------------------------------------------ PUT /api/tasks/{id}

    [SqlServerFact]
    public async Task Update_ReturnsNoContent_AndPersistsTheChange_WhenTheOwnerUpdates()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "Before the update");
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new UpdateTaskRequest { Title = "After the update", Priority = TaskPriority.Low, Status = TaskItemStatus.InProgress }, Json);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var fetched = await client.GetFromJsonAsync<TaskResponse>($"/api/tasks/{task.Id}", Json);
        Assert.Equal("After the update", fetched!.Title);
        Assert.Equal("InProgress", fetched.Status);
        Assert.Equal("Low", fetched.Priority);
        Assert.Equal(_api.Seed.UserId, fetched.UserId);       // omitting userId keeps the owner
    }

    [SqlServerFact]
    public async Task Update_ReturnsNotFound_WhenTheTaskDoesNotExist()
    {
        using var client = _api.ClientFor(UserRole.Admin);

        var response = await client.PutAsJsonAsync("/api/tasks/999999", new UpdateTaskRequest { Title = "x" }, Json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Update_ReturnsForbidden_WhenANormalUserUpdatesSomeoneElsesTask()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PutAsJsonAsync($"/api/tasks/{_api.Seed.AdminTaskId}", new UpdateTaskRequest { Title = "hijack" }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Update_ReturnsNoContent_WhenAManagerUpdatesSomeoneElsesTask()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "A user's task");
        using var client = _api.ClientFor(UserRole.Manager);

        var response = await client.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new UpdateTaskRequest { Title = "Edited by the manager", UserId = _api.Seed.UserId }, Json);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Update_ReturnsBadRequest_WhenTheTitleIsEmpty()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "Has a title");
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.PutAsJsonAsync($"/api/tasks/{task.Id}", new UpdateTaskRequest { Title = "" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Update_ReturnsConflict_WhenTheRowVersionIsStale()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "Edited twice");
        using var client = _api.ClientFor(UserRole.User);

        // Two clients read the same version. The first save wins; the second one is stale (Session 12, concurrency).
        var first = await client.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new UpdateTaskRequest { Title = "first writer", RowVersion = task.RowVersion }, Json);
        var second = await client.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new UpdateTaskRequest { Title = "second writer", RowVersion = task.RowVersion }, Json);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    // ------------------------------------------------------------------ DELETE /api/tasks/{id}

    [SqlServerFact]
    public async Task Delete_ReturnsNoContent_AndTheTaskIsGone_WhenAnAdminDeletes()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "To be deleted");
        using var admin = _api.ClientFor(UserRole.Admin);

        var response = await admin.DeleteAsync($"/api/tasks/{task.Id}");
        var afterwards = await admin.GetAsync($"/api/tasks/{task.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterwards.StatusCode);
    }

    [SqlServerFact]
    public async Task Delete_ReturnsNotFound_WhenAnAdminDeletesAMissingTask()
    {
        using var admin = _api.ClientFor(UserRole.Admin);

        var response = await admin.DeleteAsync("/api/tasks/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Delete_ReturnsForbidden_AndTheTaskSurvives_WhenTheUserLacksPermission()   // slide 21 name
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "Must survive");
        using var user = _api.ClientFor(UserRole.User);

        var response = await user.DeleteAsync($"/api/tasks/{task.Id}");
        var afterwards = await user.GetAsync($"/api/tasks/{task.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterwards.StatusCode);
    }
}
