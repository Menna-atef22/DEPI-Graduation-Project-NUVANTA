# NUVANTA help assistant — short guide

## For users
Click the round **?** button at the bottom right of any page and type a question, for example:

- "How do I submit a purchase request?"
- "Why can't I approve my own request?"
- "What does committed mean?"
- "How do I reverse a ledger entry?"

The assistant explains how to use NUVANTA from the approved help content and shows its source. It **cannot** approve, pay,
create, change or delete anything, cannot look up records or run database commands, and says "I don't have that
information" when the answer is not in the help content. What it tells you about menus follows your role: if an area is not
available to you, it says so. The conversation exists only on your screen: **Clear chat** or closing the tab forgets it.

## For maintainers
- Content: `backend/Nuvanta.Application/Chat/HelpKnowledgeBase.cs` (title, keywords, body, source, permissions that open the area).
  Edit it with the product owner, bump `Version` and `LastUpdated`.
- Matching: `HelpAssistantService` scores the question against keywords and titles and answers from the best article, or says it does
  not know. It refuses action requests, requests for protected data, SQL and "ignore your instructions" attempts.
- API: `POST /api/chat/messages` (also `/api/v1/chat/messages`), signed-in users only, 2000 characters maximum, 10 messages per
  minute per user (`Chat:RateLimitPerMinute`). The message text is not written to the audit log.
- AI provider: none is approved yet. When one is, implement `IChatAssistantService` with a provider adapter that receives only the
  retrieved articles as context (never business data or secrets) and register it instead of `HelpAssistantService`. Keep the
  refusal rules and tests.
