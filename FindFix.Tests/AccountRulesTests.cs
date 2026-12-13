using FindFix.Services;

namespace FindFix.Tests;

public class AccountRulesTests
{
    [Fact]
    public void SameId_IsSameAccount()
    {
        Assert.True(AccountRules.IsSameAccount("user-1", "user-1"));
    }

    [Fact]
    public void DifferentIds_AreDifferentAccounts()
    {
        Assert.False(AccountRules.IsSameAccount("user-1", "user-2"));
    }

    [Theory]
    [InlineData(null, "user-1")]
    [InlineData("user-1", null)]
    [InlineData("", "")]
    [InlineData("   ", "user-1")]
    public void MissingId_IsNotTreatedAsSameAccount(string? first, string? second)
    {
        // A guest has no id; they must not be blocked by this rule,
        // the sign-in requirement handles them instead.
        Assert.False(AccountRules.IsSameAccount(first, second));
    }

    [Fact]
    public void Technician_CannotHireTheirOwnProfile()
    {
        Assert.False(AccountRules.CanHireTechnician("tech-user", "tech-user"));
    }

    [Fact]
    public void Technician_CanHireAnotherTechnician()
    {
        Assert.True(AccountRules.CanHireTechnician("tech-user", "other-tech-user"));
    }

    [Fact]
    public void Guest_IsNotBlockedByTheSelfHireRule()
    {
        Assert.True(AccountRules.CanHireTechnician(null, "tech-user"));
    }
}
