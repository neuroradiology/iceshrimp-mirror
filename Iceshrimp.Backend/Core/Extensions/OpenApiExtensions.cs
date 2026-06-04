using Iceshrimp.Backend.Controllers.Federation.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Iceshrimp.Backend.Core.Extensions;

public static class OpenApiExtensions
{
    public static void AddSecurityScheme(this OpenApiDocument document, string name, OpenApiSecurityScheme scheme)
    {
        document.Components                 ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes.Add(name, scheme);
    }

    public static bool ShouldInclude(this ApiDescription description, OpenApiOptions options) =>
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
