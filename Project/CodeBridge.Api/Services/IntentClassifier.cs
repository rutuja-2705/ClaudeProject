using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;

namespace CodeBridge.Api.Services;

public enum IntentType { Question, Requirement }

public class IntentClassifier
{
    private readonly ChatClient _chat;

    private const string SystemPrompt =
        """
        Classify the following user input as either QUESTION or REQUIREMENT.

        QUESTION = asking about something that already exists
          e.g. 'How does checkout work?'
               'What happens when a payment fails?'
               'Does the system support partial refunds?'

        REQUIREMENT = describing something new to build or change
          e.g. 'We need to add a loyalty points feature'
               'Users should be able to cancel orders within 30 minutes'
               'Allow guest checkout without creating an account'

        Reply with exactly one word: QUESTION or REQUIREMENT
        """;

    public IntentClassifier(IConfiguration config)
    {
        var client = new AzureOpenAIClient(
            new Uri(config["AzureOpenAI:Endpoint"]!),
            new AzureKeyCredential(config["AzureOpenAI:ApiKey"]!));

        _chat = client.GetChatClient(config["AzureOpenAI:ChatDeployment"]!);
    }

    public async Task<IntentType> ClassifyAsync(string input)
    {
        ChatCompletion completion = await _chat.CompleteChatAsync(
        [
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage($"Input: {input}")
        ]);

        string reply = completion.Content[0].Text.Trim();

        return reply.Equals("REQUIREMENT", StringComparison.OrdinalIgnoreCase)
            ? IntentType.Requirement
            : IntentType.Question;
    }
}
