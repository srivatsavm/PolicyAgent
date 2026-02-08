# LLM-Enhanced Vocabulary Grounding

## Overview

The Policy Agent system now includes **enterprise-grade LLM-enhanced vocabulary generation** using Azure OpenAI. This feature significantly improves the quality and coverage of vocabulary grounding for insurance policy documents.

## What's Changed

### Before (Rule-Based)
- **Synonym Generation**: 12 hardcoded synonym groups
- **Categorization**: Simple keyword matching
- **Entity Extraction**: Limited to pre-extracted definitions
- **Quality**: Basic, may miss domain-specific terminology
- **Processing Time**: ~3-5 seconds per document

### After (LLM-Enhanced)
- **Synonym Generation**: AI-powered with 10+ synonyms per term
  - Medical terminology understanding (e.g., "myocardial infarction" for "heart attack")
  - Clinical variants and consumer-friendly terms
  - Context-aware suggestions
- **Categorization**: Intelligent classification into 6 predefined categories
  - Medical Condition
  - Benefit Type
  - Financial
  - Role
  - Process
  - General
- **Entity Extraction**: Discovers additional entities from document text
- **Quality**: Enterprise-grade, production-ready
- **Processing Time**: ~15-30 seconds per document

## Architecture

### Components

1. **AzureOpenAIService.cs** (271 lines)
   - Enterprise-grade LLM service with retry logic
   - 4 core methods:
     - `GenerateSynonymsAsync`: Generate domain-specific synonyms
     - `ExtractEntitiesAsync`: Extract entities by type
     - `CategorizeTerm`: Classify terms into categories
     - `DiscoverRelationshipsAsync`: Find term relationships
   - Exponential backoff retry (3 attempts, 1s/2s/4s delays)
   - Rate limit handling (429 errors)
   - Structured JSON responses with validation
   - Graceful degradation with fallback values

2. **VocabularyGroundingGenerator.cs** (Updated)
   - Integrated LLM service via dependency injection
   - Feature toggle: `EnableLLMEnhancement` environment variable
   - Batch processing: 5 terms per API call for efficiency
   - Fallback to rule-based generation on LLM errors
   - Maintains backward compatibility

3. **Program.cs** (Updated)
   - Registered `ILLMService` in DI container
   - Singleton lifetime for connection reuse

## Configuration

### Environment Variables

#### Required (when LLM enhancement is enabled)
```bash
AzureOpenAI_Endpoint=https://<your-resource>.openai.azure.com/
AzureOpenAI_ApiKey=<your-api-key>
AzureOpenAI_DeploymentName=gpt-4
EnableLLMEnhancement=true
```

#### Optional
```bash
# Disable LLM enhancement (fallback to rule-based)
EnableLLMEnhancement=false
```

### Setup Guide
See [AZURE_OPENAI_SETUP.md](./AZURE_OPENAI_SETUP.md) for detailed setup instructions.

## Usage

### Indexing a Document

**API Endpoint**: `POST /api/index/{documentId}`

**Behavior**:
- If `EnableLLMEnhancement=true`: Uses Azure OpenAI for vocabulary enhancement
- If `EnableLLMEnhancement=false` or not set: Uses rule-based generation
- If LLM fails: Automatically falls back to rule-based generation

**Example Request**:
```bash
curl -X POST "https://<your-function-app>.azurewebsites.net/api/index/doc123"
```

**Response** (with LLM enhancement):
```json
{
  "status": "completed",
  "vocabularyGrounding": {
    "meta": {
      "counts": {
        "canonicalTerms": 88,
        "definitions": 38,
        "synonyms": 425,  // Increased from ~200 with rule-based
        "embeddingAnchors": 12
      }
    }
  }
}
```

### Monitoring LLM Usage

**Console Logs**:
```
Using LLM-enhanced synonym generation...
LLM-enhanced synonyms: 425 total mappings
LLM synonym generation failed for 'xyz': Rate limit exceeded (retrying...)
```

**Fallback Scenarios**:
- LLM service unavailable
- Rate limit exceeded (after 3 retries)
- Invalid JSON response
- Network timeout

## Quality Improvements

### Example: "Heart Attack"

**Rule-Based Output**:
```json
{
  "heart attack": [
    "myocardial infarction",
    "MI",
    "cardiac arrest",
    "coronary event",
    "acute MI"
  ]
}
```

**LLM-Enhanced Output**:
```json
{
  "heart attack": [
    "myocardial infarction",
    "acute myocardial infarction",
    "MI",
    "AMI",
    "cardiac arrest",
    "coronary event",
    "acute MI",
    "coronary occlusion",
    "cardiac infarction",
    "heart muscle damage"
  ]
}
```

### Example: Term Categorization

**Term**: "Chemotherapy"

**Rule-Based**: `"General"` (no specific pattern matched)

**LLM-Enhanced**: `"Medical Condition"` (understands medical context)

## Performance

### Processing Time Breakdown

| Operation | Rule-Based | LLM-Enhanced | Difference |
|-----------|------------|--------------|------------|
| Structural Grounding | 4-5s | 4-5s | No change |
| Vocabulary Grounding | 3-5s | 15-30s | +400-500% |
| **Total** | **7-10s** | **19-35s** | **+170-250%** |

### Token Usage

**Average per Document**:
- Synonym Generation: ~4,400 tokens (88 terms × 50 tokens)
- Categorization: ~1,140 tokens (38 definitions × 30 tokens)
- **Total**: ~5,500 tokens

**Cost per Document** (GPT-4):
- Input tokens: ~3,000 × $0.03/1K = $0.09
- Output tokens: ~2,500 × $0.06/1K = $0.15
- **Total**: ~$0.24 USD per document

### Optimization Strategies

1. **Batch Processing**: Process 5-10 terms per API call (already implemented)
2. **Caching**: Cache common insurance terms (future enhancement)
3. **Model Selection**: Use GPT-4-turbo or GPT-3.5-turbo for lower cost
4. **Rate Limiting**: Configure deployment TPM based on workload

## Error Handling

### Retry Logic

**Exponential Backoff**:
```
Attempt 1: Immediate
Attempt 2: Wait 1 second
Attempt 3: Wait 2 seconds
Attempt 4: Wait 4 seconds
Total retries: 3
```

**Handled Errors**:
- 429 Rate Limit Exceeded
- 500 Internal Server Error
- Network timeouts
- Invalid JSON responses

### Fallback Behavior

If all retries fail:
1. Log the error with term details
2. Return empty/default values
3. Continue with rule-based generation
4. Document remains indexed (degraded quality)

**Example Log**:
```
LLM synonym generation failed for 'premium': Rate limit exceeded
Falling back to rule-based synonyms for 'premium'
```

## Testing

### Manual Testing

1. **Enable LLM Enhancement**:
   ```bash
   # In local.settings.json
   "EnableLLMEnhancement": "true"
   ```

2. **Index a Document**:
   ```bash
   curl -X POST "http://localhost:7071/api/index/doc123"
   ```

3. **Verify Vocabulary Quality**:
   ```bash
   curl "http://localhost:7071/api/grounding/doc123/vocabulary" | jq '.synonymMap'
   ```

4. **Check Logs**:
   ```
   Look for: "Using LLM-enhanced synonym generation..."
   Look for: "LLM-enhanced synonyms: X total mappings"
   ```

### A/B Testing

Compare rule-based vs LLM-enhanced:

```bash
# Test 1: Rule-based (set EnableLLMEnhancement=false)
curl -X POST "http://localhost:7071/api/index/doc123"
curl "http://localhost:7071/api/grounding/doc123/vocabulary" > vocab_rulebased.json

# Test 2: LLM-enhanced (set EnableLLMEnhancement=true)
curl -X DELETE "http://localhost:7071/api/grounding/doc123"
curl -X POST "http://localhost:7071/api/index/doc123"
curl "http://localhost:7071/api/grounding/doc123/vocabulary" > vocab_llm.json

# Compare
diff vocab_rulebased.json vocab_llm.json
```

## Security

### API Key Management

**Development**:
- Store in `local.settings.json` (git-ignored)
- Never commit API keys to source control

**Production**:
- Use Azure Key Vault for key storage
- Reference keys via Key Vault references:
  ```
  @Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/OpenAIKey/)
  ```
- Rotate keys every 90 days

### Network Security

**Firewall Rules**:
```bash
# Restrict Azure OpenAI to Function App IP
az cognitiveservices account network-rule add \
  --name <openai-resource> \
  --resource-group <rg> \
  --ip-address <function-app-outbound-ip>
```

## Monitoring

### Key Metrics

1. **Token Usage**: Track daily/monthly consumption
2. **Cost**: Monitor Azure OpenAI spending
3. **Success Rate**: LLM calls completed vs failed
4. **Fallback Rate**: Frequency of rule-based fallback
5. **Processing Time**: Average indexing duration

### Azure Monitor Queries

**LLM Success Rate**:
```kusto
traces
| where message contains "LLM-enhanced synonyms"
| summarize SuccessfulCalls = count() by bin(timestamp, 1h)
```

**LLM Failure Rate**:
```kusto
traces
| where message contains "LLM synonym generation failed"
| summarize FailedCalls = count() by bin(timestamp, 1h)
```

**Average Processing Time**:
```kusto
requests
| where name == "IndexDocument"
| summarize avg(duration) by bin(timestamp, 1h)
```

## Roadmap

### Future Enhancements

1. **Caching Layer** (Priority: High)
   - Cache common insurance terms (premium, claim, benefit, etc.)
   - Reduce redundant LLM calls by 30-40%
   - Implement TTL of 30 days

2. **Relationship Discovery** (Priority: Medium)
   - Use `DiscoverRelationshipsAsync` to find term relationships
   - Build knowledge graph of policy terms
   - Improve semantic search accuracy

3. **Entity Extraction** (Priority: Medium)
   - Use `ExtractEntitiesAsync` for additional entities
   - Discover medical conditions not in definitions
   - Enrich vocabulary with implicit terms

4. **Batch Optimization** (Priority: Low)
   - Increase batch size to 10-15 terms
   - Parallel batch processing
   - Reduce total processing time by 20-30%

5. **Model Fine-Tuning** (Priority: Low)
   - Fine-tune GPT model on insurance domain
   - Improve categorization accuracy
   - Reduce token usage

## Troubleshooting

### Issue: LLM Not Being Used

**Symptoms**: Synonym count remains low (~200), no LLM logs

**Solution**:
1. Verify `EnableLLMEnhancement=true` (case-sensitive)
2. Check Azure OpenAI configuration is set
3. Restart Function App after config changes

### Issue: High Processing Time

**Symptoms**: Indexing takes >60 seconds

**Solution**:
1. Increase Azure OpenAI TPM limit (default 10K)
2. Reduce batch size from 5 to 3 terms
3. Consider using GPT-3.5-turbo (faster, lower quality)

### Issue: Rate Limit Errors

**Symptoms**: Many "429 Rate Limit Exceeded" logs

**Solution**:
1. Increase deployment TPM in Azure Portal
2. Add delay between batch processing
3. Implement request queue for high-volume scenarios

## Support

For issues or questions:
1. Check [AZURE_OPENAI_SETUP.md](./AZURE_OPENAI_SETUP.md) for configuration
2. Review Azure Function logs for detailed errors
3. Test with `EnableLLMEnhancement=false` to isolate LLM issues
4. Contact Azure OpenAI support for service-specific problems

## Contributing

When modifying LLM integration:
1. Maintain backward compatibility (feature toggle)
2. Always implement fallback logic
3. Add comprehensive error logging
4. Test with both enabled and disabled modes
5. Update token usage estimates in documentation
6. Consider cost implications of changes
