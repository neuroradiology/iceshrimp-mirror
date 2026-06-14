using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaAdminStatusesWithTotalEntity
{
	[J("total")]      public required int                            Total      { get; set; }
	[J("activities")] public required List<PleromaAdminStatusEntity> Activities { get; set; }
}

public class PleromaAdminStatusEntity
{
	[J("account")]    public required PleromaAdminStatusAccountEntity Account    { get; set; }
	[J("id")]         public required string                          Id         { get; set; }
	[J("created_at")] public required DateTime                        CreatedAt  { get; set; }
	[J("content")]    public required string                          Content    { get; set; }
	[J("sensitive")]  public required bool                            Sensitive  { get; set; }
	[J("url")]        public required string                          Url        { get; set; }
	[J("visibility")] public required string                          Visibility { get; set; }
}

public class PleromaAdminStatusAccountEntity
{
	[J("id")]       public required string Id       { get; set; }
	[J("nickname")] public required string Nickname { get; set; }
	[J("url")]      public required string Url      { get; set; }
	[J("avatar")]   public required string Avatar { get; set; }
}