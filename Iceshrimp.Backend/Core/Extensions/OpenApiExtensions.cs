using Iceshrimp.Backend.Controllers.Federation.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Schemas;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Shared.Schemas.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;

namespace Iceshrimp.Backend.Core.Extensions;

public static class OpenApiExtensions
{
    public static void AddFilters(this OpenApiOptions options)
    {
        options.ShouldInclude = description => description.ShouldInclude(options);
        options.AddDocumentTransformer<PossibleErrorsTransformer>();
        options.AddOperationTransformer<PossibleErrorsTransformer>();
        options.AddDocumentTransformer<AuthorizeCheckTransformer>();
        options.AddOperationTransformer<AuthorizeCheckTransformer>();
    }

    private static bool ShouldInclude(this ApiDescription description, OpenApiOptions options) =>
        options.DocumentName switch
        {
            "iceshrimp" => description.ActionDescriptor.EndpointMetadata.Any(p => p is ApiControllerAttribute)
                           && !description.ActionDescriptor.EndpointMetadata.Any(p =>
                               p is FederationApiControllerAttribute or MastodonApiControllerAttribute),
            "federation" =>
                description.ActionDescriptor.EndpointMetadata.Any(p => p is FederationApiControllerAttribute),
            "mastodon" => description.ActionDescriptor.EndpointMetadata.Any(p => p is MastodonApiControllerAttribute),
            _          => false,
        };
}

internal class PossibleErrorsTransformer : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    public async Task TransformAsync(
        OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken
    )
    {
        var type   = context.DocumentName == "mastodon" ? typeof(MastodonErrorResponse) : typeof(ErrorResponse);
        var schema = await context.GetOrCreateSchemaAsync(type, cancellationToken: cancellationToken);
        document.AddComponent(type.Name, schema);
    }

    public Task TransformAsync(
        OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken
    )
    {
        var attribute = context.Description.ActionDescriptor.EndpointMetadata
                               .OfType<ProducesErrorsAttribute>()
                               .FirstOrDefault();

        if (attribute == null) return Task.CompletedTask;

        var type = context.DocumentName == "mastodon" ? typeof(MastodonErrorResponse) : typeof(ErrorResponse);

        foreach (var status in attribute.StatusCodes.Distinct())
        {
            var res = new OpenApiResponse
            {
                Description = ReasonPhrases.GetReasonPhrase((int)status),
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new() { Schema = new OpenApiSchemaReference(type.Name) }
                }
            };

            operation.Responses ??= [];
            operation.Responses.Remove(((int)status).ToString());
            operation.Responses.Add(((int)status).ToString(), res);
        }

        return Task.CompletedTask;
    }
}

internal class AuthorizeCheckTransformer : IOpenApiDocumentTransformer,  IOpenApiOperationTransformer
{
    private const string Web401 =
        """
        {
          "statusCode": 401,
          "error": "Unauthorized",
          "message": "This method requires an authenticated user"
        }
        """;

    private const string Web403 =
        """
        {
          "statusCode": 403,
          "error": "Forbidden",
          "message": "This action is outside the authorized scopes"
        }
        """;

    private const string Masto401 =
        """
        {
          "error": "This method requires an authenticated user"
        }
        """;

    private const string Masto403 =
        """
        {
          "message": "This action is outside the authorized scopes"
        }
        """;

    private static readonly OpenApiResponseReference Ref401 = new("error-401");
    private static readonly OpenApiResponseReference Ref403 = new("error-403");

    private static readonly OpenApiResponse MastoRes401 = new()
    {
        Description = ReasonPhrases.GetReasonPhrase(401),
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new()
            {
                Example = Masto401, Schema = new OpenApiSchemaReference(nameof(MastodonErrorResponse))
            }
        }
    };

    private static readonly OpenApiResponse MastoRes403 = new()
    {
        Description = ReasonPhrases.GetReasonPhrase(403),
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new()
            {
                Example = Masto403, Schema = new OpenApiSchemaReference(nameof(MastodonErrorResponse))
            }
        }
    };

    private static readonly OpenApiResponse WebRes401 = new()
    {
        Description = ReasonPhrases.GetReasonPhrase(401),
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new()
            {
                Example = Web401, Schema = new OpenApiSchemaReference(nameof(ErrorResponse))
            }
        }
    };

    private static readonly OpenApiResponse WebRes403 = new()
    {
        Description = ReasonPhrases.GetReasonPhrase(403),
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new()
            {
                Example = Web403, Schema = new OpenApiSchemaReference(nameof(ErrorResponse))
            }
        }
    };

    private static readonly OpenApiSecurityScheme MastoSecurity = new()
    {
        Name = "Authorization token", In = ParameterLocation.Header, Type = SecuritySchemeType.Http, Scheme = "bearer",
    };

    private static readonly OpenApiSecurityScheme WebSecurity = new()
    {
        Name = "Authorization token", In = ParameterLocation.Header, Type = SecuritySchemeType.Http, Scheme = "bearer",
    };

    public Task TransformAsync(
        OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken
    )
    {
        if (context.DocumentName == "mastodon")
        {
            document.AddComponent("mastodon", MastoSecurity);
            document.AddComponent(Ref401.Reference.Id!, MastoRes401);
            document.AddComponent(Ref403.Reference.Id!, MastoRes403);
        }
        else
        {
            document.AddComponent("iceshrimp", WebSecurity);
            document.AddComponent(Ref401.Reference.Id!, WebRes401);
            document.AddComponent(Ref403.Reference.Id!, WebRes403);
        }

        return Task.CompletedTask;
    }

    public Task TransformAsync(
        OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken
    )
    {
        var authenticateAttribute = context.Description.ActionDescriptor.EndpointMetadata
                                           .OfType<AuthenticateAttribute>()
                                           .FirstOrDefault();

        if (authenticateAttribute == null) return Task.CompletedTask;

        var authorizeAttribute = context.Description.ActionDescriptor.EndpointMetadata
                                        .OfType<AuthorizeAttribute>()
                                        .FirstOrDefault();

        var securityRef =
            new OpenApiSecuritySchemeReference(context.DocumentName == "mastodon" ? "mastodon" : "iceshrimp",
                                               context.Document);

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement { [securityRef] = [] });

        if (authorizeAttribute == null) return Task.CompletedTask;

        operation.Responses ??= new OpenApiResponses();
        operation.Responses.Remove("401");
        operation.Responses.Add("401", Ref401);

        if (authorizeAttribute is { AdminRole: false, ModeratorRole: false, Scopes.Length: 0 }
            && authenticateAttribute is { AdminRole: false, ModeratorRole: false, Scopes.Length: 0 })
            return Task.CompletedTask;

        var scopes = authorizeAttribute.Scopes.Concat(authenticateAttribute.Scopes)
                                       .Distinct()
                                       .Select(s => $"`{s}`")
                                       .ToList();

        var description = operation.Description ?? "";
        if (authorizeAttribute.AdminRole || authenticateAttribute.AdminRole)
            description += "\n\nRequires role: *Admin*";
        else if (authorizeAttribute.ModeratorRole || authenticateAttribute.ModeratorRole)
            description += "\n\nRequires role: *Moderator*";
        else if (scopes.Count != 0)
            description += "\n\nRequires scopes: " + string.Join(", ", scopes);

        operation.Description = description.Trim();

        operation.Responses.Remove("403");
        operation.Responses.Add("403", Ref403);

        return Task.CompletedTask;
    }
}
