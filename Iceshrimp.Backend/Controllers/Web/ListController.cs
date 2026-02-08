using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Mime;
using Iceshrimp.Backend.Controllers.Shared.Attributes;
using Iceshrimp.Backend.Controllers.Shared.Schemas;
using Iceshrimp.Backend.Controllers.Web.Renderers;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Extensions;
using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Backend.Core.Services;
using Iceshrimp.Shared.Schemas.Web;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Controllers.Web;

/// <summary>
/// <para>Operations for getting and managing user lists.</para>
/// </summary>
[ApiController]
[Authenticate]
[Authorize]
[EnableRateLimiting("sliding")]
[Route("/api/iceshrimp/list")]
[Produces(MediaTypeNames.Application.Json)]
[EnableCors("iceshrimp")]
public class ListController(
    DatabaseContext db,
    UserRenderer userRenderer,
    EventService eventSvc
) : ControllerBase
{
    /// <summary>
    /// Get all user lists
    /// </summary>
    /// <returns code="200">User lists</returns>
    [HttpGet]
    [ProducesResults(HttpStatusCode.OK)]
    public async Task<List<ListSchemas.ListResponse>> GetLists()
    {
        var user = HttpContext.GetUserOrFail();

        return await db.UserLists
                       .Where(p => p.User == user)
                       .Select(p => new ListSchemas.ListResponse
                       {
                           Id             = p.Id,
                           CreatedAt      = p.CreatedAt,
                           UserId         = p.UserId,
                           Name           = p.Name,
                           HideFromHomeTl = p.HideFromHomeTl,
                           MemberUserIds = p.UserListMembers
                                            .Select(m => m.UserId)
                                            .ToList()
                       })
                       .ToListAsync();
    }

    /// <summary>
    /// Get user list
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <returns code="200">User list</returns>
    [HttpGet("{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound)]
    public async Task<ListSchemas.ListResponse> GetList(string id)
    {
        var user = HttpContext.GetUserOrFail();

        return await db.UserLists
                       .Where(p => p.User == user && p.Id == id)
                       .Select(p => new ListSchemas.ListResponse
                       {
                           Id = p.Id,
                           UserId = p.UserId, 
                           Name = p.Name, 
                           HideFromHomeTl = p.HideFromHomeTl,
                           MemberUserIds = p.UserListMembers
                                            .Select(m => m.UserId)
                                            .ToList()
                       })
                       .FirstOrDefaultAsync()
               ?? throw GracefulException.RecordNotFound();
    }

    /// <summary>
    /// Create user list
    /// </summary>
    /// <param name="request">Create user list request</param>
    /// <returns code="200">New user list</returns>
    [HttpPost]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.UnprocessableEntity)]
    public async Task<ListSchemas.ListResponse> CreateList(ListSchemas.ListCreationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw GracefulException.UnprocessableEntity("Validation failed: Name can't be blank");

        var user = HttpContext.GetUserOrFail();
        var list = new UserList
        {
            Id             = IdHelpers.GenerateSnowflakeId(),
            CreatedAt      = DateTime.UtcNow,
            User           = user,
            Name           = request.Name,
            HideFromHomeTl = request.HideFromHomeTl,
            UserListMembers = (request.MemberUserIds ?? new List<string>())
                                     .Select(userId => new UserListMember { UserId = userId })
                                     .ToList() 
        };

        await db.AddAsync(list);
        await db.SaveChangesAsync();

        return new ListSchemas.ListResponse
        {
            Id = list.Id, 
            UserId = list.UserId, 
            Name = list.Name, 
            HideFromHomeTl = list.HideFromHomeTl,
            MemberUserIds = list.UserListMembers
                                .Select(m => m.UserId)
                                .ToList()
        };
    }

    /// <summary>
    /// Edit user list
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <param name="request">Update user list request</param>
    /// <returns code="200">User list updated</returns>
    [HttpPut("{id}")]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound, HttpStatusCode.UnprocessableEntity)]
    public async Task<ListSchemas.ListResponse> UpdateList(string id, ListSchemas.ListUpdateRequest request)
    {
        var user = HttpContext.GetUserOrFail();
        var list = await db.UserLists
                           .Where(p => p.User == user && p.Id == id)
                           .Include(p => p.UserListMembers)
                           .FirstOrDefaultAsync()
                   ?? throw GracefulException.RecordNotFound();

        if (request.Name != null && string.IsNullOrWhiteSpace(request.Name))
            throw GracefulException.UnprocessableEntity("Validation failed: Name can't be blank");

        list.Name            = request.Name ?? list.Name;
        list.HideFromHomeTl  = request.HideFromHomeTl ?? list.HideFromHomeTl;
        list.UserListMembers = (request.MemberUserIds ?? [])
                               .Select(userId => new UserListMember { UserId = userId })
                               .ToList();

        db.Update(list);
        await db.SaveChangesAsync();

        return new ListSchemas.ListResponse
        {
            Id = list.Id, 
            UserId = list.UserId, 
            Name = list.Name, 
            HideFromHomeTl = list.HideFromHomeTl,
            MemberUserIds = list.UserListMembers
                                .Select(m => m.UserId)
                                .ToList()
        };
    }
    /// <summary>
    /// Delete user list
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <returns code="200">User list deleted</returns>
    [HttpDelete("{id}")]
    [OverrideResultType<object>]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound)]
    public async Task<object> DeleteList(string id)
    {
        var user = HttpContext.GetUserOrFail();
        var list = await db.UserLists
                           .Where(p => p.User == user && p.Id == id)
                           .FirstOrDefaultAsync()
                   ?? throw GracefulException.RecordNotFound();

        db.Remove(list);
        await db.SaveChangesAsync();
        eventSvc.RaiseListMembersUpdated(list);
        return new object();
    }

    /// <summary>
    /// Get user list members
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <param name="pq">Pagination query</param>
    /// <returns code="200">User list members</returns>
    [LinkPagination(40, 80)]
    [HttpGet("{id}/accounts")]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound)]
    public async Task<List<UserResponse>> GetListMembers(string id, PaginationQuery pq)
    {
        var user = HttpContext.GetUserOrFail();
        var list = await db.UserLists
                           .Where(p => p.User == user && p.Id == id)
                           .FirstOrDefaultAsync()
                   ?? throw GracefulException.RecordNotFound();

        var users = pq.Limit == 0
            ? await db.UserListMembers
                      .Where(p => p.UserList == list)
                      .Include(p => p.User.UserProfile)
                      .Select(p => p.User)
                      .ToListAsync()
            : await db.UserListMembers
                      .Where(p => p.UserList == list)
                      .Paginate(pq, ControllerContext)
                      .Include(p => p.User.UserProfile)
                      .Select(p => p.User)
                      .ToListAsync();

        return await userRenderer.RenderManyAsync(users).ToListAsync();
    }
    
    /// <summary>
    /// Update user list members
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <param name="request">Update user list members request</param>
    /// <returns code="200">User list members updated</returns>
    [HttpPost("{id}/accounts")]
    [OverrideResultType<object>]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound, HttpStatusCode.UnprocessableEntity)]
    [SuppressMessage("ReSharper", "EntityFramework.UnsupportedServerSideFunctionCall", Justification = "Projectables")]
    public async Task<object> AddListMember(string id, ListSchemas.ListUpdateMembersRequest request)
    {
        var user = HttpContext.GetUserOrFail();
        var list = await db.UserLists
                           .Where(p => p.User == user && p.Id == id)
                           .FirstOrDefaultAsync() ??
                   throw GracefulException.RecordNotFound();

        var subjects = await db.Users.Where(p => request.MemberUserIds.Contains(p.Id) && p.IsFollowedBy(user))
                               .Select(p => p.Id)
                               .ToListAsync();

        if (subjects.Count == 0 || subjects.Count != request.MemberUserIds.Count)
            throw GracefulException.RecordNotFound();

        if (await db.UserListMembers.AnyAsync(p => subjects.Contains(p.UserId) && p.UserList == list))
            throw GracefulException.UnprocessableEntity("Validation failed: Account has already been taken");

        var memberships = subjects.Select(subject => new UserListMember
        {
            Id        = IdHelpers.GenerateSnowflakeId(),
            CreatedAt = DateTime.UtcNow,
            UserList  = list,
            UserId    = subject
        });

        await db.AddRangeAsync(memberships);
        await db.SaveChangesAsync();

        eventSvc.RaiseListMembersUpdated(list);

        return new object();
    }
    
    /// <summary>
    /// Delete members from a user list
    /// </summary>
    /// <param name="id">The list's ID</param>
    /// <param name="request">Update user list members request</param>
    /// <returns code="200">Members from user list deleted</returns>
    [HttpDelete("{id}/accounts")]
    [OverrideResultType<object>]
    [ProducesResults(HttpStatusCode.OK)]
    [ProducesErrors(HttpStatusCode.NotFound)]
    public async Task<object> RemoveListMember(
        string id, ListSchemas.ListUpdateMembersRequest request
    )
    {
        var user = HttpContext.GetUserOrFail();
        var list = await db.UserLists
                           .Where(p => p.User == user && p.Id == id)
                           .FirstOrDefaultAsync() ??
                   throw GracefulException.RecordNotFound();

        await db.UserListMembers
                .Where(p => p.UserList == list && request.MemberUserIds.Contains(p.UserId))
                .ExecuteDeleteAsync();

        eventSvc.RaiseListMembersUpdated(list);

        return new object();
    }
}
