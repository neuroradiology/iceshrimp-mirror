using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Iceshrimp.Shared.Helpers;
using Microsoft.EntityFrameworkCore;

namespace Iceshrimp.Backend.Core.Database.Tables;

[Index(nameof(UserId))]
[Index(nameof(InstanceId))]
[Table("user_blocked_instance")]
public class UserBlockedInstance : IIdentifiable
{
	[Key]
	[Column("id")]
	[StringLength(32)]
	public string Id { get; set; } = null!;
	
	[Column("user_id")]
	[StringLength(32)]
	public string UserId { get; set; } = null!;

	[Column("instance_id")]
	[StringLength(512)]
	public string InstanceId { get; set; } = null!;
	
	[ForeignKey(nameof(UserId))]
	[InverseProperty(nameof(User.InstanceBlockings))]
	public virtual User User { get; set; } = null!;
	
	[ForeignKey(nameof(InstanceId))]
	[InverseProperty(nameof(Instance.UserBlockings))]
	public virtual Instance Instance { get; set; } = null!;
}