namespace CodeBridge.Shared;

/// <summary>Request body for the <c>POST /api/ask</c> endpoint.</summary>
public record AskRequest
{
    public string Question { get; init; } = string.Empty;
    /// <summary>Conversation history. Optional — omit or send empty array for a fresh question.</summary>
    public List<ChatTurn> History { get; init; } = [];
}

/// <summary>A single turn in the conversation history.</summary>
/// <param name="Role">Either <c>"user"</c> or <c>"assistant"</c>.</param>
/// <param name="Content">The message text for this turn.</param>
public record ChatTurn(string Role, string Content);

/// <summary>Response body returned by <c>POST /api/ask</c>.</summary>
/// <param name="Answer">The model's answer in plain text.</param>
/// <param name="Sources">Documents retrieved from Azure AI Search used to form the answer.</param>
public record AskResponse(string Answer, List<SourceRef> Sources);

/// <summary>A retrieved source document cited in an <see cref="AskResponse"/>.</summary>
/// <param name="Title">Human-readable title of the document.</param>
/// <param name="SourceType">Either <c>"story"</c> or <c>"code"</c>.</param>
/// <param name="StoryId">ADO work item ID — populated for story sources, null for code.</param>
public record SourceRef(string Title, string SourceType, string? StoryId);
