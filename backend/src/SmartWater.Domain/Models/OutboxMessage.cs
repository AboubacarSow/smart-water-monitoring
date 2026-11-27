namespace SmartWater.Application.Models;

public sealed class OutboxMessage
{
    public Guid Id { get; private set; }

    public string Type { get; private set; } = null!;

    public string Topic { get; private set; } = null!;

    public string Payload { get; private set; } = null!;

    public int QualityOfService { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public OutboxMessageStatus Status { get; private set; }
    public Guid? LockId { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    private OutboxMessage() { }

    private OutboxMessage(
        string type,
        string topic,
        string payload,
        int qualityOfService,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        Type = type;
        Topic = topic;
        Payload = payload;
        QualityOfService = qualityOfService;
        CreatedAt = createdAt;
        Status = OutboxMessageStatus.Pending;
    }

    public static OutboxMessage Create(
        string type,
        string topic,
        string payload,
        int qualityOfService,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(type))
            throw new ArgumentException(
                "Message type is required.", nameof(type));

        if (string.IsNullOrWhiteSpace(topic))
            throw new ArgumentException(
                "Topic is required.", nameof(topic));

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException(
                "Payload is required.", nameof(payload));

        if (qualityOfService is < 0 or > 2)
            throw new ArgumentOutOfRangeException(
                nameof(qualityOfService));

        if (createdAt == default)
            throw new ArgumentException(
                "Creation timestamp is required.", nameof(createdAt));

        return new OutboxMessage(
            type.Trim(),
            topic.Trim(),
            payload,
            qualityOfService,
            createdAt);
    }

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        if (Status != OutboxMessageStatus.Processing)
            throw new InvalidOperationException(
                "Only processing messages can be marked as published.");

        if (publishedAt < CreatedAt)
            throw new ArgumentException(
                "Publication time cannot precede creation time.");

        Status = OutboxMessageStatus.Published;
        PublishedAt = publishedAt;
        LastError = null;

        ClearLock();
    }

    public void MarkFailed(string error)
    {
        if (Status != OutboxMessageStatus.Processing)
            throw new InvalidOperationException(
                "Only processing messages can be marked as failed.");

        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException(
                "An error message is required.", nameof(error));

        Status = OutboxMessageStatus.Failed;
        Attempts++;
        LastError = error.Trim();

        ClearLock();
    }

    private void ClearLock()
    {
        LockId = null;
        LockedUntil = null;
    }

    public void MarkPending()
    {
        if (Status == OutboxMessageStatus.Published)
            throw new InvalidOperationException(
                "A published message cannot return to pending.");

        Status = OutboxMessageStatus.Pending;
    }
}

public enum OutboxMessageStatus
{
    Pending = 0,

    Processing = 1,
    Published = 2,
    Failed = 3
}