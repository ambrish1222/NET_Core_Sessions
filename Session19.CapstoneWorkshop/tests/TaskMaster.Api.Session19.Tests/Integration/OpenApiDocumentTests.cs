using System.Net;
using System.Text.Json;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Session 17, Exercise 1 ("Document the Task API"), as tests: the generated OpenAPI document is the contract, so the
/// contract is checked like code. If someone adds an endpoint and forgets its summary or its error responses, or exposes
/// an entity, or changes a DTO, one of these fails.
///
/// No SQL Server is needed. They sit in the "Api" collection only because OpenApiTestHost briefly sets an environment variable.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class OpenApiDocumentTests
{
    // One document for the whole class: it is generated once, and the tests below only read it.
    private static readonly Lazy<JsonDocument> Document = new(() => OpenApiTestHost.FetchDocumentAsync().GetAwaiter().GetResult());

    private static JsonElement Doc => Document.Value.RootElement;
    private static JsonElement Paths => Doc.GetProperty("paths");
    private static JsonElement Schemas => Doc.GetProperty("components").GetProperty("schemas");

    private static readonly string[] HttpMethods = ["get", "post", "put", "delete", "patch"];

    /// <summary>Every (path, method, operation) of the document.</summary>
    private static IEnumerable<(string Path, string Method, JsonElement Operation)> Operations()
    {
        foreach (var path in Paths.EnumerateObject())
            foreach (var method in path.Value.EnumerateObject().Where(m => HttpMethods.Contains(m.Name)))
                yield return (path.Name, method.Name, method.Value);
    }

    /// <summary>Path matching ignores case: the route template "api/[controller]" is documented as /api/Tasks but served at /api/tasks.</summary>
    private static JsonElement Operation(string method, string path)
    {
        var match = Operations().Where(o => o.Method == method && string.Equals(o.Path, path, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.True(match.Count == 1, $"{method.ToUpperInvariant()} {path} is not documented exactly once. Documented: " +
            string.Join(", ", Operations().Select(o => $"{o.Method.ToUpperInvariant()} {o.Path}")));
        return match[0].Operation;
    }

    // ------------------------------------------------------------------ the document itself (slides 4-5)

    [Fact]
    public void TheDocument_IsOpenApi3_WithATitleAndAVersion()
    {
        Assert.StartsWith("3.", Doc.GetProperty("openapi").GetString());
        Assert.Equal("TaskMaster API", Doc.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("v1", Doc.GetProperty("info").GetProperty("version").GetString());
        Assert.Contains("Authorize", Doc.GetProperty("info").GetProperty("description").GetString());
    }

    [Fact]
    public async Task SwaggerUi_IsServed_WithoutTheStrictApiContentSecurityPolicy()
    {
        using var host = new OpenApiTestHost();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("TaskMaster API", await response.Content.ReadAsStringAsync());
        // "default-src 'none'" would stop the page from loading its own scripts and styles (Session 14, SecurityHeadersMiddleware).
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Theory]
    [InlineData("/swagger/v1/swagger.json")]
    [InlineData("/swagger/index.html")]
    public async Task WhenSwaggerIsSwitchedOff_NeitherTheDocumentNorTheUiExists(string url)
    {
        // Slide 5: "Production exposure should be a deliberate security decision." Off is the default outside Development.
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ------------------------------------------------------------------ every endpoint is documented (slides 7-8)

    [Fact]
    public void OnlyTheApiContractIsDocumented_NotTheOperationalEndpoints()
    {
        Assert.All(Operations(), o => Assert.StartsWith("/api/", o.Path));
        Assert.DoesNotContain(Operations(), o => o.Path.Contains("debug") || o.Path.Contains("health"));
    }

    [Fact]
    public void EveryOperation_HasASummary_AndAUniqueOperationId()
    {
        var operations = Operations().ToList();
        Assert.NotEmpty(operations);

        foreach (var (path, method, operation) in operations)
        {
            var label = $"{method.ToUpperInvariant()} {path}";
            Assert.True(operation.TryGetProperty("summary", out var summary) && !string.IsNullOrWhiteSpace(summary.GetString()),
                $"{label} has no summary. Add a /// <summary> comment to the action (is TaskMaster.Api.Session19.xml next to the dll?).");
            Assert.True(operation.TryGetProperty("operationId", out var id) && !string.IsNullOrWhiteSpace(id.GetString()),
                $"{label} has no operationId. Add Name = \"...\" to its Http attribute.");
        }

        var ids = operations.Select(o => o.Operation.GetProperty("operationId").GetString()).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    /// <summary>
    /// The documented status codes of every endpoint (Exercise 1: "Document 200/201/204/400/401/403/404 responses as appropriate").
    /// This table is also the list to check Postman against.
    /// </summary>
    public static TheoryData<string, string, string> DocumentedStatusCodes => new()
    {
        { "get",    "/api/Tasks",                              "200 400 401" },
        { "get",    "/api/Tasks/{id}",                         "200 401 404" },
        { "post",   "/api/Tasks",                              "201 400 401 403" },
        { "put",    "/api/Tasks/{id}",                         "204 400 401 403 404 409" },
        { "delete", "/api/Tasks/{id}",                         "204 401 403 404" },
        { "post",   "/api/auth/login",                         "200 400 401 429" },
        { "get",    "/api/auth/me",                            "200 401" },
        { "post",   "/api/Users",                              "201 400 401 403" },
        { "get",    "/api/Users/{id}",                         "200 401 404" },
        { "get",    "/api/Users/{id}/tasks",                   "200 401 404" },
        { "post",   "/api/Users/{fromUserId}/transfer-tasks/{toUserId}", "200 400 401 403 404 500" },
    };

    [Theory]
    [MemberData(nameof(DocumentedStatusCodes))]
    public void EveryEndpoint_DocumentsItsStatusCodes(string method, string path, string expected)
    {
        var responses = Operation(method, path).GetProperty("responses").EnumerateObject().Select(r => r.Name).OrderBy(c => c).ToArray();

        Assert.Equal(expected.Split(' ').OrderBy(c => c).ToArray(), responses);
    }

    [Fact]
    public void EveryErrorResponse_IsDocumentedAsProblemJson_WithAProblemDetailsSchema()
    {
        foreach (var (path, method, operation) in Operations())
            foreach (var response in operation.GetProperty("responses").EnumerateObject().Where(r => int.Parse(r.Name) >= 400))
            {
                var label = $"{method.ToUpperInvariant()} {path} {response.Name}";
                Assert.True(response.Value.TryGetProperty("content", out var content), $"{label} documents no body.");
                Assert.True(content.TryGetProperty("application/problem+json", out var media), $"{label} is not application/problem+json.");
                var reference = media.GetProperty("schema").GetProperty("$ref").GetString();
                Assert.Contains("ProblemDetails", reference);   // ProblemDetails or ValidationProblemDetails
            }
    }

    [Fact]
    public void EveryResponse_DocumentsTheTraceIdHeader()
    {
        foreach (var (path, method, operation) in Operations())
            foreach (var response in operation.GetProperty("responses").EnumerateObject())
                Assert.True(response.Value.TryGetProperty("headers", out var headers) && headers.TryGetProperty("X-Trace-Id", out _),
                    $"{method.ToUpperInvariant()} {path} {response.Name} does not document X-Trace-Id.");
    }

    // ------------------------------------------------------------------ JWT in Swagger (slides 11-12)

    [Fact]
    public void TheBearerScheme_IsHttpBearerJwt()
    {
        var scheme = Doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");

        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
    }

    [Fact]
    public void ProtectedEndpoints_ShowThePadlock_AndLoginDoesNot()
    {
        foreach (var (path, method, operation) in Operations())
        {
            var hasSecurity = operation.TryGetProperty("security", out var security) && security.GetArrayLength() > 0;
            var isLogin = path == "/api/auth/login";

            Assert.True(hasSecurity != isLogin,
                isLogin ? "Login is public and must not show a padlock." : $"{method.ToUpperInvariant()} {path} needs a Bearer token but shows no padlock.");
            if (hasSecurity)
                Assert.True(security[0].TryGetProperty("Bearer", out _));
        }
    }

    // ------------------------------------------------------------------ request and response contracts (slides 9-10)

    [Fact]
    public void TaskResponse_IsExactlyTheContract_AndEntitiesAreNotExposed()
    {
        var properties = Schemas.GetProperty("TaskResponse").GetProperty("properties").EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "createdAt", "createdByUserId", "description", "dueDate", "id", "priority", "rowVersion", "status", "title", "updatedAt", "userId" }, properties);

        var schemaNames = Schemas.EnumerateObject().Select(s => s.Name).ToList();
        Assert.DoesNotContain("TaskItem", schemaNames);     // the entity
        Assert.DoesNotContain("User", schemaNames);         // the entity
    }

    [Fact]
    public void NoSchema_MentionsAPasswordHash()
    {
        Assert.DoesNotContain("passwordHash", Doc.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreateTaskRequest_DocumentsItsValidationRules()
    {
        var schema = Schemas.GetProperty("CreateTaskRequest");

        Assert.Contains("title", schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()));
        var title = schema.GetProperty("properties").GetProperty("title");
        Assert.Equal(200, title.GetProperty("maxLength").GetInt32());
        Assert.True(title.TryGetProperty("example", out _), "title has no example: is the <example> tag in the XML comment?");
    }

    [Fact]
    public void LoginRequest_RequiresUsernameAndPassword()
    {
        var required = Schemas.GetProperty("LoginRequest").GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToArray();

        Assert.Contains("username", required);
        Assert.Contains("password", required);
    }

    [Fact]
    public void Enums_AreDocumentedByName_NotByNumber()
    {
        // JsonStringEnumConverter is registered in Program.cs; the document must show what a client really sends.
        var priority = Schemas.GetProperty("TaskPriority");
        Assert.Equal("string", priority.GetProperty("type").GetString());
        Assert.Equal(new[] { "Low", "Medium", "High" }, priority.GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToArray());

        var status = Schemas.GetProperty("TaskItemStatus");
        Assert.Equal(new[] { "Pending", "InProgress", "Completed" }, status.GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToArray());
    }

    [Fact]
    public void TheListEndpoint_DocumentsItsQueryParameters_WithTheirLimits()
    {
        var parameters = Operation("get", "/api/Tasks").GetProperty("parameters").EnumerateArray().ToList();
        var names = parameters.Select(p => p.GetProperty("name").GetString()).ToList();

        Assert.Equal(new[] { "descending", "pageNumber", "pageSize", "sortBy", "status" }, names.OrderBy(n => n).ToArray());
        Assert.All(parameters, p => Assert.Equal("query", p.GetProperty("in").GetString()));
        var pageSize = parameters.Single(p => p.GetProperty("name").GetString() == "pageSize").GetProperty("schema");
        Assert.Equal(1, pageSize.GetProperty("minimum").GetInt32());
        Assert.Equal(50, pageSize.GetProperty("maximum").GetInt32());
    }
}
