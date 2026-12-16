using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace TaskMaster.Api.Documentation;

/// <summary>
/// Looks at every endpoint once and completes its documentation (slides 7, 11 and 17):
///   1. [Authorize] without [AllowAnonymous]  -> the Bearer padlock, and a documented 401.
///   2. [Authorize] with a policy or roles    -> a documented 403 (a valid token that lacks the permission).
///   3. Every response gets the X-Trace-Id header (Session 16), so a client developer knows it exists.
/// Responses the controller already declared with [ProducesResponseType] are never replaced, only completed.
/// </summary>
public sealed class AuthorizeAndErrorsOperationFilter : IOperationFilter
{
    public const string TraceHeader = "X-Trace-Id";
    private const string ProblemJson = "application/problem+json";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;

        var isAnonymous = metadata.OfType<IAllowAnonymous>().Any();
        var authorizeData = metadata.OfType<IAuthorizeData>().ToList();
        var requiresAuth = authorizeData.Count > 0 && !isAnonymous;

        if (requiresAuth)
        {
            operation.Security = new List<OpenApiSecurityRequirement>
            {
                new()
                {
                    [new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = SwaggerSetup.BearerSchemeName
                        }
                    }] = Array.Empty<string>()
                }
            };

            AddProblemResponse(operation, context, "401", "No token, an invalid token or an expired token.");

            var hasPolicyOrRole = authorizeData.Any(a =>
                !string.IsNullOrEmpty(a.Policy) || !string.IsNullOrEmpty(a.Roles));
            if (hasPolicyOrRole)
                AddProblemResponse(operation, context, "403", "A valid token, but it does not have the required permission.");
        }

        foreach (var response in operation.Responses.Values)
        {
            response.Headers ??= new Dictionary<string, OpenApiHeader>();
            response.Headers.TryAdd(TraceHeader, new OpenApiHeader
            {
                Description = "Id of this request. The same value is in the server log and, for errors, in the traceId field.",
                Schema = new OpenApiSchema { Type = "string" }
            });
        }
    }

    private static void AddProblemResponse(OpenApiOperation operation, OperationFilterContext context, string status, string description)
    {
        if (operation.Responses.ContainsKey(status))
            return;

        var schema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository);
        operation.Responses[status] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                [ProblemJson] = new OpenApiMediaType { Schema = schema }
            }
        };
    }
}
