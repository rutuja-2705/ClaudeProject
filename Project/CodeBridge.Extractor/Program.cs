using Azure;
using Azure.AI.OpenAI;
using Azure.Search.Documents;
using Microsoft.Extensions.Configuration;
using SharedDoc = CodeBridge.Shared.SearchDocument;

// ── Args ────────────────────────────────────────────────────────────────────
int srcIdx = Array.IndexOf(args, "--source");
if (srcIdx < 0 || srcIdx + 1 >= args.Length)
{
    Console.Error.WriteLine("Usage: dotnet run -- --source <path-to-.sln>");
    return 1;
}
string slnPath = args[srcIdx + 1];

// ── Config — appsettings.Development.json > appsettings.json > env vars ─────
IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

string Require(string key) =>
    config[key] ?? throw new InvalidOperationException($"Missing required config key: {key}");

string aoaiEndpoint   = Require("AzureOpenAI:Endpoint");
string aoaiApiKey     = Require("AzureOpenAI:ApiKey");
string chatDeploy     = Require("AzureOpenAI:ChatDeployment");
string embedDeploy    = Require("AzureOpenAI:EmbeddingDeployment");
string searchEndpoint = Require("AzureSearch:Endpoint");
string searchApiKey   = Require("AzureSearch:ApiKey");
string indexName      = Require("AzureSearch:IndexName");

// ── Clients ──────────────────────────────────────────────────────────────────
var aoaiClient   = new AzureOpenAIClient(new Uri(aoaiEndpoint), new AzureKeyCredential(aoaiApiKey));
var embedClient  = aoaiClient.GetEmbeddingClient(embedDeploy);
var searchClient = new SearchClient(new Uri(searchEndpoint), indexName, new AzureKeyCredential(searchApiKey));

// ── Step 1: Extract methods via Roslyn ──────────────────────────────────────
Console.WriteLine($"Loading solution: {slnPath}");
var loader  = new CodeBridge.Extractor.SolutionLoader(slnPath);
var methods = await loader.LoadAsync();
Console.WriteLine($"  Extracted {methods.Count} public service methods");

if (methods.Count == 0)
{
    Console.Error.WriteLine("No service methods found — check that the .sln path is correct.");
    return 1;
}

// ── Step 2: Summarise via GPT-4o ────────────────────────────────────────────
Console.WriteLine("Summarising methods with GPT-4o...");
var summariser = new CodeBridge.Extractor.CodeSummariser(aoaiEndpoint, aoaiApiKey, chatDeploy);
var summaries  = await summariser.SummariseAsync(methods);
Console.WriteLine($"  Summarised {summaries.Count} methods");

// ── Step 3: Build plain-text artefacts ──────────────────────────────────────
var builder = new CodeBridge.Extractor.ArtifactBuilder();

var artefacts = new (string Id, string Title, string ArtifactType, string Content)[]
{
    ("code-logic-flows", "Logic Flows",  "logic-flows", builder.BuildLogicFlows(summaries)),
    ("code-api-surface", "API Surface",  "api-surface", builder.BuildApiSurface(summaries)),
    ("code-data-models", "Data Models",  "data-models", builder.BuildDataModels(summaries)),
};

// ── Step 4: Embed and upload ─────────────────────────────────────────────────
Console.WriteLine("Embedding artefacts and uploading to Azure AI Search...");
var docs = new List<SharedDoc>(artefacts.Length);

foreach (var (id, title, artifactType, content) in artefacts)
{
    var result = await embedClient.GenerateEmbeddingAsync(content);
    docs.Add(new SharedDoc
    {
        Id            = id,
        Title         = title,
        Content       = content,
        SourceType    = "code",
        ArtifactType  = artifactType,
        ContentVector = result.Value.ToFloats().ToArray(),
    });
    Console.WriteLine($"  Embedded: {title} ({content.Length} chars)");
}

await searchClient.MergeOrUploadDocumentsAsync(docs);
Console.WriteLine($"Done — uploaded {docs.Count} artefacts to index '{indexName}'.");
return 0;
