using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminStatsEntity
{
	[J("status_visibility")] public required PleromaAdminStatsStatusVisibilityEntity StatusVisibility { get; set; }
}

public class PleromaAdminStatsStatusVisibilityEntity
{
	[J("public")]   public int Public   { get; set; }
	[J("unlisted")] public int Unlisted { get; set; }
	[J("private")]  public int Private { get; set; }
	[J("direct")]   public int Direct  { get; set; }
}