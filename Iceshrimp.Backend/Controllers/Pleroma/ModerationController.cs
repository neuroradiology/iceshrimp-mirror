using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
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
    public async Task<PleromaReportsEntity> GetReports()
    {
        var user = HttpContext.GetUserOrFail();

        var reports = await db.Reports
                              .Include(p => p.TargetUser)
                              .Include(p => p.Reporter)
                              .Include(p => p.Notes)
                              .IncludeCommonProperties()
                              .ToListAsync();

        return new PleromaReportsEntity()
        {
            Total = reports.Count,
            Reports = reports.Select(async p => new PleromaReportEntity
                             {
                                 Id        = p.Id,
                                 CreatedAt = p.CreatedAt,
                                 Account   = await userRenderer.RenderAsync(p.TargetUser, user),
                                 Actor     = await userRenderer.RenderAsync(p.Reporter, user),
                                 Statuses  = await noteRenderer.RenderManyAsync(p.Notes, user),
                                 Content   = p.Comment,
                                 State     = p.Resolved ? "resolved" : "open"
                             })
                             .ToList()
        };
    }
}
