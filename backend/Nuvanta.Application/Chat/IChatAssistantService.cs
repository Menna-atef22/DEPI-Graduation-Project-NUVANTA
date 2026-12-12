namespace Nuvanta.Application.Chat;

/// <summary>The assistant answer to one question.</summary>
/// <param name="ConversationId">The conversation the answer belongs to.</param>
/// <param name="Reply">The answer text.</param>
/// <param name="Sources">The help topics the answer was built from.</param>
/// <param name="Answered">False when no help topic matched and a fallback message was returned.</param>
public sealed record ChatReply(string ConversationId, string Reply, IReadOnlyList<string> Sources, bool Answered);

/// <summary>
/// In-app help assistant. It only explains how to use NUVANTA from approved help content: it never reads
/// business records and never performs an action. The current implementation retrieves from the curated
/// knowledge base; an AI provider can be plugged in behind this interface once one is approved.
/// </summary>
public interface IChatAssistantService
{
    /// <summary>
    /// Answers a question about using NUVANTA, using only the built-in help topics that the current user is allowed to see.
    /// </summary>
    /// <returns>The answer, its sources and whether a topic matched.</returns>
    Task<ChatReply> AskAsync(string message, string? conversationId, CancellationToken ct = default);
}
