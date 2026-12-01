using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.UseCases.Cash;
using PeriquitoManagement.Domain.Constants;

namespace PeriquitoManagement.Api.Controllers;

[ApiController]
[Route("api/cash")]
[Authorize(Roles = RoleNames.Administrator)]
public sealed class CashController(ISender sender) : ControllerBase
{
    [HttpGet("current")]
    public Task<CashSessionDto?> Current(CancellationToken cancellationToken) => sender.Send(new GetCashStatusQuery(), cancellationToken);

    [HttpGet("history")]
    public Task<IReadOnlyList<CashSessionDto>> History([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken cancellationToken) =>
        sender.Send(new GetCashHistoryQuery(from?.UtcDateTime, to?.UtcDateTime), cancellationToken);

    [HttpPost("open")]
    public async Task<ActionResult<CashSessionDto>> Open([FromBody] OpenCashRequest request, CancellationToken cancellationToken)
    {
        if (!TryUserId(out var userId)) return Unauthorized();
        return Ok(await sender.Send(new OpenCashCommand(userId, request.OpeningCash, request.Notes), cancellationToken));
    }

    [HttpPost("inflows")]
    public async Task<ActionResult<CashMovementDto>> Inflow([FromBody] CashMovementRequest request, CancellationToken cancellationToken)
    {
        if (!TryUserId(out var userId)) return Unauthorized();
        return Ok(await sender.Send(new RegisterCashMovementCommand(userId, "Entrada", request.Amount, request.Reason), cancellationToken));
    }

    [HttpPost("withdrawals")]
    public async Task<ActionResult<CashMovementDto>> Withdrawal([FromBody] CashMovementRequest request, CancellationToken cancellationToken)
    {
        if (!TryUserId(out var userId)) return Unauthorized();
        return Ok(await sender.Send(new RegisterCashMovementCommand(userId, "Retiro", request.Amount, request.Reason), cancellationToken));
    }

    [HttpPost("close")]
    public async Task<ActionResult<CashSessionDto>> Close([FromBody] CloseCashRequest request, CancellationToken cancellationToken)
    {
        if (!TryUserId(out var userId)) return Unauthorized();
        return Ok(await sender.Send(new CloseCashCommand(userId, request.CountedCash, request.VerifiedYape, request.Notes, request.DifferenceReason), cancellationToken));
    }

    private bool TryUserId(out long userId) => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
