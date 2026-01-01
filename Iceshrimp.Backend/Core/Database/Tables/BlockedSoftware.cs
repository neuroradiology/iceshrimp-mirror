using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iceshrimp.Backend.Core.Database.Tables;

[Table("blocked_software")]
public class BlockedSoftware
{
    [Key]
    [Column("software")]
    [StringLength(256)]
    public string Software { get; set; } = null!;

    [Column("reason")]
    [StringLength(1024)]
    public string? Reason { get; set; }

    [Column("imported")] public bool IsImported { get; set; }
	
    private class EntityTypeConfiguration : IEntityTypeConfiguration<BlockedSoftware>
    {
        public void Configure(EntityTypeBuilder<BlockedSoftware> builder)
        {
            builder.Property(p => p.IsImported).HasDefaultValue(false);
        }
    }
}
