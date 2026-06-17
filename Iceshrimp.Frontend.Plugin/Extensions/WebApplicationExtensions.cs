using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Iceshrimp.Frontend.Plugin;

public static class WebApplicationExtensions
{
    extension(IEndpointRouteBuilder endpoints)
    {
        public void MapFrontendRoutes<TComponent>() where TComponent : IComponent
        {
            endpoints = endpoints.WithStaticAssets();
            endpoints.MapFallbackToRazorComponent<TComponent>("/@{user}").CacheOutput().WithOrder(int.MaxValue - 1);
            endpoints.MapFallbackToRazorComponent<TComponent>().CacheOutput().WithOrder(int.MaxValue - 2);
            endpoints.MapFallbackToRazorComponent<TComponent>("/@{user}@{host}").CacheOutput().WithOrder(int.MaxValue);
        }

        public IEndpointConventionBuilder MapFallbackToRazorComponent<TComponent>(
            [StringSyntax("Route")] string? route = null
        ) where TComponent : IComponent
        {
            return route == null
                ? endpoints.MapFallback(() => new RazorComponentResult<TComponent>())
                : endpoints.MapFallback(route, () => new RazorComponentResult<TComponent>());
        }
        
		// Temporary fix until https://github.com/dotnet/aspnetcore/issues/63398 is merged upstream
        public RouteGroupBuilder WithStaticAssets(string? staticAssetsManifestPath = null)
        {
            var resources = new List<ResourceAsset>();

            foreach (var descriptor in StaticAssetsEndpointDataSourceHelper.ResolveStaticAssetDescriptors(endpoints, null))
            {
                string? label     = null;
                string? integrity = null;

                if (descriptor.Selectors.Count != 0)
                {
                    continue;
                }

                var foundProperties = 0;

                foreach (var property in descriptor.Properties)
                {
                    if (property.Name.Equals("label", StringComparison.OrdinalIgnoreCase))
                    {
                        label = property.Value;
                        foundProperties++;
                    }
                    else if (property.Name.Equals("integrity", StringComparison.OrdinalIgnoreCase))
                    {
                        integrity = property.Value;
                        foundProperties++;
                    }
                }

                if (label != null || integrity != null)
                {
                    var properties = new ResourceAssetProperty[foundProperties];
                    var index      = 0;
                    if (label != null)
                    {
                        properties[index++] = new("label", label);
                    }

                    if (integrity != null)
                    {
                        properties[index] = new("integrity", integrity);
                    }

                    resources.Add(new ResourceAsset(descriptor.Route, properties));
                }
                else
                {
                    resources.Add(new ResourceAsset(descriptor.Route));
                }
            }

            resources.Sort((a, b) => string.Compare(a.Url, b.Url, StringComparison.Ordinal));

            return endpoints.MapGroup(string.Empty).WithMetadata(new ResourceAssetCollection(new ResourceAssetCollection(resources)));
        }
    }
}
