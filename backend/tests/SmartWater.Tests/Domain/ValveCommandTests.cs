using SmartWater.Domain.Entities;
using SmartWater.Domain.Enums;

namespace SmartWater.Tests.Domain;

public class ValveCommandTests
{
    [Fact]
    public void Create_ShouldCreatePendingCommand()
    {
        var valveId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var expiresAt = createdAt.AddMinutes(2);

        var command = ValveCommand.Create(
            valveId,
            ValveState.Closed,
            createdAt,
            expiresAt);

        Assert.NotEqual(Guid.Empty, command.Id);
        Assert.Equal(valveId, command.ValveId);
        Assert.Equal(ValveState.Closed, command.TargetState);
        Assert.Equal(ValveCommandStatus.Pending, command.Status);
        Assert.Equal(createdAt, command.CreatedAt);
        Assert.Equal(expiresAt, command.ExpiresAt);
        Assert.Null(command.AcknowledgedAt);
        Assert.Null(command.ExecutedAt);
        Assert.Null(command.FailedAt);
        Assert.Null(command.FailureReason);
    }

    [Fact]
    public void Create_ShouldRejectEmptyValveId()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentException>(() =>
            ValveCommand.Create(
                Guid.Empty,
                ValveState.Open,
                now,
                now.AddMinutes(1)));
    }

    [Fact]
    public void Create_ShouldRejectUnknownTargetState()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentException>(() =>
            ValveCommand.Create(
                Guid.NewGuid(),
                ValveState.Unknown,
                now,
                now.AddMinutes(1)));
    }

    [Fact]
    public void Create_ShouldRejectInvalidExpiration()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentException>(() =>
            ValveCommand.Create(
                Guid.NewGuid(),
                ValveState.Open,
                now,
                now));
    }

    [Fact]
    public void Acknowledge_ShouldUpdateCommandStatus()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var acknowledgedAt = createdAt.AddSeconds(5);
        var command = CreateCommand(createdAt);

        command.Acknowledge(acknowledgedAt);

        Assert.Equal(
            ValveCommandStatus.Acknowledged,
            command.Status);

        Assert.Equal(acknowledgedAt, command.AcknowledgedAt);
    }

    [Fact]
    public void Acknowledge_ShouldRejectAlreadyAcknowledgedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        command.Acknowledge(createdAt.AddSeconds(5));

        Assert.Throws<InvalidOperationException>(() =>
            command.Acknowledge(createdAt.AddSeconds(10)));
    }

    [Fact]
    public void Acknowledge_ShouldRejectExpiredTimestamp()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        Assert.Throws<InvalidOperationException>(() =>
            command.Acknowledge(createdAt.AddMinutes(3)));
    }

    [Fact]
    public void Acknowledge_ShouldRejectTimestampBeforeCreation()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        Assert.Throws<ArgumentException>(() =>
            command.Acknowledge(createdAt.AddSeconds(-1)));
    }

    [Fact]
    public void MarkExecuted_ShouldExecuteAcknowledgedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var acknowledgedAt = createdAt.AddSeconds(5);
        var executedAt = acknowledgedAt.AddSeconds(2);
        var command = CreateCommand(createdAt);

        command.Acknowledge(acknowledgedAt);
        command.MarkExecuted(executedAt);

        Assert.Equal(ValveCommandStatus.Executed, command.Status);
        Assert.Equal(executedAt, command.ExecutedAt);
    }

    [Fact]
    public void MarkExecuted_ShouldRejectPendingCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        Assert.Throws<InvalidOperationException>(() =>
            command.MarkExecuted(createdAt.AddSeconds(5)));
    }

    [Fact]
    public void MarkExecuted_ShouldRejectTimestampBeforeAcknowledgment()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var acknowledgedAt = createdAt.AddSeconds(5);
        var command = CreateCommand(createdAt);

        command.Acknowledge(acknowledgedAt);

        Assert.Throws<ArgumentException>(() =>
            command.MarkExecuted(createdAt.AddSeconds(4)));
    }

    [Fact]
    public void MarkFailed_ShouldFailPendingCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var failedAt = createdAt.AddSeconds(5);
        var command = CreateCommand(createdAt);

        command.MarkFailed(failedAt, "Device did not execute command.");

        Assert.Equal(ValveCommandStatus.Failed, command.Status);
        Assert.Equal(failedAt, command.FailedAt);
        Assert.Equal(
            "Device did not execute command.",
            command.FailureReason);
    }

    [Fact]
    public void MarkFailed_ShouldFailAcknowledgedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        command.Acknowledge(createdAt.AddSeconds(5));
        command.MarkFailed(
            createdAt.AddSeconds(10),
            "Valve operation failed.");

        Assert.Equal(ValveCommandStatus.Failed, command.Status);
    }

    [Fact]
    public void MarkFailed_ShouldRejectEmptyReason()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        Assert.Throws<ArgumentException>(() =>
            command.MarkFailed(
                createdAt.AddSeconds(5),
                " "));
    }

    [Fact]
    public void MarkFailed_ShouldRejectAlreadyExecutedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        command.Acknowledge(createdAt.AddSeconds(5));
        command.MarkExecuted(createdAt.AddSeconds(10));

        Assert.Throws<InvalidOperationException>(() =>
            command.MarkFailed(
                createdAt.AddSeconds(15),
                "Late failure."));
    }

    [Fact]
    public void Expire_ShouldExpirePendingCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var expiresAt = createdAt.AddMinutes(2);
        var command = CreateCommand(createdAt);

        command.MarkExpired(expiresAt);

        Assert.Equal(ValveCommandStatus.Expired, command.Status);
    }

    [Fact]
    public void Expire_ShouldExpireAcknowledgedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var expiresAt = createdAt.AddMinutes(2);
        var command = CreateCommand(createdAt);

        command.Acknowledge(createdAt.AddSeconds(5));
        command.MarkExpired(expiresAt);

        Assert.Equal(ValveCommandStatus.Expired, command.Status);
    }

    [Fact]
    public void Expire_ShouldRejectExpirationBeforeDeadline()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        Assert.Throws<InvalidOperationException>(() =>
            command.MarkExpired(createdAt.AddMinutes(1)));
    }

    [Fact]
    public void Expire_ShouldNotChangeExecutedCommand()
    {
        var createdAt = DateTimeOffset.UtcNow;
        var command = CreateCommand(createdAt);

        command.Acknowledge(createdAt.AddSeconds(5));
        command.MarkExecuted(createdAt.AddSeconds(10));
        command.MarkExpired(createdAt.AddMinutes(3));

        Assert.Equal(ValveCommandStatus.Executed, command.Status);
    }

    private static ValveCommand CreateCommand(DateTimeOffset createdAt)
    {
        return ValveCommand.Create(
            Guid.NewGuid(),
            ValveState.Closed,
            createdAt,
            createdAt.AddMinutes(2));
    }
}