using System.Text.Json;

namespace GrabFood.Contracts;

public record EventEnvelope(
    string EventId,
    string EventType,
    int EventVersion,
    DateTimeOffset OccurredAt,
    string Producer,
    string CorrelationId,
    string? CausationId,
    string? SagaId,
    string AggregateId,
    JsonElement Payload
)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public T Read<T>() =>
        Payload.Deserialize<T>(Json) ?? throw new InvalidDataException("Missing payload");

    public static EventEnvelope Create<T>(
        string type,
        string producer,
        string aggregateId,
        T payload,
        EventEnvelope? cause = null,
        bool saga = true
    ) =>
        new(
            Guid.NewGuid().ToString("N"),
            type,
            1,
            DateTimeOffset.UtcNow,
            producer,
            cause?.CorrelationId ?? Guid.NewGuid().ToString("N"),
            cause?.EventId,
            saga ? aggregateId : null,
            aggregateId,
            JsonSerializer.SerializeToElement(payload, Json)
        );

    public string Serialize() => JsonSerializer.Serialize(this, Json);

    public static EventEnvelope Parse(string json)
    {
        using var value = JsonDocument.Parse(json);
        if (!SchemaValidator.Valid(value.RootElement, SchemaValidator.Schema))
            throw new InvalidDataException("Unsupported event schema/version/producer");
        var result = JsonSerializer.Deserialize<EventEnvelope>(json, Json)!;
        var id = result.Payload.TryGetProperty("orderId", out var orderId)
            ? orderId.GetString()
            : result.Payload.GetProperty("identityId").GetString();
        if (id != result.AggregateId || (result.SagaId != null && result.SagaId != id))
            throw new InvalidDataException("Aggregate/saga ID mismatch");
        return result;
    }
}
