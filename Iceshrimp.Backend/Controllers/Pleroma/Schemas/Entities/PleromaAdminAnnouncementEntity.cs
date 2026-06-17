using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminAnnouncementRequestEntity
{
	[J("content")] public required string Content { get; set; }
}