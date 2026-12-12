using WaterFlow.Api.Readings;

namespace WaterFlow.Api.Tests;

public class ReadingCheckTests
{
    [Fact]
    public void Assess_WhenTheDialGoesBackward_WarnsLower()
    {
        var assessment = ReadingCheck.Assess(6230, 10777, 6, []);

        Assert.Null(assessment.Usage);
        Assert.False(assessment.Rollover);
        var warning = Assert.Single(assessment.Warnings);
        Assert.Equal("lower", warning.Code);
        Assert.Equal("Lower than the last reading of 10,777.", warning.Message);
    }

    [Fact]
    public void Assess_WhenTheRegisterRollsOver_CountsTheWrappedUsage()
    {
        var usages = new decimal[] { 3000, 3000, 3000 };
        var assessment = ReadingCheck.Assess(2000, 999000, 6, usages);

        Assert.True(assessment.Rollover);
        Assert.Equal(3000m, assessment.Usage);
        Assert.Empty(assessment.Warnings);
    }

    [Fact]
    public void Assess_WhenUsageIsAboveTheRecentHigh_WarnsHigh()
    {
        var assessment = ReadingCheck.Assess(7000, 4000, 6, [1000, 1000, 1000]);

        Assert.False(assessment.Rollover);
        Assert.Equal(3000m, assessment.Usage);
        var warning = Assert.Single(assessment.Warnings);
        Assert.Equal("high", warning.Code);
        Assert.Equal("Usage of 3,000 is much higher than the recent high of 1,000.", warning.Message);
    }

    [Fact]
    public void Assess_WhenTheJumpIsWithinTheRecentHigh_DoesNotWarn()
    {
        var assessment = ReadingCheck.Assess(5800, 4000, 6, [1000, 1200, 1800]);

        Assert.Equal(1800m, assessment.Usage);
        Assert.Empty(assessment.Warnings);
    }

    [Fact]
    public void Usages_SkipASuspectReadingAndResetOnANewMeter()
    {
        var points = new ReadingPoint[]
        {
            new(1000, "regular", "valid"),
            new(1500, "regular", "valid"),
            new(9000, "regular", "suspect"),
            new(1800, "regular", "valid"),
            new(50, "initial", "valid"),
            new(80, "regular", "valid")
        };

        var usages = ReadingCheck.Usages(points, 6);

        Assert.Equal([500m, 300m, 30m], usages);
    }

    [Fact]
    public void RecentHigh_NeedsThreePeriods()
    {
        Assert.Null(ReadingCheck.RecentHigh([10, 20]));
        Assert.Equal(30m, ReadingCheck.RecentHigh([10, 20, 30]));
    }
}
