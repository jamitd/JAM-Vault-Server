using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerMemberEntityTypeConfiguration : IEntityTypeConfiguration<PartnerMember>
{
    public void Configure(EntityTypeBuilder<PartnerMember> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => new { e.PartnerBusinessId, e.ExternalId })
            .IsUnique()
            .IsClustered(false);

        builder
            .HasOne<PartnerBusiness>()
            .WithMany()
            .HasForeignKey(e => e.PartnerBusinessId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(PartnerMember));
    }
}
