using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Middleware;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Controllers.Pleroma;

[MastodonApiController]
[Authenticate]
[Authorize("role:moderator")]
[EnableCors("mastodon")]
[EnableRateLimiting("sliding")]
[Produces(MediaTypeNames.Application.Json)]
public class ModerationController(DatabaseContext db, UserRenderer userRenderer, NoteRenderer noteRenderer) : ControllerBase
{
    [HttpGet("/api/v1/pleroma/admin/reports")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaReportsEntity> GetReports(ModerationSchemas.ReportsListRequest request)
    {
        var user = HttpContext.GetUserOrFail();

        if (request.State is "closed")
            request.State = "resolved";

        var pgReports = db.Reports
                        .Include(p => p.TargetUser)
                        .Include(p => p.Reporter)
                        .Include(p => p.Notes)
                        .IncludeCommonProperties();

        if (request.State == "resolved")
            pgReports = pgReports.Where(p => p.Resolved == true);

        if (request.State == "open")
            pgReports = pgReports.Where(p => p.Resolved == false);

        if (request.Page != null)
            pgReports = pgReports.Skip((int)(request.PageSize * (request.Page - 1)));

        pgReports = pgReports.Take(request.PageSize);
            
        if (request.Limit != null)
            pgReports = pgReports.Take((int)request.Limit);

        var reports = await pgReports.ToListAsync();
        
        var accounts = reports
                         .Select(p => p.TargetUser)
                         .ToList();

        var actors = reports
                     .Select(p => p.Reporter)
                     .ToList();

        var renderedUsers = await userRenderer.RenderManyAsync(accounts.Concat(actors), user).ToListAsync();

        var statuses = reports
                       .Select(p => p.Notes)
                       .First();

        var renderedStatuses = await noteRenderer.RenderManyAsync(statuses, user);

        return new PleromaReportsEntity
        {
            Total = reports.Count,
            Reports = reports.Select(p => new PleromaReportEntity
                                 {
                                     Id        = p.Id,
                                     CreatedAt = p.CreatedAt,
                                     Account   = renderedUsers.First(m => m.Id == p.TargetUserId),
                                     Actor     = renderedUsers.First(m => m.Id == p.ReporterId),
                                     Statuses  = renderedStatuses.Where(m => p.Notes.Select(u => u.Id).Contains(m.Id)),
                                     Content   = p.Comment,
                                     State     = p.Resolved ? "resolved" : "open"
                                 }
                             )
                             .ToList()
        };
    }

    [HttpPatch("/api/v1/pleroma/admin/reports")]
    [ProducesResults(HttpStatusCode.NoContent)]
    public async Task UpdateReports(PleromaReportsEntity reportsEntity)
    {
        var reportIds = reportsEntity.Reports
                                     .Select(p => p.Id)
                                     .ToList();
        
        var dbReports = await db.Reports
                                .Where(p => reportIds.Contains(p.Id))
                                .ToListAsync();

        foreach (var report in reportsEntity.Reports)
        {
            var dbReport = dbReports.FirstOrDefault(p => p.Id == report.Id) 
                           ?? throw GracefulException.RecordNotFound();

            if (report.State is "closed" or "resolved")
                dbReport.Resolved = true;
            if (report.State is "open")
                dbReport.Resolved = false;
        }
        
        await db.SaveChangesAsync();

        Response.StatusCode = 204;
    }
}
