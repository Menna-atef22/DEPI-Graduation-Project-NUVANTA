namespace Nuvanta.Application.Chat;

public sealed record ChatReply(string ConversationId, string Reply, IReadOnlyList<string> Sources, bool Answered);

/// <summary>
/// In-app help assistant. It only explains how to use NUVANTA from approved help content: it never reads
/// business records and never performs an action. The current implementation retrieves from the curated
/// knowledge base; an AI provider can be plugged in behind this interface once one is approved.
/// </summary>
public interface IChatAssistantService
{
    Task<ChatReply> AskAsync(string message, string? conversationId, CancellationToken ct = default);
}
