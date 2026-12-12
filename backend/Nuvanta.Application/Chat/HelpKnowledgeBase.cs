#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Chat;

/// <summary>One help topic the in-app assistant can answer from.</summary>
/// <param name="Id">Stable topic id.</param>
/// <param name="Title">Short title shown as the source of an answer.</param>
/// <param name="Keywords">Words that make the topic match a question.</param>
/// <param name="Body">The answer text.</param>
/// <param name="Source">Where the topic comes from (a guide or screen name).</param>
/// <param name="RequiredPermissions">Any one of these opens the area the article describes (empty = everybody).</param>
public sealed record HelpArticle(
    string Id, string Title, string[] Keywords, string Body, string Source, string[] RequiredPermissions);

/// <summary>
/// Approved help content, owned by the product team. Add or edit articles here; every answer the assistant gives
/// comes from this list (title, version and date make the source auditable).
/// </summary>
public static class HelpKnowledgeBase
{
    public const string Version = "1.0";
    public const string LastUpdated = "2026-12-05";

    private static readonly string[] None = Array.Empty<string>();

    public static readonly IReadOnlyList<HelpArticle> Articles = new HelpArticle[]
    {
        new("login", "Signing in and out",
            new[] { "login", "sign in", "log in", "password", "forgot", "reset", "session", "expired", "logout", "sign out" },
            "Open the NUVANTA address and enter your work email and password, then choose Sign In. If you forgot your password, ask an administrator to reset it. " +
            "You can change your own password under Settings > Change password (8+ characters with upper and lower case, a digit and a symbol). " +
            "For safety your session ends when you close the tab; use Sign out in the top right when you are done.",
            "NUVANTA User Guide - Getting started", None),

        new("navigation", "Finding your way around",
            new[] { "menu", "navigate", "navigation", "sidebar", "missing", "menu item" },
            "The menu on the left lists the areas you can open: Dashboard, Budget, Purchase Requests, Approvals, Suppliers & Orders, Inventory, Invoices, Payments, Ledger, Users, Notifications and Settings. " +
            "You only see the areas your role allows. If an area you expect is missing, your role does not include it: ask your manager or an administrator.",
            "NUVANTA User Guide - Getting started", None),

        new("permissions", "Why can't I see or do something?",
            new[] { "permission", "permissions", "denied", "forbidden", "403", "not allowed", "role", "roles", "no access" },
            "What you can see and do depends on your role. A message such as 'You do not have permission to do this' means your role does not include that action. " +
            "You also only see data from your own company. Ask your manager or an administrator if you need different access; the assistant cannot change permissions.",
            "NUVANTA User Guide - Roles and access", None),

        new("terms", "Budget terms: approved, committed, spent, available",
            new[] { "committed", "spent", "available amount", "approved amount", "planned", "terminology", "budget terms" },
            "Approved is the budget the company has signed off. Planned is the sum of the allocations. Committed is money reserved by approved purchase requests that has not been paid yet. " +
            "Spent is money paid through confirmed payments. Available = approved - committed - spent.",
            "NUVANTA User Guide - Budget", new[] { "Budget.View" }),

        new("makerchecker", "Why can't I approve my own request?",
            new[] { "own", "myself", "creator", "maker", "checker", "same person", "self", "approve my", "cannot approve", "separation" },
            "The person who creates or submits a financial item can never approve it. This applies to budgets, purchase requests, payments and ledger reversals, whatever your role. " +
            "Another authorised person has to make the decision.",
            "NUVANTA Policy - Maker-checker", None),

        new("budget", "Creating and approving a budget",
            new[] { "budget", "budgets", "allocation", "allocations", "department budget", "approve budget", "draft", "create budget", "new budget" },
            "Open Budget > New budget, choose the financial period, name and total, then save the draft. Open it to add allocations per department (the total cannot exceed the budget) and choose Submit for approval. " +
            "An authorised approver who did not create the budget can then Approve or Reject it. Approved budgets are locked.",
            "NUVANTA User Guide - Budget", new[] { "Budget.View" }),

        new("purchase-request", "Submitting a purchase request",
            new[] { "purchase request", "request", "requests", "buy", "purchase", "submit", "new request", "create request", "item", "justification" },
            "Open Purchase Requests > New request. Choose your department and an approved budget, explain why you need it and add the items with quantity and estimated price. " +
            "Save the draft, open it and choose Submit for approval. You are notified when it is approved, rejected or returned for correction.",
            "NUVANTA User Guide - Purchasing", new[] { "Request.View" }),

        new("approvals", "Approving, rejecting or returning a request",
            new[] { "approve", "approval", "approvals", "reject", "return", "inbox", "pending", "decide", "decision", "waiting" },
            "Open Approvals to see the requests waiting for your decision. Select Review, then Approve, Return (needs a reason, the requester can correct it) or Reject (needs a reason). " +
            "Larger amounts go through more levels: your direct manager first, then senior roles. You cannot approve your own request or two levels of the same request.",
            "NUVANTA User Guide - Approvals", new[] { "Approval.View" }),

        new("purchase-order", "Creating and issuing a purchase order",
            new[] { "purchase order", "po", "supplier", "suppliers", "order", "issue", "cancel order", "vendor" },
            "Open Suppliers & Orders > Purchase orders > New purchase order. Pick an approved request and an active supplier and save the draft, then choose Issue to supplier. " +
            "A draft or issued order can be cancelled as long as nothing was received or invoiced against it.",
            "NUVANTA User Guide - Purchasing", new[] { "PO.View", "Supplier.View" }),

        new("receiving", "Receiving goods",
            new[] { "receive", "receipt", "goods", "delivery", "warehouse", "received", "stock in", "grn" },
            "Open Suppliers & Orders, open an issued purchase order and choose Receive goods. Pick the warehouse and enter received and rejected quantities. " +
            "You cannot receive more than what is still outstanding. Stock increases through a recorded movement, never by editing a balance.",
            "NUVANTA User Guide - Inventory", new[] { "Receipt.Record", "Receipt.View" }),

        new("inventory", "Checking stock and low-stock items",
            new[] { "stock", "inventory", "low stock", "minimum", "items", "quantity", "on hand" },
            "Open Inventory. 'Stock by warehouse' shows quantities on hand, 'Items' lists the catalogue and 'Low stock' lists items below their minimum level.",
            "NUVANTA User Guide - Inventory", new[] { "Inventory.View" }),

        new("invoice", "Registering and matching a supplier invoice",
            new[] { "invoice", "invoices", "match", "matching", "mismatch", "three-way", "bill", "supplier invoice", "validate" },
            "Open Invoices > Register invoice. Choose the purchase order, enter the supplier's invoice number and the lines as written on the invoice, then register it. " +
            "Open it and choose Validate: NUVANTA compares supplier, quantities against what was accepted at receipt, and prices against the order. A matching invoice becomes payable; " +
            "a mismatch is flagged with the reasons and cannot be paid until it is corrected.",
            "NUVANTA User Guide - Finance", new[] { "Invoice.View" }),

        new("payment", "Recording and confirming a payment",
            new[] { "payment", "payments", "pay", "paid", "confirm", "transfer", "bank", "failed", "settle", "sandbox" },
            "Open Payments > New payment, choose the supplier and the validated invoices to pay and the amounts, then record it: it starts as Pending. A different person with payment approval rights then opens it and confirms it " +
            "against a cash account; confirming twice never pays twice. If the transfer did not go through, mark the payment as failed with a reason and the invoice stays unpaid. NUVANTA records payments; it does not move real money.",
            "NUVANTA User Guide - Finance", new[] { "Payment.View" }),

        new("ledger", "The ledger and correcting an entry",
            new[] { "ledger", "journal", "entry", "entries", "reverse", "reversal", "account", "accounts", "debit", "credit", "posted", "correct" },
            "Open Ledger to see journal entries and the chart of accounts. Every entry is balanced (debits equal credits) and posted entries can never be edited or deleted. " +
            "To correct a mistake, open the entry and choose Reverse entry with a reason: a new entry with opposite sides is posted and the original stays as it was. You cannot reverse an entry you created.",
            "NUVANTA User Guide - Finance", new[] { "Ledger.View" }),

        new("notifications", "Notifications",
            new[] { "notification", "notifications", "alert", "alerts", "bell", "unread", "told", "notified" },
            "The bell at the top shows how many notifications are unread. Open Notifications to read them and mark them as read. You are notified about approval requests and decisions, purchase orders, goods receipts and payments that concern you.",
            "NUVANTA User Guide - Getting started", None),

        new("users", "Managing users",
            new[] { "user", "users", "create user", "new user", "deactivate", "activate", "manager", "reports to", "employee" },
            "Open Users to see the people in your company. Authorised administrators can add a user, give them a role and a manager, and activate or deactivate accounts. " +
            "You can only assign roles at or below your own level.",
            "NUVANTA User Guide - Administration", new[] { "Users.View" }),

        new("errors", "Something went wrong",
            new[] { "error", "problem", "not working", "bug", "broken", "issue", "unauthorized", "401", "trace id" },
            "If you were signed out, sign in again. If a message says you lack permission, see 'Why can't I see or do something?'. For anything else, contact support and quote what you were doing and the trace id shown in the error, if there is one.",
            "NUVANTA User Guide - Troubleshooting", None),
    };
}
