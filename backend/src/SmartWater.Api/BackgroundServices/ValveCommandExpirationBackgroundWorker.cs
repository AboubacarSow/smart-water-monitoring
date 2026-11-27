using Microsoft.EntityFrameworkCore;
using SmartWater.Application.Abstractions.Persistence;
using SmartWater.Domain.Enums;

namespace SmartWater.Api.BackgroundServices;



public sealed class ValveCommandExpirationBackgroundWorker
    : BackgroundService
{
    private static readonly TimeSpan PollingInterval =
        TimeSpan.FromSeconds(5);

    private const int BatchSize = 100;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ValveCommandExpirationBackgroundWorker> _logger;

    public ValveCommandExpirationBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<ValveCommandExpirationBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Valve command expiration worker started...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpireCommandsAsync(stoppingToken);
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
                    "An error occurred while expiring valve commands.");
            }

            try
            {
                await Task.Delay(PollingInterval, stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "Valve command expiration worker stopped.");
    }

    private async Task ExpireCommandsAsync(
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<IApplicationDbContext>();

        var now = _timeProvider.GetUtcNow();

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var commands = await dbContext.ValveCommands
            .FromSqlInterpolated($"""
                SELECT *
                FROM "ValveCommands"
                WHERE
                    "ExpiresAt" <= {now}
                    AND "Status" IN (
                        {ValveCommandStatus.Pending.ToString()},
                        {ValveCommandStatus.Acknowledged.ToString()}
                    )
                ORDER BY "ExpiresAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (commands.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation(
            "No expired valve command found");
            return;
        }
        _logger.LogInformation(
            "Found @{ExpiredCount} valve command(s) expired",commands.Count);
        foreach (var command in commands)
        {
            command.MarkExpired(now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Expired {Count} valve commands.",
            commands.Count);
    }
}