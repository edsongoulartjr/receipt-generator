using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Interfaces;
using ReceiptGenerator.Application.Services;
using DomainRoles = ReceiptGenerator.Domain.Entities.UserRole;

namespace ReceiptGenerator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/receipts")]
public sealed class ReceiptsController : ControllerBase
{
    private readonly IReceiptService _receiptService;
    private readonly IUserService _userService;

    public ReceiptsController(IReceiptService receiptService, IUserService userService)
    {
        _receiptService = receiptService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<ReceiptResponse>>> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? month = null,
        [FromQuery] int? year = null,
        [FromQuery] bool includeCancelled = false,
        [FromQuery] int? driverUserId = null,
        CancellationToken cancellationToken = default)
    {
        // Somente admins veem cancelados e filtram por motorista, e só dentro da própria organização
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is not null)
            return Ok(await _receiptService.GetAllAsync(scope, page, pageSize, month, year, includeCancelled, driverUserId, cancellationToken));

        return Ok(await _receiptService.GetByUserIdAsync(UserId, page, pageSize, month, year, false, cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReceiptResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        var receipt = scope is not null
            ? await _receiptService.GetByAnyIdAsync(id, scope, cancellationToken)
            : await _receiptService.GetByIdAsync(id, UserId, cancellationToken);

        return receipt is null ? NotFound() : Ok(receipt);
    }

    [HttpPost]
    public async Task<ActionResult<ReceiptResponse>> Create(ReceiptRequest request, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        var receipt = await _receiptService.CreateAsync(UserId, scope, request, cancellationToken);
        return receipt is null
            ? BadRequest("Motorista ou cliente não encontrado, ou inativo.")
            : CreatedAtAction(nameof(GetById), new { id = receipt.Id }, receipt);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ReceiptRequest request, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        var updated = scope is not null
            ? await _receiptService.UpdateByAnyIdAsync(id, scope, request, cancellationToken)
            : await _receiptService.UpdateAsync(id, UserId, request, cancellationToken);
        return updated ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        [FromBody] CancelReceiptRequest? request,
        CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        var deleted = scope is not null
            ? await _receiptService.DeleteByAnyIdAsync(id, scope, request?.Reason, cancellationToken)
            : await _receiptService.DeleteAsync(id, UserId, request?.Reason, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        var receipt = scope is not null
            ? await _receiptService.GetByAnyIdAsync(id, scope, cancellationToken)
            : await _receiptService.GetByIdAsync(id, UserId, cancellationToken);

        if (receipt is null) return NotFound();

        var pdf = scope is not null
            ? await _receiptService.GeneratePdfByAnyIdAsync(id, scope, cancellationToken)
            : await _receiptService.GeneratePdfAsync(id, UserId, cancellationToken);

        if (pdf is null) return NotFound();

        var number = receipt.Number.ToString().PadLeft(6, '0');
        return File(pdf, "application/pdf", $"Coopertaxi-Jundiai-recibo-{number}.pdf");
    }

    private bool IsAdmin =>
        User.IsInRole(DomainRoles.SystemAdmin) || User.IsInRole(DomainRoles.CoopAdmin);

    // Lido do banco a cada requisição: mudança de organização ou desativação vale na hora
    private Task<AdminScope?> AdminScopeAsync(CancellationToken cancellationToken) =>
        IsAdmin ? _userService.GetAdminScopeAsync(UserId, cancellationToken) : Task.FromResult<AdminScope?>(null);

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("User id claim was not found."));
}
