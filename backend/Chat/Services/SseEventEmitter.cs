using System.Text.Json;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Writes AG-UI protocol events as SSE (Server-Sent Events) to an HTTP response stream.
/// Each event: "data: {json}\n\n"
/// </summary>
public class SseEventEmitter : IAgUiEventEmitter
{
    private readonly Stream _outputStream;
    private readonly StreamWriter _writer;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public SseEventEmitter(Stream outputStream)
    {
        _outputStream = outputStream;
        _writer = new StreamWriter(outputStream, leaveOpen: true) { AutoFlush = true };
    }

    private async Task EmitAsync(object agUiEvent)
    {
        var json = JsonSerializer.Serialize(agUiEvent, _jsonOptions);
        await _writer.WriteAsync($"data: {json}\n\n");
        await _writer.FlushAsync();
    }

    public Task EmitRunStartedAsync(string threadId, string runId)
        => EmitAsync(new { type = "RunStarted", threadId, runId });

    public Task EmitRunFinishedAsync(string threadId, string runId)
        => EmitAsync(new { type = "RunFinished", threadId, runId });

    public Task EmitRunErrorAsync(string message, string? code = null)
        => EmitAsync(new { type = "RunError", message, code });

    public Task EmitStepStartedAsync(string stepName)
        => EmitAsync(new { type = "StepStarted", stepName });

    public Task EmitStepFinishedAsync(string stepName)
        => EmitAsync(new { type = "StepFinished", stepName });

    public Task EmitActivitySnapshotAsync(string messageId, string activityType, object content)
        => EmitAsync(new { type = "ActivitySnapshot", messageId, activityType, content });

    public Task EmitTextMessageStartAsync(string messageId, string role = "assistant")
        => EmitAsync(new { type = "TextMessageStart", messageId, role });

    public Task EmitTextMessageContentAsync(string messageId, string delta)
        => EmitAsync(new { type = "TextMessageContent", messageId, delta });

    public Task EmitTextMessageEndAsync(string messageId)
        => EmitAsync(new { type = "TextMessageEnd", messageId });
}
