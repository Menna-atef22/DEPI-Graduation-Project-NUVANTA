using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Approval chains: the amount ranges and the ordered approver steps a purchase request must pass.</summary>
[Route("api/v1/approval-rules")]
public class ApprovalRulesController : ApiControllerBase
{
    private readonly IApprovalRuleService _rules;
    /// <summary>Creates the controller with the services it uses.</summary>
    public ApprovalRulesController(IApprovalRuleService rules) => _rules = rules;

    /// <summary>Lists approval rules.</summary>
    /// <remarks>Route: <c>GET /api/v1/approval-rules</c>. Requires permission <c>Approval.View</c> or <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.View", "Approval.Configure")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApprovalRuleDto>>> GetAll([FromQuery] string? entityType, CancellationToken ct)
        => Ok(await _rules.GetAllAsync(entityType, ct));

    /// <summary>Gets one approval rule.</summary>
    /// <remarks>Route: <c>GET /api/v1/approval-rules/{id:int}</c>. Requires permission <c>Approval.View</c> or <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.View", "Approval.Configure")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApprovalRuleDto>> GetById(int id, CancellationToken ct)
    {
        var rule = await _rules.GetAsync(id, ct);
        return rule is null ? NotFound() : Ok(rule);
    }

    /// <summary>Creates an approval rule.</summary>
    /// <remarks>Route: <c>POST /api/v1/approval-rules</c>. Requires permission <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.Configure")]
    [HttpPost]
    public async Task<ActionResult<ApprovalRuleDto>> Create([FromBody] UpsertApprovalRuleDto dto, CancellationToken ct)
    {
        var result = await _rules.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.ApprovalRuleID }, result.Value);
    }

    /// <summary>Changes an approval rule.</summary>
    /// <remarks>Route: <c>PUT /api/v1/approval-rules/{id:int}</c>. Requires permission <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.Configure")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApprovalRuleDto>> Update(int id, [FromBody] UpsertApprovalRuleDto dto, CancellationToken ct)
        => Respond(await _rules.UpdateAsync(id, dto, ct));

    /// <summary>Turns an approval rule on.</summary>
    /// <remarks>Route: <c>POST /api/v1/approval-rules/{id:int}/activate</c>. Requires permission <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.Configure")]
    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<ApprovalRuleDto>> Activate(int id, CancellationToken ct)
        => Respond(await _rules.SetActiveAsync(id, true, ct));

    /// <summary>Turns an approval rule off so new approvals ignore it.</summary>
    /// <remarks>Route: <c>POST /api/v1/approval-rules/{id:int}/deactivate</c>. Requires permission <c>Approval.Configure</c>.</remarks>
    [HasPermission("Approval.Configure")]
    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<ApprovalRuleDto>> Deactivate(int id, CancellationToken ct)
        => Respond(await _rules.SetActiveAsync(id, false, ct));
}
