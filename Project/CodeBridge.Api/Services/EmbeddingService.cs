using Azure;
using Azure.AI.OpenAI;
using OpenAI.Embeddings;

namespace CodeBridge.Api.Services;

/// <summary>Converts text to a 1536-dimensional embedding vector via Azure OpenAI.</summary>
public class EmbeddingService
{
    private readonly EmbeddingClient _client;

    public EmbeddingService(IConfiguration config)
    {
        var endpoint = new Uri(config["AzureOpenAI:Endpoint"]!);
        var key = new AzureKeyCredential(config["AzureOpenAI:ApiKey"]!);
        var deployment = config["AzureOpenAI:EmbeddingDeployment"]!;

        _client = new AzureOpenAIClient(endpoint, key).GetEmbeddingClient(deployment);
    }

    /// <summary>Returns the embedding vector for <paramref name="text"/>.</summary>
    public async Task<float[]> GetEmbeddingAsync(string text)
    {
        // TODO: add retry/back-off here (e.g. Polly) for transient 429s
        OpenAIEmbedding result = await _client.GenerateEmbeddingAsync(text);
        return result.ToFloats().ToArray();
    }
}
