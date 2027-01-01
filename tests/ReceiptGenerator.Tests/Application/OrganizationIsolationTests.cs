using System.Reflection;
using AwesomeAssertions;
using NSubstitute;
using ReceiptGenerator.Application.Abstractions;
using ReceiptGenerator.Application.DTOs;
using ReceiptGenerator.Application.Services;
using ReceiptGenerator.Domain.Entities;
using ReceiptGenerator.Domain.Repositories;

namespace ReceiptGenerator.Tests.Application;

/// <summary>Admin de uma organização não vê nem altera nada de outra organização ou de independentes.</summary>
public sealed class OrganizationIsolationTests
{
    private const int CoopId = 1;
    private const int OtherOrgId = 2;

    private static readonly AdminScope CoopAdmin = AdminScope.For(UserRole.CoopAdmin, CoopId);
    private static readonly AdminScope SystemAdmin = AdminScope.For(UserRole.SystemAdmin, CoopId);

    private readonly IReceiptRepository _receipts = Substitute.For<IReceiptRepository>();
    private readonly IClientRepository _clients = Substitute.For<IClientRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IReceiptPdfGenerator _pdf = Substitute.For<IReceiptPdfGenerator>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ReceiptService _receiptService;
    private readonly UserService _userService;

    public OrganizationIsolationTests()
    {
        _receiptService = new ReceiptService(_receipts, _clients, _users, _pdf);
        _userService = new UserService(_users, _hasher);
        _hasher.Hash(Arg.Any<string>()).Returns("novo-hash");
        _receipts.GetAllPagedAsync(default, default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(((IReadOnlyList<Receipt>)new List<Receipt>(), 0));
        _receipts.GetNextNumberAsync(default, default).ReturnsForAnyArgs(1);
    }

    private static User Driver(int? organizationId, string role = UserRole.Driver, bool active = true)
    {
        var user = new User($"u{Guid.NewGuid():N}"[..12], "hash-original", role, "Fulano");
        user.AssignOrganization(organizationId);
        if (!active) user.Deactivate();
        return user;
    }

    private static Receipt ReceiptOf(User owner)
    {
        var receipt = new Receipt(null, 20, "Corrida", 50m);
        typeof(Receipt).GetProperty(nameof(Receipt.User), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(receipt, owner);
        return receipt;
    }

    private static ReceiptRequest Request(int? driverUserId = null) =>
        new(null, "Corrida", 10m, null, null, null, null, null, null, null, DriverUserId: driverUserId);

    // ── Recibos: listagem e relatório ─────────────────────────────────────────

    [Fact(DisplayName = "Lista de recibos do CoopAdmin filtra pela organização dele")]
    public async Task GetAll_CoopAdmin_FiltersByOrganization()
    {
        await _receiptService.GetAllAsync(CoopAdmin, 1, 20);

        await _receipts.Received(1).GetAllPagedAsync(1, 20, null, null, false, null, CoopId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Lista de recibos do SystemAdmin não filtra organização")]
    public async Task GetAll_SystemAdmin_HasNoFilter()
    {
        await _receiptService.GetAllAsync(SystemAdmin, 1, 20);

        await _receipts.Received(1).GetAllPagedAsync(1, 20, null, null, false, null, null, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CoopAdmin sem organização recebe filtro que não casa com ninguém")]
    public async Task GetAll_CoopAdminWithoutOrganization_SeesNothing()
    {
        await _receiptService.GetAllAsync(AdminScope.For(UserRole.CoopAdmin, null), 1, 20);

        await _receipts.Received(1).GetAllPagedAsync(1, 20, null, null, false, null, AdminScope.NoOrganization, Arg.Any<CancellationToken>());
    }

    // ── Recibos: acesso por id ────────────────────────────────────────────────

    [Fact(DisplayName = "CoopAdmin abre recibo de motorista da própria organização")]
    public async Task GetByAnyId_SameOrganization_Returns()
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(CoopId)));

        (await _receiptService.GetByAnyIdAsync(5, CoopAdmin)).Should().NotBeNull();
    }

    [Theory(DisplayName = "CoopAdmin não abre recibo de outra organização nem de independente")]
    [InlineData(OtherOrgId)]
    [InlineData(null)]
    public async Task GetByAnyId_OutOfScope_ReturnsNull(int? ownerOrganization)
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(ownerOrganization)));

        (await _receiptService.GetByAnyIdAsync(5, CoopAdmin)).Should().BeNull();
    }

    [Fact(DisplayName = "CoopAdmin não edita recibo de outra organização")]
    public async Task UpdateByAnyId_OutOfScope_DoesNotUpdate()
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(OtherOrgId)));

        (await _receiptService.UpdateByAnyIdAsync(5, CoopAdmin, Request())).Should().BeFalse();
        await _receipts.DidNotReceive().UpdateAsync(Arg.Any<Receipt>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CoopAdmin não cancela recibo de outra organização")]
    public async Task DeleteByAnyId_OutOfScope_DoesNotCancel()
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(OtherOrgId)));

        (await _receiptService.DeleteByAnyIdAsync(5, CoopAdmin, "x")).Should().BeFalse();
        await _receipts.DidNotReceive().CancelAsync(Arg.Any<Receipt>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CoopAdmin não gera PDF de recibo de outra organização")]
    public async Task GeneratePdfByAnyId_OutOfScope_ReturnsNull()
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(OtherOrgId)));

        (await _receiptService.GeneratePdfByAnyIdAsync(5, CoopAdmin)).Should().BeNull();
        _pdf.DidNotReceive().Generate(Arg.Any<Receipt>());
    }

    [Fact(DisplayName = "SystemAdmin abre recibo de qualquer organização")]
    public async Task GetByAnyId_SystemAdmin_SeesEverything()
    {
        _receipts.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(ReceiptOf(Driver(OtherOrgId)));

        (await _receiptService.GetByAnyIdAsync(5, SystemAdmin)).Should().NotBeNull();
    }

    // ── Recibos: emitir em nome de motorista ──────────────────────────────────

    [Fact(DisplayName = "CoopAdmin não emite recibo em nome de motorista de outra organização")]
    public async Task Create_OnBehalfOfOtherOrganization_ReturnsNull()
    {
        _users.GetByIdAsync(20, Arg.Any<CancellationToken>()).Returns(Driver(OtherOrgId));

        (await _receiptService.CreateAsync(99, CoopAdmin, Request(driverUserId: 20))).Should().BeNull();
        await _receipts.DidNotReceive().AddAsync(Arg.Any<Receipt>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CoopAdmin emite recibo em nome de motorista da própria organização")]
    public async Task Create_OnBehalfOfSameOrganization_Creates()
    {
        _users.GetByIdAsync(20, Arg.Any<CancellationToken>()).Returns(Driver(CoopId));

        (await _receiptService.CreateAsync(99, CoopAdmin, Request(driverUserId: 20))).Should().NotBeNull();
        await _receipts.Received(1).AddAsync(Arg.Is<Receipt>(r => r.UserId == 20), Arg.Any<CancellationToken>());
    }

    // ── Usuários ──────────────────────────────────────────────────────────────

    [Fact(DisplayName = "Lista de usuários e de motoristas do CoopAdmin filtra pela organização")]
    public async Task Users_CoopAdmin_FiltersByOrganization()
    {
        _users.GetAllAsync(Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(new List<User>());
        _users.GetActiveDriversAsync(Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(new List<User>());

        await _userService.GetAllAsync(CoopAdmin);
        await _userService.GetActiveDriversAsync(CoopAdmin);

        await _users.Received(1).GetAllAsync(CoopId, Arg.Any<CancellationToken>());
        await _users.Received(1).GetActiveDriversAsync(CoopId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Usuário criado pelo admin entra na organização dele")]
    public async Task CreateUser_InheritsAdminOrganization()
    {
        var request = new CreateUserRequest("novo", "senha123", UserRole.Driver, "Novo Motorista");

        await _userService.CreateAsync(request, CoopAdmin);

        await _users.Received(1).AddAsync(Arg.Is<User>(u => u.OrganizationId == CoopId), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CoopAdmin não reseta senha nem desativa motorista de outra organização")]
    public async Task ManageUser_OtherOrganization_IsRefused()
    {
        var stranger = Driver(OtherOrgId);
        _users.GetByIdAsync(30, Arg.Any<CancellationToken>()).Returns(stranger);

        (await _userService.ResetPasswordAsync(30, "novasenha", CoopAdmin)).Should().BeFalse();
        (await _userService.DeactivateAsync(30, CoopAdmin)).Should().BeFalse();
        (await _userService.ActivateAsync(30, CoopAdmin)).Should().BeFalse();

        stranger.PasswordHash.Should().Be("hash-original");
        stranger.IsActive.Should().BeTrue();
        await _users.DidNotReceive().UpdateAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "CoopAdmin não reseta senha de outro admin, nem da própria organização")]
    [InlineData(UserRole.CoopAdmin)]
    [InlineData(UserRole.SystemAdmin)]
    public async Task ResetPassword_OfAnotherAdmin_IsRefused(string role)
    {
        var admin = Driver(CoopId, role);
        _users.GetByIdAsync(31, Arg.Any<CancellationToken>()).Returns(admin);

        (await _userService.ResetPasswordAsync(31, "novasenha", CoopAdmin)).Should().BeFalse();
        admin.PasswordHash.Should().Be("hash-original");
    }

    [Fact(DisplayName = "CoopAdmin reseta senha de motorista da própria organização")]
    public async Task ResetPassword_DriverOfSameOrganization_Works()
    {
        var driver = Driver(CoopId);
        _users.GetByIdAsync(32, Arg.Any<CancellationToken>()).Returns(driver);

        (await _userService.ResetPasswordAsync(32, "novasenha", CoopAdmin)).Should().BeTrue();
        driver.PasswordHash.Should().Be("novo-hash");
    }

    // ── Resolução do escopo ───────────────────────────────────────────────────

    [Fact(DisplayName = "Escopo do admin vem da organização gravada no banco")]
    public async Task GetAdminScope_UsesStoredOrganization()
    {
        _users.GetByIdAsync(40, Arg.Any<CancellationToken>()).Returns(Driver(CoopId, UserRole.CoopAdmin));

        var scope = await _userService.GetAdminScopeAsync(40);

        scope.Should().NotBeNull();
        scope!.OrganizationFilter.Should().Be(CoopId);
    }

    [Fact(DisplayName = "Motorista, admin desativado ou usuário inexistente não têm escopo de admin")]
    public async Task GetAdminScope_NonAdminOrInactive_ReturnsNull()
    {
        _users.GetByIdAsync(41, Arg.Any<CancellationToken>()).Returns(Driver(CoopId));
        _users.GetByIdAsync(42, Arg.Any<CancellationToken>()).Returns(Driver(CoopId, UserRole.CoopAdmin, active: false));

        (await _userService.GetAdminScopeAsync(41)).Should().BeNull();
        (await _userService.GetAdminScopeAsync(42)).Should().BeNull();
        (await _userService.GetAdminScopeAsync(43)).Should().BeNull();
    }
}
