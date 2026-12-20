using ControlFinanzas.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<RecurringRule> RecurringRules => Set<RecurringRule>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();
    public DbSet<SavingsGoalMovement> SavingsGoalMovements => Set<SavingsGoalMovement>();
    public DbSet<Debt> Debts => Set<Debt>();
    public DbSet<DebtPayment> DebtPayments => Set<DebtPayment>();
    public DbSet<DebtAdjustment> DebtAdjustments => Set<DebtAdjustment>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<CardPurchase> CardPurchases => Set<CardPurchase>();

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
            entity.HasIndex(item => item.RecurringRuleId);
            entity.HasOne(item => item.RecurringRule)
                .WithMany()
                .HasForeignKey(item => item.RecurringRuleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RecurringRule>(entity =>
        {
            entity.ToTable("recurring_rules");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.Property(item => item.DaysCsv).HasMaxLength(120);
            entity.Property(item => item.WeekdaysCsv).HasMaxLength(40);
            entity.Property(item => item.DayAmountsJson).HasMaxLength(4000);
            entity.HasOne(item => item.Category)
                .WithMany()
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Account)
                .WithMany()
                .HasForeignKey(item => item.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Debt)
                .WithMany()
                .HasForeignKey(item => item.DebtId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Debt>(entity =>
        {
            entity.ToTable("debts");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(item => item.AnnualRate).HasPrecision(8, 2);
            entity.Property(item => item.InitialBalance).HasPrecision(12, 2);
            entity.Property(item => item.MonthlyPayment).HasPrecision(12, 2);
            entity.HasIndex(item => item.Name);
            entity.HasIndex(item => item.AccountId);
            entity.HasOne(item => item.Account)
                .WithMany()
                .HasForeignKey(item => item.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(item => item.Payments)
                .WithOne(payment => payment.Debt)
                .HasForeignKey(payment => payment.DebtId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(item => item.Adjustments)
                .WithOne(adjustment => adjustment.Debt)
                .HasForeignKey(adjustment => adjustment.DebtId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DebtPayment>(entity =>
        {
            entity.ToTable("debt_payments");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.Property(item => item.Note).HasMaxLength(500);
            entity.HasIndex(item => item.DebtId);
            entity.HasIndex(item => item.Date);
            entity.HasIndex(item => item.MovementId);
            entity.HasOne(item => item.Movement)
                .WithMany()
                .HasForeignKey(item => item.MovementId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DebtAdjustment>(entity =>
        {
            entity.ToTable("debt_adjustments");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.PreviousCapital).HasPrecision(12, 2);
            entity.Property(item => item.PreviousAccruedInterest).HasPrecision(12, 2);
            entity.Property(item => item.NewCapital).HasPrecision(12, 2);
            entity.Property(item => item.NewAccruedInterest).HasPrecision(12, 2);
            entity.Property(item => item.Note).HasMaxLength(500);
            entity.HasIndex(item => item.DebtId);
            entity.HasIndex(item => item.Date);
        });

        modelBuilder.Entity<SavingsGoal>(entity =>
        {
            entity.ToTable("savings_goals");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(80).IsRequired();
            entity.Property(item => item.TargetAmount).HasPrecision(12, 2);
        });

        modelBuilder.Entity<SavingsGoalMovement>(entity =>
        {
            entity.ToTable("savings_goal_movements");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.Property(item => item.Note).HasMaxLength(500);
            entity.HasIndex(item => item.GoalId);
            entity.HasIndex(item => item.MovementId);
            entity.HasOne(item => item.Goal)
                .WithMany(goal => goal.Movements)
                .HasForeignKey(item => item.GoalId)
                .OnDelete(DeleteBehavior.Cascade);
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

        modelBuilder.Entity<PushSubscription>(entity =>
        {
            entity.ToTable("push_subscriptions");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Endpoint).HasMaxLength(2048).IsRequired();
            entity.Property(item => item.P256dh).HasMaxLength(256).IsRequired();
            entity.Property(item => item.Auth).HasMaxLength(128).IsRequired();
            entity.Property(item => item.UserAgent).HasMaxLength(512);
            entity.HasIndex(item => item.Endpoint).IsUnique();
            entity.HasMany(item => item.Deliveries)
                .WithOne(delivery => delivery.Subscription)
                .HasForeignKey(delivery => delivery.SubscriptionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NotificationDelivery>(entity =>
        {
            entity.ToTable("notification_deliveries");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.ReminderKey).HasMaxLength(160).IsRequired();
            entity.HasIndex(item => new { item.SubscriptionId, item.ReminderKey }).IsUnique();
            entity.HasIndex(item => item.SentAtUtc);
        });

        modelBuilder.Entity<CardPurchase>(entity =>
        {
            entity.ToTable("card_purchases");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.CardId).HasMaxLength(32).IsRequired();
            entity.Property(item => item.Category).HasMaxLength(40).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(12, 2);
            entity.Property(item => item.ReturnRate).HasPrecision(8, 2);
            entity.Property(item => item.Savings).HasPrecision(12, 2);
            entity.Property(item => item.CapAmount).HasPrecision(12, 2);
            entity.Property(item => item.Note).HasMaxLength(500);
            entity.HasIndex(item => item.Date);
            entity.HasIndex(item => item.CardId);
        });
    }
}
