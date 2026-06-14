using Microsoft.AspNetCore.Mvc;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas;

public class AdminSchemas
{
    public class PleromaAdminUsersRequest
    {
        [FromQuery(Name = "query")]         public string?      Query      { get; set; }
        [FromQuery(Name = "filters")]       public string?      Filters    { get; set; }
        [FromQuery(Name = "name")]          public string?      Name       { get; set; }
        [FromQuery(Name = "actor_types[]")] public List<string> ActorTypes { get; set; } = [];
        [FromQuery(Name = "email")]         public string?      Email      { get; set; } // todo for when ISH-256 gets merged
    }

    public class PleromaAdminStatsRequest
    {
        [FromQuery(Name = "instance")] public string? Instance { get; set; }
    }

    public class PleromaAdminStatusesRequest
    {
        [FromQuery(Name = "with_reblogs")] public bool WithReblogs { get; set; } = false;
    }
}
