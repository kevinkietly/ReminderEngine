using Microsoft.EntityFrameworkCore;

namespace ReminderEngine.Api.Data;

public sealed class ReminderDbContext(DbContextOptions<ReminderDbContext> options) : DbContext(options)
{
    public const int NameMaxLength = 200;
    public const int TemplateMaxLength = 1000;
    public const int FieldMaxLength = 64;
    public const int TimeZoneIdMaxLength = 64;
    public const int EmailMaxLength = 254;
    public const int PhoneMaxLength = 16;

    public DbSet<RuleEntity> Rules => Set<RuleEntity>();

    public DbSet<ItemEntity> Items => Set<ItemEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<RuleEntity>(rule =>
        {
            rule.ToTable("Rules", t =>
            {
                // Each condition type has exactly the columns it needs, so a bad row can't be stored
                // even by a hand-written INSERT in SSMS.
                t.HasCheckConstraint(
                    "CK_Rules_ConditionShape",
                    "([ConditionType] IN ('DaysBeforeDate', 'DaysAfterDate') AND [ConditionField] IS NOT NULL AND [ConditionDays] IS NOT NULL AND [ConditionDays] >= 0 AND [ConditionDate] IS NULL)"
                    + " OR ([ConditionType] = 'OnFixedDate' AND [ConditionDate] IS NOT NULL AND [ConditionField] IS NULL AND [ConditionDays] IS NULL)");
                t.HasCheckConstraint("CK_Rules_Channel", "[Channel] IN ('Email', 'Sms')");
            });
            rule.HasKey(r => r.Id);
            rule.Property(r => r.Name).HasMaxLength(NameMaxLength);
            rule.Property(r => r.TimeZoneId).HasMaxLength(TimeZoneIdMaxLength).IsUnicode(false);
            rule.Property(r => r.ConditionType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            rule.Property(r => r.ConditionField).HasMaxLength(FieldMaxLength).IsUnicode(false);
            rule.Property(r => r.Channel).HasConversion<string>().HasMaxLength(10).IsUnicode(false);
            rule.Property(r => r.Template).HasMaxLength(TemplateMaxLength);
            rule.HasIndex(r => r.IsEnabled);
        });

        modelBuilder.Entity<ItemEntity>(item =>
        {
            item.ToTable("Items");
            item.HasKey(i => i.Id);
            item.Property(i => i.Title).HasMaxLength(NameMaxLength);
            item.Property(i => i.OwnerName).HasMaxLength(NameMaxLength);
            item.Property(i => i.OwnerEmail).HasMaxLength(EmailMaxLength);
            item.Property(i => i.OwnerPhone).HasMaxLength(PhoneMaxLength).IsUnicode(false);
            item.HasMany(i => i.Dates).WithOne().HasForeignKey(d => d.ItemId).OnDelete(DeleteBehavior.Cascade);
            item.Navigation(i => i.Dates).AutoInclude();
        });

        modelBuilder.Entity<ItemDateEntity>(date =>
        {
            date.ToTable("ItemDates");
            date.HasKey(d => new { d.ItemId, d.Field });
            date.Property(d => d.Field).HasMaxLength(FieldMaxLength).IsUnicode(false);
        });
    }
}
