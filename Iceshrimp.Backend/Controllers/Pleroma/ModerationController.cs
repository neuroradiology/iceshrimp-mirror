using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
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
    public async Task<PleromaReportsEntity> GetReports()
    {
        var user = HttpContext.GetUserOrFail();

        var reports = await db.Reports
                              .Include(p => p.TargetUser)
                              .Include(p => p.Reporter)
                              .Include(p => p.Notes)
                              .IncludeCommonProperties()
                              .ToListAsync();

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
            Reports = reports.Select(p =>
                             {
                                 return new PleromaReportEntity
                                 {
                                     Id        = p.Id,
                                     CreatedAt = p.CreatedAt,
                                     Account   = renderedUsers.First(m => m.Id == p.TargetUserId),
                                     Actor     = renderedUsers.First(m => m.Id == p.ReporterId),
                                     Statuses  = renderedStatuses.Where(m => p.Notes.Select(u => u.Id).Contains(m.Id)),
                                     Content   = p.Comment,
                                     State     = p.Resolved ? "resolved" : "open"
                                 };
                             })
                             .ToList()
        };
    }
}
