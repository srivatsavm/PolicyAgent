# PolicyAgent API Test Script
# This script tests the backend API endpoints

$baseUrl = "http://localhost:7071/api"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "PolicyAgent API Test Script" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Function to make API calls with error handling
function Invoke-ApiCall {
    param(
        [string]$Method,
        [string]$Endpoint,
        [string]$Body = $null,
        [string]$ContentType = "application/json"
    )
    
    try {
        $uri = "$baseUrl$Endpoint"
        $params = @{
            Uri = $uri
            Method = $Method
            ContentType = $ContentType
            ErrorAction = "Stop"
        }
        
        if ($Body) {
            $params.Body = $Body
        }
        
        $response = Invoke-RestMethod @params
        return @{
            Success = $true
            Data = $response
        }
    }
    catch {
        return @{
            Success = $false
            Error = $_.Exception.Message
        }
    }
}

# Test 1: Check if API is running
Write-Host "Test 1: Check API Health (GetDocuments)" -ForegroundColor Yellow
$result = Invoke-ApiCall -Method "GET" -Endpoint "/documents"
if ($result.Success) {
    Write-Host "  ✓ API is running!" -ForegroundColor Green
    $docCount = if ($result.Data) { @($result.Data).Count } else { 0 }
    Write-Host "  Documents in database: $docCount" -ForegroundColor Gray
}
else {
    Write-Host "  ✗ API call failed: $($result.Error)" -ForegroundColor Red
    Write-Host "  Make sure the API is running with: func start" -ForegroundColor Yellow
    exit 1
}

# Test 2: Upload AIA-life-insurance-pds.json
Write-Host ""
Write-Host "Test 2: Upload AIA-life-insurance-pds.json" -ForegroundColor Yellow

$jsonFilePath = "C:\Sri\CodeDev\PolicyAgent\AIA-results\AIA-life-insurance-pds.json"
if (Test-Path $jsonFilePath) {
    $jsonContent = Get-Content -Path $jsonFilePath -Raw
    $result = Invoke-ApiCall -Method "POST" -Endpoint "/documents/upload" -Body $jsonContent
    
    if ($result.Success) {
        Write-Host "  ✓ Document uploaded successfully!" -ForegroundColor Green
        $documentId = $result.Data.documentId
        Write-Host "  Document ID: $documentId" -ForegroundColor Gray
        Write-Host "  Status: $($result.Data.status)" -ForegroundColor Gray
        Write-Host "  Message: $($result.Data.message)" -ForegroundColor Gray
        
        # Save documentId for later tests
        $global:uploadedDocId = $documentId
    }
    else {
        Write-Host "  ✗ Upload failed: $($result.Error)" -ForegroundColor Red
    }
}
else {
    Write-Host "  ✗ File not found: $jsonFilePath" -ForegroundColor Red
}

# Test 3: Get document metadata
if ($global:uploadedDocId) {
    Write-Host ""
    Write-Host "Test 3: Get Document Metadata" -ForegroundColor Yellow
    $result = Invoke-ApiCall -Method "GET" -Endpoint "/documents/$($global:uploadedDocId)/metadata"
    
    if ($result.Success) {
        Write-Host "  ✓ Metadata retrieved successfully!" -ForegroundColor Green
        Write-Host "  Title: $($result.Data.title)" -ForegroundColor Gray
        Write-Host "  Status: $($result.Data.status)" -ForegroundColor Gray
    }
    else {
        Write-Host "  ✗ Failed: $($result.Error)" -ForegroundColor Red
    }
}

# Test 4: Process Document (parse and store in Cosmos DB)
if ($global:uploadedDocId) {
    Write-Host ""
    Write-Host "Test 4: Process Document (Store to Cosmos DB)" -ForegroundColor Yellow
    $result = Invoke-ApiCall -Method "POST" -Endpoint "/documents/$($global:uploadedDocId)/process"
    
    if ($result.Success) {
        Write-Host "  ✓ Document processing started!" -ForegroundColor Green
        Write-Host "  Status: $($result.Data.status)" -ForegroundColor Gray
        
        # Wait for processing
        Write-Host "  Waiting for processing to complete..." -ForegroundColor Gray
        Start-Sleep -Seconds 3
        
        # Check processing status
        $statusResult = Invoke-ApiCall -Method "GET" -Endpoint "/documents/$($global:uploadedDocId)/process-status"
        if ($statusResult.Success) {
            Write-Host "  Processing Status: $($statusResult.Data.status)" -ForegroundColor Gray
        }
    }
    else {
        Write-Host "  ✗ Processing failed: $($result.Error)" -ForegroundColor Red
    }
}

# Test 5: Verify Cosmos DB entries by getting document content
if ($global:uploadedDocId) {
    Write-Host ""
    Write-Host "Test 5: Verify Cosmos DB Entries (Get Document)" -ForegroundColor Yellow
    $result = Invoke-ApiCall -Method "GET" -Endpoint "/documents/$($global:uploadedDocId)"
    
    if ($result.Success -and $result.Data) {
        Write-Host "  ✓ Document content retrieved from Cosmos DB!" -ForegroundColor Green
        
        $data = $result.Data
        $sectionCount = if ($data.sections) { @($data.sections).Count } else { 0 }
        $tableCount = if ($data.tables) { @($data.tables).Count } else { 0 }
        $definitionCount = if ($data.definitions -and $data.definitions.terms) { @($data.definitions.terms).Count } else { 0 }
        
        Write-Host "  Sections: $sectionCount" -ForegroundColor Gray
        Write-Host "  Tables: $tableCount" -ForegroundColor Gray
        Write-Host "  Definitions: $definitionCount" -ForegroundColor Gray
    }
    else {
        Write-Host "  ✗ Document content not found (may still be processing)" -ForegroundColor Yellow
    }
}

# Test 6: Get all documents to verify listing works
Write-Host ""
Write-Host "Test 6: List All Documents" -ForegroundColor Yellow
$result = Invoke-ApiCall -Method "GET" -Endpoint "/documents"
if ($result.Success) {
    $docs = @($result.Data)
    Write-Host "  ✓ Found $($docs.Count) document(s) in database" -ForegroundColor Green
    foreach ($doc in $docs) {
        Write-Host "    - $($doc.id): $($doc.title) [$($doc.status)]" -ForegroundColor Gray
    }
}
else {
    Write-Host "  ✗ Failed: $($result.Error)" -ForegroundColor Red
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Test Script Complete" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
