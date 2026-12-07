using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Tests.Validation;

public class MigrationTests
{
    [Fact]
    public void Model_HasNoChangesMissingAMigration()
    {
        // Fails if someone edits an entity or OnModelCreating and forgets `dotnet ef migrations add`.
        var options = new DbContextOptionsBuilder<ReminderDbContext>()
            .UseSqlServer("Server=unused;Database=unused")
            .Options;
        using var db = new ReminderDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
