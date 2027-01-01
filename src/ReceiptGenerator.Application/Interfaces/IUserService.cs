using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Services;

namespace ReceiptGenerator.Application.Interfaces;

public interface IUserService
{
    /// <summary>Escopo de admin do usuário; nulo se não for admin ativo.</summary>
    Task<AdminScope?> GetAdminScopeAsync(int userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserResponse>> GetAllAsync(AdminScope scope, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserResponse>> GetActiveDriversAsync(AdminScope scope, CancellationToken cancellationToken = default);
    Task<UserResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<CreateUserResult> CreateAsync(CreateUserRequest request, AdminScope scope, CancellationToken cancellationToken = default);
    Task<bool> ActivateAsync(int id, AdminScope scope, CancellationToken cancellationToken = default);
    Task<bool> DeactivateAsync(int id, AdminScope scope, CancellationToken cancellationToken = default);
    Task<UpdateProfileResult> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<bool> ResetPasswordAsync(int targetUserId, string newPassword, AdminScope scope, CancellationToken cancellationToken = default);
}
