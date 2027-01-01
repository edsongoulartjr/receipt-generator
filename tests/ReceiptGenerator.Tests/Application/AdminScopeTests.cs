using AwesomeAssertions;
using ReceiptGenerator.Application.Services;
using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Tests.Application;

public sealed class AdminScopeTests
{
    private static User UserIn(int? organizationId, string role = UserRole.Driver)
    {
        var user = new User($"u{Guid.NewGuid():N}"[..10], "hash", role);
        user.AssignOrganization(organizationId);
        return user;
    }

    [Fact(DisplayName = "SystemAdmin enxerga todas as organizações")]
    public void SystemAdmin_HasNoOrganizationFilter()
    {
        var scope = AdminScope.For(UserRole.SystemAdmin, organizationId: 1);

        scope.OrganizationFilter.Should().BeNull();
        scope.Covers(UserIn(2)).Should().BeTrue();
        scope.Covers(UserIn(null)).Should().BeTrue();
    }

    [Fact(DisplayName = "CoopAdmin enxerga só a própria organização")]
    public void CoopAdmin_FiltersByOwnOrganization()
    {
        var scope = AdminScope.For(UserRole.CoopAdmin, organizationId: 1);

        scope.OrganizationFilter.Should().Be(1);
        scope.Covers(UserIn(1)).Should().BeTrue();
        scope.Covers(UserIn(2)).Should().BeFalse();
        scope.Covers(UserIn(null)).Should().BeFalse();
    }

    [Fact(DisplayName = "CoopAdmin sem organização não enxerga ninguém")]
    public void CoopAdmin_WithoutOrganization_SeesNothing()
    {
        var scope = AdminScope.For(UserRole.CoopAdmin, organizationId: null);

        scope.OrganizationFilter.Should().Be(AdminScope.NoOrganization);
        scope.Covers(UserIn(null)).Should().BeFalse();
        scope.Covers(UserIn(1)).Should().BeFalse();
    }

    [Fact(DisplayName = "CoopAdmin só gerencia motoristas da própria organização")]
    public void CoopAdmin_CanManageOnlyDriversOfOwnOrganization()
    {
        var scope = AdminScope.For(UserRole.CoopAdmin, organizationId: 1);

        scope.CanManage(UserIn(1, UserRole.Driver)).Should().BeTrue();
        scope.CanManage(UserIn(1, UserRole.CoopAdmin)).Should().BeFalse();
        scope.CanManage(UserIn(1, UserRole.SystemAdmin)).Should().BeFalse();
        scope.CanManage(UserIn(2, UserRole.Driver)).Should().BeFalse();
    }

    [Fact(DisplayName = "SystemAdmin gerencia qualquer usuário")]
    public void SystemAdmin_CanManageAnyone()
    {
        var scope = AdminScope.For(UserRole.SystemAdmin, organizationId: null);

        scope.CanManage(UserIn(2, UserRole.CoopAdmin)).Should().BeTrue();
        scope.CanManage(UserIn(null, UserRole.Driver)).Should().BeTrue();
    }

    [Fact(DisplayName = "Motorista não tem escopo de admin")]
    public void Driver_IsNotAnAdminScope()
    {
        var act = () => AdminScope.For(UserRole.Driver, organizationId: 1);

        act.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Novos usuários herdam a organização de quem os cria")]
    public void OrganizationForNewUsers_IsTheAdminsOrganization()
    {
        AdminScope.For(UserRole.CoopAdmin, 1).OrganizationForNewUsers.Should().Be(1);
        AdminScope.For(UserRole.SystemAdmin, 3).OrganizationForNewUsers.Should().Be(3);
        AdminScope.For(UserRole.SystemAdmin, null).OrganizationForNewUsers.Should().BeNull();
    }
}
