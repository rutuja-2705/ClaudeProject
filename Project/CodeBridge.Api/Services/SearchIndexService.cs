using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using SearchDocument = CodeBridge.Shared.SearchDocument;

namespace CodeBridge.Api.Services;

/// <summary>
/// Manages the Azure AI Search index lifecycle and document ingestion.
/// Does NOT perform search queries — that is <c>RetrievalService</c>'s job.
/// </summary>
public class SearchIndexService
{
    private readonly SearchIndexClient _indexClient;
    private readonly SearchClient _searchClient;
    private readonly string _indexName;

    private const string AlgorithmName = "codebridge-hnsw";
    private const string ProfileName = "codebridge-hnsw-profile";
    private const int VectorDimensions = 1536;

    public SearchIndexService(IConfiguration config)
    {
        var endpoint = new Uri(config["AzureSearch:Endpoint"]!);
        var key = new AzureKeyCredential(config["AzureSearch:ApiKey"]!);
        _indexName = config["AzureSearch:IndexName"]!;

        _indexClient = new SearchIndexClient(endpoint, key);
        _searchClient = new SearchClient(endpoint, _indexName, key);
    }

    /// <summary>
    /// Creates the search index if it does not already exist.
    /// Defines all fields explicitly and configures HNSW vector search.
    /// Safe to call repeatedly — an already-existing index is left unchanged.
    /// </summary>
    public async Task EnsureIndexExistsAsync()
    {
        var index = new SearchIndex(_indexName)
        {
            Fields =
            [
                new SimpleField("Id", SearchFieldDataType.String)
                    { IsKey = true, IsFilterable = true },

                new SearchableField("Content"),

                new SearchableField("Title")
                    { IsFilterable = true, IsSortable = true },

                new SimpleField("SourceType", SearchFieldDataType.String)
                    { IsFilterable = true, IsFacetable = true },

                new SimpleField("StoryId", SearchFieldDataType.String)
                    { IsFilterable = true },

                new SimpleField("Repo", SearchFieldDataType.String)
                    { IsFilterable = true },

                new SimpleField("ArtifactType", SearchFieldDataType.String)
                    { IsFilterable = true, IsFacetable = true },

                new VectorSearchField("ContentVector", VectorDimensions, ProfileName)
            ],
            VectorSearch = new VectorSearch
            {
                Algorithms =
                {
                    new HnswAlgorithmConfiguration(AlgorithmName)
                    {
                        Parameters = new HnswParameters
                        {
                            Metric = VectorSearchAlgorithmMetric.Cosine,
                            M = 4,
                            EfConstruction = 400,
                            EfSearch = 500
                        }
                    }
                },
                Profiles =
                {
                    new VectorSearchProfile(ProfileName, AlgorithmName)
                }
            }
        };

        try
        {
            await _indexClient.CreateIndexAsync(index);
        }
        catch (RequestFailedException ex) when (ex.Status == 409)
        {
            // Index already exists — nothing to do.
        }
    }

    /// <summary>
    /// Uploads or merges a batch of documents into the search index.
    /// Uses <c>MergeOrUpload</c> so re-ingestion is idempotent.
    /// </summary>
    /// <param name="documents">Documents to upload. Batched automatically by the SDK.</param>
    public async Task UploadDocumentsAsync(IEnumerable<SearchDocument> documents)
    {
        var batch = IndexDocumentsBatch.MergeOrUpload(documents);
        await _searchClient.IndexDocumentsAsync(batch);
    }
}
