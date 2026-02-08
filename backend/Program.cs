using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Services;
using PolicyAgent.Functions.Indexing.Services;
using PolicyAgent.Functions.Chat.Services;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        
        // Register services
        services.AddSingleton<IBlobStorageService, BlobStorageService>();
        services.AddSingleton<ICosmosDbService, CosmosDbService>();
        services.AddSingleton<IDocumentProcessingService, DocumentProcessingService>();
        
        // Register LLM service
        services.AddSingleton<ILLMService, AzureOpenAIService>();
        
        // Register indexing services
        services.AddSingleton<IGroundingStorageService, GroundingStorageService>();
        services.AddSingleton<IStructuralGroundingGenerator, StructuralGroundingGenerator>();
        services.AddSingleton<IVocabularyGroundingGenerator, VocabularyGroundingGenerator>();
        
        // Register NEW indexing pipeline services
        services.AddSingleton<ISectionDependencyGraphGenerator, SectionDependencyGraphGenerator>();
        services.AddSingleton<IVocabularyMicroGenerator, VocabularyMicroGenerator>();
        services.AddSingleton<IChatPromptGenerator, ChatPromptGenerator>();
        services.AddSingleton<IKnowledgeIndexService, KnowledgeIndexService>();
        services.AddSingleton<IVocabIndexService, VocabIndexService>();
        services.AddSingleton<IAISearchClient, AISearchClient>();
        services.AddSingleton<IEmbeddingService, AzureOpenAIEmbeddingService>();
        
        // Register Chat services (7 modular modules + agent + loader)
        services.AddSingleton<IGroundingContextLoader, GroundingContextLoader>();
        services.AddSingleton<ICandidateSpanExtractor, CandidateSpanExtractor>();
        services.AddSingleton<IQueryRewriter, QueryRewriter>();
        services.AddSingleton<IQueryDecomposer, QueryDecomposer>();
        services.AddSingleton<IRetrievalExecutor, RetrievalExecutor>();
        services.AddSingleton<IContextAssembler, ContextAssembler>();
        services.AddSingleton<IAnswerSynthesizer, AnswerSynthesizer>();
        services.AddSingleton<IEvidenceValidator, EvidenceValidator>();
        services.AddSingleton<IPdsChatAgent, PdsChatAgent>();
    })
    .Build();

// Initialize Cosmos DB on startup
var logger = host.Services.GetRequiredService<ILogger<Program>>();
try
{
    logger.LogInformation("Starting database initialization...");
    var cosmosService = host.Services.GetRequiredService<ICosmosDbService>();
    await cosmosService.InitializeAsync();
    logger.LogInformation("Database initialization complete.");
}
catch (Exception ex)
{
    logger.LogWarning(ex, "Database initialization failed - will retry on first request");
}

await host.RunAsync();
