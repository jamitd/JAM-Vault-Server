using Bit.Infrastructure.EntityFramework.Auth.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Auth.Configurations;

public class AdminTwoStepEntityTypeConfiguration : IEntityTypeConfiguration<AdminTwoStep>
{
    public void Configure(EntityTypeBuilder<AdminTwoStep> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.Email)
            .IsUnique()
            .IsClustered(false);

        builder.ToTable(nameof(AdminTwoStep));
    }
}
