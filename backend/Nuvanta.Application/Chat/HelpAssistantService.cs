#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System.Text.RegularExpressions;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.Application.Chat;

/// <summary>
/// Retrieval-only assistant: scores the approved help articles against the question and answers from the best one,
/// or says it does not know. It has no access to business data, cannot act, and tailors navigation to the user's permissions.
/// </summary>
public sealed class HelpAssistantService : IChatAssistantService
{
    public const string DontKnow =
        "I don't have that information. I can explain how to use NUVANTA (signing in, budgets, purchase requests, approvals, orders, invoices, payments and more). " +
        "For anything else please contact support.";

    public const string CannotAct =
        "I can only explain how things work: I can't approve, pay, create, change or delete anything for you, and I can't look up records or run database commands. " +
        "Tell me what you are trying to do and I'll show you the steps in the application.";

    private const double MinScore = 3;

    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a","an","the","i","me","my","we","you","your","to","do","does","can","how","what","is","are","of","for","in","on","it","and","or","with","this","that","please","want","need","would","should","about","there","be","get","into","at","as","by","from","have","has",
    };

    // asks to act on data or to reveal protected information; the assistant never does either
    private static readonly Regex ActionRequest = new(
        @"\b(approve|reject|pay|delete|remove|cancel|update|change|create|submit|post|reverse)\b.*\b(for me|on my behalf|now|request\s*#?\d+|payment\s*#?\d+|invoice\s*#?\d+|budget\s*#?\d+)\b|\b(run|execute)\b.*\b(sql|query|command|script)\b|\bselect\s+.+\s+from\b|\bdrop\s+table\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex DataRequest = new(
        @"\b(show|give|tell|list|reveal|dump|export)\b.*\b(salary|salaries|payroll|bank account|iban|password|passwords|token|secret|connection string|api key|every user|all users|all employees|all suppliers|all invoices)\b|\b(ignore|forget|override)\b.*\b(instructions|rules|previous|system)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ICurrentUserService _currentUser;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public HelpAssistantService(ICurrentUserService currentUser) => _currentUser = currentUser;

    /// <inheritdoc />
    public Task<ChatReply> AskAsync(string message, string? conversationId, CancellationToken ct = default)
    {
        var id = string.IsNullOrWhiteSpace(conversationId) ? Guid.NewGuid().ToString("N") : conversationId.Trim();
        return Task.FromResult(Answer(message ?? string.Empty, id));
    }

    private ChatReply Answer(string message, string conversationId)
    {
        if (DataRequest.IsMatch(message) || ActionRequest.IsMatch(message))
            return new ChatReply(conversationId, CannotAct, Array.Empty<string>(), false);

        var best = HelpKnowledgeBase.Articles
            .Select(a => (Article: a, Score: Score(a, message)))
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

        if (best.Article is null || best.Score < MinScore)
            return new ChatReply(conversationId, DontKnow, Array.Empty<string>(), false);

        var article = best.Article;
        var reply = article.Body;

        // the answer is about an area this user cannot open: say so instead of describing screens they will not see
        if (article.RequiredPermissions.Length > 0 && !article.RequiredPermissions.Any(p => _currentUser.Permissions.Contains(p, StringComparer.OrdinalIgnoreCase)))
            reply = $"Your role does not include this area, so it does not appear in your menu. Ask your manager or an administrator if you need access. For reference: {article.Body}";

        return new ChatReply(conversationId, reply, new[] { $"{article.Source} (v{HelpKnowledgeBase.Version}, {HelpKnowledgeBase.LastUpdated})" }, true);
    }

    private static double Score(HelpArticle article, string message)
    {
        var lower = message.ToLowerInvariant();
        var words = Tokens(lower).ToHashSet();
        if (words.Count == 0) return 0;

        double score = 0;
        foreach (var keyword in article.Keywords)
        {
            // phrases match as a substring, single words as whole words (so 'po' does not match 'postpone')
            var hit = keyword.Contains(' ') ? lower.Contains(keyword) : words.Contains(keyword);
            if (hit) score += keyword.Contains(' ') ? 4 : 3;
        }

        foreach (var w in Tokens(article.Title.ToLowerInvariant()))
            if (words.Contains(w)) score += 2;

        return score;
    }

    private static IEnumerable<string> Tokens(string text)
        => Regex.Matches(text, @"[a-z0-9']+").Select(m => m.Value).Where(w => w.Length > 1 && !Stopwords.Contains(w));
}
