using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Domain.Repositories;

public interface IUserRepository
{
    /// <param name="organizationId">Restringe à organização; nulo = todos.</param>
    Task<IReadOnlyList<User>> GetAllAsync(int? organizationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetActiveDriversAsync(int? organizationId, CancellationToken cancellationToken = default);
    Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task AddAsync(User user, CancellationToken cancellationToken = default);
    Task UpdateAsync(User user, CancellationToken cancellationToken = default);
}
