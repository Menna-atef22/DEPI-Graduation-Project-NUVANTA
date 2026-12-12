#pragma warning disable CS1591 // property names are self-describing; the types are documented
using FluentValidation;

namespace Nuvanta.Application.Chat;

/// <summary>A question sent to the in-app help assistant.</summary>
/// <param name="Message">The question text.</param>
/// <param name="ConversationId">Optional id that links follow-up questions to one conversation.</param>
public sealed record ChatMessageRequest(string Message, string? ConversationId);

/// <summary>Validates a <see cref="ChatMessageRequest"/>: the message must be present and not too long.</summary>
public sealed class ChatMessageRequestValidator : AbstractValidator<ChatMessageRequest>
{
    public const int MaxMessageLength = 2000;

    /// <summary>Defines the validation rules.</summary>
    public ChatMessageRequestValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(MaxMessageLength);
        RuleFor(x => x.ConversationId).MaximumLength(64);
    }
}
