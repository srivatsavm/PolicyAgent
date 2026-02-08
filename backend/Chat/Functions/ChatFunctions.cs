using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Chat.Models;
using PolicyAgent.Functions.Chat.Services;

namespace PolicyAgent.Functions.Chat.Functions;

/// <summary>
/// Azure Function endpoints for the PDS document chat feature.
/// Provides SSE streaming via the AG-UI protocol.
/// </summary>
public class ChatFunctions
{
    private readonly ILogger<ChatFunctions> _logger;
    private readonly IGroundingContextLoader _groundingLoader;
    private readonly IPdsChatAgent _chatAgent;

    public ChatFunctions(
        ILogger<ChatFunctions> logger,
        IGroundingContextLoader groundingLoader,
        IPdsChatAgent chatAgent)
    {
        _logger = logger;
        _groundingLoader = groundingLoader;
        _chatAgent = chatAgent;
    }

    /// <summary>
    /// POST /api/chat/{docId} — Main chat endpoint with SSE streaming.
    /// </summary>
    [Function("ChatWithDocument")]
    public async Task<HttpResponseData> ChatWithDocument(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "chat/{docId}")]
        HttpRequestData req, string docId)
    {
        _logger.LogInformation("Chat request received for document {DocId}", docId);

        try
        {
            // Parse request body
            ChatRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<ChatRequest>(req.Body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse chat request body");
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new { error = "Invalid request body" });
                return errorResponse;
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Message))
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await errorResponse.WriteAsJsonAsync(new { error = "Message is required" });
                return errorResponse;
            }

            // Load grounding context
            GroundingContext groundingContext;
            try
            {
                groundingContext = await _groundingLoader.LoadAsync(docId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load grounding context for {DocId}", docId);
                // Continue with empty grounding — the pipeline will still work with AI Search
                groundingContext = new GroundingContext { DocId = docId };
            }

            // Set up SSE response
            var response = req.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "text/event-stream");
            response.Headers.Add("Cache-Control", "no-cache");
            response.Headers.Add("X-Accel-Buffering", "no");
            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add("Access-Control-Allow-Methods", "POST, OPTIONS");
            response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

            var emitter = new SseEventEmitter(response.Body);

            // Run the agent pipeline
            await _chatAgent.RunAsync(request.Message, request.History, groundingContext, emitter);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error in chat endpoint");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = "Internal server error", details = ex.Message });
            return errorResponse;
        }
    }

    /// <summary>
    /// OPTIONS /api/chat/{docId} — CORS preflight handler.
    /// </summary>
    [Function("ChatWithDocument_Options")]
    public HttpResponseData ChatOptions(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "chat/{docId}")]
        HttpRequestData req, string docId)
    {
        var response = req.CreateResponse(HttpStatusCode.NoContent);
        response.Headers.Add("Access-Control-Allow-Origin", "*");
        response.Headers.Add("Access-Control-Allow-Methods", "POST, OPTIONS");
        response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");
        response.Headers.Add("Access-Control-Max-Age", "86400");
        return response;
    }

    /// <summary>
    /// GET /api/chat/health — Health check for the chat service.
    /// </summary>
    [Function("ChatHealth")]
    public async Task<HttpResponseData> ChatHealth(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "chat/health")]
        HttpRequestData req)
    {
        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new
        {
            status = "healthy",
            service = "PolicyAgent.Chat",
            timestamp = DateTime.UtcNow,
            modules = new[]
            {
                "CandidateSpanExtractor",
                "QueryRewriter",
                "QueryDecomposer",
                "RetrievalExecutor",
                "ContextAssembler",
                "AnswerSynthesizer",
                "EvidenceValidator"
            }
        });
        return response;
    }
}
