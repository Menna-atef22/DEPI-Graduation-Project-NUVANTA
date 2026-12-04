using FluentValidation;

namespace Nuvanta.Application.Chat;

public sealed record ChatMessageRequest(string Message, string? ConversationId);

public sealed class ChatMessageRequestValidator : AbstractValidator<ChatMessageRequest>
{
    public const int MaxMessageLength = 2000;

    public ChatMessageRequestValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(MaxMessageLength);
        RuleFor(x => x.ConversationId).MaximumLength(64);
    }
}
