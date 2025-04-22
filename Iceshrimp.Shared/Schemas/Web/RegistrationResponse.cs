using Iceshrimp.Shared.Helpers;

namespace Iceshrimp.Shared.Schemas.Web;

public class RegistrationResponse : IIdentifiable
{
    public required string   Id        { get; set; }
    public required string   Username  { get; set; }
    public required DateTime CreatedAt { get; set; }
    public required string   Reason    { get; set; }
}
