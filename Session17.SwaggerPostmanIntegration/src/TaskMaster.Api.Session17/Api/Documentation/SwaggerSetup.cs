using System.Reflection;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace TaskMaster.Api.Documentation;

/// <summary>
/// Session 17, slides 4-6 and 11-12. Everything about the OpenAPI document and Swagger UI lives here, so Program.cs
/// stays readable and a student can find "where is Swagger configured?" in one place.
///
/// OpenAPI = the specification (a JSON document describing the API). Swagger = the tools: Swashbuckle generates the
/// document from the controllers; Swagger UI renders it as a page you can click through and execute requests from.
/// </summary>
public static class SwaggerSetup
{
    public const string DocumentName = "v1";
    public const string BearerSchemeName = "Bearer";
    public const string OpenApiConfigKey = "OpenApi:Enabled";

    public static IServiceCollection AddTaskMasterSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            // Slide 6/7: the document's own description: title, version, and what a client must know before calling.
            options.SwaggerDoc(DocumentName, new OpenApiInfo
            {
                Title = "TaskMaster API",
                Version = "v1",
                Description =
                    "Task management API of the TaskMaster course.\n\n" +
                    "**Authentication.** Call `POST /api/auth/login`, then click **Authorize** and paste the `accessToken` " +
                    "(without the word Bearer). Swagger UI sends it as `Authorization: Bearer <token>` (slide 12).\n\n" +
                    "**Errors.** Every error is `application/problem+json` (RFC 9457) with a `traceId`. " +
                    "The same id is in the `X-Trace-Id` response header and in the server log: quote it when you report a problem.\n\n" +
                    "**Operations.** `GET /health/live` and `GET /health/ready` are for monitoring and are not listed here.\n\n" +
                    "**Demo users (Development only):** asha (Admin), rohan (Manager), meera (User); see the README.",
                Contact = new OpenApiContact { Name = "TaskMaster course" }
            });

            // Slides 7-8: the /// comments of controllers and DTOs become summaries, descriptions and examples.
            // The file is produced by <GenerateDocumentationFile> in the .csproj. If it is missing, Swagger still works,
            // it just shows less text (OpenApiDocumentTests would then fail on missing summaries).
            // The file sits next to the API's .dll. (In the test project that is the test's bin folder: the build copies it there.)
            var assembly = typeof(SwaggerSetup).Assembly;
            var xmlFile = $"{assembly.GetName().Name}.xml";
            foreach (var folder in new[] { Path.GetDirectoryName(assembly.Location), AppContext.BaseDirectory })
            {
                var xmlPath = folder is null ? null : Path.Combine(folder, xmlFile);
                if (xmlPath is not null && File.Exists(xmlPath))
                {
                    options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
                    break;
                }
            }

            options.SupportNonNullableReferenceTypes();

            // Slides 11-12: a Bearer security scheme: type http, scheme bearer, format JWT.
            // This only DEFINES the scheme (it gives you the Authorize button).
            options.AddSecurityDefinition(BearerSchemeName, new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the accessToken from POST /api/auth/login. Never paste a production token into a shared screenshot."
            });

            // Which operations USE the scheme (the padlock icon) is decided per operation, from [Authorize]/[AllowAnonymous]:
            // login and the health checks show no padlock. (Session 13 used one global requirement: every endpoint, even login, showed a padlock.)
            options.OperationFilter<AuthorizeAndErrorsOperationFilter>();
        });

        return services;
    }

    public static WebApplication UseTaskMasterSwagger(this WebApplication app)
    {
        app.UseSwagger();                       // serves /swagger/v1/swagger.json: the OpenAPI document
        app.UseSwaggerUI(options =>             // serves /swagger: the interactive page that reads that document
        {
            options.SwaggerEndpoint($"{DocumentName}/swagger.json", "TaskMaster API v1");   // relative: works behind a path prefix
            options.DocumentTitle = "TaskMaster API";
            options.DisplayRequestDuration();
            // EnablePersistAuthorization() is NOT turned on: it would keep the token in the browser's localStorage (slide 11).
        });
        return app;
    }
}
