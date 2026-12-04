using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

[Route("api/v1/approval-rules")]
public class ApprovalRulesController : ApiControllerBase
{
    private readonly IApprovalRuleService _rules;
    public ApprovalRulesController(IApprovalRuleService rules) => _rules = rules;

    [HasPermission("Approval.View", "Approval.Configure")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApprovalRuleDto>>> GetAll([FromQuery] string? entityType, CancellationToken ct)
        => Ok(await _rules.GetAllAsync(entityType, ct));

    [HasPermission("Approval.View", "Approval.Configure")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApprovalRuleDto>> GetById(int id, CancellationToken ct)
    {
        var rule = await _rules.GetAsync(id, ct);
        return rule is null ? NotFound() : Ok(rule);
    }

    [HasPermission("Approval.Configure")]
    [HttpPost]
    public async Task<ActionResult<ApprovalRuleDto>> Create([FromBody] UpsertApprovalRuleDto dto, CancellationToken ct)
    {
        var result = await _rules.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.ApprovalRuleID }, result.Value);
    }

    [HasPermission("Approval.Configure")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApprovalRuleDto>> Update(int id, [FromBody] UpsertApprovalRuleDto dto, CancellationToken ct)
        => Respond(await _rules.UpdateAsync(id, dto, ct));

    [HasPermission("Approval.Configure")]
    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<ApprovalRuleDto>> Activate(int id, CancellationToken ct)
        => Respond(await _rules.SetActiveAsync(id, true, ct));

    [HasPermission("Approval.Configure")]
    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<ApprovalRuleDto>> Deactivate(int id, CancellationToken ct)
        => Respond(await _rules.SetActiveAsync(id, false, ct));
}
