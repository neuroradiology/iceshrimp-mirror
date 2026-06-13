using Microsoft.AspNetCore.Mvc;

namespace Iceshrimp.Backend.Controllers.Shared.Schemas;

public class PleromaPaginationQuery
{
	[FromQuery(Name = "page")]      public int Page     { get; set; } = 1;
	[FromQuery(Name = "page_size")] public int PageSize { get; set; } = 50;
}