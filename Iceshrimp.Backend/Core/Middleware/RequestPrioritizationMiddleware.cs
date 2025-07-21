using System.Net;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;

namespace Iceshrimp.Backend.Core.Middleware;

[UsedImplicitly]
public class RequestPrioritizationMiddleware(
	IOptions<Config.PerformanceSection> config,
	IHostApplicationLifetime appLifetime
) : IMiddlewareService
{
	public static ServiceLifetime Lifetime => ServiceLifetime.Singleton;

	private readonly PrioritySemaphore _semaphore = new(Math.Max(config.Value.ConcurrentRequests, 1));
	
	/**
	 * Requests are prioritized in the following order, highest to lowest
	 * - API GETs (logged in)
	 * - Other API requests (logged in)
	 * - API GETs (logged out)
	 * - Other API requests (logged out)
	 * - Other requests
	 * - Other federation requests
	 * - Federation GETs
	 *
	 * "The next item read from the channel will be the element available in the channel with the lowest priority value."
	 * https://learn.microsoft.com/en-us/dotnet/api/system.threading.channels.channel.createunboundedprioritized?view=net-9.0
	 */
	private static int Prioritize(HttpContext ctx)
	{
		var isFederation = ctx.Request.Headers.Accept.Concat(ctx.Request.Headers.ContentType)
		              .Any(header => header != null && (header.Contains("activity+json") || header.Contains("ld+json")));
		var isWebfinger = ctx.Request.Path.StartsWithSegments("/.well-known/webfinger") || ctx.Request.Path.StartsWithSegments("/.well-known/host-meta");
		if (isFederation || isWebfinger)
		{
			if (ctx.Request.Method is "GET" or "OPTIONS" or "HEAD")
			{
				return 0;
			}
			
			return -1;
		}
		
		var isApi = ctx.Request.Path.StartsWithSegments("/api");
		if (isApi)
		{
			var loginModifier = ctx.GetOauthToken() != null || ctx.GetSession() != null ? 2 : 0;
			if (ctx.Request.Method is "GET" or "OPTIONS" or "HEAD")
			{
				return -4 - loginModifier;
			}
			
			return -3 - loginModifier;
		}

		return -2;
	}

	public async Task InvokeAsync(HttpContext ctx, RequestDelegate next)
	{
		if (config.Value.ConcurrentRequests <= 0)
		{
			await next(ctx);
			return;
		}

		var maxPriority = (ctx.GetOauthToken()?.User.IsAdmin ?? ctx.GetSession()?.User.IsAdmin) == true;
		
		try
		{
			using var cts = CancellationTokenSource
				.CreateLinkedTokenSource(ctx.RequestAborted, appLifetime.ApplicationStopping);

			var priority = maxPriority ? int.MinValue : Prioritize(ctx);
			ctx.Response.Headers.Append("X-Request-Priority", priority.ToString());

			await _semaphore.LimitAsync(priority, cts.Token);
			try
			{
				await next(ctx);
			}
			finally
			{
				_semaphore.Release();
			}
		}
		catch (OperationCanceledException)
		{
			throw new GracefulException(HttpStatusCode.ServiceUnavailable, "Service temporarily unavailable",
			                            "Please try again later", suppressLog: true);
		}
	}
}
