using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminRelayEntity
{
	[J("actor")]         public required string Actor        { get; set; }
	[J("followed_back")] public required bool   FollowedBack { get; set; }
}