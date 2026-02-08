using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using PolicyAgent.Functions.Models;
using PolicyAgent.Functions.Services;

namespace PolicyAgent.Functions;

public class DocumentFunctions
{
    private readonly ILogger _logger;
    private readonly IBlobStorageService _blobService;
    private readonly ICosmosDbService _cosmosService;
    private readonly IDocumentProcessingService _processingService;

    public DocumentFunctions(
        ILoggerFactory loggerFactory,
        IBlobStorageService blobService,
        ICosmosDbService cosmosService,
        IDocumentProcessingService processingService)
    {
        _logger = loggerFactory.CreateLogger<DocumentFunctions>();
        _blobService = blobService;
        _cosmosService = cosmosService;
        _processingService = processingService;
    }

    [Function("UploadDocument")]
    public async Task<HttpResponseData> UploadDocument(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "documents/upload")] HttpRequestData req)
    {
        _logger.LogInformation("Processing upload request");

        try
        {
            // Get content type to determine if multipart/form-data or raw JSON
            var contentType = req.Headers.TryGetValues("Content-Type", out var values) 
                ? values.FirstOrDefault() ?? "" 
                : "";

            byte[] jsonBytes;
            string originalFileName = "document.json";
            UploadDocumentRequest? uploadMetadata = null;

            if (contentType.Contains("multipart/form-data"))
            {
                // Parse multipart form data
                _logger.LogInformation("Parsing multipart/form-data");
                var parsed = await ParseMultipartFormDataWithMetadata(req);
                jsonBytes = parsed.FileContent;
                originalFileName = parsed.FileName;
                uploadMetadata = parsed.Metadata;
            }
            else
            {
                // Assume raw JSON in body
                _logger.LogInformation("Parsing raw JSON body");
                using var ms = new MemoryStream();
                await req.Body.CopyToAsync(ms);
                jsonBytes = ms.ToArray();
            }

            if (jsonBytes.Length == 0)
            {
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, "No file uploaded");
            }

            _logger.LogInformation("File size: {Size} bytes, original name: {Name}", jsonBytes.Length, originalFileName);

            using var stream = new MemoryStream(jsonBytes);
            
            // Generate unique ID
            var documentId = $"doc-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 6)}";
            var fileName2 = $"{documentId}.json";

            // Upload to blob storage
            stream.Position = 0;
            var blobName = await _blobService.UploadDocumentAsync(stream, fileName2);
            var storageUrl = await _blobService.GetBlobUrlAsync(blobName);

            // Quick parse to get docId and title
            stream.Position = 0;
            var quickParse = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(stream);
            var docId = quickParse?.ContainsKey("docId") == true 
                ? quickParse["docId"].GetString() ?? documentId 
                : documentId;

            // Create metadata entry
            var metadata = new DocumentMetadata
            {
                Id = documentId,
                DocId = docId,
                Status = "uploaded",
                DocumentType = "PolicyDocument",
                Title = uploadMetadata?.Title ?? "Policy Document",
                Issuer = "AIA",
                Version = "1.0",
                StorageUrl = storageUrl,
                UploadedBy = "system",
                UploadedDate = DateTime.UtcNow,
                FileSize = stream.Length,
                ContractName = uploadMetadata?.ContractName,
                Description = uploadMetadata?.Description,
                LineOfBusiness = uploadMetadata?.LineOfBusiness,
                BusinessUnit = uploadMetadata?.BusinessUnit,
                L400Codes = uploadMetadata?.L400Codes ?? new List<string>(),
                CustomCodes = uploadMetadata?.CustomCodes ?? new List<string>(),
                FundNames = uploadMetadata?.FundNames ?? new List<string>(),
                PolicyReplacementDate = uploadMetadata?.PolicyReplacementDate
            };

            // Debug log the metadata
            var metadataJson = JsonSerializer.Serialize(metadata);
            _logger.LogInformation("Creating metadata: {MetadataJson}", metadataJson);

            await _cosmosService.CreateMetadataAsync(metadata);

            // Return response
            var response = req.CreateResponse(HttpStatusCode.OK);
            var uploadResponse = new UploadResponse
            {
                DocumentId = documentId,
                Status = "uploaded",
                StorageUrl = storageUrl,
                Message = "Document uploaded successfully. Click 'Process' to parse the document."
            };

            await response.WriteAsJsonAsync(uploadResponse);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading document");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Upload failed", ex.Message);
        }
    }

    [Function("GetDocuments")]
    public async Task<HttpResponseData> GetDocuments(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents")] HttpRequestData req)
    {
        _logger.LogInformation("Getting documents list");

        try
        {
            // Get query parameters
            var query = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
            var status = query["status"];

            var documents = await _cosmosService.GetAllMetadataAsync(status);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(documents);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting documents");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve documents", ex.Message);
        }
    }

    [Function("GetDocumentMetadata")]
    public async Task<HttpResponseData> GetDocumentMetadata(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/metadata")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Getting metadata for document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(metadata);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting metadata for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve metadata", ex.Message);
        }
    }

    [Function("ProcessDocument")]
    public async Task<HttpResponseData> ProcessDocument(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "documents/{documentId}/process")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Processing document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            if (metadata.Status != "uploaded" && metadata.Status != "processed")
            {
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, 
                    $"Document cannot be processed. Current status: {metadata.Status}");
            }

            // Extract blob name from storage URL
            var uri = new Uri(metadata.StorageUrl);
            var blobName = uri.Segments[^1];

            // Process synchronously (for local dev, in production use Durable Functions or Queue)
            _logger.LogInformation($"Starting synchronous processing for document {documentId}, blob: {blobName}");
            
            try
            {
                var result = await _processingService.ProcessDocumentAsync(documentId, blobName);
                
                var response = req.CreateResponse(HttpStatusCode.OK);
                await response.WriteAsJsonAsync(result);
                return response;
            }
            catch (Exception procEx)
            {
                _logger.LogError(procEx, $"Processing failed for document {documentId}");
                return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, 
                    "Processing failed", procEx.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error processing document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to start processing", ex.Message);
        }
    }

    [Function("GetProcessingStatus")]
    public async Task<HttpResponseData> GetProcessingStatus(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/process-status")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Getting processing status for document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            var status = new ProcessingStatus
            {
                DocumentId = documentId,
                Status = metadata.Status,
                Progress = metadata.Status == "processed" ? 100 : (metadata.Status == "processing" ? 50 : 0),
                CurrentStep = metadata.Status == "processed" ? "Completed" : metadata.Status,
                Message = metadata.Status == "failed" ? metadata.ErrorMessage ?? "Processing failed" : "OK"
            };

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(status);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting processing status for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to get status", ex.Message);
        }
    }

    [Function("GetDocument")]
    public async Task<HttpResponseData> GetDocument(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Getting full document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            if (metadata.Status != "processed")
            {
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, 
                    $"Document not yet processed. Status: {metadata.Status}");
            }

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document content not found");
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(content);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve document", ex.Message);
        }
    }

    [Function("DeleteDocument")]
    public async Task<HttpResponseData> DeleteDocument(
        [HttpTrigger(AuthorizationLevel.Function, "delete", Route = "documents/{documentId}")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Deleting document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            // Delete from blob storage
            var uri = new Uri(metadata.StorageUrl);
            var blobName = uri.Segments[^1];
            await _blobService.DeleteDocumentAsync(blobName);

            // Delete content if processed
            if (metadata.Status == "processed")
            {
                await _cosmosService.DeleteContentAsync(metadata.DocId);
            }

            // Delete metadata
            await _cosmosService.DeleteMetadataAsync(documentId);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteStringAsync("{\"message\": \"Document deleted successfully\"}");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error deleting document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to delete document", ex.Message);
        }
    }

    [Function("GetTOC")]
    public async Task<HttpResponseData> GetTOC(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/toc")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(content.Toc);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting TOC for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve TOC", ex.Message);
        }
    }

    [Function("GetSections")]
    public async Task<HttpResponseData> GetSections(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/sections")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var query = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
            var level = query["level"];
            var parentId = query["parentId"];

            var sections = content.Sections.AsEnumerable();
            
            if (!string.IsNullOrEmpty(level) && int.TryParse(level, out var levelValue))
                sections = sections.Where(s => s.Level == levelValue);
            
            if (!string.IsNullOrEmpty(parentId))
                sections = sections.Where(s => s.ParentSectionId == parentId);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(sections.ToList());
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting sections for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve sections", ex.Message);
        }
    }

    [Function("GetSection")]
    public async Task<HttpResponseData> GetSection(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/sections/{sectionId}")] HttpRequestData req,
        string documentId,
        string sectionId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var section = await _cosmosService.GetSectionAsync(metadata.DocId, sectionId);
            if (section == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Section not found");

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(section);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting section {sectionId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve section", ex.Message);
        }
    }

    [Function("UpdateSection")]
    public async Task<HttpResponseData> UpdateSection(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "documents/{documentId}/sections/{sectionId}")] HttpRequestData req,
        string documentId,
        string sectionId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var updatedSection = await req.ReadFromJsonAsync<Section>();
            if (updatedSection == null)
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, "Invalid section data");

            updatedSection.SectionId = sectionId;
            await _cosmosService.UpdateSectionAsync(metadata.DocId, updatedSection);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(updatedSection);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating section {sectionId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to update section", ex.Message);
        }
    }

    [Function("GetTables")]
    public async Task<HttpResponseData> GetTables(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/tables")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(content.Tables);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting tables for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve tables", ex.Message);
        }
    }

    [Function("UpdateTable")]
    public async Task<HttpResponseData> UpdateTable(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "documents/{documentId}/tables/{tableId}")] HttpRequestData req,
        string documentId,
        string tableId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var updatedTable = await req.ReadFromJsonAsync<Table>();
            if (updatedTable == null)
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, "Invalid table data");

            updatedTable.TableId = tableId;
            await _cosmosService.UpdateTableAsync(metadata.DocId, updatedTable);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(updatedTable);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating table {tableId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to update table", ex.Message);
        }
    }

    [Function("GetFormulas")]
    public async Task<HttpResponseData> GetFormulas(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/formulas")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(content.Formulas);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting formulas for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve formulas", ex.Message);
        }
    }

    [Function("GetDefinitions")]
    public async Task<HttpResponseData> GetDefinitions(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/definitions")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(content.Definitions.Terms);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting definitions for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to retrieve definitions", ex.Message);
        }
    }

    [Function("UpdateDefinitions")]
    public async Task<HttpResponseData> UpdateDefinitions(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "documents/{documentId}/definitions")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Updating definitions for document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var updatedTerms = await req.ReadFromJsonAsync<List<DefinitionTerm>>();
            if (updatedTerms == null)
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, "Invalid definitions data");

            content.Definitions.Terms = updatedTerms;
            await _cosmosService.UpdateDefinitionsAsync(metadata.DocId, content.Definitions);

            // Update statistics
            metadata.Statistics.TotalDefinitions = updatedTerms.Count;
            await _cosmosService.UpdateMetadataAsync(metadata);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(updatedTerms);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating definitions for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to update definitions", ex.Message);
        }
    }

    [Function("SearchDocument")]
    public async Task<HttpResponseData> SearchDocument(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "documents/{documentId}/search")] HttpRequestData req,
        string documentId)
    {
        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");

            var content = await _cosmosService.GetContentAsync(metadata.DocId);
            if (content == null)
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Content not found");

            var query = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
            var searchQuery = query["q"]?.ToLower() ?? "";
            var searchType = query["type"]?.Split(',') ?? new[] { "section", "definition", "table", "formula" };

            var results = new Dictionary<string, object>();

            if (searchType.Contains("section"))
            {
                var matchingSections = content.Sections
                    .Where(s => s.Title.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                               s.Keywords.Any(k => k.Contains(searchQuery, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                results["sections"] = matchingSections;
            }

            if (searchType.Contains("definition"))
            {
                var matchingDefinitions = content.Definitions.Terms
                    .Where(d => d.Term.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                               d.Definition.Contains(searchQuery, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                results["definitions"] = matchingDefinitions;
            }

            if (searchType.Contains("table"))
            {
                var matchingTables = content.Tables
                    .Where(t => t.Title.Contains(searchQuery, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                results["tables"] = matchingTables;
            }

            if (searchType.Contains("formula"))
            {
                var matchingFormulas = content.Formulas
                    .Where(f => f.Title.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                               f.Description.Contains(searchQuery, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                results["formulas"] = matchingFormulas;
            }

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(results);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error searching document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Search failed", ex.Message);
        }
    }

    [Function("UpdateDocumentMetadata")]
    public async Task<HttpResponseData> UpdateDocumentMetadata(
        [HttpTrigger(AuthorizationLevel.Function, "put", Route = "documents/{documentId}/metadata")] HttpRequestData req,
        string documentId)
    {
        _logger.LogInformation($"Updating metadata for document {documentId}");

        try
        {
            var metadata = await _cosmosService.GetMetadataAsync(documentId);
            if (metadata == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.NotFound, "Document not found");
            }

            var updates = await req.ReadFromJsonAsync<UploadDocumentRequest>();
            if (updates == null)
            {
                return await CreateErrorResponse(req, HttpStatusCode.BadRequest, "Invalid metadata");
            }

            // Apply updates
            if (!string.IsNullOrEmpty(updates.Title)) metadata.Title = updates.Title;
            if (!string.IsNullOrEmpty(updates.ContractName)) metadata.ContractName = updates.ContractName;
            if (!string.IsNullOrEmpty(updates.Description)) metadata.Description = updates.Description;
            if (!string.IsNullOrEmpty(updates.LineOfBusiness)) metadata.LineOfBusiness = updates.LineOfBusiness;
            if (!string.IsNullOrEmpty(updates.BusinessUnit)) metadata.BusinessUnit = updates.BusinessUnit;
            if (updates.L400Codes != null) metadata.L400Codes = updates.L400Codes;
            if (updates.CustomCodes != null) metadata.CustomCodes = updates.CustomCodes;
            if (updates.FundNames != null) metadata.FundNames = updates.FundNames;
            if (!string.IsNullOrEmpty(updates.PolicyReplacementDate)) metadata.PolicyReplacementDate = updates.PolicyReplacementDate;

            await _cosmosService.UpdateMetadataAsync(metadata);

            var response = req.CreateResponse(HttpStatusCode.OK);
            await response.WriteAsJsonAsync(metadata);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating metadata for document {documentId}");
            return await CreateErrorResponse(req, HttpStatusCode.InternalServerError, "Failed to update metadata", ex.Message);
        }
    }

    /// <summary>
    /// Parse multipart/form-data to extract file content and metadata fields
    /// </summary>
    private async Task<MultipartParseResult> ParseMultipartFormDataWithMetadata(HttpRequestData req)
    {
        using var ms = new MemoryStream();
        await req.Body.CopyToAsync(ms);
        var bodyBytes = ms.ToArray();
        var bodyString = Encoding.UTF8.GetString(bodyBytes);

        // Get boundary from content-type header
        var contentType = req.Headers.TryGetValues("Content-Type", out var values) 
            ? values.FirstOrDefault() ?? "" 
            : "";
        
        var boundaryMatch = Regex.Match(contentType, @"boundary=""?(?<boundary>[^"";]+)""?");
        string boundary;
        if (!boundaryMatch.Success)
        {
            var firstLine = bodyString.Split('\n')[0].Trim();
            if (firstLine.StartsWith("--"))
            {
                boundary = firstLine.Substring(2).TrimEnd('\r');
            }
            else
            {
                throw new Exception("Could not find multipart boundary");
            }
        }
        else
        {
            boundary = boundaryMatch.Groups["boundary"].Value.Trim();
        }
        
        _logger.LogInformation("Multipart boundary: [{Boundary}]", boundary);

        var result = new MultipartParseResult();
        var parts = SplitMultipartParts(bodyString, bodyBytes, boundary);

        foreach (var part in parts)
        {
            if (part.IsFile)
            {
                result.FileContent = part.ContentBytes;
                result.FileName = part.FileName ?? "document.json";
            }
            else if (part.Name != null)
            {
                result.FormFields[part.Name] = part.ContentString ?? "";
            }
        }

        // Map form fields to UploadDocumentRequest
        var metadata = new UploadDocumentRequest();
        if (result.FormFields.TryGetValue("title", out var title))
            metadata.Title = title;
        if (result.FormFields.TryGetValue("contractName", out var contractName))
            metadata.ContractName = contractName;
        if (result.FormFields.TryGetValue("description", out var description))
            metadata.Description = description;
        if (result.FormFields.TryGetValue("lineOfBusiness", out var lob))
            metadata.LineOfBusiness = lob;
        if (result.FormFields.TryGetValue("businessUnit", out var bu))
            metadata.BusinessUnit = bu;
        if (result.FormFields.TryGetValue("l400Codes", out var l400))
            metadata.L400Codes = l400.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
        if (result.FormFields.TryGetValue("customCodes", out var cc))
            metadata.CustomCodes = cc.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
        if (result.FormFields.TryGetValue("fundNames", out var fn))
            metadata.FundNames = fn.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
        if (result.FormFields.TryGetValue("policyReplacementDate", out var prd))
            metadata.PolicyReplacementDate = prd;

        result.Metadata = metadata;

        _logger.LogInformation("Parsed multipart: file={FileName} ({Size} bytes), fields={FieldCount}", 
            result.FileName, result.FileContent.Length, result.FormFields.Count);

        return result;
    }

    private class MultipartParseResult
    {
        public byte[] FileContent { get; set; } = Array.Empty<byte>();
        public string FileName { get; set; } = "document.json";
        public Dictionary<string, string> FormFields { get; set; } = new();
        public UploadDocumentRequest? Metadata { get; set; }
    }

    private class MultipartPart
    {
        public string? Name { get; set; }
        public string? FileName { get; set; }
        public bool IsFile { get; set; }
        public byte[] ContentBytes { get; set; } = Array.Empty<byte>();
        public string? ContentString { get; set; }
    }

    private List<MultipartPart> SplitMultipartParts(string bodyString, byte[] bodyBytes, string boundary)
    {
        var parts = new List<MultipartPart>();
        var boundaryBytes = Encoding.UTF8.GetBytes("--" + boundary);
        var crlf = Encoding.UTF8.GetBytes("\r\n");
        var doubleCrlf = Encoding.UTF8.GetBytes("\r\n\r\n");
        var doubleLf = Encoding.UTF8.GetBytes("\n\n");

        // Find all boundary positions in byte array
        var positions = new List<int>();
        for (int i = 0; i <= bodyBytes.Length - boundaryBytes.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < boundaryBytes.Length; j++)
            {
                if (bodyBytes[i + j] != boundaryBytes[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                positions.Add(i);
            }
        }

        for (int p = 0; p < positions.Count - 1; p++)
        {
            // Part starts after boundary + CRLF
            var partStart = positions[p] + boundaryBytes.Length;
            // Skip CRLF or -- after boundary
            if (partStart + 2 <= bodyBytes.Length)
            {
                if (bodyBytes[partStart] == (byte)'-' && bodyBytes[partStart + 1] == (byte)'-')
                    continue; // This is the closing boundary
                if (bodyBytes[partStart] == (byte)'\r' && bodyBytes[partStart + 1] == (byte)'\n')
                    partStart += 2;
                else if (bodyBytes[partStart] == (byte)'\n')
                    partStart += 1;
            }

            var partEnd = positions[p + 1];
            // Remove trailing CRLF before next boundary
            if (partEnd >= 2 && bodyBytes[partEnd - 2] == (byte)'\r' && bodyBytes[partEnd - 1] == (byte)'\n')
                partEnd -= 2;
            else if (partEnd >= 1 && bodyBytes[partEnd - 1] == (byte)'\n')
                partEnd -= 1;

            if (partEnd <= partStart) continue;

            // Find header/body split (double CRLF)
            int headerEnd = -1;
            int headerEndLen = 0;
            for (int i = partStart; i <= partEnd - 4; i++)
            {
                if (bodyBytes[i] == (byte)'\r' && bodyBytes[i + 1] == (byte)'\n' && bodyBytes[i + 2] == (byte)'\r' && bodyBytes[i + 3] == (byte)'\n')
                {
                    headerEnd = i;
                    headerEndLen = 4;
                    break;
                }
            }
            if (headerEnd == -1)
            {
                for (int i = partStart; i <= partEnd - 2; i++)
                {
                    if (bodyBytes[i] == (byte)'\n' && bodyBytes[i + 1] == (byte)'\n')
                    {
                        headerEnd = i;
                        headerEndLen = 2;
                        break;
                    }
                }
            }
            if (headerEnd == -1) continue;

            var headersStr = Encoding.UTF8.GetString(bodyBytes, partStart, headerEnd - partStart);
            var contentStart = headerEnd + headerEndLen;
            var contentLength = partEnd - contentStart;

            var part = new MultipartPart();
            // Support both quoted and unquoted name/filename values
            var nameMatch = Regex.Match(headersStr, @"name=""?([^""\s;]+)""?");
            var filenameMatch = Regex.Match(headersStr, @"filename=""?([^""\s;]+)""?");

            if (nameMatch.Success)
                part.Name = nameMatch.Groups[1].Value;
            if (filenameMatch.Success)
            {
                part.FileName = filenameMatch.Groups[1].Value;
                part.IsFile = true;
            }

            if (contentLength > 0)
            {
                if (part.IsFile)
                {
                    part.ContentBytes = new byte[contentLength];
                    Array.Copy(bodyBytes, contentStart, part.ContentBytes, 0, contentLength);
                }
                else
                {
                    part.ContentString = Encoding.UTF8.GetString(bodyBytes, contentStart, contentLength).Trim();
                }
            }

            parts.Add(part);
        }

        return parts;
    }

    /// <summary>
    /// Parse multipart/form-data to extract file content (legacy compatibility)
    /// </summary>
    private async Task<(byte[] Content, string FileName)> ParseMultipartFormData(HttpRequestData req)
    {
        using var ms = new MemoryStream();
        await req.Body.CopyToAsync(ms);
        var bodyBytes = ms.ToArray();
        var bodyString = Encoding.UTF8.GetString(bodyBytes);

        // Get boundary from content-type header
        var contentType = req.Headers.TryGetValues("Content-Type", out var values) 
            ? values.FirstOrDefault() ?? "" 
            : "";
        
        var boundaryMatch = Regex.Match(contentType, @"boundary=(?<boundary>.+?)($|;)");
        if (!boundaryMatch.Success)
        {
            _logger.LogWarning("No boundary found in content-type: {ContentType}", contentType);
            // Try to extract from body
            var firstLine = bodyString.Split('\n')[0].Trim();
            if (firstLine.StartsWith("--"))
            {
                var boundary = firstLine.Substring(2);
                return ExtractFileFromMultipart(bodyBytes, boundary);
            }
            throw new Exception("Could not find multipart boundary");
        }

        return ExtractFileFromMultipart(bodyBytes, boundaryMatch.Groups["boundary"].Value);
    }

    private (byte[] Content, string FileName) ExtractFileFromMultipart(byte[] bodyBytes, string boundary)
    {
        var bodyString = Encoding.UTF8.GetString(bodyBytes);
        
        // Find filename
        var filenameMatch = Regex.Match(bodyString, @"filename=""?([^""\r\n]+)""?");
        var fileName = filenameMatch.Success ? filenameMatch.Groups[1].Value : "upload.json";

        // Find the content part (after \r\n\r\n after the header)
        var headerEndPattern = "\r\n\r\n";
        var headerEndIndex = bodyString.IndexOf(headerEndPattern);
        if (headerEndIndex == -1)
        {
            headerEndPattern = "\n\n";
            headerEndIndex = bodyString.IndexOf(headerEndPattern);
        }
        
        if (headerEndIndex == -1)
        {
            throw new Exception("Could not find end of multipart headers");
        }

        var contentStart = headerEndIndex + headerEndPattern.Length;
        
        // Find the ending boundary - look for newline + -- + boundary
        var endBoundaryPattern1 = "\r\n--" + boundary;
        var endBoundaryPattern2 = "\n--" + boundary;
        
        var contentEnd = bodyString.IndexOf(endBoundaryPattern1, contentStart);
        if (contentEnd == -1)
        {
            contentEnd = bodyString.IndexOf(endBoundaryPattern2, contentStart);
        }
        
        if (contentEnd == -1 || contentEnd <= contentStart)
        {
            throw new Exception("Could not find end boundary");
        }

        // Extract content bytes
        var contentLength = contentEnd - contentStart;
        var content = new byte[contentLength];
        Array.Copy(bodyBytes, contentStart, content, 0, contentLength);

        _logger.LogInformation("Extracted file: {FileName}, size: {Size} bytes, contentStart: {Start}, contentEnd: {End}", 
            fileName, content.Length, contentStart, contentEnd);
        return (content, fileName);
    }

    private async Task<HttpResponseData> CreateErrorResponse(
        HttpRequestData req, 
        HttpStatusCode statusCode, 
        string error, 
        string? details = null)
    {
        var response = req.CreateResponse(statusCode);
        var errorResponse = new ErrorResponse
        {
            Error = error,
            Message = error,
            Details = details
        };
        await response.WriteAsJsonAsync(errorResponse);
        return response;
    }
}
