using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TaskMaster.Api.Tests.Support;

/// <summary>
/// Session 17: starts the real application in memory, with Swagger switched on or off, and no database.
/// (Generating the OpenAPI document only reads the controllers' metadata; it never touches SQL Server.)
/// Program.cs reads OpenApi:Enabled while it builds the pipeline, so, as in ErrorTestHost, the value is an environment
/// variable that exists only while the host is being built. Use it from the "Api" collection so it never runs in
/// parallel with another test that builds an application.
/// </summary>
public sealed class OpenApiTestHost : IDisposable
{
    private sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");
    }

    private readonly Factory _factory;

    public OpenApiTestHost(bool openApiEnabled = true)
    {
        const string variable = "OpenApi__Enabled";
        var previous = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, openApiEnabled ? "true" : "false");
        try
        {
            _factory = new Factory();
            _ = _factory.Services;                      // build now, while the variable is set
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    public HttpClient CreateClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>GET /swagger/v1/swagger.json, parsed. The host is disposed afterwards.</summary>
    public static async Task<JsonDocument> FetchDocumentAsync()
    {
        using var host = new OpenApiTestHost(openApiEnabled: true);
        using var client = host.CreateClient();
        var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    public void Dispose() => _factory.Dispose();
}
