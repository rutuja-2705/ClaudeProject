using Azure;
using Azure.AI.OpenAI;
using CodeBridge.Shared;
using OpenAI.Chat;
using System.Text.Json;

namespace CodeBridge.Api.Services;

/// <summary>
/// Orchestrates the BA drafting flow: retrieve related context, call GPT-4o once,
/// parse the structured JSON response, and return a complete draft.
/// </summary>
public class DraftingService
{
    private readonly ChatClient _chat;
    private readonly RetrievalService _retrieval;

    private const string SystemPrompt =
        """
        You are a senior business analyst assistant.
        A BA has described a new requirement. Produce a structured JSON
        response. No markdown, no explanation outside the JSON.

        JSON structure:
        {
          "user_story": "As a [specific role], I want [clear goal], so that [measurable benefit].",
          "acceptance_criteria": [
            "Given [context], when [action], then [outcome].",
            "..."
          ],
          "conflicts": [
            {
              "title": "Story title that conflicts",
              "reason": "One sentence explaining the conflict."
            }
          ],
          "edge_cases": [
            "Specific scenario the BA should consider.",
            "..."
          ]
        }

        Rules:
        - Write exactly 4-6 ACs in Given/When/Then format
        - Only flag a conflict if there is a genuine logical contradiction
        - List exactly 3 edge cases — specific to this domain, not generic
        - User story role must be specific (e.g. 'logged-in customer')
        - If context is insufficient, set user_story to null and add
          'clarification_needed' listing questions to ask
        """;

    public DraftingService(IConfiguration config, RetrievalService retrieval)
    {
        var client = new AzureOpenAIClient(
            new Uri(config["AzureOpenAI:Endpoint"]!),
            new AzureKeyCredential(config["AzureOpenAI:ApiKey"]!));

        _chat     = client.GetChatClient(config["AzureOpenAI:ChatDeployment"]!);
        _retrieval = retrieval;
    }

    /// <summary>
    /// Runs the three-step retrieval, calls GPT-4o with all context in one shot,
    /// and returns a parsed <see cref="DraftResponse"/>.
    /// Throws <see cref="JsonException"/> if the model response cannot be parsed —
    /// callers should map this to HTTP 400.
    /// </summary>
    public async Task<DraftResponse> DraftAsync(DraftRequest request)
    {
        string desc = request.RequirementDescription;

        List<SearchDocument> relatedStories    = await _retrieval.SearchStoriesAsync(desc, topK: 5);
        List<SearchDocument> codeContext       = await _retrieval.SearchCodeAsync(desc, topK: 3);
        List<SearchDocument> conflictCandidates = await _retrieval.SearchStoriesAsync(
            desc + " conflict restrict prevent block", topK: 3);

        string payload = BuildPayload(desc, relatedStories, codeContext, conflictCandidates);

        ChatCompletion completion = await _chat.CompleteChatAsync(
        [
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage(payload)
        ]);

        return ParseResponse(completion.Content[0].Text, relatedStories);
    }

    private static string BuildPayload(
        string desc,
        List<SearchDocument> stories,
        List<SearchDocument> code,
        List<SearchDocument> conflicts)
    {
        static string FormatDocs(IEnumerable<SearchDocument> docs) =>
            string.Join('\n', docs.Select(d => $"- [{d.Title}]: {d.Content}"));

        return $"""
                REQUIREMENT:
                {desc}

                RELATED STORIES:
                {FormatDocs(stories)}

                CODE CONTEXT:
                {FormatDocs(code)}

                POTENTIAL CONFLICTS:
                {FormatDocs(conflicts)}
                """;
    }

    private static DraftResponse ParseResponse(string raw, List<SearchDocument> relatedStories)
    {
        int start = raw.IndexOf('{'), end = raw.LastIndexOf('}');
        if (start < 0 || end < 0)
            throw new JsonException("No JSON object found in the model response.");

        var opts   = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, PropertyNameCaseInsensitive = true };
        var parsed = JsonSerializer.Deserialize<ParsedDraft>(raw[start..(end + 1)], opts)
                     ?? throw new JsonException("Model response deserialised to null.");

        return new DraftResponse(
            UserStory:          parsed.UserStory ?? string.Empty,
            AcceptanceCriteria: parsed.AcceptanceCriteria ?? [],
            RelatedStories:     relatedStories.Select(d => new SourceRef(d.Title, d.SourceType, d.StoryId)).ToList(),
            Conflicts:          parsed.Conflicts?.Select(c => new ConflictNote(c.Title ?? "", c.Reason ?? "")).ToList() ?? [],
            EdgeCases:          parsed.EdgeCases ?? []
        );
    }

    // Private DTOs for JSON deserialization only
    private record ParsedDraft(
        string? UserStory,
        List<string>? AcceptanceCriteria,
        List<ParsedConflict>? Conflicts,
        List<string>? EdgeCases);

    private record ParsedConflict(string? Title, string? Reason);
}
