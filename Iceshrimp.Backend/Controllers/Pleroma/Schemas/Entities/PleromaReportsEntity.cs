using Iceshrimp.Backend.Controllers.Mastodon.Schemas.Entities;
using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

public class PleromaReportsEntity
{
	[J("total")]   public          int                       Total   { get; set; }
	[J("reports")] public required List<PleromaReportEntity> Reports { get; set; }
}

public class PleromaReportEntity
{
	[J("id")]         public required string                     Id        { get; set; }
	[J("created_at")] public          DateTime                   CreatedAt { get; set; }
	[J("account")]    public          AccountEntity?             Account   { get; set; }
	[J("actor")]      public          AccountEntity?             Actor     { get; set; }
	[J("statuses")]   public          IEnumerable<StatusEntity>? Statuses  { get; set; }
	[J("content")]    public          string?                    Content   { get; set; }
	[J("state")]      public required string                     State     { get; set; }
	[J("notes")]      public          List<string>               Notes     { get; set; } = [];
}