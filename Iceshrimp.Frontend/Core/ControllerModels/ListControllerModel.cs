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
    public Task UpdateListAsync(string id, ListSchemas.ListUpdateRequest request) => api.CallAsync(HttpMethod.Patch, $"/list/{id}", data: request);
    public Task DeleteListAsync(string id) => api.CallAsync(HttpMethod.Delete, $"/list/{id}");
    public Task AddListMembersAsync(string id,ListSchemas.ListUpdateMembersRequest request) =>
        api.CallAsync(HttpMethod.Post, $"/list/{id}/accounts", data: request);
    public Task RemoveListMembersAsync(string id,ListSchemas.ListUpdateMembersRequest request) =>
        api.CallAsync(HttpMethod.Delete, $"/list/{id}/accounts", data: request);

}
