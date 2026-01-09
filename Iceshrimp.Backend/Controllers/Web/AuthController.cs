using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Web.Renderers;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Shared.Schemas.Web;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Iceshrimp.Backend.Controllers.Web;

[ApiController]
[Tags("Authentication")]
[EnableRateLimiting("sliding")]
[Produces(MediaTypeNames.Application.Json)]
[Route("/api/iceshrimp/auth")]
[EnableCors("iceshrimp-trusted")]
public class AuthController(
	DatabaseContext db,
	IOptionsSnapshot<Config.InstanceSection> instance,
	IOptionsSnapshot<Config.EmailSection> email,
	EmailService emailSvc,
	UserService userSvc,
	UserRenderer userRenderer
) : ControllerBase
{
	[HttpGet]
	[Authenticate(AllowInactive = true)]
	[ProducesResults(HttpStatusCode.OK)]
	[EnableCors("iceshrimp")]
	public async Task<AuthResponse> GetAuthStatus()
	{
		var session = HttpContext.GetSession();
		if (session == null) return new AuthResponse { Status = AuthStatusEnum.Guest };

		return await GetAuthResponse(session, session.User);
	}

	[HttpPost("login")]
	[HideRequestDuration]
	[EnableRateLimiting("auth")]
	[Consumes(MediaTypeNames.Application.Json)]
	[ProducesResults(HttpStatusCode.OK)]
	[ProducesErrors(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden)]
	[SuppressMessage("ReSharper.DPA", "DPA0011: High execution time of MVC action",
	                 Justification = "Argon2 is execution time-heavy by design")]
	public async Task<AuthResponse> Login([FromBody] AuthRequest request)
	{
		var user = await db.Users.FirstOrDefaultAsync(p => p.IsLocalUser
		                                                   && p.UsernameLower == request.Username.ToLowerInvariant());
		if (user == null)
			throw GracefulException.Forbidden("Invalid username or password");
		if (user.IsSystemUser)
			throw GracefulException.BadRequest("Cannot log in as system user");
		var settings = await db.UserSettings.FirstOrDefaultAsync(p => p.User == user);
		if (settings?.Password == null)
			throw GracefulException.Forbidden("Invalid username or password");
		if (!AuthHelpers.ComparePassword(request.Password, settings.Password))
			throw GracefulException.Forbidden("Invalid username or password");

		var session = HttpContext.GetSession();
		if (session == null)
		{
			session = new Session
			{
				Id        = IdHelpers.GenerateSnowflakeId(),
				UserId    = user.Id,
				Active    = !settings.TwoFactorEnabled,
				CreatedAt = DateTime.UtcNow,
				Token     = CryptographyHelpers.GenerateRandomString(32)
			};
			await db.AddAsync(session);
			await db.SaveChangesAsync();
		}

		return await GetAuthResponse(session, user);
	}

	[HttpPost("register")]
	[EnableRateLimiting("auth")]
	[Consumes(MediaTypeNames.Application.Json)]
	[ProducesResults(HttpStatusCode.OK)]
	[ProducesErrors(HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden)]
	public async Task<AuthResponse> Register([FromBody] RegistrationRequest request)
	{
		//TODO: captcha support

		await userSvc.CreateLocalUserAsync(request.Username, request.Password, request.Invite);
		return await Login(request);
	}

	[HttpPost("2fa")]
	[Authenticate(AllowInactive = true)]
	[Authorize(AllowInactive = true)]
	[EnableRateLimiting("auth")]
	[Consumes(MediaTypeNames.Application.Json)]
	[ProducesResults(HttpStatusCode.OK)]
	[ProducesErrors(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden)]
	public async Task<AuthResponse> SubmitTwoFactor([FromBody] TwoFactorRequest request)
	{
		var user    = HttpContext.GetUserOrFail();
		var session = HttpContext.GetSessionOrFail();

		if (session.Active)
			return await GetAuthResponse(session, user);
		if (user.UserSettings?.TwoFactorEnabled != true)
			throw GracefulException.BadRequest("2FA is disabled");
		if (user.UserSettings?.TwoFactorSecret is not { } secret)
			throw new Exception("2FA is enabled but no secret is known");
		if (request.Code is not { Length: 6 } totp)
			throw GracefulException.Forbidden("Missing or invalid TOTP code");
		if (!TotpHelper.Validate(secret, totp))
			throw GracefulException.Forbidden("Invalid TOTP code");

		session.Active = true;
		await db.SaveChangesAsync();
		return await GetAuthResponse(session, user);
	}

	[HttpPost("logout")]
	[Authenticate]
	[Authorize]
	[ProducesResults(HttpStatusCode.OK)]
	public async Task Logout()
	{
		var session = HttpContext.GetSessionOrFail();
		db.Remove(session);
		await db.SaveChangesAsync();
	}

	[HttpPost("change-email")]
	[Authenticate]
	[Authorize]
	[EnableRateLimiting("auth")]
	[ProducesResults(HttpStatusCode.OK)]
	[ProducesErrors(HttpStatusCode.BadRequest)]
	public async Task ChangeEmail([FromBody] ChangeEmailRequest request)
	{
		var user     = HttpContext.GetUserOrFail();
		var settings = await db.UserSettings.FirstOrDefaultAsync(p => p.User == user);

		if (!email.Value.Enabled)
			throw GracefulException.BadRequest("Email is not configured on this instance");

		if (!RegexHelpers.EmailRegex().IsMatch(request.NewEmail))
			throw GracefulException.BadRequest("Invalid email address");

		if (settings?.Email == request.NewEmail.Trim())
			throw GracefulException.BadRequest("You are already using this email address");

		var token = new EmailToken
		{
			UserId    = user.Id,
			Token     = CryptographyHelpers.GenerateRandomString(32),
			NewEmail  = request.NewEmail.Trim(),
			ExpiresAt = DateTime.UtcNow.AddHours(1)
		};

		await db.EmailTokens.Upsert(token).On(p => p.UserId).RunAsync();

		bool success = false;
		if (settings?.Email == null)
		{
			var content = $"""
			               Hello {user.Username}

			               To verify your email address [click here](https://{instance.Value.WebDomain}/verify-email?token={token.Token}).
			               """;

			success = await emailSvc.SendEmailAsync("Verify email", content,
			                                        new EmailService.EmailTo(request.NewEmail.Trim(), user.Username));
		}
		else
		{
			var content = $"""
			               Hello {user.Username}

			               You have requested to update your email address to {request.NewEmail}.
			               To update your email address [click here](https://{instance.Value.WebDomain}/verify-email?token={token.Token}).

			               If this wasn't you please ignore this link and change your password.
			               """;

			// This is sent to the account's old email address for security purposes
			success = await emailSvc.SendEmailAsync("Update account email", content,
			                                        new EmailService.EmailTo(settings.Email, user.Username));
		}

		if (!success)
			throw GracefulException.BadRequest("Email failed to send");
	}

	[HttpPost("change-password")]
	[Authenticate]
	[Authorize]
	[EnableRateLimiting("auth")]
	[Consumes(MediaTypeNames.Application.Json)]
	[ProducesResults(HttpStatusCode.OK)]
	[ProducesErrors(HttpStatusCode.BadRequest)]
	[SuppressMessage("ReSharper.DPA", "DPA0011: High execution time of MVC action",
	                 Justification = "Argon2 is execution time-heavy by design")]
	public async Task<AuthResponse> ChangePassword([FromBody] ChangePasswordRequest request)
	{
		var user     = HttpContext.GetUserOrFail();
		var settings = await db.UserSettings.FirstOrDefaultAsync(p => p.User == user);
		if (settings is not { Password: not null }) throw new Exception("settings?.Password was null");
		if (!AuthHelpers.ComparePassword(request.OldPassword, settings.Password))
			throw GracefulException.BadRequest("Old password is incorrect");
		if (request.NewPassword.Length < 8)
			throw GracefulException.BadRequest("Password must be at least 8 characters long");

		settings.Password = AuthHelpers.HashPassword(request.NewPassword);
		await db.SaveChangesAsync();

		return await Login(new AuthRequest { Username = user.Username, Password = request.NewPassword });
	}

	private async Task<AuthResponse> GetAuthResponse(Session session, User user)
	{
		return new AuthResponse
		{
			Status      = session.Active ? AuthStatusEnum.Authenticated : AuthStatusEnum.TwoFactor,
			Token       = session.Token,
			IsAdmin     = session.User.IsAdmin,
			IsModerator = session.User.IsModerator,
			User        = await userRenderer.RenderOne(user)
		};
	}
}
