using Bit.Infrastructure.EntityFramework.AdminConsole.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerSharedVaultEntityTypeConfiguration : IEntityTypeConfiguration<PartnerSharedVault>
{
    public void Configure(EntityTypeBuilder<PartnerSharedVault> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.CollectionId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasOne<Collection>()
            .WithMany()
            .HasForeignKey(e => e.CollectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(PartnerSharedVault));
    }
}
