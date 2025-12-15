using Iceshrimp.Backend.Components.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Pages;

public partial class VerifyEmail : AsyncComponentBase
{
    [SupplyParameterFromQuery] public required string Token { get; set; }

    private string Email { get; set; } = null!;

    private readonly Exception _invalidTokenException =
        GracefulException.BadRequest("A valid token is required to verify email address.");

    protected override async Task OnGet()
    {
        if (string.IsNullOrWhiteSpace(Token))
            throw _invalidTokenException;

        var token = await Database.EmailTokens
                                  .Include(p => p.User)
                                  .Include(p => p.User.UserSettings)
                                  .FirstOrDefaultAsync(p => p.Token == Token)
                    ?? throw _invalidTokenException;

        if (token.ExpiresAt < DateTime.UtcNow)
            throw _invalidTokenException;

        if (token.NewEmail != null)
            token.User.UserSettings!.Email = token.NewEmail;

        token.User.UserSettings!.EmailVerified = true;

        token.ExpiresAt = DateTime.UtcNow;

        await Database.SaveChangesAsync();

        Email = token.User.UserSettings!.Email!;
    }
}

