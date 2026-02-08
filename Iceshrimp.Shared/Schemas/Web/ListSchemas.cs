
namespace Iceshrimp.Shared.Schemas.Web;

public class ListSchemas
{
    public class ListCreationRequest
    {
        public required string        Name           { get; set; }
        public required bool          HideFromHomeTl { get; set; }
        public          List<string>? MemberUserIds  { get; set; }
    }
    public class ListUpdateRequest
    {
        public string?       Name           { get; set; }
        public bool?         HideFromHomeTl { get; set; }
        public List<string>? MemberUserIds  { get; set; }
    }
    
    public class ListUpdateMembersRequest
    {
        public required List<string> MemberUserIds { get; set; }
    }
    
    public class ListResponse
    {
        public required string       Id             { get; init; }
        public          DateTime     CreatedAt      { get; set; }
        public required string       UserId         { get; set; }
        public required string       Name           { get; set; }
        public          bool         HideFromHomeTl { get; set; }
        public required List<string> MemberUserIds  { get; set; }
    }
}