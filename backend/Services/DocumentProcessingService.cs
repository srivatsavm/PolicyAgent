using System.Linq;
using System.Text.Json;
using PolicyAgent.Functions.Models;

namespace PolicyAgent.Functions.Services;

public class DocumentProcessingService : IDocumentProcessingService
{
    private readonly IBlobStorageService _blobService;
    private readonly ICosmosDbService _cosmosService;

    public DocumentProcessingService(IBlobStorageService blobService, ICosmosDbService cosmosService)
    {
        _blobService = blobService;
        _cosmosService = cosmosService;
    }

    public async Task<ProcessingStatus> ProcessDocumentAsync(string documentId, string blobName)
    {
        var status = new ProcessingStatus
        {
            DocumentId = documentId,
            Status = "processing",
            Progress = 0,
            CurrentStep = "Downloading document"
        };

        try
        {
            // Update metadata status to processing
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                throw new Exception($"Document metadata not found for ID: {documentId}");
            }

            metadata.Status = "processing";
            await _cosmosService.UpdateMetadataAsync(metadata);

            // Download document from blob storage
            status.Progress = 10;
            status.CurrentStep = "Downloading document";
            
            using var documentStream = await _blobService.DownloadDocumentAsync(blobName);
            
            // Parse document
            status.Progress = 30;
            status.CurrentStep = "Parsing document structure";
            
            var documentContent = await ParseDocumentAsync(documentStream, metadata.DocId);
            
            // Store in Cosmos DB
            status.Progress = 80;
            status.CurrentStep = "Storing in database";
            
            await _cosmosService.CreateContentAsync(documentContent);
            
            // Update metadata with statistics and status
            status.Progress = 95;
            status.CurrentStep = "Finalizing";
            
            metadata.Status = "processed";
            metadata.ProcessedDate = DateTime.UtcNow;
            metadata.Statistics = new DocumentStatistics
            {
                TotalSections = documentContent.Sections.Count,
                TotalTocItems = CountTocItems(documentContent.Toc),
                TotalTables = documentContent.Tables.Count,
                TotalFormulas = documentContent.Formulas.Count,
                TotalDefinitions = documentContent.Definitions.Terms.Count
            };
            
            await _cosmosService.UpdateMetadataAsync(metadata);

            status.Progress = 100;
            status.Status = "completed";
            status.CurrentStep = "Completed";
            status.Message = "Document processed successfully";
        }
        catch (Exception ex)
        {
            status.Status = "failed";
            status.Message = $"Processing failed: {ex.Message}";
            
            // Update metadata status to failed
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata != null)
            {
                metadata.Status = "failed";
                metadata.ErrorMessage = ex.Message;
                await _cosmosService.UpdateMetadataAsync(metadata);
            }
        }

        return status;
    }

    public async Task<DocumentContent> ParseDocumentAsync(Stream documentStream, string docId)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        // Parse the nested JSON structure using wrapper class
        var rawWrapper = await JsonSerializer.DeserializeAsync<RawDocumentWrapper>(documentStream, options);
        
        if (rawWrapper == null)
        {
            throw new Exception("Failed to parse document JSON");
        }

        // Map wrapper to DocumentContent
        var rawDocument = new DocumentContent
        {
            Id = docId,
            DocId = docId,
            Type = "DocumentContent",
            Toc = rawWrapper.Toc?.Toc ?? new List<TocItem>(),
            Sections = rawWrapper.Sections?.Sections ?? new List<Section>(),
            Tables = rawWrapper.Tables?.Tables ?? new List<Table>(),
            Formulas = MapRawFormulas(rawWrapper.Formulas?.Formulas),
            Definitions = new DefinitionsSection
            {
                DefinitionsSectionId = rawWrapper.Definitions?.Definitions?.DefinitionsSectionId ?? string.Empty,
                Terms = MapDefinitionTerms(rawWrapper.Definitions?.Definitions?.Terms)
            }
        };

        // Enrich tables: copy PdfPage to PageNumber if PageNumber is 0
        foreach (var table in rawDocument.Tables)
        {
            if (table.PageNumber == 0 && table.PdfPage > 0)
                table.PageNumber = table.PdfPage;
        }

        // Build TOC hierarchy
        rawDocument.Toc = BuildTocHierarchy(rawDocument.Toc);

        // Validate and enrich sections
        foreach (var section in rawDocument.Sections)
        {
            if (string.IsNullOrEmpty(section.SectionPath) && !string.IsNullOrEmpty(section.ParentSectionId))
            {
                section.SectionPath = BuildSectionPath(rawDocument.Sections, section);
            }
        }

        return rawDocument;
    }

    private List<Formula> MapRawFormulas(List<RawFormula>? rawFormulas)
    {
        if (rawFormulas == null || rawFormulas.Count == 0)
        {
            return new List<Formula>();
        }

        return rawFormulas.Select(raw => new Formula
        {
            FormulaId = raw.FormulaId,
            Title = raw.Title ?? string.Empty,
            Expression = raw.FormulaText,
            FormulaText = raw.FormulaText,
            Description = raw.Context,
            Context = raw.Context,
            SectionId = raw.SectionId,
            PageNumber = raw.PdfPage,
            Variables = raw.Variables.Select(v => new FormulaVariable
            {
                Name = v.Variable,
                Variable = v.Variable,
                Description = v.Description,
                Type = "Number"
            }).ToList()
        }).ToList();
    }

    private List<TocItem> BuildTocHierarchy(List<TocItem> flatTocItems)
    {
        var tocDict = flatTocItems.ToDictionary(t => t.TocId);
        var rootItems = new List<TocItem>();

        foreach (var item in flatTocItems.OrderBy(t => t.Order))
        {
            if (item.Level == 1)
            {
                rootItems.Add(item);
            }
            else
            {
                // Find parent and add as child
                var parentItem = flatTocItems
                    .Where(t => t.Level == item.Level - 1 && t.Order < item.Order)
                    .OrderByDescending(t => t.Order)
                    .FirstOrDefault();

                if (parentItem != null)
                {
                    parentItem.Children.Add(item);
                }
            }
        }

        return rootItems;
    }

    private string BuildSectionPath(List<Section> allSections, Section currentSection)
    {
        var path = new List<string> { currentSection.Title };
        var parentId = currentSection.ParentSectionId;

        while (!string.IsNullOrEmpty(parentId))
        {
            var parent = allSections.FirstOrDefault(s => s.SectionId == parentId);
            if (parent == null) break;
            
            path.Insert(0, parent.Title);
            parentId = parent.ParentSectionId;
        }

        return string.Join(" → ", path);
    }

    private int CountTocItems(List<TocItem> tocItems)
    {
        int count = tocItems.Count;
        foreach (var item in tocItems)
        {
            count += CountTocItems(item.Children);
        }
        return count;
    }

    private List<DefinitionTerm> MapDefinitionTerms(List<RawDefinitionTerm>? rawTerms)
    {
        if (rawTerms == null || rawTerms.Count == 0)
        {
            return new List<DefinitionTerm>();
        }

        return rawTerms.Select(raw => new DefinitionTerm
        {
            Term = raw.Term,
            Normalized = NormalizeTermName(raw.Term),
            Definition = raw.DefinitionText,
            SectionId = raw.TermId,
            Aliases = raw.Aliases,
            Category = DetermineCategory(raw.Term, raw.DefinitionText),
            IntentHint = "definition_lookup"
        }).ToList();
    }

    private string NormalizeTermName(string term)
    {
        return term.ToLowerInvariant()
            .Replace(" ", "_")
            .Replace("(", "")
            .Replace(")", "")
            .Replace("/", "_")
            .Replace("-", "_");
    }

    private string DetermineCategory(string term, string definition)
    {
        var lowerTerm = term.ToLowerInvariant();
        var lowerDef = definition.ToLowerInvariant();

        if (lowerDef.Contains("medical") || lowerDef.Contains("diagnosis") || 
            lowerDef.Contains("doctor") || lowerDef.Contains("practitioner") ||
            lowerDef.Contains("disease") || lowerDef.Contains("injury") ||
            lowerDef.Contains("surgery") || lowerDef.Contains("treatment"))
        {
            return "Medical";
        }
        if (lowerDef.Contains("premium") || lowerDef.Contains("benefit") ||
            lowerDef.Contains("payment") || lowerDef.Contains("sum insured") ||
            lowerDef.Contains("monthly") || lowerDef.Contains("annual"))
        {
            return "Financial";
        }
        if (lowerDef.Contains("policy") || lowerDef.Contains("cover") ||
            lowerDef.Contains("insured") || lowerDef.Contains("owner"))
        {
            return "Policy Terms";
        }
        if (lowerDef.Contains("disability") || lowerDef.Contains("disabled") ||
            lowerDef.Contains("incapacity") || lowerDef.Contains("unable"))
        {
            return "Disability";
        }
        return "General";
    }
}
