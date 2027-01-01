using ReceiptGenerator.Application.Abstractions;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Interfaces;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Domain.Repositories;

namespace ReceiptGenerator.Application.Services;

public sealed class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;

    public UserService(IUserRepository users, IPasswordHasher passwordHasher)
    {
        _users = users;
        _passwordHasher = passwordHasher;
    }

    public async Task<AdminScope?> GetAdminScopeAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        return user is { IsActive: true } && UserRole.IsAdmin(user.Role)
            ? AdminScope.For(user.Role, user.OrganizationId)
            : null;
    }

    public async Task<IReadOnlyList<UserResponse>> GetAllAsync(AdminScope scope, CancellationToken cancellationToken = default)
    {
        var users = await _users.GetAllAsync(scope.OrganizationFilter, cancellationToken);
        return users.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<UserResponse>> GetActiveDriversAsync(AdminScope scope, CancellationToken cancellationToken = default)
    {
        var drivers = await _users.GetActiveDriversAsync(scope.OrganizationFilter, cancellationToken);
        return drivers.Select(Map).ToList();
    }

    public async Task<CreateUserResult> CreateAsync(CreateUserRequest request, AdminScope scope, CancellationToken cancellationToken = default)
    {
        if (!UserRole.IsValid(request.Role))
        {
            return new CreateUserResult(CreateUserStatus.InvalidRole);
        }

        if (await _users.GetByUsernameAsync(request.Username, cancellationToken) is not null)
        {
            return new CreateUserResult(CreateUserStatus.UsernameAlreadyExists);
        }

        var user = new User(request.Username, _passwordHasher.Hash(request.Password), request.Role, request.FullName);
        user.AssignOrganization(scope.OrganizationForNewUsers);
        await _users.AddAsync(user, cancellationToken);
        return new CreateUserResult(CreateUserStatus.Created, Map(user));
    }

    public async Task<bool> ActivateAsync(int id, AdminScope scope, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken);
        if (!scope.CanManage(user))
        {
            return false;
        }

        user.Activate();
        await _users.UpdateAsync(user, cancellationToken);
        return true;
    }

    public async Task<bool> DeactivateAsync(int id, AdminScope scope, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken);
        if (!scope.CanManage(user))
        {
            return false;
        }

        user.Deactivate();
        await _users.UpdateAsync(user, cancellationToken);
        return true;
    }

    public async Task<UserResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(id, cancellationToken);
        return user is null ? null : Map(user);
    }

    public async Task<UpdateProfileResult> UpdateProfileAsync(
        int userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return new UpdateProfileResult(UpdateProfileStatus.UserNotFound);
        }

        if (request.NewPassword is not null)
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword)
                || !_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            {
                return new UpdateProfileResult(UpdateProfileStatus.WrongPassword);
            }

            user.ChangePasswordHash(_passwordHasher.Hash(request.NewPassword));
        }

        if (request.FullName is not null)
        {
            user.SetFullName(request.FullName);
        }

        if (request.Phone is not null)
        {
            user.SetPhone(request.Phone);
        }

        if (request.Email is not null)
        {
            user.SetEmail(request.Email);
        }

        await _users.UpdateAsync(user, cancellationToken);
        return new UpdateProfileResult(UpdateProfileStatus.Ok);
    }

    public async Task<bool> ResetPasswordAsync(int targetUserId, string newPassword, AdminScope scope, CancellationToken cancellationToken = default)
    {
        var user = await _users.GetByIdAsync(targetUserId, cancellationToken);
        if (!scope.CanManage(user))
        {
            return false;
        }

        user.ChangePasswordHash(_passwordHasher.Hash(newPassword));
        await _users.UpdateAsync(user, cancellationToken);
        return true;
    }

    private static UserResponse Map(User user) =>
        new(user.Id, user.Username, user.FullName, user.Role, user.IsActive, user.Phone, user.Email, user.UpdatedAt);
}
