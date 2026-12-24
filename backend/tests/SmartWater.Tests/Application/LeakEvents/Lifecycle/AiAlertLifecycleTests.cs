using Microsoft.EntityFrameworkCore;
using Moq;
using SmartWater.Application.Abstractions.Dashboard;
using SmartWater.Application.LeakEvents.Lifecycle;
using SmartWater.Application.LeakEvents.Recording;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.LeakEvents.Lifecycle;

public class AiAlertLifecycleTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
    private readonly IDashboardEventPublisher _publisher =
        Mock.Of<IDashboardEventPublisher>();

    [Fact]
    public async Task RepeatedAlerts_ShareOneOpenRow_UntilResolved()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var context = database.DbContext;
        await SeedAsync(context);

        await RecordAsync(context, LeakSeverity.High);
        await RecordAsync(context, LeakSeverity.Medium);

        var alert = await context.LeakEvents.SingleAsync();
        Assert.Equal(LeakSeverity.High, alert.Severity);

        Assert.Equal(UpdateAiAlertStatus.Updated,
            await UpdateAsync(context, alert.Id, AiAlertAction.Acknowledge));
        Assert.Equal(UpdateAiAlertStatus.InvalidTransition,
            await UpdateAsync(context, alert.Id, AiAlertAction.Acknowledge));
        await RecordAsync(context, LeakSeverity.High);
        Assert.Equal(1, await context.LeakEvents.CountAsync());

        Assert.Equal(UpdateAiAlertStatus.Updated,
            await UpdateAsync(context, alert.Id, AiAlertAction.Resolve));
        Assert.Equal(UpdateAiAlertStatus.InvalidTransition,
            await UpdateAsync(context, alert.Id, AiAlertAction.Resolve));
        await RecordAsync(context, LeakSeverity.Medium);
        Assert.Equal(2, await context.LeakEvents.CountAsync());
    }

    [Fact]
    public async Task PhysicalLeak_CannotBeUpdatedManually()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var context = database.DbContext;
        await SeedAsync(context);
        await RecordAsync(
            context, LeakSeverity.High, LeakDetectionSource.PhysicalSensor);
        var leak = await context.LeakEvents.SingleAsync();

        Assert.Equal(UpdateAiAlertStatus.NotAiAlert,
            await UpdateAsync(context, leak.Id, AiAlertAction.Resolve));
        Assert.Equal(LeakEventStatus.Active, leak.Status);
        Assert.Equal(UpdateAiAlertStatus.NotFound,
            await UpdateAsync(context, Guid.NewGuid(), AiAlertAction.Resolve));
    }

    private static async Task SeedAsync(TestApplicationDbContext context)
    {
        var device = Device.Register("esp", "Device", Now);
        context.Devices.Add(device);
        context.Zones.Add(Zone.Register(device.Id, "zone-1", "Zone", Now));
        await context.SaveChangesAsync();
    }

    private async Task RecordAsync(
        TestApplicationDbContext context,
        LeakSeverity severity,
        LeakDetectionSource source = LeakDetectionSource.AnomalyDetection) =>
        await new RecordLeakEventHandler(
                context,
                new TestDatabaseExceptionClassifier(),
                new FixedTimeProvider(Now),
                _publisher)
            .Handle(
                new RecordLeakEventCommand(
                    Guid.NewGuid(), "esp", "zone-1", source, severity, Now),
                default);

    private async Task<UpdateAiAlertStatus> UpdateAsync(
        TestApplicationDbContext context,
        Guid id,
        AiAlertAction action) =>
        (await new UpdateAiAlertHandler(
                context, _publisher, new FixedTimeProvider(Now))
            .Handle(new UpdateAiAlertCommand(id, action), default)).Status;
}
