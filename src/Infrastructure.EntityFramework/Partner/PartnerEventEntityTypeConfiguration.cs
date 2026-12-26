using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerEventEntityTypeConfiguration : IEntityTypeConfiguration<PartnerEvent>
{
    public void Configure(EntityTypeBuilder<PartnerEvent> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.NextAttemptDate)
            .IsClustered(false);

        builder.ToTable(nameof(PartnerEvent));
    }
}
