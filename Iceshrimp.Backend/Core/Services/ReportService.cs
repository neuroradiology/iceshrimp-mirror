using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Microsoft.Extensions.Options;

namespace Iceshrimp.Backend.Core.Services;

public class ReportService(
	IOptionsSnapshot<Config.InstanceSection> instance,
	ActivityPub.ActivityDeliverService deliverSvc,
	ActivityPub.ActivityRenderer activityRenderer,
	SystemUserService sysUserSvc,
	EmailService emailSvc,
	NotificationService notificationSvc,
	DatabaseContext db
) : IScopedService
{
	public async Task ForwardReportAsync(Report report, string? comment)
	{
		if (report.Forwarded)
			return;
		if (report.TargetUser.IsLocalUser)
			throw new Exception("Refusing to forward report to local instance");

		var actor    = await sysUserSvc.GetInstanceActorAsync();
		var activity = activityRenderer.RenderFlag(actor, report.TargetUser, report.Notes, comment ?? report.Comment);

		var inbox = report.TargetUser.SharedInbox
		            ?? report.TargetUser.Inbox
		            ?? throw new Exception("Target user does not have inbox");

		await deliverSvc.DeliverToAsync(activity, actor, inbox);
		report.Forwarded = true;
		await db.SaveChangesAsync();
	}

	public async Task<Report> CreateReportAsync(
		User reporter, User target, IEnumerable<Note> notes, IEnumerable<Rule> rules, string comment
	)
	{
		var report = new Report
		{
			Id             = IdHelpers.GenerateSnowflakeId(),
			CreatedAt      = DateTime.UtcNow,
			TargetUser     = target,
			TargetUserHost = target.Host,
			Reporter       = reporter,
			ReporterHost   = reporter.Host,
			Notes          = notes.ToArray(),
			Rules          = rules.ToArray(),
			Comment        = comment
		};

		db.Add(report);
		await db.SaveChangesAsync();
		await db.ReloadEntityRecursivelyAsync(report);

		var emailContent =
			$"A new report has been created by @{reporter.Acct}. To view the details [click here](https://{instance.Value.WebDomain}/mod/reports/{report.Id}).";

		await notificationSvc.GenerateReportNotificationsAsync(report);
		await emailSvc.SendModMailAsync("New report created", emailContent);
		return report;
	}
}
