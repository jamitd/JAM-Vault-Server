using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerDomainConfirmationEntityTypeConfiguration : IEntityTypeConfiguration<PartnerDomainConfirmation>
{
    public void Configure(EntityTypeBuilder<PartnerDomainConfirmation> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.PartnerBusinessId)
            .IsClustered(false);

        builder
            .HasOne<PartnerBusiness>()
            .WithMany()
            .HasForeignKey(e => e.PartnerBusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(PartnerDomainConfirmation));
    }
}
