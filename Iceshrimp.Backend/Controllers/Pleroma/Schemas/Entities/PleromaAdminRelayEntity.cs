using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminRelayEntity
{
	[J("actor")]         public required string Actor        { get; set; }
	[J("followed_back")] public required bool   FollowedBack { get; set; }
}

public class PleromaAdminRelaysEntity
{
	[J("relays")] public required List<PleromaAdminRelayEntity> Relays { get; set; }
}

public class PleromaAdminRelayRequestEntity
{
	[J("relay_url")] public required string RelayUrl { get; set; }
}