using System.Text.Json.Serialization;

namespace BuildingBlocks.Messaging.Events;

/// <summary>
/// Base type for integration events shipped over MassTransit. Uses JSON-serializable properties only
/// (no mutable fields) so System.Text.Json consistently emits a non-empty body.
/// </summary>
public abstract record IntegrationEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;

    [JsonIgnore]
    public string EventType => GetType().AssemblyQualifiedName!;
}
