using KRT.Onboarding.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KRT.Onboarding.Infrastructure.Persistence.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");

        builder.HasKey(account => account.Id);
        builder.Property(account => account.Id).ValueGeneratedNever();

        builder.Property(account => account.HolderName)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(account => account.Cpf)
            .HasMaxLength(11)
            .IsFixedLength()
            .IsRequired();

        builder.HasIndex(account => account.Cpf).IsUnique();

        builder.Property(account => account.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(account => account.CreatedAt).IsRequired();
    }
}
