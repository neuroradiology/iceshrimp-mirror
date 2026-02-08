using Iceshrimp.Frontend.Core.Miscellaneous;
using Iceshrimp.Frontend.Core.Services;
using Iceshrimp.Shared.Schemas.Web;

namespace Iceshrimp.Frontend.Core.ControllerModels;

internal class ListControllerModel(ApiClient api)
{
    public Task<List<ListSchemas.ListResponse>> GetListsAsync() =>
        api.CallAsync<List<ListSchemas.ListResponse>>(HttpMethod.Get, "/list");

    public Task<ListSchemas.ListResponse> GetListAsync(string id) =>
        api.CallAsync<ListSchemas.ListResponse>(HttpMethod.Get, $"/list/{id}");

    public Task<ListSchemas.ListResponse> CreateListAsync(ListSchemas.ListCreationRequest request) =>
        api.CallAsync<ListSchemas.ListResponse>(HttpMethod.Post, "/list", data: request);
    public Task UpdateListAsync(string id, ListSchemas.ListUpdateRequest request) => api.CallAsync(HttpMethod.Put, $"/list/{id}", data: request);
    public Task DeleteListAsync(string id) => api.CallAsync(HttpMethod.Delete, $"/list/{id}");

    public Task<List<UserResponse>> GetListMembersAsync(string id, PaginationQuery pq) =>
        api.CallAsync<List<UserResponse>>(HttpMethod.Get, $"/list/{id}/accounts", query: pq);

    public Task<object> AddListMembersAsync(string id,ListSchemas.ListUpdateMembersRequest request) =>
        api.CallAsync<object>(HttpMethod.Post, $"/list/{id}/accounts", data: request);
    public Task<object> RemoveListMembersAsync(string id,ListSchemas.ListUpdateMembersRequest request) =>
        api.CallAsync<object>(HttpMethod.Delete, $"/list/{id}/accounts", data: request);

}
