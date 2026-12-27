using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerFamilyClaimEntityTypeConfiguration : IEntityTypeConfiguration<PartnerFamilyClaim>
{
    public void Configure(EntityTypeBuilder<PartnerFamilyClaim> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.PartnerMemberId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasIndex(e => e.OrganizationId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasOne<PartnerMember>()
            .WithMany()
            .HasForeignKey(e => e.PartnerMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(PartnerFamilyClaim));
    }
}
