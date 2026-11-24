using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Domain;

public class ValveTests
{
    [Fact]
    public void Register_ShouldCreateValveWithUnknownState()
    {
        var valve = CreateValve();

        Assert.NotEqual(Guid.Empty, valve.Id);
        Assert.NotEqual(Guid.Empty, valve.ZoneId);
        Assert.Equal(ValveState.Unknown, valve.ReportedState);
        Assert.Null(valve.LastReportedAt);
        Assert.Null(valve.LastStateChangedAt);
    }

    [Fact]
    public void ReportState_ShouldUpdateStateAndTimestamps()
    {
        var valve = CreateValve();
        var now = DateTimeOffset.UtcNow;
        var previousState = valve.ReportedState;
        valve.ReportState(ValveState.Open, now);

        Assert.Equal(ValveState.Open, valve.ReportedState);
        Assert.NotEqual(valve.ReportedState,previousState);
        Assert.Equal(now, valve.LastReportedAt);
        Assert.Equal(now, valve.LastStateChangedAt);
    }

    [Fact]
    public void ReportState_ShouldUpdateLastReportedAtWhenStateDoesNotChange()
    {
        var valve = CreateValve();
        var firstReport = DateTimeOffset.UtcNow;
        var secondReport = firstReport.AddSeconds(10);

        valve.ReportState(ValveState.Open, firstReport);
        valve.ReportState(ValveState.Open, secondReport);

        Assert.Equal(ValveState.Open, valve.ReportedState);
        Assert.Equal(secondReport, valve.LastReportedAt);
        Assert.Equal(firstReport, valve.LastStateChangedAt);
    }

    [Fact]
    public void ReportState_ShouldUpdateLastStateChangedAtWhenStateChanges()
    {
        var valve = CreateValve();
        var firstReport = DateTimeOffset.UtcNow;
        var secondReport = firstReport.AddSeconds(10);

        valve.ReportState(ValveState.Open, firstReport);
        valve.ReportState(ValveState.Closed, secondReport);

        Assert.Equal(ValveState.Closed, valve.ReportedState);
        Assert.Equal(secondReport, valve.LastReportedAt);
        Assert.Equal(secondReport, valve.LastStateChangedAt);
    }

    [Fact]
    public void ReportState_ShouldRejectUnknownState()
    {
        var valve = CreateValve();

        Assert.Throws<ArgumentException>(() =>
            valve.ReportState(
                ValveState.Unknown,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ReportState_ShouldIgnoreOlderReport()
    {
        var valve = CreateValve();
        var firstReport = DateTimeOffset.UtcNow;

        valve.ReportState(ValveState.Open, firstReport);
        valve.ReportState(
            ValveState.Closed,
            firstReport.AddSeconds(-10));

        Assert.Equal(ValveState.Open, valve.ReportedState);
        Assert.Equal(firstReport, valve.LastReportedAt);
        Assert.Equal(firstReport, valve.LastStateChangedAt);
    }

    private static Valve CreateValve()
    {
        return Valve.Register(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);
    }
}