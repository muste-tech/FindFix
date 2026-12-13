using FindFix.Models;
using FindFix.Services;

namespace FindFix.Tests;

public class JobRulesTests
{
    [Theory]
    [InlineData(JobStatus.pending, JobStatus.Accepted)]
    [InlineData(JobStatus.pending, JobStatus.Declined)]
    [InlineData(JobStatus.pending, JobStatus.Cancelled)]
    [InlineData(JobStatus.Accepted, JobStatus.InProgress)]
    [InlineData(JobStatus.Accepted, JobStatus.Cancelled)]
    [InlineData(JobStatus.InProgress, JobStatus.Completed)]
    [InlineData(JobStatus.InProgress, JobStatus.Cancelled)]
    public void LegalTransitions_AreAllowed(JobStatus from, JobStatus to)
    {
        Assert.True(JobRules.CanTransition(from, to));
    }

    [Theory]
    [InlineData(JobStatus.Declined, JobStatus.Accepted)]
    [InlineData(JobStatus.Cancelled, JobStatus.InProgress)]
    [InlineData(JobStatus.Completed, JobStatus.InProgress)]
    [InlineData(JobStatus.pending, JobStatus.Completed)]
    [InlineData(JobStatus.Accepted, JobStatus.Completed)]
    [InlineData(JobStatus.InProgress, JobStatus.Accepted)]
    [InlineData(JobStatus.pending, JobStatus.pending)]
    public void IllegalTransitions_AreRejected(JobStatus from, JobStatus to)
    {
        Assert.False(JobRules.CanTransition(from, to));
    }

    [Fact]
    public void TerminalJobs_AreNotOpen()
    {
        Assert.False(JobRules.IsOpen(JobStatus.Declined));
        Assert.False(JobRules.IsOpen(JobStatus.Completed));
        Assert.False(JobRules.IsOpen(JobStatus.Cancelled));
        Assert.True(JobRules.IsOpen(JobStatus.pending));
        Assert.True(JobRules.IsOpen(JobStatus.Accepted));
        Assert.True(JobRules.IsOpen(JobStatus.InProgress));
    }

    [Fact]
    public void StalePendingRequest_ExpiresAfterSevenDays()
    {
        var now = DateTime.UtcNow;
        Assert.True(JobRules.HasExpired(JobStatus.pending, now.AddDays(-8), now));
        Assert.False(JobRules.HasExpired(JobStatus.pending, now.AddDays(-1), now));
        // Only pending requests expire; accepted work is not auto-cancelled.
        Assert.False(JobRules.HasExpired(JobStatus.Accepted, now.AddDays(-30), now));
    }

    [Theory]
    [InlineData("pending", JobStatus.pending)]
    [InlineData("ACCEPTED", JobStatus.Accepted)]
    [InlineData(" completed ", JobStatus.Completed)]
    public void ParseStatus_ReadsKnownValues(string input, JobStatus expected)
    {
        Assert.Equal(expected, JobRules.ParseStatus(input.Trim()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bogus")]
    [InlineData("99")]
    public void ParseStatus_IgnoresJunk(string? input)
    {
        Assert.Null(JobRules.ParseStatus(input));
    }

    [Fact]
    public void WeightedRating_ShrinksLowReviewAveragesTowardsTheMean()
    {
        // One 5-star review should not outrank a proven 4.8 average.
        Assert.True(JobRules.WeightedRating(4.8, 50) > JobRules.WeightedRating(5.0, 1));
        // No reviews at all scores exactly the prior mean.
        Assert.Equal(4.0, JobRules.WeightedRating(0, 0));
    }
}
