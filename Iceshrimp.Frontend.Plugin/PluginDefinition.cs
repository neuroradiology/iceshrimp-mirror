using System.Diagnostics.CodeAnalysis;
using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Backend.SignalR;
using Iceshrimp.Frontend.Plugin.Extensions;
using Iceshrimp.Frontend.Plugin.Middleware;
using Iceshrimp.Frontend.Plugin.Pages.Shared;
using Iceshrimp.Shared.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Iceshrimp.Frontend.Plugin;

[SuppressMessage("ReSharper", "UnusedType.Global", Justification = "Instantiated at runtime")]
public sealed class FrontendPlugin : IPlugin
{
    // Must be unique between all installed plugins, generate using `uuidgen` cli tool
    public Guid   Id      => Guid.Parse("f7eb0d35-bc1b-4da8-94db-0b6b2f710a57");
    public string Name    => "Iceshrimp.NET Frontend";
    public string Version => VersionHelpers.VersionInfo.Value.Version;

    public WebApplicationBuilder BuilderHook(WebApplicationBuilder builder)
    {
        builder.Services.AddRazorComponents();
        builder.Services.AddScoped<IFrontendErrorHandler, ErrorHandler>();
        builder.Services.PostConfigure<RazorComponentsServiceOptions>(BlazorSsrHandoffMiddleware.DisableBlazorJsInitializers);

        builder.Configuration[WebHostDefaults.StaticWebAssetsKey] = "plugins/v1/Iceshrimp.Frontend.Plugin.staticwebassets.runtime.json";
        builder.WebHost.UseStaticWebAssets();
        return builder;
    }

    public WebApplication AppHook(WebApplication app)
    {
        #if DEBUG
        if (app.Environment.IsDevelopment())
            app.UseWebAssemblyDebugging();
        #endif

        app.UseMiddleware<BlazorSsrHandoffMiddleware>();
        
        app.MapStaticAssetsWithTransparentDecompression();
        app.MapHub<StreamingHub>("/hubs/streaming");
        app.MapRazorComponents<RootComponent>().WithStaticAssets();
        app.MapFrontendRoutes<FrontendSPA>();

        return app;
    }

    public static Task Initialize()
    {
        return Task.CompletedTask;
    }
}
