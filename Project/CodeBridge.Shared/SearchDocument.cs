namespace CodeBridge.Shared;

/// <summary>
/// Represents a single document stored in the Azure AI Search index.
/// Both story and code artefact documents share this schema; the
/// <see cref="SourceType"/> field distinguishes them at query time.
/// </summary>
public class SearchDocument
{
    /// <summary>Unique document identifier (GUID or composite key).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Full text used for keyword search and passed to the LLM as context.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Human-readable title (story title or class/file name).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Discriminator field. Allowed values: <c>"story"</c> or <c>"code"</c>.</summary>
    public string SourceType { get; set; } = string.Empty;

    /// <summary>Azure DevOps work item ID. Populated for story documents; null for code.</summary>
    public string? StoryId { get; set; }

    /// <summary>Source repository name. Populated for code documents; null for stories.</summary>
    public string? Repo { get; set; }

    /// <summary>
    /// Category of Roslyn-generated artefact.
    /// Allowed values: <c>"api-surface"</c>, <c>"data-models"</c>, <c>"logic-flows"</c>.
    /// Null for story documents.
    /// </summary>
    public string? ArtifactType { get; set; }

    /// <summary>
    /// 1536-dimensional embedding vector produced by text-embedding-ada-002.
    /// Used for vector similarity search.
    /// </summary>
    public float[]? ContentVector { get; set; }
}
