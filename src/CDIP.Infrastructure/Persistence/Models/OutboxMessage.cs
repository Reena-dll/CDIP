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

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        if (PublishedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Message has already been published.");
        }

        PublishedAt = publishedAt.ToUniversalTime();
        NextRetryAt = null;
        LastError = null;
    }

    public void RegisterFailure(
        string error,
        DateTimeOffset failedAt)
    {
        if (PublishedAt.HasValue)
        {
            throw new InvalidOperationException(
                "Published messages cannot be retried.");
        }

        if (RetryCount < int.MaxValue)
        {
            RetryCount++;
        }

        LastError = error;

        int delaySeconds = Math.Min(
            300,
            5 * (1 << Math.Min(RetryCount - 1, 6)));

        NextRetryAt = failedAt
            .ToUniversalTime()
            .AddSeconds(delaySeconds);
    }
}