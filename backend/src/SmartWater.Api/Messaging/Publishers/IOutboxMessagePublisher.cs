using SmartWater.Application.Messaging.Contracts;
using SmartWater.Application.Models;

namespace SmartWater.Api.Messaging;



public interface IOutboxMessagePublisher
{
    Task PublishAsync(
        OutboxMessage message,
        CancellationToken cancellationToken);
}