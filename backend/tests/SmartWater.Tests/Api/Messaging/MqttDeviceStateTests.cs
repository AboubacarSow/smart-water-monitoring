using ConduitR.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MQTTnet;
using Moq;
using System.Text.Json;
using SmartWater.Api.Messaging;
using SmartWater.Application.ValveStates.Recording;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Api.Messaging;

public sealed class MqttDeviceStateTests
{
    [Theory]
    [InlineData("Open", ValveState.Open)]
    [InlineData("Closed", ValveState.Closed)]
    public async Task HandleMessage_ValidFirmwareState_RecordsReportedState(
        string reportedState,
        ValveState expectedState)
    {
        var messageId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(
                It.IsAny<IRequest<RecordDeviceStateResult>>(),
                It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<RecordDeviceStateResult>(
                new RecordDeviceStateResult(DeviceStateRecordingStatus.Recorded)));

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
            occurredAt = "2026-12-20T10:00:00Z",
            zoneId = "zone-1",
            valveState = reportedState
        });

        await service.HandleMessageAsync(
            "smartwater/v1/devices/ESP32-001/state",
            payload);

        mediator.Verify(x => x.Send(
            It.Is<IRequest<RecordDeviceStateResult>>(request =>
                ((RecordDeviceStateCommand)request).MessageId == messageId &&
                ((RecordDeviceStateCommand)request).DeviceHardwareId ==
                    "ESP32-001" &&
                ((RecordDeviceStateCommand)request).ZoneHardwareId == "zone-1" &&
                ((RecordDeviceStateCommand)request).ReportedState == expectedState),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
