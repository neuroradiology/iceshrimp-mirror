using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
using Iceshrimp.Backend.Controllers.Mastodon.Attributes;
using Iceshrimp.Backend.Controllers.Mastodon.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas;
using Iceshrimp.Backend.Controllers.Shared.Schemas;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Middleware;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Iceshrimp.Backend.Controllers.Pleroma;

[MastodonApiController]
[Authenticate]
[Authorize("role:admin")]
[EnableCors("mastodon")]
[EnableRateLimiting("sliding")]
[Produces(MediaTypeNames.Application.Json)]
public class AdminController(
    DatabaseContext db,
    UserRenderer userRenderer,
    IOptions<Config.InstanceSection> config
) : ControllerBase
{
    [HttpGet("/api/v1/pleroma/admin/need_reboot")]
    [ProducesResults(HttpStatusCode.OK)]
    public PleromaNeedRebootEntity NeedReboot()
    {
        return new PleromaNeedRebootEntity();
    }

    [SuppressMessage("ReSharper", "EntityFramework.UnsupportedServerSideFunctionCall",
                     Justification = "Inspection doesn't know about the Projectable attribute")]
    [HttpGet("/api/v1/pleroma/admin/users")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminUsersEntity> GetUsers(AdminSchemas.PleromaAdminUsersRequest request, PleromaPaginationQuery pq)
    {
        var splitFilters = request.Filters?.Split(",").ToList();
        var users = await db.Users
                            .Where(p => request.Query == null || p.DisplayNameOrUsernameOrFqnContainsCaseInsensitive(request.Query!,
                                            config.Value.AccountDomain))
                            .Where(p => !(splitFilters != null && splitFilters.Contains("local"))        || p.Host == null)
                            .Where(p => !(splitFilters != null && splitFilters.Contains("external"))     || p.Host != null)
                            .Where(p => !(splitFilters != null && splitFilters.Contains("active"))       || !p.IsSuspended)
                            .Where(p => !(splitFilters != null && splitFilters.Contains("deactivated"))  || p.IsSuspended)
                            .Where(p => !(splitFilters != null && splitFilters.Contains("is_admin"))     || p.IsAdmin)
                            .Where(p => !(splitFilters != null && splitFilters.Contains("is_moderator")) || p.IsModerator)
                            .Where(p => !request.ActorTypes.Contains("Person") || !p.IsBot)
                            .Where(p => !request.ActorTypes.Contains("Service") || p.IsBot)
                            .OrderBy(p => p.Host)
                            .ThenBy(p => p.Username)
                            .Paginate(pq)
                            .ToListAsync();

        return new PleromaAdminUsersEntity
        {
            PageSize = pq.PageSize,
            Count    = users.Count,
            Users = users.Select(p => new PleromaAdminUserEntity
            {
                IsActive    = !p.IsSuspended,
                Id          = p.Id,
                Nickname    = p.Username + (p.Host != null ? $"@{p.Host}" : ""),
                Roles = new PleromaAdminUserRolesEntity
                {
                    Admin = p.IsAdmin,
                    Moderator = p.IsModerator
                },
                Local       = p.Host == null,
                Avatar      = p.GetAvatarUrl(config.Value),
                DisplayName = p.DisplayName ?? ""
            }).ToList()
        };
    }
    
    [HttpGet("/api/v1/pleroma/admin/users/{idOrFqn}")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<AccountEntity> GetUser(string idOrFqn)
    {
        var user = HttpContext.GetUserOrFail();

        idOrFqn = idOrFqn.ToLowerInvariant();

        var dbUser = await db.Users
                             .Where(p => p.Id == idOrFqn
                                         || (p.Host != null 
                                             && idOrFqn.Contains(p.UsernameLower)
                                             && idOrFqn.Contains(p.Host))
                                         || (p.Host == null
                                             && idOrFqn.Contains(p.UsernameLower)))
                             .IncludeCommonProperties()
                             .FirstOrDefaultAsync()
                     ?? throw GracefulException.RecordNotFound();

        return await userRenderer.RenderAsync(dbUser, user);
    }
}
