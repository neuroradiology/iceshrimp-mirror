using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers.LibMfm.Conversion;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Iceshrimp.Backend.Core.Services;

public class EmailService(
    DatabaseContext db,
    MetaService metaSvc,
    ILogger<EmailService> logger,
    IOptionsSnapshot<Config.EmailSection> emailConfig,
    MfmConverter mfm
) : IScopedService
{
    /// <summary>
    /// Sends an email
    /// </summary>
    /// <param name="subject">Subject of the email</param>
    /// <param name="content">Contents of the email as MFM</param>
    /// <param name="to">Email addresses and names to send to</param>
    /// <returns>Whether the email was sent successfully</returns>
    /// <exception cref="ArgumentException"><c>to</c> is empty</exception>
    public async Task<bool> SendEmailAsync(string subject, string content, params List<EmailTo> to)
    {
        if (to.Count == 0)
            throw new ArgumentException("Must have at least one To address", nameof(to));

        if (!emailConfig.Value.Enabled)
        {
            logger.LogWarning("Tried sending email but email is not configured. Skipping.");
            return false;
        }

        var name = await metaSvc.GetAsync(MetaEntity.InstanceName);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(name ?? "Iceshrimp.NET", emailConfig.Value.Address));
        message.Subject = subject;

        foreach (var address in to)
            message.To.Add(new MailboxAddress(address.Name ?? address.Address, address.Address));

        // TODO: Add /_content/Iceshrimp.Assets.Branding/mail-wordmark.png image above MFM contents
        var builder = new BodyBuilder {
            TextBody = content,
            HtmlBody = mfm.ToHtml(content, [], null).Html
        };

        message.Body = builder.ToMessageBody();

        using var client = new SmtpClient();

        try
        {
            await client.ConnectAsync(emailConfig.Value.SmtpHost, emailConfig.Value.SmtpPort);
            await client.AuthenticateAsync(emailConfig.Value.SmtpUser, emailConfig.Value.SmtpPass);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (AuthenticationException)
        {
            logger.LogError("SMTP username or password is incorrect");
            return false;
        }
        catch (SocketException e)
        {
            logger.LogError("Socket connection failed: {e}", e);
            return false;
        }
        catch (SslHandshakeException e)
        {
            logger.LogError("SSL/TLS connection failed: {e}", e);
            return false;
        }
        catch (Exception e)
        {
            logger.LogError("Exception occurred while sending email: {e}", e);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Sends an email to all admins/moderators who have a verified email address
    /// </summary>
    /// <param name="subject">Subject of the email with [Mod Mail] automatically prepended</param>
    /// <param name="content">Contents of the email as MFM</param>
    /// <returns>Whether the emails were sent successfully</returns>
    public async Task<bool> SendModMailAsync(string subject, string content)
    {
        var emails = await db.Users
                             .Where(p => p.IsLocalUser
                                         && (p.IsAdmin || p.IsModerator)
                                         && p.UserSettings != null
                                         && p.UserSettings.Email != null
                                         && p.UserSettings.EmailVerified)
                             .Select(p => new EmailTo(p.UserSettings!.Email!, p.Username))
                             .ToListAsync();

        return await SendEmailAsync($"[Mod Mail] {subject}", content, emails.NotNull().ToList());
    }

    public class EmailTo
    {
        public required string  Address { get; set; }
        public          string? Name    { get; set; }

        [SetsRequiredMembers]
        public EmailTo(string address)
        {
            Address = address;
        }

        [SetsRequiredMembers]
        public EmailTo(string address, string name)
        {
            Address = address;
            Name    = name;
        }

        public static implicit operator EmailTo(string address) => new(address);
    }
}
