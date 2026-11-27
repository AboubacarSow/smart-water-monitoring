using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Persistence;
using SmartWater.Application.Models;
using SmartWater.Infrastructure.Persistence;

namespace SmartWater.Api.Messaging;

public sealed class OutboxBackgroundService : BackgroundService
{
    private const int BatchSize = 20;

    private static readonly TimeSpan PollingInterval =
        TimeSpan.FromSeconds(5);

    private static readonly TimeSpan LockDuration =
        TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOutboxMessagePublisher _publisher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxBackgroundService> _logger;

    public OutboxBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOutboxMessagePublisher publisher,
        TimeProvider timeProvider,
        ILogger<OutboxBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _publisher = publisher;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox dispatcher started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var lockId = Guid.NewGuid();

                var messageIds = await ClaimMessagesAsync(
                    lockId,
                    stoppingToken);

                foreach (var messageId in messageIds)
                {
                    await ProcessMessageAsync(
                        messageId,
                        lockId,
                        stoppingToken);
                }

                if (messageIds.Count == 0)
                {
                    await Task.Delay(
                        PollingInterval,
                        stoppingToken);
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "An unexpected error occurred in the outbox dispatcher.");

                await Task.Delay(
                    PollingInterval,
                    stoppingToken);
            }
        }

        _logger.LogInformation("Outbox dispatcher stopped.");
    }

    private async Task<List<Guid>> ClaimMessagesAsync(
        Guid lockId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<IApplicationDbContext>();

        var now = _timeProvider.GetUtcNow();
        var lockedUntil = now.Add(LockDuration);

        var pendingStatus = (int)OutboxMessageStatus.Pending;
        var failedStatus = (int)OutboxMessageStatus.Failed;
        var processingStatus = (int)OutboxMessageStatus.Processing;

        await using var transaction =
            await dbContext.Database
                .BeginTransactionAsync(cancellationToken);

        var claimedMessages = await dbContext.OutboxMessages
            .FromSqlInterpolated($"""
                WITH candidates AS
                (
                    SELECT "Id"
                    FROM "OutboxMessages"
                    WHERE
                        "Status" = {pendingStatus}
                        OR "Status" = {failedStatus}
                        OR (
                            "Status" = {processingStatus}
                            AND "LockedUntil" <= {now}
                        )
                    ORDER BY "CreatedAt"
                    LIMIT {BatchSize}
                    FOR UPDATE SKIP LOCKED
                )
                UPDATE "OutboxMessages" AS o
                SET
                    "Status" = {processingStatus},
                    "LockId" = {lockId},
                    "LockedUntil" = {lockedUntil}
                FROM candidates
                WHERE o."Id" = candidates."Id"
                RETURNING o.*;
                """)
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        var messageIds = claimedMessages
            .Select(x => x.Id)
            .ToList();

        if (messageIds.Count > 0)
        {
            _logger.LogInformation(
                "Claimed {Count} outbox messages. LockId: {LockId}",
                messageIds.Count,
                lockId);
        }

        return messageIds;
    }

    private async Task ProcessMessageAsync(
        Guid messageId,
        Guid lockId,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<IApplicationDbContext>();

        var message = await dbContext.OutboxMessages
            .FirstOrDefaultAsync(
                x => x.Id == messageId
                     && x.LockId == lockId
                     && x.Status == OutboxMessageStatus.Processing,
                cancellationToken);

        if (message is null)
        {
            _logger.LogWarning(
                "Outbox message {MessageId} is no longer owned by lock {LockId}.",
                messageId,
                lockId);

            return;
        }

        try
        {
            await _publisher.PublishAsync(
                message,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to publish outbox message {MessageId}.",
                messageId);

            message.MarkFailed(exception.Message);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Could not persist failure status for outbox message {MessageId}.",
                    messageId);
            }

            return;
        }

        message.MarkPublished(_timeProvider.GetUtcNow());

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Outbox message {MessageId} published successfully.",
                messageId);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Message {MessageId} was published to MQTT, but its status could not be updated.",
                messageId);

        }
    }
}