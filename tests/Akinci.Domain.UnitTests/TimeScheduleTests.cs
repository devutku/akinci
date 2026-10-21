using Akinci.Domain.Exceptions;
using Akinci.Domain.ValueObjects;
using Xunit;

namespace Akinci.Domain.UnitTests;

public class TimeScheduleTests
{
    [Theory]
    [InlineData("02:00", true, 120)]
    [InlineData("07:30", true, 450)]
    [InlineData("00:00", true, 0)]
    [InlineData("23:59", true, 1439)]
    [InlineData("", false, 0)]
    [InlineData("24:00", false, 0)]
    [InlineData("12:60", false, 0)]
    [InlineData("invalid", false, 0)]
    [InlineData("12:34:56", false, 0)]
    public void TryParseTime_ParsesCorrectly(string input, bool expectedSuccess, int expectedMinutes)
    {
        bool success = TimeSchedule.TryParseTime(input, out int minutes);

        Assert.Equal(expectedSuccess, success);
        if (expectedSuccess)
        {
            Assert.Equal(expectedMinutes, minutes);
        }
    }

    [Fact]
    public void Create_ValidTimes_CreatesInstanceCorrectly()
    {
        var schedule = TimeSchedule.Create("02:00", "07:30", true);

        Assert.Equal("02:00", schedule.StartTime);
        Assert.Equal("07:30", schedule.StopTime);
        Assert.Equal(120, schedule.StartMinute);
        Assert.Equal(450, schedule.StopMinute);
        Assert.True(schedule.StopDownloadsOnTime);
    }

    [Fact]
    public void Create_InvalidTime_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => TimeSchedule.Create("25:00", "07:00"));
        Assert.Throws<DomainException>(() => TimeSchedule.Create("02:00", "invalid"));
    }

    [Fact]
    public void IsInStartMinute_And_IsInStopMinute_MatchesExactMinute()
    {
        var schedule = TimeSchedule.Create("02:00", "07:30");
        var timeAtStart = new DateTime(2026, 10, 21, 2, 0, 45);
        var timeAtStop = new DateTime(2026, 10, 21, 7, 30, 10);
        var otherTime = new DateTime(2026, 10, 21, 2, 1, 0);

        Assert.True(schedule.IsInStartMinute(timeAtStart));
        Assert.False(schedule.IsInStartMinute(otherTime));

        Assert.True(schedule.IsInStopMinute(timeAtStop));
        Assert.False(schedule.IsInStopMinute(otherTime));
    }
}
