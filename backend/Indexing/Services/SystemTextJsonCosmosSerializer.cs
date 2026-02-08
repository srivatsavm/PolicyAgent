using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Cosmos;

namespace PolicyAgent.Functions.Indexing.Services;

/// <summary>
/// A CosmosSerializer backed by System.Text.Json so that [JsonPropertyName] attributes
/// are honoured everywhere — including inside the polymorphic 'object Data' property
/// on DocumentGrounding.
/// </summary>
public class SystemTextJsonCosmosSerializer : CosmosSerializer
{
    private readonly JsonSerializerOptions _options;

    public SystemTextJsonCosmosSerializer(JsonSerializerOptions? options = null)
    {
        _options = options ?? new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public override T FromStream<T>(Stream stream)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));

        // The Cosmos SDK expects the caller to dispose the stream when T is Stream
        if (typeof(T) == typeof(Stream))
            return (T)(object)stream;

        using (stream)
        {
            return JsonSerializer.Deserialize<T>(stream, _options)!;
        }
    }

    public override Stream ToStream<T>(T input)
    {
        var stream = new MemoryStream();
        // Use input.GetType() so the runtime type is serialised (important for 'object Data')
        JsonSerializer.Serialize(stream, input, input?.GetType() ?? typeof(T), _options);
        stream.Position = 0;
        return stream;
    }
}
