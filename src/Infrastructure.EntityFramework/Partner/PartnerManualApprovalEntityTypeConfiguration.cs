using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerManualApprovalEntityTypeConfiguration : IEntityTypeConfiguration<PartnerManualApproval>
{
    public void Configure(EntityTypeBuilder<PartnerManualApproval> builder)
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

        builder.ToTable(nameof(PartnerManualApproval));
    }
}
