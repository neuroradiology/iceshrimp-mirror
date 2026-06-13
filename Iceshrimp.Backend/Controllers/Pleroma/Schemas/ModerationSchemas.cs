using Microsoft.AspNetCore.Mvc;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas;

public class ModerationSchemas
{
    public class ReportsListRequest
    {
        [FromQuery(Name = "state")]     public string? State    { get; set; }
        [FromQuery(Name = "limit")]     public int?    Limit    { get; set; }
        [FromQuery(Name = "page")]      public int?    Page     { get; set; }
        [FromQuery(Name = "page_size")] public int     PageSize { get; set; } = 50;
    }
}
