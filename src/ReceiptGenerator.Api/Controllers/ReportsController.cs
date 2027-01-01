using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Interfaces;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    private readonly IUserService _userService;

    public ReportsController(IReportService reportService, IUserService userService)
    {
        _reportService = reportService;
        _userService = userService;
    }

    [HttpGet("monthly-summary")]
    public async Task<ActionResult<ReportSummaryResponse>> GetMonthlySummary(
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] int? driverId,
        CancellationToken cancellationToken)
    {
        // Motorista vê só os próprios dados; admin filtra por motorista dentro da própria organização
        var scope = IsAdmin ? await _userService.GetAdminScopeAsync(UserId, cancellationToken) : null;
        var result = scope is not null
            ? await _reportService.GetMonthlySummaryAsync(driverId, year, month, scope.OrganizationFilter, cancellationToken)
            : await _reportService.GetMonthlySummaryAsync(UserId, year, month, organizationId: null, cancellationToken);
        return Ok(result);
    }

    private bool IsAdmin =>
        User.IsInRole(UserRole.SystemAdmin) || User.IsInRole(UserRole.CoopAdmin);

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("User id claim was not found."));
}
