using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Persistence;

internal sealed class SavedTemplate
{
    public Guid Id { get; set; }
    public required string Manifest { get; set; }
}

internal sealed class AgentRow
{
    public string? PreviousJson { get; set; }
    public string? PackageJson { get; set; }
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public required string Instructions { get; set; }
    public Provider Provider { get; set; }
    public required string Model { get; set; }
    public string? Digest { get; set; }
    public bool AllowDocuments { get; set; }
    public ProfileIcon Icon { get; set; }
    public BlockedTools Blocked { get; set; }
    public int DailyCalls { get; set; }
    public int Seconds { get; set; }
    public decimal DailyUsd { get; set; }
    public decimal MonthlyUsd { get; set; }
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
    public Guid? ExternalId { get; set; }
    public Guid? RunId { get; set; }
    public int? StepNumber { get; set; }
    public string? StepName { get; set; }
    public Guid Revision { get; set; }
    public string Agent { get; set; } = "Writing Assistant";
    public string? BuiltInKey { get; set; }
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
    public int Attempt { get; set; }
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
