using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Indexing.Services;

namespace PolicyAgent.Functions.Chat.Services;

/// <summary>
/// Loads grounding artefacts (VocabMicro, DependencyGraph, ChatPrompt) from Cosmos DB
/// with an in-memory cache (TTL-based).
/// </summary>
public class GroundingContextLoader : IGroundingContextLoader
{
    private readonly IGroundingStorageService _storage;
    private readonly ILogger<GroundingContextLoader> _logger;

    private static readonly ConcurrentDictionary<string, (GroundingContext ctx, DateTime loadedAt)> _cache = new();
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);

    public GroundingContextLoader(
        IGroundingStorageService storage,
        ILogger<GroundingContextLoader> logger)
    {
        _storage = storage;
        _logger = logger;
    }

    public async Task<GroundingContext> LoadAsync(string docId)
    {
        // Check cache
        if (_cache.TryGetValue(docId, out var cached) && DateTime.UtcNow - cached.loadedAt < CacheTtl)
        {
            _logger.LogDebug("Grounding context cache hit for {DocId}", docId);
            return cached.ctx;
        }

        _logger.LogInformation("Loading grounding context for {DocId}", docId);

        // Parallel load from Cosmos DB
        var vocabMicroTask = _storage.GetGroundingAsync(docId, "vocabulary_micro");
        var depGraphTask = _storage.GetGroundingAsync(docId, "dependency_graph");
        var chatPromptTask = _storage.GetGroundingAsync(docId, "chat_prompt");

        await Task.WhenAll(vocabMicroTask, depGraphTask, chatPromptTask);

        var context = new GroundingContext
        {
            DocId = docId,
            VocabMicro = DeserializeSafe<VocabularyMicro>(vocabMicroTask.Result),
            DependencyGraph = DeserializeSafe<SectionDependencyGraph>(depGraphTask.Result),
            ChatPrompt = DeserializeSafe<ChatPromptTemplate>(chatPromptTask.Result)
        };

        _cache[docId] = (context, DateTime.UtcNow);
        _logger.LogInformation("Grounding context loaded for {DocId}: vocabMicro={HasVocab}, depGraph={HasDep}, chatPrompt={HasPrompt}",
            docId,
            context.VocabMicro != null,
            context.DependencyGraph != null,
            context.ChatPrompt != null);

        return context;
    }

    private T? DeserializeSafe<T>(dynamic? grounding) where T : class
    {
        try
        {
            if (grounding == null) return null;

            // The DocumentGrounding.Data is a JsonElement
            var dataProperty = grounding.GetType().GetProperty("Data");
            if (dataProperty == null) return null;

            var data = dataProperty.GetValue(grounding);
            if (data == null) return null;

            if (data is JsonElement jsonElement)
            {
                return JsonSerializer.Deserialize<T>(jsonElement.GetRawText(), new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }

            // Fallback: serialize then deserialize
            var json = JsonSerializer.Serialize(data);
            return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize grounding data of type {Type}", typeof(T).Name);
            return null;
        }
    }
}
