# PolicyAgent - Quick Start Guide

## ⚡ 5-Minute Setup

### Step 1: Start Backend Services

1. **Start Cosmos DB Emulator** (if not already running):
   - Open Azure Cosmos DB Emulator from Start Menu
   - Wait for it to initialize at https://localhost:8081

2. **Start Storage Emulator** (Azurite):
   ```powershell
   azurite --silent
   ```

3. **Start Azure Functions**:
   ```powershell
   cd c:\Srivatsav\AIA AI\Development\PolicyAgent\backend
   func start
   ```
   
   ✅ Backend running at: `http://localhost:7071`

### Step 2: Start Frontend

```powershell
cd c:\Srivatsav\AIA AI\Development\PolicyAgent\frontend
npm install
npm run dev
```

✅ Frontend running at: `http://localhost:3000`

### Step 3: Test the Application

1. **Open browser**: Navigate to `http://localhost:3000`
2. **Upload a document**: Click "Upload" → drag/drop JSON file
3. **Process document**: Click "Start Processing"
4. **View document**: Navigate to document viewer to see TOC, sections, tables, etc.

## 📋 Sample Test Flow

### Using PowerShell to Test Backend APIs

```powershell
# 1. Upload a document
$jsonContent = @"
{
  "documentId": "TEST-001",
  "type": "PolicyDocument",
  "documentType": "Test Policy",
  "title": "Test Insurance Policy",
  "issuer": "Test Insurance Co",
  "version": "1.0",
  "toc": [
    {
      "tocId": "toc1",
      "title": "Introduction",
      "level": 1,
      "order": 1,
      "sectionId": "sec1",
      "page": 1,
      "pdfPages": [1],
      "printedPages": ["1"],
      "children": []
    }
  ],
  "sections": [
    {
      "sectionId": "sec1",
      "title": "Introduction",
      "level": 1,
      "sectionPath": "Introduction",
      "parentSectionId": null,
      "childSectionIds": [],
      "canonicalTerms": ["Policy", "Coverage"],
      "keywords": ["insurance", "policy", "introduction"],
      "guideHints": ["This section introduces the policy"],
      "pageRange": { "start": 1, "end": 2 },
      "pdfPages": [1, 2],
      "printedPages": ["1", "2"],
      "content": "This is the introduction to the test policy."
    }
  ],
  "tables": [],
  "formulas": [],
  "definitions": {
    "definitionsSectionId": "def1",
    "terms": []
  }
}
"@

$response = Invoke-RestMethod -Uri "http://localhost:7071/api/documents/upload" `
    -Method Post `
    -Body $jsonContent `
    -ContentType "application/json"

$docId = $response.documentId
Write-Host "Document uploaded: $docId"

# 2. Process the document
Invoke-RestMethod -Uri "http://localhost:7071/api/documents/$docId/process" -Method Post
Write-Host "Processing started"

# 3. Check status
Start-Sleep -Seconds 2
$status = Invoke-RestMethod -Uri "http://localhost:7071/api/documents/$docId/process-status" -Method Get
Write-Host "Status: $($status.status)"

# 4. Get full document (once processed)
Start-Sleep -Seconds 3
$document = Invoke-RestMethod -Uri "http://localhost:7071/api/documents/$docId" -Method Get
Write-Host "Document retrieved with $($document.sections.Count) sections"
```

## 🔍 Troubleshooting

### Backend Issues

**Error: Cosmos DB connection failed**
```powershell
# Check if Cosmos Emulator is running
Test-NetConnection -ComputerName localhost -Port 8081
```

**Error: Storage connection failed**
```powershell
# Start Azurite
azurite --silent
```

**Error: Function host not starting**
```powershell
# Check .NET version
dotnet --version  # Should be 8.0.x

# Restore packages
cd backend
dotnet clean
dotnet restore
dotnet build
```

### Frontend Issues

**Error: Cannot connect to backend**
- Verify backend is running at `http://localhost:7071`
- Check vite.config.ts proxy settings

**Error: npm install fails**
```powershell
# Clear cache and reinstall
Remove-Item -Recurse -Force node_modules
Remove-Item package-lock.json
npm cache clean --force
npm install
```

## 📦 What's Included

### ✅ Backend (12 files)
- Complete .NET 8 Azure Functions project
- 15 HTTP-triggered endpoints
- 3 service implementations (Blob, Cosmos, Processing)
- Full error handling and logging
- Two-phase processing model

### ✅ Frontend (26 files)
- React 18 + TypeScript + Vite setup
- 5 pages (Dashboard, Upload, Document List, Viewer, Editor)
- 6 components (Layout, TOC, Sections, Tables, Formulas, Definitions)
- Complete API integration
- Responsive gradient UI design

### ✅ Configuration
- README with full documentation
- Environment files
- .gitignore files
- VS Code settings (if needed)

## 🎯 Next Steps

1. **Customize UI**: Modify CSS files in `frontend/src/` for branding
2. **Add Features**: Extend APIs in `backend/Functions/DocumentFunctions.cs`
3. **Deploy**: Follow deployment instructions in main README.md
4. **Test**: Create comprehensive test suites

## 💡 Tips

- Use VS Code with Azure Functions extension for better debugging
- Install Postman for API testing
- Use React DevTools browser extension for frontend debugging
- Check Application Insights for production monitoring

---

**Ready to go! 🚀**

Open `http://localhost:3000` and start managing policy documents!
