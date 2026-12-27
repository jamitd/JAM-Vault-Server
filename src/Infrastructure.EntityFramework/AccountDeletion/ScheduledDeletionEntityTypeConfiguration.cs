using Bit.Infrastructure.EntityFramework.AdminConsole.Models;
using Bit.Infrastructure.EntityFramework.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.AccountDeletion;

public class ScheduledDeletionEntityTypeConfiguration : IEntityTypeConfiguration<ScheduledDeletion>
{
    public void Configure(EntityTypeBuilder<ScheduledDeletion> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.OrganizationId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasIndex(e => e.UserId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(e => e.OrganizationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(ScheduledDeletion));
    }
}
