using ConduitR.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MQTTnet;
using Moq;
using System.Text.Json;
using SmartWater.Api.Messaging;
using SmartWater.Application.LeakEvents.Recording;

namespace SmartWater.Tests.Api.Messaging;

public sealed class MqttDeviceEventTests
{
    [Fact]
    public async Task HandleMessage_ValidFirmwareLeakEvent_SendsRecordingCommand()
    {
        var messageId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(
                It.IsAny<IRequest<RecordLeakEventResult>>(),
                It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<RecordLeakEventResult>(
                new RecordLeakEventResult(LeakEventRecordingStatus.Recorded)));

        using var services = new ServiceCollection()
            .AddSingleton(mediator.Object)
            .BuildServiceProvider();
        var mqttClient = new Mock<IMqttClient>();
        using var service = new MqttBackgroundService(
            Options.Create(new MqttOptions()),
            NullLogger<MqttBackgroundService>.Instance,
            services.GetRequiredService<IServiceScopeFactory>(),
            mqttClient.Object);

        var payload = CreatePayload(messageId);

        await service.HandleMessageAsync(
            "smartwater/v1/devices/ESP32-001/events",
            payload);

        mediator.Verify(x => x.Send(
            It.Is<IRequest<RecordLeakEventResult>>(request =>
                ((RecordLeakEventCommand)request).MessageId == messageId &&
                ((RecordLeakEventCommand)request).DeviceHardwareId ==
                    "ESP32-001" &&
                ((RecordLeakEventCommand)request).ZoneHardwareId == "zone-1" &&
                ((RecordLeakEventCommand)request).DetectionSource.ToString() ==
                    "PhysicalSensor" &&
                ((RecordLeakEventCommand)request).Severity.ToString() == "High"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task HandleMessage_ValidFirmwareLeakClear_SendsResolutionCommand()
    {
        var messageId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(
                It.IsAny<IRequest<ResolvePhysicalLeakEventsResult>>(),
                It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<ResolvePhysicalLeakEventsResult>(
                new ResolvePhysicalLeakEventsResult(
                    PhysicalLeakResolutionStatus.Resolved)));

        using var services = new ServiceCollection()
            .AddSingleton(mediator.Object)
            .BuildServiceProvider();
        var mqttClient = new Mock<IMqttClient>();
        using var service = new MqttBackgroundService(
            Options.Create(new MqttOptions()),
            NullLogger<MqttBackgroundService>.Instance,
            services.GetRequiredService<IServiceScopeFactory>(),
            mqttClient.Object);

        var payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            messageId,
            deviceId = "ESP32-001",
            occurredAt = "2026-12-20T10:01:00Z",
            zoneId = "zone-1",
            eventType = "LeakCleared",
            source = "PhysicalSensor",
            severity = "Low"
        });

        await service.HandleMessageAsync(
            "smartwater/v1/devices/ESP32-001/events",
            payload);

        mediator.Verify(x => x.Send(
            It.Is<IRequest<ResolvePhysicalLeakEventsResult>>(request =>
                ((ResolvePhysicalLeakEventsCommand)request).MessageId == messageId &&
                ((ResolvePhysicalLeakEventsCommand)request).DeviceHardwareId ==
                    "ESP32-001" &&
                ((ResolvePhysicalLeakEventsCommand)request).ZoneHardwareId ==
                    "zone-1" &&
                ((ResolvePhysicalLeakEventsCommand)request).ResolvedAt ==
                    DateTimeOffset.Parse("2026-12-20T10:01:00Z")),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData("smartwater/v1/devices/OTHER-DEVICE/events")]
    [InlineData("smartwater/v1/devices/ESP32-001/telemetry")]
    public async Task HandleMessage_InvalidTopicOrDevice_DoesNotProcessEvent(
        string topic)
    {
        var mediator = new Mock<IMediator>();
        using var services = new ServiceCollection()
            .AddSingleton(mediator.Object)
            .BuildServiceProvider();
        var mqttClient = new Mock<IMqttClient>();
        using var service = new MqttBackgroundService(
            Options.Create(new MqttOptions()),
            NullLogger<MqttBackgroundService>.Instance,
            services.GetRequiredService<IServiceScopeFactory>(),
            mqttClient.Object);

        await service.HandleMessageAsync(
            topic,
            CreatePayload(Guid.Parse("ad3ffbed-c418-4ed8-b2cc-35cdeac5e173")));

        mediator.Verify(
            x => x.Send(
                It.IsAny<IRequest<RecordLeakEventResult>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(2, "LeakDetected", "PhysicalSensor", "High")]
    [InlineData(1, "UnknownEvent", "PhysicalSensor", "High")]
    [InlineData(1, "LeakDetected", "UnknownSource", "High")]
    [InlineData(1, "LeakDetected", "PhysicalSensor", "UnknownSeverity")]
    public async Task HandleMessage_InvalidPayload_DoesNotProcessEvent(
        int schemaVersion,
        string eventType,
        string source,
        string severity)
    {
        var mediator = new Mock<IMediator>();
        using var services = new ServiceCollection()
            .AddSingleton(mediator.Object)
            .BuildServiceProvider();
        var mqttClient = new Mock<IMqttClient>();
        using var service = new MqttBackgroundService(
            Options.Create(new MqttOptions()),
            NullLogger<MqttBackgroundService>.Instance,
            services.GetRequiredService<IServiceScopeFactory>(),
            mqttClient.Object);

        await service.HandleMessageAsync(
            "smartwater/v1/devices/ESP32-001/events",
            CreatePayload(Guid.NewGuid(), schemaVersion, eventType, source, severity));

        mediator.Verify(
            x => x.Send(
                It.IsAny<IRequest<RecordLeakEventResult>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static string CreatePayload(
        Guid messageId,
        int schemaVersion = 1,
        string eventType = "LeakDetected",
        string source = "PhysicalSensor",
        string severity = "High")
    {
        return JsonSerializer.Serialize(new
        {
            schemaVersion,
            messageId,
            deviceId = "ESP32-001",
            occurredAt = "2026-12-20T10:00:00Z",
            zoneId = "zone-1",
            eventType,
            source,
            severity
        });
    }
}
