using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Interfaces;
using ReceiptGenerator.Application.Services;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Api.Controllers;

[ApiController]
[Authorize(Roles = $"{UserRole.SystemAdmin},{UserRole.CoopAdmin}")]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> Get(CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();
        return Ok(await _userService.GetAllAsync(scope, cancellationToken));
    }

    [HttpGet("drivers")]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> GetDrivers(CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();
        return Ok(await _userService.GetActiveDriversAsync(scope, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        // CoopAdmin só pode criar contas de Driver
        if (User.IsInRole(UserRole.CoopAdmin) && request.Role != UserRole.Driver)
        {
            return Forbid();
        }

        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();

        var result = await _userService.CreateAsync(request, scope, cancellationToken);

        return result.Status switch
        {
            CreateUserStatus.Created => CreatedAtAction(
                nameof(Get),
                new { id = result.User!.Id },
                result.User),
            CreateUserStatus.UsernameAlreadyExists => Conflict(new
            {
                message = "Este nome de usuário já está cadastrado."
            }),
            CreateUserStatus.InvalidRole => BadRequest(new
            {
                message = "O perfil informado é inválido."
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPut("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();

        var activated = await _userService.ActivateAsync(id, scope, cancellationToken);
        return activated ? NoContent() : NotFound();
    }

    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
    {
        if (id == UserId)
        {
            return BadRequest("You cannot deactivate your own user.");
        }

        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();

        var deactivated = await _userService.DeactivateAsync(id, scope, cancellationToken);
        return deactivated ? NoContent() : NotFound();
    }

    [HttpPut("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbid();

        var reset = await _userService.ResetPasswordAsync(id, request.NewPassword, scope, cancellationToken);
        return reset ? NoContent() : NotFound();
    }

    // Lido do banco a cada requisição: mudança de organização ou desativação vale na hora
    private Task<AdminScope?> AdminScopeAsync(CancellationToken cancellationToken) =>
        _userService.GetAdminScopeAsync(UserId, cancellationToken);

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("User id claim was not found."));
}
