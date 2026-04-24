namespace CodeBridge.Shared;

/// <summary>Root settings record bound from appsettings.json via the Options pattern.</summary>
public record AppSettings
{
    public AzureOpenAISettings AzureOpenAI { get; init; } = new();
    public AzureSearchSettings AzureSearch { get; init; } = new();
    public AzureDevOpsSettings AzureDevOps { get; init; } = new();
}

/// <summary>Azure OpenAI connection details.</summary>
public record AzureOpenAISettings
{
    public string Endpoint         { get; init; } = string.Empty;
    public string ApiKey           { get; init; } = string.Empty;
    public string ChatDeployment   { get; init; } = string.Empty;
    public string EmbeddingDeployment { get; init; } = string.Empty;
}

/// <summary>Azure AI Search connection details.</summary>
public record AzureSearchSettings
{
    public string Endpoint  { get; init; } = string.Empty;
    public string ApiKey    { get; init; } = string.Empty;
    public string IndexName { get; init; } = string.Empty;
}

/// <summary>Azure DevOps connection details.</summary>
public record AzureDevOpsSettings
{
    public string OrgUrl               { get; init; } = string.Empty;
    public string Project              { get; init; } = string.Empty;
    public string PersonalAccessToken  { get; init; } = string.Empty;
}
