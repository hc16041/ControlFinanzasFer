using ControlFinanzas.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<Budget> Budgets => Set<Budget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(item => item.OpeningBalance).HasPrecision(12, 2);
            entity.Property(item => item.CreditLimit).HasPrecision(12, 2);
            entity.HasIndex(item => item.Name);
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.HasIndex(item => item.Name);
        });

        modelBuilder.Entity<Movement>(entity =>
        {
            entity.ToTable("transactions");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.Property(item => item.Note).HasMaxLength(500);
            entity.HasIndex(item => item.Date);
            entity.HasIndex(item => item.FromAccountId);
            entity.HasIndex(item => item.ToAccountId);
            entity.HasIndex(item => item.CategoryId);
            entity.HasOne(item => item.FromAccount)
                .WithMany()
                .HasForeignKey(item => item.FromAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.ToAccount)
                .WithMany()
                .HasForeignKey(item => item.ToAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Category)
                .WithMany()
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.ToTable("budgets");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.HasIndex(item => new { item.PeriodMonth, item.CategoryId }).IsUnique();
            entity.HasOne(item => item.Category)
                .WithMany()
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
