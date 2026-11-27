using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Models;
using SmartWater.Application.ValveCommands.Acknowledgments;
using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.ValveCommands.Acknowledgments;

public class RecordValveCommandAcknowledgmentHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    // ──────────────────────────────────────────────
    //  Duplicate (idempotency)
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnDuplicate_WhenMessageIdIsAlreadyProcessed()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var firstResult = await handler.Handle(
            request, CancellationToken.None);

        var secondResult = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            firstResult.Status);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Duplicate,
            secondResult.Status);

        Assert.Single(database.DbContext.ProcessedMessages);
    }

    // ──────────────────────────────────────────────
    //  DeviceNotRegistered
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnDeviceNotRegistered_WhenDeviceDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            hardwareId: "nonexistent-device",
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.DeviceNotRegistered,
            result.Status);

        Assert.Empty(database.DbContext.ProcessedMessages);
    }

    // ──────────────────────────────────────────────
    //  CommandNotFound
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnCommandNotFound_WhenCommandDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(
            database.DbContext, "device123");

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: Guid.NewGuid(),
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.CommandNotFound,
            result.Status);

        Assert.Empty(database.DbContext.ProcessedMessages);
    }
    

    [Fact]
    public async Task Handle_ShouldReturnCommandNotFound_WhenValveDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(
            database.DbContext, "device123");

        // Create a ValveCommand whose ValveId doesn't match any Valve.
        // Because the FK is enforced in SQLite, we build the full graph
        // first and then delete the valve so the command is orphaned.
        var zone = Zone.Register(
            device.Id,
            "zone-1",
            "Main Zone",
            Now.AddDays(-1));

        database.DbContext.Zones.Add(zone);

        var valve = Valve.Register(zone.Id, Now.AddDays(-1));
        database.DbContext.Valves.Add(valve);

        var valveCommand = ValveCommand.Create(
            valve.Id,
            ValveState.Open,
            Now,
            Now.AddMinutes(2));

        database.DbContext.ValveCommands.Add(valveCommand);
        database.DbContext.SaveChanges();

        // Remove the valve so the handler can't find it.
        database.DbContext.Valves.Remove(valve);
        database.DbContext.SaveChanges();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.CommandNotFound,
            result.Status);
    }

    [Fact]
    public async Task Handle_ShouldReturnCommandNotFound_WhenZoneDoesNotExist()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var device = CreateRegisteredDevice(
            database.DbContext, "device123");

        // Build the full graph, then delete the zone.
        var zone = Zone.Register(
            device.Id,
            "zone-1",
            "Main Zone",
            Now.AddDays(-1));

        database.DbContext.Zones.Add(zone);

        var valve = Valve.Register(zone.Id, Now.AddDays(-1));
        database.DbContext.Valves.Add(valve);

        var valveCommand = ValveCommand.Create(
            valve.Id,
            ValveState.Open,
            Now,
            Now.AddMinutes(2));

        database.DbContext.ValveCommands.Add(valveCommand);
        database.DbContext.SaveChanges();

        // Remove the zone (cascade deletes valve too, but the command stays).
        database.DbContext.Zones.Remove(zone);
        database.DbContext.SaveChanges();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        // With cascading delete, the valve is gone too,
        // so the handler won't find the valve → CommandNotFound.
        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.CommandNotFound,
            result.Status);
    }

    // ──────────────────────────────────────────────
    //  DeviceMismatch
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnDeviceMismatch_WhenReportingDeviceDiffersFromZoneDevice()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var ownerDevice = CreateRegisteredDevice(
            database.DbContext, "owner-device");

        var reportingDevice = CreateRegisteredDevice(
            database.DbContext, "other-device");

        var zone = Zone.Register(
            ownerDevice.Id,
            "zone-1",
            "Main Zone",
            Now.AddDays(-1));

        database.DbContext.Zones.Add(zone);

        var valve = Valve.Register(zone.Id, Now.AddDays(-1));
        database.DbContext.Valves.Add(valve);

        var valveCommand = ValveCommand.Create(
            valve.Id,
            ValveState.Open,
            Now,
            Now.AddMinutes(2));

        database.DbContext.ValveCommands.Add(valveCommand);
        database.DbContext.SaveChanges();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: reportingDevice.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.DeviceMismatch,
            result.Status);

        Assert.Empty(database.DbContext.ProcessedMessages);
    }

    // ──────────────────────────────────────────────
    //  Acknowledged – happy path
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndAcknowledgeCommand_WhenAcknowledgmentIsReceived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);
        var acknowledgedAt = Now.AddSeconds(5);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: acknowledgedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Acknowledged,
            valveCommand.Status);

        Assert.Equal(acknowledgedAt, valveCommand.AcknowledgedAt);

        var processedMessage = Assert.Single(
            database.DbContext.ProcessedMessages);

        Assert.Equal(request.MessageId, processedMessage.MessageId);
        Assert.Equal(device.Id, processedMessage.DeviceId);
        Assert.Equal(zone.Id, processedMessage.ZoneId);
        Assert.Equal(
            ProcessedMessageTypes.CommandAcknowledgment,
            processedMessage.MessageType);
        Assert.Equal(Now, processedMessage.ProcessedAt);
    }

    // ──────────────────────────────────────────────
    //  Acknowledged after expiry → InvalidTransition
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnInvalidTransition_WhenAcknowledgmentIsAfterExpiresAt()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        // ReportedAt is after the command's ExpiresAt.
        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: valveCommand.ExpiresAt.AddSeconds(1));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.InvalidTransition,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Pending,
            valveCommand.Status);
    }

    // ──────────────────────────────────────────────
    //  Executed – happy path
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndMarkExecuted_WhenExecutedIsReceived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve, valveCommand) =
            CreateFullGraph(database.DbContext);

        // The command must be acknowledged before it can be executed.
        var acknowledgedAt = Now.AddSeconds(5);
        valveCommand.Acknowledge(acknowledgedAt);
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);
        var executedAt = Now.AddSeconds(10);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Executed,
            reportedAt: executedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Executed,
            valveCommand.Status);

        Assert.Equal(executedAt, valveCommand.ExecutedAt);

        Assert.Single(database.DbContext.ProcessedMessages);
    }

    // ──────────────────────────────────────────────
    //  Executed on a pending command → InvalidTransition
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnInvalidTransition_WhenExecutedOnPendingCommand()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Executed,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.InvalidTransition,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Pending,
            valveCommand.Status);
    }

    // ──────────────────────────────────────────────
    //  Failed – happy path (pending → failed)
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndMarkFailed_WhenFailedIsReceived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);
        var failedAt = Now.AddSeconds(5);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Failed,
            reason: "Hardware error.",
            reportedAt: failedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Failed,
            valveCommand.Status);

        Assert.Equal(failedAt, valveCommand.FailedAt);
        Assert.Equal("Hardware error.", valveCommand.FailureReason);

        Assert.Single(database.DbContext.ProcessedMessages
        .Where(x=>x.MessageType == ProcessedMessageTypes.CommandAcknowledgment));
    }

    // ──────────────────────────────────────────────
    //  Failed – happy path (acknowledged → failed)
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnRecorded_AndMarkFailed_WhenAcknowledgedCommandFails()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        valveCommand.Acknowledge(Now.AddSeconds(5));
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);
        var failedAt = Now.AddSeconds(10);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Failed,
            reason: "Valve jammed.",
            reportedAt: failedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Failed,
            valveCommand.Status);
    }

    // ──────────────────────────────────────────────
    //  Failed on an already-executed command → InvalidTransition
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnInvalidTransition_WhenFailedOnExecutedCommand()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        valveCommand.Acknowledge(Now.AddSeconds(5));
        valveCommand.MarkExecuted(Now.AddSeconds(10));
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Failed,
            reason: "Late failure.",
            reportedAt: Now.AddSeconds(15));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.InvalidTransition,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Executed,
            valveCommand.Status);
    }

    // ──────────────────────────────────────────────
    //  Stale – reportedAt predates last transition
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnStale_WhenReportedAtPredatesLastTransition()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        // Acknowledge the command at Now+10s.
        valveCommand.Acknowledge(Now.AddSeconds(10));
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        // A stale acknowledgment arriving with an earlier timestamp.
        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Stale,
            result.Status);

        // The stale path adds to the change tracker but doesn't call
        // SaveChangesAsync, so check the local tracker.
        var tracked = database.DbContext.ChangeTracker
            .Entries<ProcessedMessage>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();

        var processedMessage = Assert.Single(database.DbContext.ProcessedMessages
                    .Where(x=>x.MessageType==ProcessedMessageTypes.CommandAcknowledgment));
        Assert.Equal(request.MessageId, processedMessage.MessageId);
    }

    // ──────────────────────────────────────────────
    //  Stale – same timestamp and same status
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnStale_WhenSameTimestampAndSameStatus()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var acknowledgedAt = Now.AddSeconds(10);
        valveCommand.Acknowledge(acknowledgedAt);
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        // Same timestamp, same status = stale (repeated ack with different MessageId).
        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: acknowledgedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Stale,
            result.Status);

    

        Assert.Single(database.DbContext.ProcessedMessages
        .Where(x=>x.MessageType == ProcessedMessageTypes.CommandAcknowledgment));
    }

    // ──────────────────────────────────────────────
    //  Not stale – same timestamp but different status
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldNotBeStale_WhenSameTimestampButDifferentStatus()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var acknowledgedAt = Now.AddSeconds(10);
        valveCommand.Acknowledge(acknowledgedAt);
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        // Same timestamp but progressing to Executed → not stale.
        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Executed,
            reportedAt: acknowledgedAt);

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Executed,
            valveCommand.Status);
    }

    // ──────────────────────────────────────────────
    //  Not stale when command has never transitioned
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldNotBeStale_WhenCommandIsStillPending()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        // Command is pending — any acknowledgment is fresh.
        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Recorded,
            result.Status);
    }

    // ──────────────────────────────────────────────
    //  ProcessedMessage is recorded correctly
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldRecordProcessedMessage_WithCorrectFields()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, valve, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        await handler.Handle(request, CancellationToken.None);

        var processedMessage = Assert.Single(
            database.DbContext.ProcessedMessages);

        Assert.Equal(request.MessageId, processedMessage.MessageId);
        Assert.Equal(device.Id, processedMessage.DeviceId);
        Assert.Equal(zone.Id, processedMessage.ZoneId);
        Assert.Equal(
            ProcessedMessageTypes.CommandAcknowledgment,
            processedMessage.MessageType);
        Assert.Equal(Now, processedMessage.ProcessedAt);
    }

    // ──────────────────────────────────────────────
    //  Stale acknowledgment still records processed message
    // ──────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldRecordProcessedMessage_EvenWhenStale()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, zone, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        valveCommand.Acknowledge(Now.AddSeconds(10));
        await database.DbContext.SaveChangesAsync();

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Acknowledged,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request, CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.Stale,
            result.Status);


        var processedMessage = Assert.Single(database.DbContext.ProcessedMessages.Where(
            x=>x.MessageType == ProcessedMessageTypes.CommandAcknowledgment
        ));
        Assert.Equal(request.MessageId, processedMessage.MessageId);
        Assert.Equal(device.Id, processedMessage.DeviceId);
        Assert.Equal(zone.Id, processedMessage.ZoneId);
    }


    [Fact]
    public async Task Handle_ShouldNotRecordProcessedMessage_WhenTransitionIsInvalid()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var (device, _, _, valveCommand) =
            CreateFullGraph(database.DbContext);

        var handler = CreateHandler(database.DbContext);

        var request = CreateCommand(
            commandId: valveCommand.Id,
            hardwareId: device.HardwareId,
            status: ValveCommandStatus.Executed,
            reportedAt: Now.AddSeconds(5));

        var result = await handler.Handle(
            request,
            CancellationToken.None);

        Assert.Equal(
            RecordValveCommandAcknowledgmentStatus.InvalidTransition,
            result.Status);

        Assert.Equal(
            ValveCommandStatus.Pending,
            valveCommand.Status);

        Assert.Empty(database.DbContext.ProcessedMessages);
    }

    // ──────────────────────────────────────────────
    //  Helpers
    // ──────────────────────────────────────────────

    private static RecordValveCommandAcknowledgmentHandler CreateHandler(
        TestApplicationDbContext context)
    {
        return new RecordValveCommandAcknowledgmentHandler(
            context,
            new TestDatabaseExceptionClassifier(),
            new FixedTimeProvider(Now));
    }

    private static Device CreateRegisteredDevice(
        TestApplicationDbContext context,
        string hardwareId)
    {
        var device = Device.Register(
            hardwareId,
            "Test Device",
            Now.AddDays(-1));

        context.Devices.Add(device);
        context.SaveChanges();

        return device;
    }

    /// <summary>
    /// Creates a full entity graph: Device → Zone → Valve → ValveCommand
    /// wired so that zone.DeviceId == device.Id.
    /// </summary>
    private static (Device Device, Zone Zone, Valve Valve, ValveCommand Command)
        CreateFullGraph(
            TestApplicationDbContext context,
            string hardwareId = "device123")
    {
        var device = Device.Register(
            hardwareId,
            "Test Device",
            Now.AddDays(-1));

        context.Devices.Add(device);
        context.SaveChanges();

        var zone = Zone.Register(
            device.Id,
            "zone-1",
            "Main Zone",
            Now.AddDays(-1));

        context.Zones.Add(zone);

        var valve = Valve.Register(zone.Id, Now.AddDays(-1));
        context.Valves.Add(valve);

        var valveCommand = ValveCommand.Create(
            valve.Id,
            ValveState.Open,
            Now,
            Now.AddMinutes(2));

        context.ValveCommands.Add(valveCommand);
        context.SaveChanges();

        return (device, zone, valve, valveCommand);
    }

    private static RecordValveCommandAcknowledgmentCommand CreateCommand(
        Guid? commandId = null,
        string hardwareId = "device123",
        ValveCommandStatus status = ValveCommandStatus.Acknowledged,
        string? reason = null,
        DateTimeOffset? reportedAt = null)
    {
        return new RecordValveCommandAcknowledgmentCommand(
            MessageId: Guid.NewGuid(),
            CommandId: commandId ?? Guid.NewGuid(),
            DeviceHardwareId: hardwareId,
            Status: status,
            Reason: reason,
            ReportedAt: reportedAt ?? Now);
    }
}
