# Test Script for PolicyAgent API
# This script tests the upload and process endpoints

$baseUrl = "http://localhost:7071/api"
$jsonFile = "C:\Sri\CodeDev\PolicyAgent\AIA-results\AIA-life-insurance-pds.json"

Write-Host "=======================================" -ForegroundColor Cyan
Write-Host "PolicyAgent API Test Script" -ForegroundColor Cyan
Write-Host "=======================================" -ForegroundColor Cyan

# Test 1: Get Documents (should be empty initially)
Write-Host "`n[TEST 1] Getting documents list..." -ForegroundColor Yellow
try {
    $docs = Invoke-RestMethod -Uri "$baseUrl/documents" -Method GET
    Write-Host "SUCCESS: Got $($docs.Count) documents" -ForegroundColor Green
    $docs | ForEach-Object { Write-Host "  - $($_.id): $($_.status)" }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 2: Upload Document
Write-Host "`n[TEST 2] Uploading AIA-life-insurance-pds.json..." -ForegroundColor Yellow
try {
    $jsonContent = Get-Content -Raw $jsonFile
    $uploadResult = Invoke-RestMethod -Uri "$baseUrl/documents/upload" -Method POST -ContentType "application/json" -Body $jsonContent
    Write-Host "SUCCESS: Document uploaded!" -ForegroundColor Green
    Write-Host "  DocumentId: $($uploadResult.documentId)" -ForegroundColor White
    Write-Host "  Status: $($uploadResult.status)" -ForegroundColor White
    Write-Host "  StorageUrl: $($uploadResult.storageUrl)" -ForegroundColor White
    Write-Host "  Message: $($uploadResult.message)" -ForegroundColor White
    $documentId = $uploadResult.documentId
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

# Test 3: Get Documents (should have 1 now)
Write-Host "`n[TEST 3] Getting documents list after upload..." -ForegroundColor Yellow
try {
    $docs = Invoke-RestMethod -Uri "$baseUrl/documents" -Method GET
    Write-Host "SUCCESS: Got $($docs.Count) document(s)" -ForegroundColor Green
    $docs | ForEach-Object { 
        Write-Host "  - Id: $($_.id)" -ForegroundColor White
        Write-Host "    Status: $($_.status)" -ForegroundColor White
        Write-Host "    DocId: $($_.docId)" -ForegroundColor White
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 4: Get Document Metadata
Write-Host "`n[TEST 4] Getting document metadata for $documentId..." -ForegroundColor Yellow
try {
    $metadata = Invoke-RestMethod -Uri "$baseUrl/documents/$documentId/metadata" -Method GET
    Write-Host "SUCCESS: Got metadata" -ForegroundColor Green
    $metadata | ConvertTo-Json -Depth 2 | Write-Host
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 5: Process Document
Write-Host "`n[TEST 5] Processing document $documentId..." -ForegroundColor Yellow
try {
    $processResult = Invoke-RestMethod -Uri "$baseUrl/documents/$documentId/process" -Method POST
    Write-Host "SUCCESS: Document processing started!" -ForegroundColor Green
    Write-Host "  Status: $($processResult.status)" -ForegroundColor White
    Write-Host "  Message: $($processResult.message)" -ForegroundColor White
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 6: Get Processing Status
Write-Host "`n[TEST 6] Checking processing status..." -ForegroundColor Yellow
Start-Sleep -Seconds 2
try {
    $status = Invoke-RestMethod -Uri "$baseUrl/documents/$documentId/process-status" -Method GET
    Write-Host "SUCCESS: Got processing status" -ForegroundColor Green
    Write-Host "  Status: $($status.status)" -ForegroundColor White
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 7: Get TOC
Write-Host "`n[TEST 7] Getting Table of Contents..." -ForegroundColor Yellow
try {
    $toc = Invoke-RestMethod -Uri "$baseUrl/documents/$documentId/toc" -Method GET
    Write-Host "SUCCESS: Got TOC with $($toc.toc.Count) entries" -ForegroundColor Green
    $toc.toc | Select-Object -First 3 | ForEach-Object { 
        Write-Host "  - $($_.title)" -ForegroundColor White
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 8: Get Sections
Write-Host "`n[TEST 8] Getting Sections..." -ForegroundColor Yellow
try {
    $sections = Invoke-RestMethod -Uri "$baseUrl/documents/$documentId/sections" -Method GET
    Write-Host "SUCCESS: Got $($sections.Count) sections" -ForegroundColor Green
    $sections | Select-Object -First 3 | ForEach-Object { 
        Write-Host "  - $($_.sectionId): $($_.title)" -ForegroundColor White
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host "`n=======================================" -ForegroundColor Cyan
Write-Host "Test Complete!" -ForegroundColor Cyan
Write-Host "=======================================" -ForegroundColor Cyan
Write-Host "`nDocument ID for further testing: $documentId" -ForegroundColor Magenta
