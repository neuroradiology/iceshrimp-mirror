using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers.LibMfm.Conversion;
using Iceshrimp.Backend.Core.Middleware;
using MailKit.Net.Smtp;
using MimeKit;

namespace Iceshrimp.Backend.Core.Services;

public class EmailService(MetaService metaSvc, MfmConverter mfm) : IScopedService
{
    public Task SendEmailAsync(string to, string subject, string content) =>
        SendEmailAsync([to], [], subject, content);

    public async Task SendEmailAsync(string[] to, string[] cc, string subject, string content)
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

        foreach (var address in cc)
            message.Cc.Add(new MailboxAddress(address, address));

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
}
