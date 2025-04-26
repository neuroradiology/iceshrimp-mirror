using Iceshrimp.Frontend.Core.Miscellaneous;
using Iceshrimp.Frontend.Core.Services;
using Iceshrimp.Shared.Schemas.Web;

namespace Iceshrimp.Frontend.Core.ControllerModels;

internal class ModerationControllerModel(ApiClient api)
{
    [LinkPagination(20, 40)]
    public Task<List<RegistrationResponse>> GetRegistrationsAsync(PaginationQuery pq) =>
        api.CallAsync<List<RegistrationResponse>>(HttpMethod.Get, "moderation/registrations", pq);

    public Task ApproveRegistrationAsync(string userId) =>
        api.CallAsync(HttpMethod.Post, $"moderation/registrations/{userId}/approve");

    public Task RejectRegistrationAsync(string userId) =>
        api.CallAsync(HttpMethod.Post, $"moderation/registrations/{userId}/reject");
}
