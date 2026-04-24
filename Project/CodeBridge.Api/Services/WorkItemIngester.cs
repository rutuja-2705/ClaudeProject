using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CodeBridge.Shared;

namespace CodeBridge.Api.Services;

/// <summary>Fetches Azure DevOps work items, embeds them, and uploads to AI Search.</summary>
public class WorkItemIngester
{
    private readonly HttpClient _http;
    private readonly EmbeddingService _embeddings;
    private readonly SearchIndexService _index;
    private readonly string _org;
    private readonly string _project;

    public WorkItemIngester(IConfiguration config, EmbeddingService embeddings, SearchIndexService index)
    {
        _embeddings = embeddings;
        _index = index;
        _org = config["AzureDevOps:OrgUrl"]!.TrimEnd('/');
        _project = config["AzureDevOps:Project"]!;

        var pat = config["AzureDevOps:PersonalAccessToken"]!;
        var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{pat}"));

        _http = new HttpClient();
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    /// <summary>
    /// Fetches <paramref name="workItemIds"/> from Azure DevOps, embeds each one,
    /// and uploads the resulting <see cref="SearchDocument"/> batch to AI Search.
    /// </summary>
    public async Task RunAsync(int[] workItemIds)
    {
        await _index.EnsureIndexExistsAsync();

        var ids = string.Join(',', workItemIds);
        var url = $"{_org}/{_project}/_apis/wit/workitems?ids={ids}&$expand=fields&api-version=7.1";

        // TODO: add retry/back-off here for transient ADO 429s / 503s
        using var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("value");

        var documents = new List<SearchDocument>();

        foreach (var item in items.EnumerateArray())
        {
            var fields = item.GetProperty("fields");
            var id = item.GetProperty("id").GetInt32();
            var title = GetField(fields, "System.Title");
            var description = GetField(fields, "System.Description");
            var acceptance = GetField(fields, "Microsoft.VSTS.Common.AcceptanceCriteria");
            var tags = GetField(fields, "System.Tags");

            var content = string.Join('\n', new[] { title, description, acceptance, tags }
                .Where(s => !string.IsNullOrWhiteSpace(s)));

            documents.Add(new SearchDocument
            {
                Id = $"story-{id}",
                SourceType = "story",
                Title = title,
                Content = content,
                StoryId = id.ToString(),
                ContentVector = await _embeddings.GetEmbeddingAsync(content)
            });
        }

        await _index.UploadDocumentsAsync(documents);
    }

    private static string GetField(JsonElement fields, string name) =>
        fields.TryGetProperty(name, out var val) ? val.GetString() ?? string.Empty : string.Empty;
}
