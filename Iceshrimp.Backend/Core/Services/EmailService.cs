using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers.LibMfm.Conversion;
using Iceshrimp.Backend.Core.Middleware;
using MailKit.Net.Smtp;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace Iceshrimp.Backend.Core.Services;

public class EmailService(DatabaseContext db, MetaService metaSvc, MfmConverter mfm) : IScopedService
{
    public Task SendEmailAsync(string to, string subject, string content) =>
        SendEmailAsync([to], subject, content);

    public async Task SendEmailAsync(List<string> to, string subject, string content)
    {
        var enabled = await metaSvc.GetAsync(MetaEntity.EnableEmail);

        if (enabled is not true) throw GracefulException.BadRequest("Email is not enabled on this server");

        var (name, email, host, user, password) = await metaSvc.GetManyAsync(MetaEntity.InstanceName,
                                                                             MetaEntity.EmailAddress,
                                                                             MetaEntity.SmtpHost, MetaEntity.SmtpUser,
                                                                             MetaEntity.SmtpPass);

        var port = await metaSvc.GetAsync(MetaEntity.SmtpPort) ?? 465;

        if (email == null || host == null || user == null || password == null)
            throw GracefulException.BadRequest("Email is not configured");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(name ?? "Iceshrimp.NET", email));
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

        await client.ConnectAsync(host, port);
        await client.AuthenticateAsync(user, password);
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
