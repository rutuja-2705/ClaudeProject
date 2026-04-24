namespace CodeBridge.Shared;

/// <summary>Request body for the <c>POST /api/draft</c> endpoint.</summary>
public record DraftRequest
{
    public string RequirementDescription { get; init; } = string.Empty;
}

/// <summary>Response body returned by <c>POST /api/draft</c>.</summary>
/// <param name="UserStory">The generated user story in 'As a … I want … so that …' format.</param>
/// <param name="AcceptanceCriteria">Testable acceptance criteria for the story.</param>
/// <param name="RelatedStories">Existing stories retrieved as relevant context.</param>
/// <param name="Conflicts">Existing stories that may conflict with the new requirement.</param>
/// <param name="EdgeCases">Edge cases and error scenarios the story should handle.</param>
public record DraftResponse(
    string UserStory,
    List<string> AcceptanceCriteria,
    List<SourceRef> RelatedStories,
    List<ConflictNote> Conflicts,
    List<string> EdgeCases
);

/// <summary>A potential conflict between the new requirement and an existing story.</summary>
/// <param name="StoryTitle">Title of the conflicting existing story.</param>
/// <param name="Reason">Plain-English explanation of the conflict.</param>
public record ConflictNote(string StoryTitle, string Reason);
