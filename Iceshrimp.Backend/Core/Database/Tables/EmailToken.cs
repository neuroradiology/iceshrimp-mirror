using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iceshrimp.Backend.Core.Database.Tables;

[Table("email_token")]
[Index(nameof(Token))]
public class EmailToken
{
    [Key]
    [Column("userId")]
    [StringLength(32)]
    public string UserId { get; set; } = null!;

    [Column("token")] [StringLength(32)] public string Token { get; set; } = null!;

    [Column("newEmail")]
    [StringLength(128)]
    public string? NewEmail { get; set; }

    [Column("expiresAt")] public DateTime ExpiresAt { get; set; }

    [ForeignKey(nameof(UserId))]
    [InverseProperty(nameof(Tables.User.EmailToken))]
    public virtual User User { get; set; } = null!;

    private class EntityTypeConfiguration : IEntityTypeConfiguration<EmailToken>
    {
        public void Configure(EntityTypeBuilder<EmailToken> entity)
        {
            entity.HasOne(d => d.User)
                  .WithOne(p => p.EmailToken)
                  .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
