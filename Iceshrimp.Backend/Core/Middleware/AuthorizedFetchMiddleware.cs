using System.Diagnostics.CodeAnalysis;
using System.Net;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Iceshrimp.Backend.Core.Middleware;

public class AuthorizedFetchMiddleware(
	[SuppressMessage("ReSharper", "SuggestBaseTypeForParameterInConstructor")]
	IOptionsSnapshot<Config.SecuritySection> config,
	SystemUserService systemUserSvc,
	FlagService flags,
	SignatureVerificationService sigVerifySvc
) : ConditionalMiddleware<AuthorizedFetchAttribute>, IMiddlewareService
{
	public static ServiceLifetime Lifetime => ServiceLifetime.Scoped;

	private static string? _instanceActorUri;
	private static string? _relayActorUri;

	public async Task InvokeAsync(HttpContext ctx, RequestDelegate next)
	{
		// Ensure we're rendering HTML markup (AsyncLocal)
		flags.SupportsHtmlFormatting.Value = true;
		flags.SupportsInlineMedia.Value    = true;

		// Short-circuit fetches when signature validation is disabled
		if (config.Value is { AuthorizedFetch: false, ValidateRequestSignatures: false })
		{
			await next(ctx);
			return;
		}

		// Short-circuit instance & relay actor fetches
		_instanceActorUri ??= $"/users/{(await systemUserSvc.GetInstanceActorAsync()).Id}";
		_relayActorUri    ??= $"/users/{(await systemUserSvc.GetRelayActorAsync()).Id}";
		if (ctx.Request.Path.Value == _instanceActorUri || ctx.Request.Path.Value == _relayActorUri)
		{
			await next(ctx);
			return;
		}

		// Prevent authenticated responses from ending up in caches, and prevent unauthenticated responses
		// from being returned for authenticated requests
		if (ctx.Request.Headers.ContainsKey("Signature"))
			ctx.Response.Headers.CacheControl = "private, no-store";
		else
			ctx.Response.Headers.Append(HeaderNames.Vary, "Signature");

		var bundleRes = await sigVerifySvc.ParseSignatureAsync(ctx, false);

		// We want to reject blocked instances even if authorized fetch is disabled
		if (bundleRes.TryGetError(out var error) && error is InstanceBlockedException)
			throw error;

		if (bundleRes.TryGetResult(out var bundle))
		{
			var res = await sigVerifySvc.ValidateSignatureAsync(ctx, bundle, false);

			// We want to reject blocked instances even if authorized fetch is disabled
			if (res.TryGetError(out error) && error is InstanceBlockedException)
				throw error;

			if (res.TryGetResult(out var user) && user.Value != null)
			{
				ctx.SetActor(user.Value);
				await next(ctx);
			}
		}

		if (config.Value.AuthorizedFetch)
		{
			if (error != null) throw error;
			throw new GracefulException(HttpStatusCode.Forbidden, "Request signature validation failed");
		}

		await next(ctx);
	}
}

public class AuthorizedFetchAttribute : Attribute;

public static partial class HttpContextExtensions
{
	private const string ActorKey = "auth-fetch-user";

	extension(HttpContext ctx)
	{
		internal void SetActor(User actor)
		{
			ctx.Items.Add(ActorKey, actor);
		}

		public User? GetActor()
		{
			ctx.Items.TryGetValue(ActorKey, out var actor);
			return actor as User;
		}
	}
}
