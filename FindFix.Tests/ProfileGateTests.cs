using FindFix.Models;
using FindFix.Services;

namespace FindFix.Tests;

public class ProfileGateTests
{
    private static Technician Tech(
        string description = "Phone repair, 3 years",
        string location = "FUTA Campus",
        string? phone = "07030000000",
        params Service[] services)
        => new()
        {
            Description = description,
            Location = location,
            Services = services.ToList(),
            User = new ApplicationUser { PhoneNumber = phone }
        };

    private static Service Live(string name = "Phone repair") => new() { Name = name, IsActive = true };
    private static Service Retired(string name = "Old service") => new() { Name = name, IsActive = false };

    [Fact]
    public void CompleteProfile_CanWork()
    {
        Assert.True(AccountRules.CanWork(Tech(services: [Live()])));
    }

    [Fact]
    public void PhotoAndQualifications_AreOptional()
    {
        // No photo, no qualifications needed — the gate only checks essentials.
        var tech = Tech(services: [Live()]);
        tech.ProfileImageUrl = string.Empty;
        tech.Qualifications.Clear();
        Assert.True(AccountRules.CanWork(tech));
        Assert.DoesNotContain(AccountRules.MissingProfileItems(tech), m => m.Contains("photo", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("", "FUTA Campus", "0703", true)]
    [InlineData("desc", "", "0703", true)]
    [InlineData("desc", "FUTA Campus", "", true)]
    [InlineData("desc", "FUTA Campus", null, true)]
    [InlineData("desc", "FUTA Campus", "0703", false)] // no services at all
    public void IncompleteProfile_CannotWork(string desc, string loc, string? phone, bool addService)
    {
        var tech = Tech(desc, loc, phone, addService ? [Live()] : []);
        Assert.False(AccountRules.CanWork(tech));
    }

    [Fact]
    public void RetiredOnlyServices_CannotWork()
    {
        // A stale "complete" flag cannot bypass this: only live services count.
        var tech = Tech(services: [Retired()]);
        Assert.False(AccountRules.CanWork(tech));
        Assert.Contains("live service", string.Join(", ", AccountRules.MissingProfileItems(tech)));
    }

    [Fact]
    public void MissingItems_AreNamed()
    {
        var tech = Tech("", "", null);
        var missing = AccountRules.MissingProfileItems(tech);
        Assert.Contains("description", missing);
        Assert.Contains("area", missing);
        Assert.Contains("phone number", missing);
        Assert.Contains("a live service", missing);
    }

    [Fact]
    public void NullTechnician_CannotWork()
    {
        Assert.False(AccountRules.CanWork(null));
    }
}
