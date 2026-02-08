# PolicyAgent - Insurance Policy Document Management System

Complete end-to-end solution for managing, processing, and navigating complex insurance policy documents with intelligent extraction of sections, tables, formulas, and definitions.

## 🏗️ Architecture

### Backend (.NET 8 Azure Functions)
- **Technology**: .NET 8 isolated worker model
- **Storage**: Azure Blob Storage + Azure Cosmos DB (NoSQL)
- **APIs**: 15 RESTful HTTP-triggered functions
- **Processing**: Two-phase model (Upload → Process)

### Frontend (React + TypeScript)
- **Technology**: React 18 + TypeScript + Vite
- **State Management**: TanStack Query (React Query)
- **Routing**: React Router v6
- **UI**: Custom CSS with gradient designs

## 📁 Project Structure

```
PolicyAgent/
├── backend/
│   ├── PolicyAgent.Functions.csproj
│   ├── host.json
│   ├── local.settings.json
│   ├── Program.cs
│   ├── Models/
│   │   └── DocumentModels.cs
│   ├── Services/
│   │   ├── IBlobStorageService.cs
│   │   ├── BlobStorageService.cs
│   │   ├── ICosmosDbService.cs
│   │   ├── CosmosDbService.cs
│   │   ├── IDocumentProcessingService.cs
│   │   └── DocumentProcessingService.cs
│   └── Functions/
│       └── DocumentFunctions.cs
├── frontend/
│   ├── package.json
│   ├── vite.config.ts
│   ├── tsconfig.json
│   ├── index.html
│   └── src/
│       ├── main.tsx
│       ├── App.tsx
│       ├── types/index.ts
│       ├── services/api.ts
│       ├── pages/
│       │   ├── Dashboard.tsx
│       │   ├── Upload.tsx
│       │   ├── DocumentList.tsx
│       │   ├── DocumentViewer.tsx
│       │   └── SectionEditor.tsx
│       └── components/
│           ├── Layout.tsx
│           ├── TOCView.tsx
│           ├── SectionsView.tsx
│           ├── TablesView.tsx
│           ├── FormulasView.tsx
│           └── DefinitionsView.tsx
└── README.md (this file)
```

## 🚀 Getting Started

### Prerequisites

#### Backend
- .NET 8 SDK - [Download](https://dotnet.microsoft.com/download/dotnet/8.0)
- Azure Functions Core Tools v4 - `npm install -g azure-functions-core-tools@4`
- Azure Storage Emulator or Azurite - [Download](https://learn.microsoft.com/azure/storage/common/storage-use-azurite)
- Azure Cosmos DB Emulator - [Download](https://learn.microsoft.com/azure/cosmos-db/local-emulator)

#### Frontend
- Node.js 18+ - [Download](https://nodejs.org/)
- npm or yarn

### Backend Setup

1. **Navigate to backend directory**:
   ```powershell
   cd backend
   ```

2. **Restore NuGet packages**:
   ```powershell
   dotnet restore
   ```

3. **Start Cosmos DB Emulator**:
   - Launch Azure Cosmos DB Emulator (it runs on https://localhost:8081)
   - The emulator will automatically create the required database and containers

4. **Start Storage Emulator/Azurite**:
   ```powershell
   azurite --silent --location c:\azurite --debug c:\azurite\debug.log
   ```

5. **Run Azure Functions**:
   ```powershell
   func start
   ```
   
   The API will be available at `http://localhost:7071`

### Frontend Setup

1. **Navigate to frontend directory**:
   ```powershell
   cd frontend
   ```

2. **Install dependencies**:
   ```powershell
   npm install
   ```

3. **Start development server**:
   ```powershell
   npm run dev
   ```
   
   The UI will be available at `http://localhost:3000`

## 📖 API Endpoints

### Document Management
- `POST /api/documents/upload` - Upload a JSON document
- `GET /api/documents` - List all documents (optional: ?status=processed)
- `GET /api/documents/{id}/metadata` - Get document metadata
- `DELETE /api/documents/{id}` - Delete a document

### Document Processing
- `POST /api/documents/{id}/process` - Start processing a document
- `GET /api/documents/{id}/process-status` - Get processing status

### Content Retrieval
- `GET /api/documents/{id}` - Get full document content
- `GET /api/documents/{id}/toc` - Get table of contents
- `GET /api/documents/{id}/sections` - Get all sections (optional: ?level=1&parentId=xxx)
- `GET /api/documents/{id}/sections/{sectionId}` - Get specific section
- `GET /api/documents/{id}/tables` - Get all tables
- `GET /api/documents/{id}/formulas` - Get all formulas
- `GET /api/documents/{id}/definitions` - Get all definitions

### Content Editing
- `PUT /api/documents/{id}/sections/{sectionId}` - Update section
- `PUT /api/documents/{id}/tables/{tableId}` - Update table

### Search
- `GET /api/documents/{id}/search?q=term&type=section,definition` - Search document content

## 🎯 Features

### Backend Features
- ✅ Two-phase processing model (upload + on-demand processing)
- ✅ Hierarchical TOC with 3 levels (auto-generated from flat structure)
- ✅ Section path breadcrumbs ("Policy → Benefits → Disability")
- ✅ Full-text search across sections, definitions, tables, formulas
- ✅ Background processing with status tracking
- ✅ Complete error handling and logging
- ✅ Cosmos DB two-container strategy (metadata + content)
- ✅ Blob storage integration for raw JSON files

### Frontend Features
- ✅ Dashboard with statistics and recent activity
- ✅ Drag-and-drop document upload
- ✅ Document list with filtering and search
- ✅ Tabbed document viewer (Overview, TOC, Sections, Tables, Formulas, Definitions)
- ✅ Hierarchical TOC tree with expand/collapse
- ✅ Section editor for keywords, canonical terms, and guide hints
- ✅ Table grid viewer
- ✅ Formula display with variables
- ✅ Searchable definitions glossary
- ✅ Responsive design with gradient UI

## 🔧 Configuration

### Backend Configuration (local.settings.json)

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "CosmosDbConnectionString": "AccountEndpoint=https://localhost:8081/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==",
    "CosmosDbDatabaseName": "PolicyDocuments",
    "CosmosDbMetadataContainer": "DocumentMetadata",
    "CosmosDbContentContainer": "DocumentContent",
    "BlobStorageConnectionString": "UseDevelopmentStorage=true",
    "BlobStorageContainerName": "policy-uploads"
  }
}
```

### Frontend Configuration (vite.config.ts)

The frontend is configured to proxy API requests to the backend:

```typescript
server: {
  port: 3000,
  proxy: {
    '/api': {
      target: 'http://localhost:7071',
      changeOrigin: true,
    },
  },
}
```

## 📊 Data Models

### DocumentMetadata
- Document ID, title, version, issuer
- Status: uploaded → processing → processed/failed
- Statistics (sections, tables, formulas, definitions counts)
- Upload/processed timestamps

### DocumentContent
- TOC hierarchy (3 levels)
- Sections with keywords, canonical terms, guide hints
- Tables with headers and rows
- Formulas with variables
- Definitions with aliases and categories

## 🧪 Testing

### Backend Testing

```powershell
# Build the project
dotnet build

# Run tests (if test project exists)
dotnet test
```

### Test Endpoints with PowerShell

```powershell
# Upload a document
$document = Get-Content "sample-policy.json" -Raw
Invoke-RestMethod -Uri "http://localhost:7071/api/documents/upload" -Method Post -Body $document -ContentType "application/json"

# Process the document
Invoke-RestMethod -Uri "http://localhost:7071/api/documents/{docId}/process" -Method Post

# Get document status
Invoke-RestMethod -Uri "http://localhost:7071/api/documents/{docId}/process-status" -Method Get
```

## 🌐 Deployment

### Deploy Backend to Azure

1. **Create Azure Resources**:
   ```powershell
   # Create resource group
   az group create --name PolicyAgentRG --location eastus
   
   # Create storage account
   az storage account create --name policyagentstorage --resource-group PolicyAgentRG --location eastus --sku Standard_LRS
   
   # Create Cosmos DB account
   az cosmosdb create --name policyagentcosmos --resource-group PolicyAgentRG --locations regionName=eastus
   
   # Create Function App
   az functionapp create --resource-group PolicyAgentRG --consumption-plan-location eastus --runtime dotnet-isolated --functions-version 4 --name policyagent-functions --storage-account policyagentstorage
   ```

2. **Deploy Functions**:
   ```powershell
   cd backend
   func azure functionapp publish policyagent-functions
   ```

### Deploy Frontend to Azure Static Web Apps

1. **Create Static Web App**:
   ```powershell
   az staticwebapp create --name policyagent-frontend --resource-group PolicyAgentRG --location eastus
   ```

2. **Build and deploy**:
   ```powershell
   cd frontend
   npm run build
   # Deploy the dist/ folder to Azure Static Web Apps
   ```

## 📝 Sample JSON Document Structure

```json
{
  "documentId": "AIA-CRIT-2023",
  "type": "PolicyDocument",
  "documentType": "Critical Illness Policy",
  "title": "Critical Illness Insurance Policy",
  "issuer": "AIA Singapore",
  "version": "2023.1",
  "toc": [...],
  "sections": [...],
  "tables": [...],
  "formulas": [...],
  "definitions": {...}
}
```

## 🛠️ Development

### Backend Development

```powershell
# Watch mode for auto-reload
dotnet watch run --project backend
```

### Frontend Development

```powershell
# Development with hot reload
npm run dev

# Type checking
npm run build

# Linting
npm run lint
```

## 📚 Technology Stack

### Backend
- .NET 8.0
- Azure Functions isolated worker
- Azure Cosmos DB SDK 3.39.0
- Azure Storage Blobs SDK 12.19.1
- Application Insights 2.22.0

### Frontend
- React 18.2
- TypeScript 5.3
- Vite 5.0
- TanStack Query 5.17
- React Router 6.22
- Axios 1.6
- Lucide React (icons)
- React Dropzone

## 🤝 Contributing

This is a complete implementation. To extend:
1. Add new API endpoints in `DocumentFunctions.cs`
2. Create corresponding service methods
3. Update frontend API service in `services/api.ts`
4. Build UI components as needed

## 📄 License

Proprietary - AIA Singapore

## 👥 Authors

- Development Team - Initial implementation

## 🆘 Support

For issues or questions:
1. Check the logs in Azure Functions (`func start` output)
2. Check browser console for frontend errors
3. Verify Cosmos DB Emulator is running
4. Verify Storage Emulator/Azurite is running

---

**Built with ❤️ for AIA Singapore**
