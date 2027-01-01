using System.Diagnostics.CodeAnalysis;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Application.Services;

/// <summary>
/// O que um admin pode ver e gerenciar. SystemAdmin: tudo. CoopAdmin: só a própria organização,
/// e só gerencia motoristas (não reseta senha de outro admin).
/// </summary>
public sealed record AdminScope
{
    /// <summary>Filtro que não corresponde a nenhuma organização (CoopAdmin sem organização).</summary>
    public const int NoOrganization = 0;

    private AdminScope(string role, int? organizationId)
    {
        Role = role;
        OrganizationId = organizationId;
    }

    public string Role { get; }
    public int? OrganizationId { get; }

    public bool IsSystemAdmin => Role == UserRole.SystemAdmin;

    /// <summary>Organização para filtrar consultas; nulo = sem filtro.</summary>
    public int? OrganizationFilter => IsSystemAdmin ? null : OrganizationId ?? NoOrganization;

    /// <summary>Usuários criados por este admin entram na mesma organização dele.</summary>
    public int? OrganizationForNewUsers => OrganizationId;

    public static AdminScope For(string role, int? organizationId) =>
        UserRole.IsAdmin(role)
            ? new AdminScope(role, organizationId)
            : throw new ArgumentException("Only admins have an admin scope.", nameof(role));

    public bool Covers(User? user) =>
        IsSystemAdmin || (user is not null && OrganizationId.HasValue && user.OrganizationId == OrganizationId);

    public bool CanManage([NotNullWhen(true)] User? user) =>
        user is not null && Covers(user) && (IsSystemAdmin || user.Role == UserRole.Driver);
}
