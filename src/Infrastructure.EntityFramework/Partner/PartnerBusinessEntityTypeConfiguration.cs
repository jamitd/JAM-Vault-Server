using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerBusinessEntityTypeConfiguration : IEntityTypeConfiguration<PartnerBusiness>
{
    public void Configure(EntityTypeBuilder<PartnerBusiness> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.ExternalId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasIndex(e => e.OrganizationId)
            .IsUnique()
            .IsClustered(false);

        builder.ToTable(nameof(PartnerBusiness));
    }
}
