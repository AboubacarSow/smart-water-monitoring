using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartWater.Api.Dashboard;
using SmartWater.Api.Hubs;
using SmartWater.Application.Dashboard.Events;
using SmartWater.Application.LeakEvents.Dtos;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Api.Dashboard;

public sealed class DashboardEventPublisherTests
{
    [Fact]
    public async Task PublishLeakEventRecordedAsync_BroadcastsTypedLeakEvent()
    {
        var clientProxy = new Mock<IClientProxy>();
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.All).Returns(clientProxy.Object);
        var hubContext = new Mock<IHubContext<DashboardHub>>();
        hubContext.SetupGet(x => x.Clients).Returns(clients.Object);
        var publisher = new DashboardEventPublisher(
            hubContext.Object,
            NullLogger<DashboardEventPublisher>.Instance);
        var leakEvent = new LeakEventDto(
            Guid.NewGuid(),
            "ESP32-001",
            "zone-1",
            LeakDetectionSource.PhysicalSensor,
            LeakSeverity.High,
            LeakEventStatus.Active,
            new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            null,
            null);

        await publisher.PublishLeakEventRecordedAsync(
            leakEvent,
            CancellationToken.None);

        clientProxy.Verify(
            x => x.SendCoreAsync(
                "LeakEventRecorded",
                It.Is<object?[]>(arguments =>
                    arguments.Length == 1 &&
                    ReferenceEquals(arguments[0], leakEvent)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task PublishValveStateRecordedAsync_BroadcastsTypedValveState()
    {
        var clientProxy = new Mock<IClientProxy>();
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.All).Returns(clientProxy.Object);
        var hubContext = new Mock<IHubContext<DashboardHub>>();
        hubContext.SetupGet(x => x.Clients).Returns(clients.Object);
        var publisher = new DashboardEventPublisher(
            hubContext.Object,
            NullLogger<DashboardEventPublisher>.Instance);
        var valveState = new ValveStateRecordedEvent(
            "ESP32-001",
            "zone-1",
            ValveState.Open,
            new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero));

        await publisher.PublishValveStateRecordedAsync(
            valveState,
            CancellationToken.None);

        clientProxy.Verify(
            x => x.SendCoreAsync(
                "ValveStateRecorded",
                It.Is<object?[]>(arguments =>
                    arguments.Length == 1 &&
                    ReferenceEquals(arguments[0], valveState)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
