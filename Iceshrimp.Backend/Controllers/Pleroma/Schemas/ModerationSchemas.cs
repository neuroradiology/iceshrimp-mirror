using Microsoft.AspNetCore.Mvc;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas;

public class ModerationSchemas
{
    public class PleromaReportsListRequest
    {
        [FromQuery(Name = "state")] public string? State { get; set; }
        [FromQuery(Name = "limit")] public int     Limit { get; set; } = 50;
    }
}
