using Bit.Infrastructure.EntityFramework.Platform.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Platform.Configurations;

public class AdminActivityEntityTypeConfiguration : IEntityTypeConfiguration<AdminActivity>
{
    public void Configure(EntityTypeBuilder<AdminActivity> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.CreationDate)
            .IsClustered(false);

        builder
            .HasIndex(e => e.TargetId)
            .IsClustered(false);

        builder.ToTable(nameof(AdminActivity));
    }
}
