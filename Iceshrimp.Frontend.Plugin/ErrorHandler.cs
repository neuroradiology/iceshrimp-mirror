using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Frontend.Plugin.Pages.Shared;
using Iceshrimp.Shared.Schemas.Web;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Iceshrimp.Frontend.Plugin;

[UsedImplicitly]
public class ErrorHandler(
    EndpointDataSource endpointData,
    IServiceScopeFactory scopeFactory
) : IFrontendErrorHandler
{
    public async Task Handle(HttpContext ctx, ErrorResponse payload)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        // Creates a new temporary service provider for error handling purposes.
        // This is necessary to make HTML error pages work when the Blazor SSR pipeline has already been used for this request.
        var oldServices = ctx.RequestServices;
        ctx.RequestServices = scope.ServiceProvider;
        ctx.Response.Headers.Remove("blazor-enhanced-nav");

        // This is necessary to make static assets work when using RazorComponentResult in middleware
        var index = endpointData.Endpoints.First(p => p is RouteEndpoint { RoutePattern.RawText: "/" });
        ctx.SetEndpoint(index);

        // Render the error page statically
        await new RazorComponentResult<ErrorPage>(new { Error = payload }).ExecuteAsync(ctx);

        // Restore old service provider in case the response pipeline needs it
        ctx.RequestServices = oldServices;
    }
}
