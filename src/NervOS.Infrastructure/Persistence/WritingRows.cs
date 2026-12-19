using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Persistence;

internal sealed class AgentRow
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public required string Instructions { get; set; }
    public Provider Provider { get; set; }
    public required string Model { get; set; }
    public string? Digest { get; set; }
    public bool AllowDocuments { get; set; }
    public bool Enabled { get; set; }
    public int Version { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

internal sealed class CloudConnection
{
    public int Id { get; set; }
    public Guid Revision { get; set; }
    public Provider Provider { get; set; }
    public required string Model { get; set; }
    public bool Remember { get; set; }
}

internal sealed class WritingTask
{
    public long QueueOrder { get; set; }
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Guid Revision { get; set; }
    public string Agent { get; set; } = "Writing Assistant";
    public Guid? AgentId { get; set; }
    public int AgentVersion { get; set; } = 1;
    public string? Digest { get; set; }
    public Provider Provider { get; set; }
    public required string Model { get; set; }
    public Stage Stage { get; set; }
    public Failure Failure { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public WritingResult? Result { get; set; }
}

internal sealed class WritingEvent
{
    public Guid TaskId { get; set; }
    public int Sequence { get; set; }
    public DateTime AtUtc { get; set; }
    public Stage Stage { get; set; }
    public Failure Failure { get; set; }
}

internal sealed class WritingResult
{
    public Guid TaskId { get; set; }
    public string? SourceName { get; set; }
    public required string Text { get; set; }
}
