using Azure;
using Azure.AI.OpenAI;
using CodeBridge.Shared;
using OpenAI.Chat;

namespace CodeBridge.Api.Services;

/// <summary>
/// Orchestrates the Q&amp;A flow: retrieve relevant context from AI Search,
/// build a prompt with history, call GPT-4o, and return a cited answer.
/// </summary>
public class QnAService
{
    private readonly ChatClient _chat;
    private readonly RetrievalService _retrieval;

    private const string SystemPromptTemplate =
        """
        You are CodeBridge AI, a project knowledge assistant for a
        software development team.

        You have retrieved documents from the project knowledge base.
        Sources come from:
        1. Azure DevOps user stories — requirements and acceptance criteria
        2. Code summaries — plain-English descriptions of service behaviour

        Rules:
        ANSWERING:
        - Answer in 2-4 sentences unless a longer response is needed
        - Ground your answer ONLY in the retrieved context
        - If context contains a direct answer, state it confidently
        - If context is insufficient, say: 'I couldn't find clear information
          about this in the project knowledge base. Check with the dev team.'

        CITATIONS:
        - After your answer: Sources: [Story #123: Title], [Code: ServiceName]
        - Only cite sources you actually used

        TONE:
        - Speak to a product manager or BA — no technical jargon
        - Be direct. Do not pad your answer.
        - Never say 'Based on the provided context'

        CONTEXT:
        {context}
        """;

    public QnAService(IConfiguration config, RetrievalService retrieval)
    {
        var client = new AzureOpenAIClient(
            new Uri(config["AzureOpenAI:Endpoint"]!),
            new AzureKeyCredential(config["AzureOpenAI:ApiKey"]!));

        _chat     = client.GetChatClient(config["AzureOpenAI:ChatDeployment"]!);
        _retrieval = retrieval;
    }

    /// <summary>
    /// Retrieves relevant documents, builds a grounded prompt using the last 6 history
    /// turns, calls GPT-4o, and returns the answer with source citations.
    /// </summary>
    public async Task<AskResponse> AskAsync(AskRequest request)
    {
        List<SearchDocument> docs = await _retrieval.SearchAsync(request.Question);

        string context = string.Join('\n', docs.Select(d =>
            $"--- Source: {d.Title} ({d.SourceType}) ---\n{d.Content}\n"));

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(SystemPromptTemplate.Replace("{context}", context))
        };

        foreach (ChatTurn turn in request.History.TakeLast(6))
            messages.Add(turn.Role == "user"
                ? (ChatMessage)new UserChatMessage(turn.Content)
                : new AssistantChatMessage(turn.Content));

        messages.Add(new UserChatMessage(request.Question));

        ChatCompletion completion = await _chat.CompleteChatAsync(messages);
        string answer = completion.Content[0].Text;

        List<SourceRef> sources = docs
            .Select(d => new SourceRef(d.Title, d.SourceType, d.StoryId))
            .ToList();

        return new AskResponse(answer, sources);
    }
}
