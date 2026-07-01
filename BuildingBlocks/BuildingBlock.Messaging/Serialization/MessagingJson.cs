using System.Text.Json;
using System.Text.Json.Serialization;

namespace BuildingBlocks.Messaging.Serialization;

/// <summary>
/// Matches MassTransit System.Text.Json defaults as closely as needed for pre-publish diagnostics.
/// </summary>
public static class MessagingJson
{
    public static JsonSerializerOptions ForDiagnostics { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
