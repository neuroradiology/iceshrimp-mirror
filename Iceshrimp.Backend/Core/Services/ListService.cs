using System.Diagnostics.CodeAnalysis;
using Iceshrimp.Backend.Core.Database;
using Iceshrimp.Backend.Core.Database.Tables;
using Iceshrimp.Backend.Core.Middleware;
using Iceshrimp.Utils.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Core.Services;

public class ListService(DatabaseContext db) :IScopedService
{
    [SuppressMessage("ReSharper", "EntityFramework.UnsupportedServerSideFunctionCall", Justification = "Projectables")]
    public async Task<List<string>> ValidateAndResolveMembersAsync(List<string> memberUserIds, User user, UserList? list = null)
    {
        // Deduplicate member ids
        var distinctMemberUserIds = memberUserIds.Distinct().ToList();
        
        // Check all members are being followed by user
        var members = await db.Users
                               .Where(p => distinctMemberUserIds.Contains(p.Id) && p.IsFollowedBy(user))
                               .Select(p => p.Id)
                               .ToListAsync();

        if (members.Count == 0 || members.Count != distinctMemberUserIds.Count)
            throw GracefulException.RecordNotFound();

        // Check for duplicate members in current list
        if (list != null && await db.UserListMembers.AnyAsync(p => members.Contains(p.UserId) && p.UserList == list))
            throw GracefulException.UnprocessableEntity("Validation failed: Account has already been taken");

        return members;
    }
}
