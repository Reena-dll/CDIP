using System.Text.Json;
using CDIP.Domain.Entities;

namespace CDIP.Infrastructure.Persistence.Models;

public sealed class OutboxMessage
{
    public const string ImportRequestedMessageType =
        "ImportRequested";

    public Guid Id { get; private set; }

    public string MessageType { get; private set; } = null!;

    public string Payload { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public int RetryCount { get; private set; }

    public DateTimeOffset? NextRetryAt { get; private set; }

    public string? LastError { get; private set; }

    private OutboxMessage()
    {
    }

    public static OutboxMessage CreateImportRequested(
        ImportJob importJob)
    {
        ArgumentNullException.ThrowIfNull(importJob);

        return new OutboxMessage
        {
            Id = Guid.CreateVersion7(),

            MessageType = ImportRequestedMessageType,

            Payload = JsonSerializer.Serialize(new
            {
                importJobId = importJob.Id
            }),

            CreatedAt = importJob.CreatedAt,

            NextRetryAt = importJob.CreatedAt,

            RetryCount = 0,

            PublishedAt = null,

            LastError = null
        };
    }
}