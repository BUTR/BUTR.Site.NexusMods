using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModEntityConfiguration : BaseEntityConfigurationWithTenant<ModEntity>
{
    public override void Configure(ModelBuilder builder)
    {
        builder.HasSequence<long>("mod_display_id_seq", "mod");
        base.Configure(builder);
    }

    protected override void ConfigureModel(EntityTypeBuilder<ModEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("mod_id");
        builder.Property(x => x.DisplayId).HasColumnName("mod_display_id")
            .HasDefaultValueSql("nextval('mod.mod_display_id_seq')")
            .HasSentinel(ModDisplayId.None)
            .ValueGeneratedOnAdd();
        builder.Property(x => x.Name).HasColumnName("name").UseCollation("natural");
        builder.ToTable("mod", "mod").HasKey(x => new
        {
            x.TenantId,
            x.Id,
        });

        builder.HasIndex(x => new { x.TenantId, x.DisplayId }).IsUnique();

        base.ConfigureModel(builder);
    }
}