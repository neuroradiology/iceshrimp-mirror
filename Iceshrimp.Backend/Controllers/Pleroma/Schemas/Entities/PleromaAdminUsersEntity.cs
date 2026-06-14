using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminUsersEntity
{
	[J("page_size")] public required int                          PageSize { get; set; }
	[J("count")]     public required int                          Count    { get; set; }
	[J("users")]     public required List<PleromaAdminUserEntity> Users    { get; set; }
}

public class PleromaAdminUserEntity
{
	[J("id")]                  public required string                      Id                 { get; set; }
	[J("nickname")]            public required string                      Nickname           { get; set; }
	[J("display_name")]        public required string                      DisplayName        { get; set; }
	[J("is_active")]           public required bool                        IsActive           { get; set; }
	[J("local")]               public required bool                        Local              { get; set; }
	[J("avatar")]              public required string                      Avatar             { get; set; }
	[J("roles")]               public required PleromaAdminUserRolesEntity Roles              { get; set; }
	[J("actor_type")]          public required string                      ActorType          { get; set; }
	[J("tags")]                public          List<string>                Tags               { get; set; } = [];
	[J("is_confirmed")]        public          bool                        IsConfirmed        { get; set; } = true;
	[J("is_approved")]         public          bool                        IsApproved         { get; set; } = true;
	[J("registration_reason")] public          string                      RegistrationReason { get; set; } = "";
}

public class PleromaAdminUserRolesEntity
{
	[J("admin")]     public required bool Admin     { get; set; }
	[J("moderator")] public required bool Moderator { get; set; }
}

public class PleromaAdminNicknamesResponseEntity
{
	[J("users")] public required List<PleromaAdminUserEntity> Users { get; set; }
}

public class PleromaAdminNicknamesRequestEntity
{
	[J("nicknames")] public required List<string> Nicknames { get; set; }
}