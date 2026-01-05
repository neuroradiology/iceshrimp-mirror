using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers.LibMfm.Conversion;
using Iceshrimp.Backend.Core.Middleware;
using MailKit.Net.Smtp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Iceshrimp.Backend.Core.Services;

public class EmailService(
    DatabaseContext db,
    MetaService metaSvc,
    IOptionsSnapshot<Config.EmailSection> emailConfig,
    MfmConverter mfm
) : IScopedService
{
    public Task SendEmailAsync(string to, string subject, string content) =>
        SendEmailAsync([to], subject, content);

    public async Task SendEmailAsync(List<string> to, string subject, string content)
    {
        if (!emailConfig.Value.Enabled) throw GracefulException.BadRequest("Email is not enabled on this server");

        var name = await metaSvc.GetAsync(MetaEntity.InstanceName);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(name ?? "Iceshrimp.NET", emailConfig.Value.Address));
        message.Subject = subject;

        foreach (var address in to)
            message.To.Add(new MailboxAddress(address, address));

        // TODO: Add /_content/Iceshrimp.Assets.Branding/mail-wordmark.png image above MFM contents
        var builder = new BodyBuilder {
            TextBody = content,
            HtmlBody = mfm.ToHtml(content, [], null).Html
        };

        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();

        await client.ConnectAsync(emailConfig.Value.SmtpHost, emailConfig.Value.SmtpPort);
        await client.AuthenticateAsync(emailConfig.Value.SmtpUser, emailConfig.Value.SmtpPass);
        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }

    /// <summary>
    /// Sends an email to all admins/moderators who have a verified email address
    /// </summary>
    /// <param name="subject">Subject of the email with [Mod Mail] automatically prepended</param>
    /// <param name="content">Contents of the email as MFM</param>
    /// <returns>Whether the email was sent successfully</returns>
    public async Task<bool> SendModMailAsync(string subject, string content)
    {
        var emails = await db.Users
                             .Include(p => p.UserSettings)
                             .Where(p => p.IsLocalUser
                                         && (p.IsAdmin || p.IsModerator)
                                         && p.UserSettings != null
                                         && p.UserSettings.Email != null
                                         && p.UserSettings.EmailVerified)
                             .Select(p => p.UserSettings!.Email)
                             .ToListAsync();

        try
        {
            await SendEmailAsync(emails.NotNull().ToList(), $"[Mod Mail] {subject}", content);
        }
        catch (GracefulException)
        {
            return false;
        }

        return true;
    }
}
