using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using SearchDocument = CodeBridge.Shared.SearchDocument;

namespace CodeBridge.Api.Services;

/// <summary>
/// Performs hybrid Azure AI Search queries combining vector similarity and full-text BM25.
/// Does NOT call Azure OpenAI directly — delegates embedding to <see cref="EmbeddingService"/>.
/// </summary>
public class RetrievalService
{
    private readonly SearchClient _searchClient;
    private readonly EmbeddingService _embeddings;

    public RetrievalService(IConfiguration config, EmbeddingService embeddings)
    {
        var endpoint = new Uri(config["AzureSearch:Endpoint"]!);
        var key      = new AzureKeyCredential(config["AzureSearch:ApiKey"]!);
        var index    = config["AzureSearch:IndexName"]!;

        _searchClient = new SearchClient(endpoint, index, key);
        _embeddings   = embeddings;
    }

    /// <summary>
    /// Hybrid search across all documents — user stories and code artefacts combined.
    /// Use for intent-classification or exploratory queries where the source type is unknown.
    /// </summary>
    public async Task<List<SearchDocument>> SearchAsync(string query, int topK = 5) =>
        await ExecuteAsync(query, topK, filter: null);

    /// <summary>
    /// Hybrid search restricted to Azure DevOps user story documents (<c>SourceType eq 'story'</c>).
    /// Use for Q&amp;A and BA drafting flows that should draw on business requirements.
    /// </summary>
    public async Task<List<SearchDocument>> SearchStoriesAsync(string query, int topK = 5) =>
        await ExecuteAsync(query, topK, filter: "SourceType eq 'story'");

    /// <summary>
    /// Hybrid search restricted to Roslyn-extracted code artefact documents (<c>SourceType eq 'code'</c>).
    /// Use when the query is about implementation details, API surfaces, or data models.
    /// </summary>
    public async Task<List<SearchDocument>> SearchCodeAsync(string query, int topK = 3) =>
        await ExecuteAsync(query, topK, filter: "SourceType eq 'code'");

    private async Task<List<SearchDocument>> ExecuteAsync(string query, int topK, string? filter)
    {
        float[] vector = await _embeddings.GetEmbeddingAsync(query);

        var options = new SearchOptions
        {
            Filter = filter,
            Size   = topK,
            // Exclude ContentVector from results — large float[] not needed after retrieval
            Select = { "Id", "Title", "Content", "SourceType", "StoryId", "Repo", "ArtifactType" },
            VectorSearch = new VectorSearchOptions
            {
                Queries =
                {
                    new VectorizedQuery(vector)
                    {
                        KNearestNeighborsCount = topK,
                        Fields = { "ContentVector" }
                    }
                }
            }
        };

        // Azure AI Search merges BM25 and vector scores via RRF and returns results ranked.
        SearchResults<SearchDocument> response =
            await _searchClient.SearchAsync<SearchDocument>(query, options);

        var results = new List<SearchDocument>();
        await foreach (SearchResult<SearchDocument> hit in response.GetResultsAsync())
            results.Add(hit.Document);

        return results;
    }
}
