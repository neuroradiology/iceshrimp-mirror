using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Federation.ActivityStreams;
using Iceshrimp.Backend.Core.Federation.ActivityStreams.Types;
using Iceshrimp.Backend.Core.Federation.Cryptography;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Iceshrimp.Backend.Core.Middleware;

public class InboxValidationMiddleware(
    [SuppressMessage("ReSharper", "SuggestBaseTypeForParameterInConstructor")]
    IOptionsSnapshot<Config.SecuritySection> config,
    UserService userSvc,
    ActivityPub.FederationControlService fedCtrlSvc,
    ILogger<InboxValidationMiddleware> logger,
    IHostApplicationLifetime appLifetime,
    SignatureVerificationService sigVerifySvc
) : ConditionalMiddleware<InboxValidationAttribute>, IMiddlewareService
{
    private static readonly JsonSerializerSettings JsonSerializerSettings =
        new() { DateParseHandling = DateParseHandling.None };

    public static ServiceLifetime Lifetime => ServiceLifetime.Scoped;

    public async Task InvokeAsync(HttpContext ctx, RequestDelegate next)
    {
        var request = ctx.Request;
        var ct      = appLifetime.ApplicationStopping;

        if (request is not { ContentType: not null, ContentLength: > 0 })
            throw GracefulException.UnprocessableEntity("Inbox request must have a body");

        var bundleRes = await sigVerifySvc.ParseSignatureAsync(ctx, true);

        // We want to reject blocked instances even if authorized fetch is disabled
        if (bundleRes.TryGetError(out var error) && error is InstanceBlockedException)
            throw error;

        var body = await new StreamReader(request.Body).ReadToEndAsync(ct);
        request.Body.Seek(0, SeekOrigin.Begin);

        JToken parsed;
        try
        {
            parsed = JToken.Parse(body);
        }
        catch (Exception e)
        {
            logger.LogDebug("Failed to parse ASObject ({error}), skipping", e.Message);
            return;
        }

        JArray? expanded;
        try
        {
            expanded = LdHelpers.Expand(parsed);
            if (expanded == null) throw new Exception("Failed to expand ASObject");
        }
        catch (Exception e)
        {
            logger.LogDebug("Failed to expand ASObject ({error}), skipping", e.Message);
            return;
        }

        ASObject? obj;
        try
        {
            obj = ASObject.Deserialize(expanded);
            if (obj == null) throw new Exception("Failed to deserialize ASObject");
        }
        catch (Exception e)
        {
            throw GracefulException
                .UnprocessableEntity($"Failed to deserialize request body as ASObject: {e.Message}");
        }

        if (obj is not ASActivity activity)
            throw new GracefulException(HttpStatusCode.UnprocessableEntity,
                                        "Request body is not an ASActivity", $"Type: {obj.Type}");
        
        var contentType = MediaTypeHeaderValue.Parse(request.ContentType);
        if (!ActivityPub.ActivityFetcherService.IsValidActivityContentType(contentType))
            throw new Exception("Request body is not an activity");

        if (activity.Actor == null)
            throw new Exception("Activity has no actor");
        if (await fedCtrlSvc.ShouldBlockAsync(new Uri(activity.Actor.Id).Host))
            throw new GracefulException(HttpStatusCode.Forbidden, "Forbidden", "Instance is blocked",
                                        suppressLog: true);

        var verified = false;
        if (bundleRes.TryGetResult(out var bundle))
        {
            var res = await sigVerifySvc.ValidateSignatureAsync(ctx, bundle, obj is ASDelete);
            if (res.TryGetResult(out var user) && user.Value != null)
            {
                ctx.SetActor(user.Value);
                verified = true;
            }

            if (res.TryGetError(out error))
            {
                if (error is InstanceBlockedException)
                    throw error;

                // TODO: removed https://iceshrimp.dev/iceshrimp/Iceshrimp.NET/src/commit/8007393f5cc4bd5cd537abe4136d7ffddcb21661/Iceshrimp.Backend/Core/Middleware/InboxValidationMiddleware.cs#:~:text=%28key%3F%2EUser%2EUri%20%21%3D%20null%20%26%26%20activity%2EActor%3F%2EId%20%21%3D%20key%2EUser%2EUri%29
                // make sure it's OK
                if (activity is ASDelete || config.Value.AcceptLdSignatures)
                {
                    logger.LogDebug("Trying LD signature next...");

                    try
                    {
                        // We need to re-run deserialize & expand with date time handling disabled for JSON-LD canonicalization to work correctly
                        var rawDeserialized = JsonConvert.DeserializeObject<JObject?>(body, JsonSerializerSettings);
                        var rawExpanded     = LdHelpers.Expand(rawDeserialized);
                        if (rawExpanded == null)
                            throw new Exception("Failed to expand activity for LD signature processing");

                        var signature = LdSignature.GetSignature(rawExpanded);
                        if (signature?.Creator?.Id == null || new Uri(signature.Creator.Id).Host != new Uri(activity.Actor.Id).Host)
                            throw new Exception("LD signature does not have a valid key ID");

                        var keyRes   = await sigVerifySvc.GetPublicKeyAsync(signature.Creator.Id, activity is ASDelete, ct);
                        if (keyRes.TryGetResult(out var key))
                        {
                            verified = await LdSignature.VerifyAsync(rawExpanded, signature, key.KeyPem);
                            logger.LogDebug("LdSignature.VerifyAsync returned {result} for actor {id}",
                                            verified, activity.Actor.Id);
                            if (!verified)
                            {
                                logger.LogDebug("Refetching user key...");
                                key      = await userSvc.UpdateUserPublicKeyAsync(key);
                                verified = await LdSignature.VerifyAsync(rawExpanded, signature, key.KeyPem);
                                logger.LogDebug("LdSignature.VerifyAsync returned {result} for actor {id}",
                                                verified, activity.Actor.Id);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        if (e is AuthFetchException afe) throw GracefulException.Accepted(afe.Message);
                        if (e is GracefulException { SuppressLog: true }) throw;
                        logger.LogError("Error validating JSON-LD signature: {error}", e.Message);
                    }
                }

                if (!verified)
                    throw new GracefulException(HttpStatusCode.Forbidden, "Request signature validation failed");
            }

        }

        await next(ctx);
    }
}

public class InboxValidationAttribute : Attribute;
