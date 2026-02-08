using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Diagnostics;
using PolicyAgent.Functions.Indexing.Models;
using PolicyAgent.Functions.Indexing.Services;
using PolicyAgent.Functions.Services;
using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Indexing.Functions;

public class IndexingFunctions
{
    private readonly ILogger<IndexingFunctions> _logger;
    private readonly IGroundingStorageService _groundingStorage;
    private readonly IStructuralGroundingGenerator _structuralGenerator;
    private readonly IVocabularyGroundingGenerator _vocabularyGenerator;
    private readonly ISectionDependencyGraphGenerator _dependencyGraphGenerator;
    private readonly IVocabularyMicroGenerator _vocabMicroGenerator;
    private readonly IChatPromptGenerator _chatPromptGenerator;
    private readonly IKnowledgeIndexService _knowledgeIndexService;
    private readonly IVocabIndexService _vocabIndexService;
    private readonly ICosmosDbService _cosmosService;

    public IndexingFunctions(
        ILogger<IndexingFunctions> logger,
        IGroundingStorageService groundingStorage,
        IStructuralGroundingGenerator structuralGenerator,
        IVocabularyGroundingGenerator vocabularyGenerator,
        ISectionDependencyGraphGenerator dependencyGraphGenerator,
        IVocabularyMicroGenerator vocabMicroGenerator,
        IChatPromptGenerator chatPromptGenerator,
        IKnowledgeIndexService knowledgeIndexService,
        IVocabIndexService vocabIndexService,
        ICosmosDbService cosmosService)
    {
        _logger = logger;
        _groundingStorage = groundingStorage;
        _structuralGenerator = structuralGenerator;
        _vocabularyGenerator = vocabularyGenerator;
        _dependencyGraphGenerator = dependencyGraphGenerator;
        _vocabMicroGenerator = vocabMicroGenerator;
        _chatPromptGenerator = chatPromptGenerator;
        _knowledgeIndexService = knowledgeIndexService;
        _vocabIndexService = vocabIndexService;
        _cosmosService = cosmosService;
    }

    [Function("IndexDocument")]
    public async Task<HttpResponseData> IndexDocument(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "index/{docId}")] HttpRequestData req,
        string docId)
    {
        _logger.LogInformation($"Starting indexing for document: {docId}");

        try
        {
            // Update status to indexing
            var status = new IndexingStatus
            {
                DocId = docId,
                Status = "indexing",
                StartedDate = DateTime.UtcNow,
                CurrentStep = "Starting indexing process",
                Progress = new IndexingProgress()
            };
            await _groundingStorage.UpdateIndexingStatusAsync(status);

            // Generate structural grounding
            status.CurrentStep = "Generating Structural Grounding";
            await _groundingStorage.UpdateIndexingStatusAsync(status);

            var structuralTask = Task.Run(async () =>
            {
                var structural = await _structuralGenerator.GenerateAsync(docId);
                var structuralGrounding = new DocumentGrounding
                {
                    DocId = docId,
                    GroundingType = "structural",
                    Version = "2.0",
                    GeneratedDate = DateTime.UtcNow,
                    ProcessingTimeMs = double.Parse(structural.Meta.ProcessingTime.TrimEnd('s')) * 1000
                };
                structuralGrounding.SetData(structural);
                await _groundingStorage.SaveGroundingAsync(structuralGrounding);
                return structuralGrounding.ProcessingTimeMs;
            });

            // Generate vocabulary grounding
            status.CurrentStep = "Generating Vocabulary Grounding";
            await _groundingStorage.UpdateIndexingStatusAsync(status);

            var vocabularyTask = Task.Run(async () =>
            {
                var vocabulary = await _vocabularyGenerator.GenerateAsync(docId);
                var vocabularyGrounding = new DocumentGrounding
                {
                    DocId = docId,
                    GroundingType = "vocabulary",
                    Version = "3.0",
                    GeneratedDate = DateTime.UtcNow,
                    ProcessingTimeMs = 0 // Calculate based on timing
                };
                vocabularyGrounding.SetData(vocabulary);
                await _groundingStorage.SaveGroundingAsync(vocabularyGrounding);
                return vocabularyGrounding.ProcessingTimeMs;
            });

            // Wait for both to complete
            await Task.WhenAll(structuralTask, vocabularyTask);

            // Update status to indexed
            status.Status = "indexed";
            status.CompletedDate = DateTime.UtcNow;
            status.CurrentStep = "Indexing completed";
            status.Progress.StructuralCompleted = true;
            status.Progress.StructuralProcessingTime = await structuralTask;
            status.Progress.VocabularyCompleted = true;
            status.Progress.VocabularyProcessingTime = await vocabularyTask;
            await _groundingStorage.UpdateIndexingStatusAsync(status);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new
            {
                message = "Indexing completed successfully",
                docId,
                status = status.Status,
                processingTime = new
                {
                    structural = status.Progress.StructuralProcessingTime,
                    vocabulary = status.Progress.VocabularyProcessingTime
                }
            });

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error indexing document {docId}: {ex.Message}");

            // Update status to failed
            var errorStatus = new IndexingStatus
            {
                DocId = docId,
                Status = "failed",
                CompletedDate = DateTime.UtcNow,
                CurrentStep = "Indexing failed",
                ErrorMessage = ex.Message,
                Progress = new IndexingProgress()
            };
            await _groundingStorage.UpdateIndexingStatusAsync(errorStatus);

            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    [Function("GetIndexingStatus")]
    public async Task<HttpResponseData> GetIndexingStatus(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "index/status/{docId}")] HttpRequestData req,
        string docId)
    {
        _logger.LogInformation($"Getting indexing status for document: {docId}");

        try
        {
            var status = await _groundingStorage.GetIndexingStatusAsync(docId);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(status);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error getting indexing status for {docId}: {ex.Message}");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    [Function("GetGrounding")]
    public async Task<HttpResponseData> GetGrounding(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "grounding/{docId}/{type}")] HttpRequestData req,
        string docId,
        string type)
    {
        _logger.LogInformation($"Getting {type} grounding for document: {docId}");

        try
        {
            var validTypes = new[] { "structural", "vocabulary", "vocabulary_micro", "dependency_graph", "chat_prompt" };
            if (!validTypes.Contains(type))
            {
                var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await badResponse.WriteAsJsonAsync(new { error = $"Type must be one of: {string.Join(", ", validTypes)}" });
                return badResponse;
            }

            var grounding = await _groundingStorage.GetGroundingAsync(docId, type);

            if (grounding == null)
            {
                var notFoundResponse = req.CreateResponse(HttpStatusCode.NotFound);
                await notFoundResponse.WriteAsJsonAsync(new { error = $"Grounding not found for {docId}" });
                return notFoundResponse;
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(grounding);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error getting grounding for {docId}: {ex.Message}");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    [Function("UpdateGrounding")]
    public async Task<HttpResponseData> UpdateGrounding(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "grounding/{docId}/{type}")] HttpRequestData req,
        string docId,
        string type)
    {
        _logger.LogInformation($"Updating {type} grounding for document: {docId}");

        try
        {
            var validTypes = new[] { "structural", "vocabulary", "vocabulary_micro", "dependency_graph", "chat_prompt" };
            if (!validTypes.Contains(type))
            {
                var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await badResponse.WriteAsJsonAsync(new { error = $"Type must be one of: {string.Join(", ", validTypes)}" });
                return badResponse;
            }

            var requestBody = await new StreamReader(req.Body).ReadToEndAsync();
            JsonElement data;
            try
            {
                data = JsonSerializer.Deserialize<JsonElement>(requestBody);
            }
            catch
            {
                var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
                await badResponse.WriteAsJsonAsync(new { error = "Invalid grounding data" });
                return badResponse;
            }

            var grounding = new DocumentGrounding
            {
                DocId = docId,
                GroundingType = type,
                Version = type == "structural" ? "2.0" : "3.0",
                GeneratedDate = DateTime.UtcNow,
                ProcessingTimeMs = 0,
                Data = data
            };

            var success = await _groundingStorage.SaveGroundingAsync(grounding);

            if (!success)
            {
                var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
                await errorResponse.WriteAsJsonAsync(new { error = "Failed to save grounding" });
                return errorResponse;
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new
            {
                message = "Grounding updated successfully",
                docId,
                type
            });

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error updating grounding for {docId}: {ex.Message}");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    [Function("DeleteGrounding")]
    public async Task<HttpResponseData> DeleteGrounding(
        [HttpTrigger(AuthorizationLevel.Function, "delete", Route = "grounding/{docId}")] HttpRequestData req,
        string docId)
    {
        _logger.LogInformation($"Deleting all grounding for document: {docId}");

        try
        {
            var structuralDeleted = await _groundingStorage.DeleteGroundingAsync(docId, "structural");
            var vocabularyDeleted = await _groundingStorage.DeleteGroundingAsync(docId, "vocabulary");

            // Update status to not_indexed
            var status = new IndexingStatus
            {
                DocId = docId,
                Status = "not_indexed",
                CurrentStep = "",
                Progress = new IndexingProgress()
            };
            await _groundingStorage.UpdateIndexingStatusAsync(status);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new
            {
                message = "Grounding deleted successfully",
                docId,
                deleted = new
                {
                    structural = structuralDeleted,
                    vocabulary = vocabularyDeleted
                }
            });

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error deleting grounding for {docId}: {ex.Message}");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    [Function("ReIndexDocument")]
    public async Task<HttpResponseData> ReIndexDocument(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "index/{docId}/reindex")] HttpRequestData req,
        string docId)
    {
        _logger.LogInformation($"Re-indexing document: {docId}");

        try
        {
            // Delete existing grounding
            await _groundingStorage.DeleteGroundingAsync(docId, "structural");
            await _groundingStorage.DeleteGroundingAsync(docId, "vocabulary");
            await _groundingStorage.DeleteGroundingAsync(docId, "vocabulary_micro");
            await _groundingStorage.DeleteGroundingAsync(docId, "dependency_graph");
            await _groundingStorage.DeleteGroundingAsync(docId, "chat_prompt");

            // Forward to IndexDocument
            return await IndexDocument(req, docId);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error re-indexing document {docId}: {ex.Message}");
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }

    /// <summary>
    /// Full index pipeline: generates all 8 artefacts, creates AI Search indexes, and uploads documents.
    /// POST /api/index/{docId}/full
    /// </summary>
    [Function("FullIndexDocument")]
    public async Task<HttpResponseData> FullIndexDocument(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "index/{docId}/full")] HttpRequestData req,
        string docId)
    {
        _logger.LogInformation("Starting FULL indexing pipeline for document: {DocId}", docId);
        var totalSw = Stopwatch.StartNew();

        var fullStatus = new FullIndexingStatus
        {
            DocId = docId,
            Status = "indexing",
            Phase = "grounding",
            StartedDate = DateTime.UtcNow,
            CurrentStep = "Starting full indexing pipeline",
            OverallProgress = 0,
            Progress = new FullIndexingProgress()
        };

        try
        {
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            // ═══════════════════════════════════════════════
            // PHASE 1: Grounding Generation (parallel)
            // ═══════════════════════════════════════════════
            fullStatus.Phase = "grounding";
            fullStatus.CurrentStep = "Phase 1: Generating grounding artefacts...";
            fullStatus.OverallProgress = 5;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            StructuralGrounding? structuralResult = null;
            VocabularyGrounding? vocabularyResult = null;
            SectionDependencyGraph? dependencyGraphResult = null;

            // Phase 1A: Structural Grounding
            var structuralSw = Stopwatch.StartNew();
            var structuralTask = Task.Run(async () =>
            {
                var sw = Stopwatch.StartNew();
                var structural = await _structuralGenerator.GenerateAsync(docId);
                var grounding = new DocumentGrounding
                {
                    DocId = docId,
                    GroundingType = "structural",
                    Version = "2.0",
                    GeneratedDate = DateTime.UtcNow,
                    ProcessingTimeMs = sw.ElapsedMilliseconds
                };
                grounding.SetData(structural);
                await _groundingStorage.SaveGroundingAsync(grounding);
                return (structural, sw.ElapsedMilliseconds);
            });

            // Phase 1B: Vocabulary Grounding
            var vocabularyTask = Task.Run(async () =>
            {
                var sw = Stopwatch.StartNew();
                var vocabulary = await _vocabularyGenerator.GenerateAsync(docId);
                var grounding = new DocumentGrounding
                {
                    DocId = docId,
                    GroundingType = "vocabulary",
                    Version = "3.0",
                    GeneratedDate = DateTime.UtcNow,
                    ProcessingTimeMs = sw.ElapsedMilliseconds
                };
                grounding.SetData(vocabulary);
                await _groundingStorage.SaveGroundingAsync(grounding);
                return (vocabulary, sw.ElapsedMilliseconds);
            });

            // Phase 1C: Section Dependency Graph
            var dependencyTask = Task.Run(async () =>
            {
                var sw = Stopwatch.StartNew();
                var depGraph = await _dependencyGraphGenerator.GenerateAsync(docId);
                var grounding = new DocumentGrounding
                {
                    DocId = docId,
                    GroundingType = "dependency_graph",
                    Version = "1.0",
                    GeneratedDate = DateTime.UtcNow,
                    ProcessingTimeMs = sw.ElapsedMilliseconds
                };
                grounding.SetData(depGraph);
                await _groundingStorage.SaveGroundingAsync(grounding);
                return (depGraph, sw.ElapsedMilliseconds);
            });

            // Wait for Phase 1
            await Task.WhenAll(structuralTask, vocabularyTask, dependencyTask);

            var (structural1, structuralTime) = await structuralTask;
            var (vocabulary1, vocabularyTime) = await vocabularyTask;
            var (depGraph1, depGraphTime) = await dependencyTask;

            structuralResult = structural1;
            vocabularyResult = vocabulary1;
            dependencyGraphResult = depGraph1;

            fullStatus.Progress.StructuralCompleted = true;
            fullStatus.Progress.StructuralProcessingTime = structuralTime;
            fullStatus.Progress.VocabularyCompleted = true;
            fullStatus.Progress.VocabularyProcessingTime = vocabularyTime;
            fullStatus.Progress.DependencyGraphCompleted = true;
            fullStatus.Progress.DependencyGraphProcessingTime = depGraphTime;
            fullStatus.OverallProgress = 30;
            fullStatus.CurrentStep = "Phase 1 complete: Structural, Vocabulary, Dependency Graph";
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            _logger.LogInformation("Phase 1 complete: structural={StructTime}ms, vocab={VocabTime}ms, depGraph={DepTime}ms",
                structuralTime, vocabularyTime, depGraphTime);

            // ═══════════════════════════════════════════════
            // PHASE 2: Derived Artefacts (sequential after Phase 1)
            // ═══════════════════════════════════════════════
            fullStatus.Phase = "derived";
            fullStatus.CurrentStep = "Phase 2: Generating derived artefacts...";
            fullStatus.OverallProgress = 35;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            // Phase 2A: Vocabulary Micro
            var vocabMicro = _vocabMicroGenerator.Generate(vocabularyResult);
            var vocabMicroGrounding = new DocumentGrounding
            {
                DocId = docId,
                GroundingType = "vocabulary_micro",
                Version = "1.0",
                GeneratedDate = DateTime.UtcNow,
                ProcessingTimeMs = 0
            };
            vocabMicroGrounding.SetData(vocabMicro);
            await _groundingStorage.SaveGroundingAsync(vocabMicroGrounding);
            fullStatus.Progress.VocabularyMicroCompleted = true;
            fullStatus.OverallProgress = 40;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            // Phase 2B: Chat System Prompt
            var metadata = await _cosmosService.GetMetadataAsync(docId);
            if (metadata == null)
            {
                // Try finding by docId in content
                var content = await _cosmosService.GetContentAsync(docId);
                if (content != null)
                {
                    metadata = new DocumentMetadata
                    {
                        DocId = docId,
                        Title = "Policy Document",
                        Issuer = "AIA",
                        Statistics = new DocumentStatistics()
                    };
                }
                else
                {
                    metadata = new DocumentMetadata
                    {
                        DocId = docId,
                        Title = "Policy Document",
                        Issuer = "AIA",
                        Statistics = new DocumentStatistics()
                    };
                }
            }

            var chatPrompt = _chatPromptGenerator.Generate(structuralResult, vocabularyResult, metadata);
            var chatPromptGrounding = new DocumentGrounding
            {
                DocId = docId,
                GroundingType = "chat_prompt",
                Version = "1.0",
                GeneratedDate = DateTime.UtcNow,
                ProcessingTimeMs = 0
            };
            chatPromptGrounding.SetData(chatPrompt);
            await _groundingStorage.SaveGroundingAsync(chatPromptGrounding);
            fullStatus.Progress.ChatPromptCompleted = true;
            fullStatus.OverallProgress = 45;
            fullStatus.CurrentStep = "Phase 2 complete: Vocabulary Micro, Chat Prompt";
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            _logger.LogInformation("Phase 2 complete: vocab micro and chat prompt generated");

            // ═══════════════════════════════════════════════
            // PHASE 3: AI Search ETL (parallel)
            // ═══════════════════════════════════════════════
            fullStatus.Phase = "ai_search";
            fullStatus.CurrentStep = "Phase 3: AI Search ETL (knowledge + vocabulary)...";
            fullStatus.OverallProgress = 50;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            // Phase 3A: Knowledge Index
            var knowledgeTask = _knowledgeIndexService.IndexAsync(docId, dependencyGraphResult);

            // Phase 3B: Vocabulary Index
            var vocabIndexTask = _vocabIndexService.IndexAsync(docId, vocabularyResult);

            await Task.WhenAll(knowledgeTask, vocabIndexTask);

            var knowledgeResult = await knowledgeTask;
            var vocabIndexResult = await vocabIndexTask;

            fullStatus.Progress.KnowledgeIndexCompleted = true;
            fullStatus.Progress.KnowledgeIndexDocCount = knowledgeResult.TotalDocuments;
            fullStatus.Progress.KnowledgeIndexUploaded = knowledgeResult.Uploaded;
            fullStatus.Progress.KnowledgeIndexProcessingTime = knowledgeResult.ProcessingTimeMs;

            fullStatus.Progress.VocabIndexCompleted = true;
            fullStatus.Progress.VocabIndexDocCount = vocabIndexResult.TotalDocuments;
            fullStatus.Progress.VocabIndexUploaded = vocabIndexResult.Uploaded;
            fullStatus.Progress.VocabIndexProcessingTime = vocabIndexResult.ProcessingTimeMs;

            _logger.LogInformation("Phase 3 complete: knowledge={KnowledgeDocs} docs ({KnowledgeTime}ms), vocab={VocabDocs} docs ({VocabTime}ms)",
                knowledgeResult.TotalDocuments, knowledgeResult.ProcessingTimeMs,
                vocabIndexResult.TotalDocuments, vocabIndexResult.ProcessingTimeMs);

            // ═══════════════════════════════════════════════
            // PHASE 4: Update Status
            // ═══════════════════════════════════════════════
            fullStatus.Status = "indexed";
            fullStatus.Phase = "complete";
            fullStatus.CurrentStep = "Full indexing complete";
            fullStatus.OverallProgress = 100;
            fullStatus.CompletedDate = DateTime.UtcNow;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            // Also update the basic indexing status for backward compatibility
            var basicStatus = new IndexingStatus
            {
                DocId = docId,
                Status = "indexed",
                StartedDate = fullStatus.StartedDate,
                CompletedDate = fullStatus.CompletedDate,
                CurrentStep = "Full indexing completed",
                Progress = new IndexingProgress
                {
                    StructuralCompleted = true,
                    StructuralProcessingTime = structuralTime,
                    VocabularyCompleted = true,
                    VocabularyProcessingTime = vocabularyTime
                }
            };
            await _groundingStorage.UpdateIndexingStatusAsync(basicStatus);

            // Update document metadata
            if (metadata != null && !string.IsNullOrEmpty(metadata.Id))
            {
                try
                {
                    metadata.GroundingStatus = "indexed";
                    metadata.HasGrounding = true;
                    metadata.IndexedDate = DateTime.UtcNow;
                    await _cosmosService.UpdateMetadataAsync(metadata);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to update document metadata status");
                }
            }

            totalSw.Stop();
            _logger.LogInformation("Full indexing pipeline complete for {DocId} in {TotalTime}ms", docId, totalSw.ElapsedMilliseconds);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(new
            {
                message = "Full indexing completed successfully",
                docId,
                status = "indexed",
                totalProcessingTimeMs = totalSw.ElapsedMilliseconds,
                artefacts = new
                {
                    structuralGrounding = true,
                    vocabularyGrounding = true,
                    dependencyGraph = true,
                    vocabularyMicro = true,
                    chatPrompt = true,
                    knowledgeIndex = new { documents = knowledgeResult.TotalDocuments, uploaded = knowledgeResult.Uploaded },
                    vocabIndex = new { documents = vocabIndexResult.TotalDocuments, uploaded = vocabIndexResult.Uploaded }
                }
            });
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in full indexing pipeline for {DocId}", docId);

            fullStatus.Status = "failed";
            fullStatus.Phase = "failed";
            fullStatus.CurrentStep = $"Failed: {ex.Message}";
            fullStatus.ErrorMessage = ex.Message;
            fullStatus.CompletedDate = DateTime.UtcNow;
            await _groundingStorage.UpdateFullIndexingStatusAsync(fullStatus);

            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message, phase = fullStatus.Phase });
            return errorResponse;
        }
    }

    /// <summary>
    /// Get the full indexing status including AI Search ETL progress.
    /// GET /api/index/{docId}/full-status
    /// </summary>
    [Function("GetFullIndexingStatus")]
    public async Task<HttpResponseData> GetFullIndexingStatus(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "index/{docId}/full-status")] HttpRequestData req,
        string docId)
    {
        try
        {
            var status = await _groundingStorage.GetFullIndexingStatusAsync(docId);
            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(status);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting full indexing status for {DocId}", docId);
            var errorResponse = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errorResponse.WriteAsJsonAsync(new { error = ex.Message });
            return errorResponse;
        }
    }
}
