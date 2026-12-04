using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nuvanta.API.Extensions;
using Nuvanta.API.Filters;
using Nuvanta.Application.Chat;

namespace Nuvanta.API.Controllers;

/// <summary>
/// In-app help chatbot. Any signed-in user may ask; the answer only explains how to use NUVANTA and never touches business
/// data. The message text is deliberately not written to the audit log.
/// </summary>
[Route("api/v1/chat")]
[Route("api/chat")]
public class ChatController : ApiControllerBase
{
    private readonly IChatAssistantService _assistant;
    public ChatController(IChatAssistantService assistant) => _assistant = assistant;

    [HttpPost("messages")]
    [EnableRateLimiting(AuthenticationExtensions.ChatRateLimitPolicy)]
    [SkipAudit]
    public async Task<ActionResult<ChatReply>> Send([FromBody] ChatMessageRequest request, CancellationToken ct)
        => Ok(await _assistant.AskAsync(request.Message, request.ConversationId, ct));
}
