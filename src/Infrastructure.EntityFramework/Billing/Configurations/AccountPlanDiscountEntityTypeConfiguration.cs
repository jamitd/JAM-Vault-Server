using Bit.Infrastructure.EntityFramework.Billing.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Billing.Configurations;

public class AccountPlanDiscountEntityTypeConfiguration : IEntityTypeConfiguration<AccountPlanDiscount>
{
    public void Configure(EntityTypeBuilder<AccountPlanDiscount> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.AccountPlanId)
            .IsUnique()
            .IsClustered(false);

        builder
            .HasOne(e => e.AccountPlan)
            .WithMany()
            .HasForeignKey(e => e.AccountPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(nameof(AccountPlanDiscount));
    }
}
