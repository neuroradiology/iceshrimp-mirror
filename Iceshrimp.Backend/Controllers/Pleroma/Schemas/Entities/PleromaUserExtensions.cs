using Microsoft.EntityFrameworkCore;
using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace Iceshrimp.Backend.Controllers.Pleroma.Schemas.Entities;

[Keyless]
public class PleromaUserExtensions
{
    [J("favicon")]      public required string Favicon     { get; set; }
    [J("is_moderator")] public required bool   IsModerator { get; set; }
    [J("is_admin")]     public required bool   IsAdmin     { get; set; }
}
