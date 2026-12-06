using ReminderEngine.Core;

namespace ReminderEngine.Core.Tests;

/// <summary>
/// Placeholder so CI has a test to run. Replaced by evaluator tests in milestone 2.
/// </summary>
public class PlaceholderTests
{
    [Fact]
    public void CoreAssembly_IsReferenced()
    {
        Assert.Equal("ReminderEngine.Core", typeof(AssemblyMarker).Assembly.GetName().Name);
    }
}
