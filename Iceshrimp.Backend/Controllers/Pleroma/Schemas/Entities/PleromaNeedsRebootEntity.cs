using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaNeedsRebootEntity
{
	[J("needs_reboot")] public bool NeedsReboot { get; set; } = false;
}