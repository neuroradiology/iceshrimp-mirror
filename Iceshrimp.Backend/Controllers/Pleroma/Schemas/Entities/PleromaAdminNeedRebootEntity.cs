using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminNeedRebootEntity
{
	[J("need_reboot")] public bool NeedsReboot { get; set; } = false;
}