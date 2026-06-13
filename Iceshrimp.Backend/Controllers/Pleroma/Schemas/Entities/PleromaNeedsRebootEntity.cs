using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaNeedRebootEntity
{
	[J("need_reboot")] public bool NeedsReboot { get; set; } = false;
}