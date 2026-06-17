using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Mastodon.Renderers;
using Iceshrimp.Backend.Controllers.Mastodon.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Attributes;
using Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Shared.Schemas;
using Iceshrimp.Backend.Core.Configuration;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.MfmSharp;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using AdminSchemas = Iceshrimp.Backend.Controllers.Pleroma.Schemas.AdminSchemas;

namespace Iceshrimp.Backend.Controllers.Pleroma;

[PleromaApiController]
[Authenticate]
[Authorize("role:admin")]
[EnableCors("mastodon")]
[EnableRateLimiting("sliding")]
[Produces(MediaTypeNames.Application.Json)]
public class AdminController(
    DatabaseContext db,
    NoteRenderer noteRenderer,
    AnnouncementRenderer announcementRenderer,
    ActivityPub.UserResolver userResolver,
    NoteService noteSvc,
    UserService userSvc,
    RelayService relaySvc,
    EmojiService emojiSvc,
    IOptions<Config.InstanceSection> config
) : ControllerBase
{
    private PleromaAdminUserEntity RenderAdminUser(User user)
    {
        return new PleromaAdminUserEntity
        {
            Id          = user.Id,
            Nickname    = user.Acct,
            DisplayName = user.DisplayName ?? "",
            IsActive    = !user.IsSuspended,
            Local       = user.Host == null,
            Avatar      = user.GetAvatarUrl(config.Value),
            Roles       = new PleromaAdminUserRolesEntity { Admin = user.IsAdmin, Moderator = user.IsModerator },
            ActorType   = user.IsBot ? "Service" : "Person"
        };
    }

    private List<PleromaAdminUserEntity> RenderManyAdminUsers(List<User> users)
    {
        return users.Select(RenderAdminUser).ToList();
    }

    private PleromaAdminStatusEntity RenderAdminStatus(Note note)
    {
        if (note.IsPureRenote)
            note = note.Renote!;
        
        return new PleromaAdminStatusEntity
        {
            Account = new PleromaAdminStatusAccountEntity
            {
                Id       = note.User.Id,
                Nickname = note.User.Acct,
                Url      = note.User.Uri ?? $"https://{config.Value.WebDomain}/@{note.User.Username}",
                Avatar   = note.User.GetAvatarUrl(config.Value)
            },
            Id        = note.Id,
            CreatedAt = note.CreatedAt,
            Content   = note.Text ?? "",
            Sensitive = note.Cw != null,
            Url       = note.Uri ?? $"https://{config.Value.WebDomain}/notes/{note.Id}",
            Visibility = note.Visibility switch
            {
                Note.NoteVisibility.Public    => "public",
                Note.NoteVisibility.Home      => "unlisted",
                Note.NoteVisibility.Followers => "private",
                Note.NoteVisibility.Specified => "direct",
                _                             => ""
            }
        };
    }
    
    private List<PleromaAdminStatusEntity> RenderManyAdminStatuses(List<Note> notes)
    {
        return notes.Select(RenderAdminStatus).ToList();
    }

    private PleromaAdminStatusesWithTotalEntity RenderManyAdminStatusesWithTotal(List<Note> notes)
    {
        var rendered = notes.Select(RenderAdminStatus).ToList();
        return new PleromaAdminStatusesWithTotalEntity { Total = rendered.Count, Activities = rendered };
    }
    
    private async Task<List<string>> GetMentionsAsync(IMfmNode[] nodes)
    {
        var mentions = nodes
                       .SelectMany(p => p.Children.Append(p))
                       .OfType<MfmMentionNode>()
                       .DistinctBy(p => p.Acct)
                       .ToArray();

        if (mentions.Length > 100)
            throw GracefulException.UnprocessableEntity("Refusing to process note with more than 100 mentions");

        var users = await mentions.Select(p => userResolver.ResolveOrNullAsync($"acct:{p.Acct}", ActivityPub.UserResolver.ResolveFlags.Acct))
                                  .AwaitAllNoConcurrencyAsync();

        return users.NotNull().Select(p => p.Id).Distinct().ToList();
    }

    private List<string> GetHashtags(IMfmNode[] nodes)
    {
        return nodes.SelectMany(p => p.Children.Append(p))
                    .OfType<MfmHashtagNode>()
                    .Select(p => p.Hashtag.ToLowerInvariant())
                    .Select(p => p.Trim('#'))
                    .Distinct()
                    .ToList();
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
            Users    = RenderManyAdminUsers(users)
        };
    }
    
    [HttpGet("/api/v1/pleroma/admin/users/{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminUserEntity> GetUser(string id)
    {
        var user = await db.Users
                             .Where(p => p.Id == id)
                             .IncludeCommonProperties()
                             .FirstOrDefaultAsync()
                     ?? throw GracefulException.RecordNotFound();

        return RenderAdminUser(user);
    }

    [HttpPatch("/api/v1/pleroma/admin/users/activate")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminNicknamesResponseEntity> ActivateManyUsers(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                      .Where(p => request.Nicknames.Contains(p.Acct))
                      .ToListAsync();
        
        if (users.Contains(HttpContext.GetUserOrFail()))
            throw GracefulException.BadRequest("You cannot unsuspend yourself.");

        foreach (var user in users)
            await userSvc.UnsuspendUserAsync(user);
                
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }
    
    [HttpPatch("/api/v1/pleroma/admin/users/deactivate")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminNicknamesResponseEntity> DeactivateManyUsers(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                            .Where(p => request.Nicknames.Contains(p.Acct))
                            .ToListAsync();

        if (users.Contains(HttpContext.GetUserOrFail()))
            throw GracefulException.BadRequest("You cannot suspend yourself.");

        foreach (var user in users)
            await userSvc.SuspendUserAsync(user);
        
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }

    [HttpDelete("/api/v1/pleroma/admin/users")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task DeleteManyUsers(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                           .IncludeCommonProperties()
                           .Where(p => request.Nicknames.Contains(p.Acct) && !p.IsSystemUser)
                           .ToListAsync();

        if (users.Contains(HttpContext.GetUserOrFail()))
            throw GracefulException.BadRequest("You cannot delete yourself.");

        foreach (var user in users)
            await userSvc.DeleteUserAsync(user);
    }
    
    [HttpPost("/api/v1/pleroma/admin/users/permission_group/moderator")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminNicknamesResponseEntity> GrantManyUsersModerator(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                            .Where(p => request.Nicknames.Contains(p.Acct))
                            .ToListAsync();

        foreach (var user in users)
        {
            if (user.Host != null)
                throw GracefulException.BadRequest("Remote users cannot be set as moderators.");
            
            user.IsModerator = true;
        }
        
        await db.SaveChangesAsync();
        
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }
    
    [HttpDelete("/api/v1/pleroma/admin/users/permission_group/moderator")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminNicknamesResponseEntity> RevokeManyUsersModerator(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                            .Where(p => request.Nicknames.Contains(p.Acct))
                            .ToListAsync();

        foreach (var user in users)
            user.IsModerator = false;
        
        await db.SaveChangesAsync();
        
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }

    [HttpPost("/api/v1/pleroma/admin/users/permission_group/admin")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<object> GrantManyUsersAdmin(PleromaAdminNicknamesRequestEntity request)
    {
        var users = await db.Users
                           .Where(p => request.Nicknames.Contains(p.Acct))
                           .ToListAsync();

        foreach (var user in users)
        {
            if (user.Host != null)
                throw GracefulException.BadRequest("Remote users cannot be set as admins.");
            
            user.IsAdmin = true;
        }
        
        await db.SaveChangesAsync();
        
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }
    
    [HttpDelete("/api/v1/pleroma/admin/users/permission_group/admin")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminNicknamesResponseEntity> RevokeManyUsersAdmin(PleromaAdminNicknamesRequestEntity request)
    {
        var currentUser = HttpContext.GetUserOrFail();
        
        var users = await db.Users
                            .Where(p => request.Nicknames.Contains(p.Acct))
                            .ToListAsync();

        foreach (var user in users)
        {
            if (user.Id == currentUser.Id)
                throw GracefulException.BadRequest("You cannot revoke your own admin privileges.");
            
            user.IsAdmin = false;
        }
        
        await db.SaveChangesAsync();
        
        return new PleromaAdminNicknamesResponseEntity
        {
            Users = RenderManyAdminUsers(users)
        };
    }

    [HttpGet("/api/v1/pleroma/admin/users/{id}/statuses")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminStatusesWithTotalEntity> GetUserStatuses(string id, PleromaPaginationQuery pq)
    {
        var user = HttpContext.GetUserOrFail();

        var notes = await db.Notes
                            .IncludeCommonProperties()
                            .Where(p => p.UserId == id)
                            .Where(p => !p.IsPureRenote)
                            .EnsureVisibleFor(user)
                            .FilterHidden(user, db)
                            .FilterMutedThreads(user, db)
                            .FilterMutedRenotes(user)
                            .OrderByDescending(p => p.CreatedAt)
                            .Paginate(pq)
                            .PrecomputeVisibilities(user)
                            .ToListAsync();

        return RenderManyAdminStatusesWithTotal(notes);
    }
    
    [HttpGet("/api/v1/pleroma/admin/statuses")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<List<PleromaAdminStatusEntity>> GetLocalStatuses(PleromaPaginationQuery pq)
    {
        var user = HttpContext.GetUserOrFail();

        var notes = await db.Notes
                            .IncludeCommonProperties()
                            .Where(p => p.UserHost == null)
                            .Where(p => !p.IsPureRenote)
                            .EnsureVisibleFor(user)
                            .FilterHidden(user, db)
                            .FilterMutedThreads(user, db)
                            .FilterMutedRenotes(user)
                            .OrderByDescending(p => p.CreatedAt)
                            .Paginate(pq)
                            .PrecomputeVisibilities(user)
                            .ToListAsync();

        return RenderManyAdminStatuses(notes);
    }
    
    [HttpGet("/api/v1/pleroma/admin/instances/{instance}/statuses")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<List<PleromaAdminStatusEntity>> GetInstanceStatuses(string? instance, PleromaPaginationQuery pq)
    {
        var user = HttpContext.GetUserOrFail();

        if (instance == config.Value.WebDomain)
            instance = null;

        var notes = await db.Notes
                            .IncludeCommonProperties()
                            .Where(p => p.UserHost == instance)
                            .Where(p => !p.IsPureRenote)
                            .EnsureVisibleFor(user)
                            .FilterHidden(user, db)
                            .FilterMutedThreads(user, db)
                            .FilterMutedRenotes(user)
                            .OrderByDescending(p => p.CreatedAt)
                            .Paginate(pq)
                            .PrecomputeVisibilities(user)
                            .ToListAsync();

        return RenderManyAdminStatuses(notes);
    }

    [HttpGet("/api/v1/pleroma/admin/statuses/{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<StatusEntity> GetStatus(string id)
    {
        var user = HttpContext.GetUserOrFail();
        var note = await db.Notes
                           .Where(p => p.Id == id)
                           .IncludeCommonProperties()
                           .FilterHidden(user, db, false, false,
                                         filterMentions: false)
                           .EnsureVisibleFor(user)
                           .PrecomputeVisibilities(user)
                           .FirstOrDefaultAsync() ??
                   throw GracefulException.RecordNotFound();
        return await noteRenderer.RenderAsync(note.EnforceRenoteReplyVisibility(), user);
    }

    [HttpDelete("/api/v1/pleroma/admin/statuses/{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task DeleteStatus(string id)
    {
        var note = await db.Notes.IncludeCommonProperties().FirstOrDefaultAsync(p => p.Id == id)
                   ?? throw GracefulException.NotFound("Note not found");

        await noteSvc.DeleteNoteAsync(note);
    }

    [HttpGet("/api/v1/pleroma/admin/relay")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminRelaysEntity> GetRelays()
    {
        var relays = await db.Relays
                       .Select(p => new PleromaAdminRelayEntity
                       {
                           Actor = p.Inbox,
                           FollowedBack = p.Status == Relay.RelayStatus.Accepted
                       })
                       .ToListAsync();

        return new PleromaAdminRelaysEntity { Relays = relays };
    }
    
    [HttpPost("/api/v1/pleroma/admin/relay")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminRelayEntity?> AddRelay(PleromaAdminRelayRequestEntity request)
    {
        await relaySvc.SubscribeToRelayAsync(request.RelayUrl);
        
        return await db.Relays
                       .Where(p => p.Inbox == request.RelayUrl)
                       .Select(p => new PleromaAdminRelayEntity
                       {
                           Actor        = p.Inbox,
                           FollowedBack = p.Status == Relay.RelayStatus.Accepted
                       })
                       .FirstOrDefaultAsync();
    }
    
    [HttpDelete("/api/v1/pleroma/admin/relay")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task RemoveRelay(PleromaAdminRelayRequestEntity request)
    {
        var relay = await db.Relays.Where(p => p.Inbox == request.RelayUrl).FirstOrDefaultAsync() 
                    ?? throw GracefulException.NotFound("Relay not found");
        await relaySvc.UnsubscribeFromRelayAsync(relay);
    }

    [HttpGet("/api/v1/pleroma/admin/announcements")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<IEnumerable<AnnouncementEntity>> GetAnnouncements()
    {
        var user = HttpContext.GetUserOrFail();
        var announcements = await db.Announcements
                                    .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                                    .ToListAsync();

        return await announcementRenderer.RenderManyAsync(announcements, user);
    }

    [HttpPost("/api/v1/pleroma/admin/announcements")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<AnnouncementEntity?> CreateAnnouncement(PleromaAdminAnnouncementRequestEntity request)
    {
        var user = HttpContext.GetUserOrFail();
        
        var parsedText = MfmParser.Parse(request.Content.ReplaceLineEndings("\n"));
        var mentions   = await GetMentionsAsync(parsedText);
        var emojis     = (await emojiSvc.ResolveEmojiAsync(parsedText)).Select(p => p.Id).ToList();
        var tags       = GetHashtags(parsedText);

        var announcement = new Announcement
        {
            Id        = IdHelpers.GenerateSnowflakeId(),
            CreatedAt = DateTime.UtcNow,
            Title     = "",
            Text      = request.Content.Trim(),
            ImageUrl  = null,
            ShowPopup = false,
            Mentions  = mentions,
            Emojis    = emojis,
            Tags      = tags
        };

        db.Add(announcement);
        await db.SaveChangesAsync();

        List<Announcement> announcementAsList = [announcement];

        return await announcementRenderer.RenderManyAsync(announcementAsList, user).FirstOrDefaultAsync();
    }

    [HttpDelete("/api/v1/pleroma/admin/announcements/{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<object> RemoveAnnouncement(string id)
    {
        var announcement = await db.Announcements.FirstOrDefaultAsync(p => p.Id == id)
                           ?? throw GracefulException.RecordNotFound();
        
        db.Remove(announcement);
        await db.SaveChangesAsync();

        return new object();
    }

    [HttpGet("/api/v1/pleroma/admin/stats")]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<PleromaAdminStatsEntity> GetStats(AdminSchemas.PleromaAdminStatsRequest request)
    {
        if (request.Instance == config.Value.WebDomain)
            request.Instance = null;
        
        return new PleromaAdminStatsEntity
        {
            StatusVisibility = new PleromaAdminStatsStatusVisibilityEntity
            {
                Public   = await db.Notes.Where(p => p.UserHost == request.Instance && p.Visibility == Note.NoteVisibility.Public).CountAsync(),
                Unlisted = await db.Notes.Where(p => p.UserHost == request.Instance && p.Visibility == Note.NoteVisibility.Home).CountAsync(),
                Private  = await db.Notes.Where(p => p.UserHost == request.Instance && p.Visibility == Note.NoteVisibility.Followers).CountAsync(),
                Direct   = await db.Notes.Where(p => p.UserHost == request.Instance && p.Visibility == Note.NoteVisibility.Specified).CountAsync(),
            }
        };
    }
    
    [HttpGet("/api/v1/pleroma/admin/need_reboot")]
    [ProducesResults(HttpStatusCode.OK)]
    public PleromaAdminNeedRebootEntity NeedReboot()
    {
        return new PleromaAdminNeedRebootEntity();
    }

    [HttpGet("/api/v1/pleroma/admin/config/descriptions")]
    [ProducesResults(HttpStatusCode.OK)]
    public List<object> GetDescriptions()
    {
        return [];
    }
}
