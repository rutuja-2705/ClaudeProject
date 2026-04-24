using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using System.Text.Json;

namespace CodeBridge.Extractor;

/// <summary>
/// Sends batches of <see cref="MethodInfo"/> to GPT-4o and returns a plain-text
/// summary for each method. Batches 10 methods per call to stay within token limits.
/// </summary>
public sealed class CodeSummariser
{
    private const int BatchSize = 10;
    private readonly ChatClient _chat;

    /// <param name="endpoint">Azure OpenAI endpoint URL.</param>
    /// <param name="apiKey">Azure OpenAI API key.</param>
    /// <param name="chatDeployment">Name of the GPT-4o deployment.</param>
    public CodeSummariser(string endpoint, string apiKey, string chatDeployment)
    {
        var azureClient = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));
        _chat = azureClient.GetChatClient(chatDeployment);
    }

    /// <summary>
    /// Summarises all methods in batches. Methods absent from the LLM response
    /// receive an empty summary string.
    /// </summary>
    /// <returns>One tuple per input method, preserving input order.</returns>
    public async Task<List<(MethodInfo Info, string Summary)>> SummariseAsync(
        List<MethodInfo> methods)
    {
        var results = new List<(MethodInfo, string)>();

        foreach (var batch in methods.Chunk(BatchSize))
        {
            var lookup = await SummariseBatchAsync(batch);
            foreach (var m in batch)
            {
                lookup.TryGetValue((m.ClassName, m.MethodName), out var summary);
                results.Add((m, summary ?? string.Empty));
            }
        }

        return results;
    }

    private const string SystemPrompt =
        """
        You are summarising software service methods for a business analyst
        who needs to understand what the system does, not how it works.

        For each method, write 2-3 plain English sentences covering:
        1. What it does in business terms
        2. What other services or systems it interacts with (if any)
        3. What outcome it produces

        Rules:
        - No technical terms: no async, repository, DTO, null check
        - Write as if explaining to a product manager
        - If a method name is unclear, make a reasonable business interpretation
        - 2-3 sentences maximum per method

        Return a JSON array only — no other text:
        [
          {
            "class": "OrderService",
            "method": "PlaceOrderAsync",
            "summary": "Validates the customer's cart and reserves the selected items in inventory. Charges the payment method and creates a new order record. Notifies the fulfilment team by publishing an order-placed event."
          }
        ]
        """;

    private async Task<Dictionary<(string, string), string>> SummariseBatchAsync(MethodInfo[] batch)
    {
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage($"METHODS TO SUMMARISE:\n{FormatBatch(batch)}")
        };

        var response = await _chat.CompleteChatAsync(messages);
        return ParseResponse(response.Value.Content[0].Text);
    }

    private static string FormatBatch(MethodInfo[] batch)
    {
        var entries = batch.Select(m => new
        {
            @class   = m.ClassName,
            method   = m.MethodName,
            returns  = m.ReturnType,
            @params  = m.Parameters.Select(p => new { p.Name, p.Type }),
            calls    = m.ServiceCalls,
            events   = m.RaisedEvents
        });
        return JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
    }

    private static Dictionary<(string, string), string> ParseResponse(string raw)
    {
        var start = raw.IndexOf('[');
        var end   = raw.LastIndexOf(']');
        if (start < 0 || end < 0) return [];

        var result = new Dictionary<(string, string), string>();
        using var doc = JsonDocument.Parse(raw[start..(end + 1)]);

        foreach (var el in doc.RootElement.EnumerateArray())
        {
            var cls  = el.TryGetProperty("class",   out var c) ? c.GetString() ?? "" : "";
            var meth = el.TryGetProperty("method",  out var m) ? m.GetString() ?? "" : "";
            var sum  = el.TryGetProperty("summary", out var s) ? s.GetString() ?? "" : "";
            if (cls.Length > 0 && meth.Length > 0)
                result[(cls, meth)] = sum;
        }

        return result;
    }
}
