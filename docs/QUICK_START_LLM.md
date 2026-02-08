# Quick Start: LLM-Enhanced Vocabulary

## TL;DR
Enable AI-powered vocabulary generation by setting one environment variable.

## Enable LLM Enhancement

### Local Development
Edit `backend/local.settings.json`:
```json
{
  "Values": {
    "EnableLLMEnhancement": "true",
    "AzureOpenAI_Endpoint": "https://YOUR-RESOURCE.openai.azure.com/",
    "AzureOpenAI_ApiKey": "YOUR-API-KEY",
    "AzureOpenAI_DeploymentName": "gpt-4"
  }
}
```

### Azure Functions (Portal)
1. Go to your Function App
2. Settings → Configuration
3. Add these settings:
   - `EnableLLMEnhancement` = `true`
   - `AzureOpenAI_Endpoint` = `https://YOUR-RESOURCE.openai.azure.com/`
   - `AzureOpenAI_ApiKey` = `YOUR-API-KEY`
   - `AzureOpenAI_DeploymentName` = `gpt-4`
4. Click Save

### Azure Functions (CLI)
```bash
az functionapp config appsettings set \
  --name YOUR-FUNCTION-APP \
  --resource-group YOUR-RG \
  --settings \
    "EnableLLMEnhancement=true" \
    "AzureOpenAI_Endpoint=https://YOUR-RESOURCE.openai.azure.com/" \
    "AzureOpenAI_ApiKey=YOUR-API-KEY" \
    "AzureOpenAI_DeploymentName=gpt-4"
```

## Disable LLM Enhancement

### Quick Disable (No Redeployment)
```bash
# Set to false or remove the variable
az functionapp config appsettings set \
  --name YOUR-FUNCTION-APP \
  --resource-group YOUR-RG \
  --settings "EnableLLMEnhancement=false"
```

System immediately reverts to rule-based generation.

## Verify It's Working

### Check Logs
Look for this message when indexing:
```
Using LLM-enhanced synonym generation...
LLM-enhanced synonyms: 425 total mappings
```

### Check Vocabulary Quality
```bash
# Index a document
curl -X POST "http://localhost:7071/api/index/doc123"

# Get vocabulary grounding
curl "http://localhost:7071/api/grounding/doc123/vocabulary" | jq '.meta.counts'
```

**Expected Output**:
```json
{
  "synonyms": 425  // LLM-enhanced (vs ~200 for rule-based)
}
```

## What Changes?

| Feature | Rule-Based | LLM-Enhanced |
|---------|------------|--------------|
| Synonyms per term | 3-5 | 10+ |
| Medical terminology | Basic | Comprehensive |
| Processing time | 3-5s | 15-30s |
| Cost per document | $0 | ~$0.25 |
| Quality | Good | Enterprise-grade |

## Troubleshooting

### Not Working?
1. Check `EnableLLMEnhancement=true` (case-sensitive, lowercase "true")
2. Verify Azure OpenAI credentials are correct
3. Restart Function App after config changes
4. Check deployment name matches actual Azure deployment

### Too Slow?
1. Increase Azure OpenAI TPM limit (default 10K → 20K)
2. Consider GPT-3.5-turbo (faster, slightly lower quality)
3. Disable if real-time processing is critical

### Too Expensive?
1. Check token usage in logs
2. Implement caching (future enhancement)
3. Use GPT-3.5-turbo instead of GPT-4
4. Disable for low-priority documents

## Need Help?

- **Setup Guide**: [AZURE_OPENAI_SETUP.md](./AZURE_OPENAI_SETUP.md)
- **Feature Docs**: [LLM_ENHANCED_VOCABULARY.md](./LLM_ENHANCED_VOCABULARY.md)
- **Implementation**: [IMPLEMENTATION_SUMMARY.md](./IMPLEMENTATION_SUMMARY.md)
