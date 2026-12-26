using Bit.Infrastructure.EntityFramework.Auth.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bit.Infrastructure.EntityFramework.Auth.Configurations;

public class AccountLockEntityTypeConfiguration : IEntityTypeConfiguration<AccountLock>
{
    public void Configure(EntityTypeBuilder<AccountLock> builder)
    {
        builder
            .Property(e => e.Id)
            .ValueGeneratedNever();

        builder
            .HasIndex(e => e.UserId)
            .IsUnique()
            .IsClustered(false);

        builder.ToTable(nameof(AccountLock));
    }
}
