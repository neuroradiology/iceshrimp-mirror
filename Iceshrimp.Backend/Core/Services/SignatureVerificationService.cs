using System.Net;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Federation.Cryptography;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Utils.Common;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Core.Services;

public class SignatureVerificationService(
    DatabaseContext db,
    ActivityPub.UserResolver userResolver,
    UserService userSvc,
    ActivityPub.FederationControlService fedCtrlSvc,
    ILogger<AuthorizedFetchMiddleware> logger,
    IHostApplicationLifetime appLifetime
) : IScopedService
{
    public async Task<Result<UserPublickey>> GetPublicKeyAsync(string keyId, bool onlyExisting, CancellationToken ct)
    {
        if (await fedCtrlSvc.ShouldBlockAsync(keyId))
            return new InstanceBlockedException();

        // First, we check if we already have the key
        var key = await db.UserPublickeys.Include(p => p.User)
                          .FirstOrDefaultAsync(p => p.KeyId == keyId, ct);

        // If we don't, we need to try to fetch it
        if (key == null)
        {
            try
            {
                User user;

                if (onlyExisting)
                {
                    var maybeUser = await userResolver.ResolveOrNullAsync(keyId, ActivityPub.UserResolver.ResolveFlags.Uri | ActivityPub.UserResolver.ResolveFlags.OnlyExisting).WaitAsync(ct);
                    if (maybeUser == null) return AuthFetchException.NotFound("Delete activity actor is unknown");
                    user = maybeUser;
                }
                else
                {
                    user = await userResolver.ResolveAsync(keyId, ActivityPub.UserResolver.ResolveFlags.Uri).WaitAsync(ct);
                }

                key = await db.UserPublickeys.Include(p => p.User)
                              .FirstOrDefaultAsync(p => p.User == user, ct);

                // If the key is still null here, we have a data consistency issue and need to update the key manually
                key ??= await userSvc.UpdateUserPublicKeyAsync(user).WaitAsync(ct);
            }
            catch (Exception e)
            {
                if (e is GracefulException) return e;
                return new Exception($"Failed to fetch key of signature user ({keyId}) - {e.Message}");
            }
        }

        if (key.User.IsSuspended)
            return GracefulException.Forbidden("User is suspended");
        if (key.User.IsLocalUser)
            return new Exception("Remote user must have a host");

        // We want to check both the user host & the keyId host (as account & web domain might be different)
        if (await fedCtrlSvc.ShouldBlockAsync(key.User.Host, key.KeyId))
            return new InstanceBlockedException();

        return key;
    }

    public record SignatureBundle(HttpSignature.HttpSignatureHeader sig, List<string> headers);

    public async Task<Result<SignatureBundle>> ParseSignatureAsync(HttpContext ctx, bool hasBody)
    {
        var request = ctx.Request;

        logger.LogTrace("Processing authorized fetch request for {path}", request.Path);

        try
        {
            if (!request.Headers.TryGetValue("signature", out var sigHeader))
                return new GracefulException(HttpStatusCode.Unauthorized, "Request is missing the signature header");

            var            sig       = HttpSignature.Parse(sigHeader.ToString());

            List<string> headers = ["(request-target)", "host"];
            if (hasBody) headers.Add("digest");

            if (sig.Created != null && !sig.Headers.Contains("date"))
                headers.Add("(created)");
            else
                headers.Add("date");
            
            return new SignatureBundle(sig, headers);
        }
        catch (Exception e)
        {
            if (e is AuthFetchException afe) return GracefulException.Accepted(afe.Message);
            if (e is not GracefulException { SuppressLog: true }) 
                logger.LogDebug("Error parsing HTTP signature: {error}", e.Message);
            return e;
        }
    }

    public async Task<Result<Optional<User>>> ValidateSignatureAsync(HttpContext ctx, SignatureBundle bundle, bool onlyExisting)
    {
        var request = ctx.Request;
        var ct      = appLifetime.ApplicationStopping;

        var sig     = bundle.sig;
        var headers = bundle.headers;

        var keyResult = await GetPublicKeyAsync(sig.KeyId, onlyExisting, ct);
        if (keyResult.TryGetResult(out var key)) { }
        else if (keyResult.TryGetError(out var error))
        {
            return error;
        }
        
        if (key == null)
            return new Exception($"Failed to fetch key of signature user ({sig.KeyId})");

        var verified = false;
        try {
            verified = await HttpSignature.VerifyAsync(request, sig, headers, key.KeyPem);
            logger.LogDebug("HttpSignature.Verify returned {result} for key {keyId}", verified, sig.KeyId);

            if (!verified)
            {
                logger.LogDebug("Refetching user key...");
                key      = await userSvc.UpdateUserPublicKeyAsync(key);
                verified = await HttpSignature.VerifyAsync(request, sig, headers, key.KeyPem);
                logger.LogDebug("HttpSignature.Verify returned {result} for key {keyId}", verified, sig.KeyId);
            }
        }
        catch (Exception e)
        {
            if (e is AuthFetchException afe) return GracefulException.Accepted(afe.Message);
            if (e is GracefulException { SuppressLog: true }) return e;
            logger.LogDebug("Error validating HTTP signature: {error}", e.Message);
        }

        if (!verified)
            return new Optional<User>(null);

        return new Optional<User>(key.User);
    }

    private class InstanceBlockedException() : GracefulException(HttpStatusCode.Forbidden, "Forbidden",
                                                                 "Instance is blocked", suppressLog: true);
}
