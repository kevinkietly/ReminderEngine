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
    public const int BodyMaxLength = 4000;
    public const int ErrorMaxLength = 1000;
    public const int WorkerIdMaxLength = 100;
    public const int DetailsMaxLength = 1000;

    /// <summary>Name of the unique index that makes claiming an occurrence idempotent.</summary>
    public const string OccurrenceIndexName = "UX_Sends_Occurrence";

    public DbSet<RuleEntity> Rules => Set<RuleEntity>();

    public DbSet<ItemEntity> Items => Set<ItemEntity>();

    public DbSet<SendEntity> Sends => Set<SendEntity>();

    public DbSet<AuditEntryEntity> AuditEntries => Set<AuditEntryEntity>();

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

            // Soft delete: every query skips deleted rules unless it calls IgnoreQueryFilters().
            rule.HasQueryFilter(r => r.DeletedUtc == null);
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
            item.HasQueryFilter(i => i.DeletedUtc == null);
        });

        modelBuilder.Entity<ItemDateEntity>(date =>
        {
            date.ToTable("ItemDates");
            date.HasKey(d => new { d.ItemId, d.Field });
            date.Property(d => d.Field).HasMaxLength(FieldMaxLength).IsUnicode(false);
        });

        modelBuilder.Entity<SendEntity>(send =>
        {
            send.ToTable("Sends", t => t.HasCheckConstraint(
                "CK_Sends_Status",
                "[Status] IN ('Claimed', 'Sent', 'WillRetry', 'Failed', 'DryRun', 'NoAddress')"));
            send.HasKey(s => s.Id);
            send.Ignore(s => s.Key);

            // The idempotency guarantee. Inserting a second row for the same occurrence fails, whichever
            // run or worker tries it, so exactly one of them owns the send.
            send.HasIndex(s => new { s.RuleId, s.ItemId, s.FireDate }).IsUnique().HasDatabaseName(OccurrenceIndexName);
            send.HasIndex(s => s.CreatedUtc);
            send.HasIndex(s => new { s.Status, s.DueAtUtc });
            send.HasIndex(s => new { s.Status, s.LeaseExpiresUtc });

            send.Property(s => s.Channel).HasConversion<string>().HasMaxLength(10).IsUnicode(false);
            send.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            send.Property(s => s.Recipient).HasMaxLength(EmailMaxLength);
            send.Property(s => s.Subject).HasMaxLength(NameMaxLength);
            send.Property(s => s.Body).HasMaxLength(BodyMaxLength);
            send.Property(s => s.ClaimedBy).HasMaxLength(WorkerIdMaxLength);
            send.Property(s => s.LastError).HasMaxLength(ErrorMaxLength);
            send.Property(s => s.ProviderMessageId).HasMaxLength(100).IsUnicode(false);

            // Rules and items are only ever soft-deleted, and Restrict makes sure a hard DELETE can't
            // take their send history with them.
            send.HasOne<RuleEntity>().WithMany().HasForeignKey(s => s.RuleId).OnDelete(DeleteBehavior.Restrict);
            send.HasOne<ItemEntity>().WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEntryEntity>(audit =>
        {
            audit.ToTable("AuditEntries");
            audit.HasKey(a => a.Id);
            audit.Property(a => a.Id).UseIdentityColumn();
            audit.Property(a => a.Event).HasConversion<string>().HasMaxLength(40).IsUnicode(false);
            audit.Property(a => a.WorkerId).HasMaxLength(WorkerIdMaxLength);
            audit.Property(a => a.Details).HasMaxLength(DetailsMaxLength);
            audit.HasIndex(a => a.AtUtc);
        });
    }
}
