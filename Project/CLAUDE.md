## Progress Log

### 2026-04-23
- Finalised `DraftingService` system prompt — BA-focused, snake_case JSON schema, Given/When/Then ACs, conflict/edge-case rules; fixed `ParsedConflict` to use `Title` and added `JsonNamingPolicy.SnakeCaseLower` for deserialization
- Added `IntentClassifier` + `IntentType` enum — single GPT-4o call, prompt finalised; registered as scoped in `Program.cs`

### 2026-04-20
- Added `ServiceWalker` (CSharpSyntaxWalker), `SolutionLoader` (MSBuildWorkspace), and `MethodInfo` record to `CodeBridge.Extractor`
- Added `CodeSummariser` — batches methods 10 at a time, calls GPT-4o, parses JSON response; prompt finalised with BA-focused summarisation rules
- Added `ArtifactBuilder` — produces `logic-flows`, `api-surface`, and `data-models` plain-text artefacts from summariser output
- Added `AppSettings` records to `CodeBridge.Shared`; wired Options pattern in `Program.cs` (Configure<AppSettings> + singleton unwrap)
- Added `RetrievalService` — hybrid BM25 + HNSW vector search via Azure AI Search RRF; exposes `SearchAsync`, `SearchStoriesAsync`, `SearchCodeAsync`
- Added `QnAService` + `POST /api/ask` — retrieve → grounded prompt with last-6-turn history → GPT-4o → `AskResponse` with citations; system prompt finalised
- Added CORS, Swagger (Swashbuckle), global exception handler, and request-timing middleware to `Program.cs`
- Added `DraftRequest`, `DraftResponse`, `ConflictNote` records to `CodeBridge.Shared`
- Added `DraftingService` + `POST /api/draft` — three retrieval calls (related stories, code context, conflict candidates) → single GPT-4o call → parsed `DraftResponse`; `JsonException` maps to HTTP 400

### 2026-04-19
- Generated 60 seed user stories (`SeedData/stories.json`, IDs 1001–1060) across 10 functional areas with 7 conflict pairs

- Added `EmbeddingService` — wraps `AzureOpenAIClient`, exposes `GetEmbeddingAsync(string) → float[]`
- Added `WorkItemIngester` — fetches ADO work items via REST/PAT, embeds content, uploads `SearchDocument` batch; retry comment in place
- Registered both as singletons in `Program.cs`

- Scaffolded `CodeBridge.sln` with three projects (`Api`, `Extractor`, `Shared`), all targeting net8.0 / C# 12
- Added NuGet packages per project; resolved `Azure.AI.OpenAI` version conflict with `Microsoft.SemanticKernel`
- Created minimal `Program.cs` for Api and Extractor; added appsettings files and `.gitignore`
- Added `SearchDocument` POCO to `CodeBridge.Shared`
- Added `SearchIndexService` to `CodeBridge.Api` — creates index with explicit field definitions + HNSW vector config, `UploadDocumentsAsync` uses MergeOrUpload for idempotent ingestion
- Registered `SearchIndexService` as singleton in `Program.cs`

# CodeBridge AI

RAG-based demo assistant that answers questions about a software project using two knowledge sources: Azure DevOps user stories (work items) and plain-text summaries extracted from a .NET codebase using Roslyn.

**Modes:** Q&A (product team asking about existing features) and BA Draft (generating user story drafts from a new requirement description).

## Solution Structure

```
CodeBridge.sln
  CodeBridge.Api/       — .NET 8 Minimal API. All HTTP endpoints + all service classes.
  CodeBridge.Extractor/ — .NET 8 Console app. Roslyn analysis + code artefact generation.
  CodeBridge.Shared/    — .NET 8 Class library. Request/response models shared between projects.
```

Project references: `Api → Shared`, `Extractor → Shared`. No circular references.

## Tech Stack

- **.NET 8, C# 12**, nullable enabled, implicit usings enabled
- **Minimal API (no controllers)** — keeps Program.cs and endpoints readable
- **No ORM, no database** — Azure AI Search is the only persistent store
- **Single AI Search index**, filtered by `SourceType` field (`"story"` or `"code"`)
- **Plain-text artefacts from Roslyn**, not raw source code — safer and better for retrieval
- **Single index.html frontend** — no React, no build step, Tailwind CDN only

## NuGet Packages

| Project | Package | Purpose |
|---|---|---|
| Api | `Microsoft.SemanticKernel` | Prompt orchestration |
| Api | `Azure.AI.OpenAI` | Embeddings + chat completions |
| Api | `Azure.Search.Documents` | AI Search queries |
| Api | `Microsoft.Extensions.Configuration.Json` | Config binding |
| Extractor | `Microsoft.CodeAnalysis.CSharp` | Roslyn parsing |
| Extractor | `Azure.AI.OpenAI` | Embeddings |
| Extractor | `Azure.Search.Documents` | Artefact upload |

## Service Responsibilities (CodeBridge.Api)

| Service | Responsibility |
|---|---|
| `EmbeddingService` | Converts text to `float[]` using Azure OpenAI embeddings. Does NOT cache. |
| `SearchIndexService` | Creates/manages the AI Search index. Does NOT perform queries. |
| `RetrievalService` | Performs hybrid search queries. Does NOT call OpenAI. |
| `QnAService` | Orchestrates Q&A: retrieve → prompt → return answer with citations. |
| `DraftingService` | Orchestrates BA drafting: retrieve → prompt → parse JSON → return draft. |
| `IntentClassifier` | Classifies input as `QUESTION` or `REQUIREMENT` using a single GPT-4o call. |
| `WorkItemIngester` | Fetches ADO work items, embeds them, uploads to AI Search. Run once. |

## Configuration

All config keys use the nested JSON structure in `appsettings.json` (empty placeholders committed).
Real values go in `appsettings.Development.json` — **this file is gitignored, never commit it**.
See `appsettings.example.json` for the expected shape with fake values.

```
AzureOpenAI__Endpoint
AzureOpenAI__ApiKey
AzureOpenAI__ChatDeployment
AzureOpenAI__EmbeddingDeployment

AzureSearch__Endpoint
AzureSearch__ApiKey
AzureSearch__IndexName

AzureDevOps__OrgUrl
AzureDevOps__Project
AzureDevOps__PersonalAccessToken
```

## How to Run Locally

```bash
# 1. Copy appsettings.example.json → appsettings.Development.json and fill in real keys

# 2. Start the API
cd CodeBridge.Api && dotnet run

# 3. Open the UI
# http://localhost:5000/index.html

# 4. Re-run ingestion (if needed)
cd CodeBridge.Api && dotnet run --ingest
# Or call the endpoint directly:
# POST http://localhost:5000/api/admin/ingest
```

## Demo Data

- Seed stories: `CodeBridge.Api/SeedData/stories.json` — 60 items, IDs 1001–1060
- Re-index via: `POST /api/admin/ingest` (no auth in demo build)

## Out of Scope (Demo Build)

- No authentication or Azure API Management
- No nightly delta sync
- Single repo only (no multi-repo)
- No conversation persistence across sessions
- No production error handling
