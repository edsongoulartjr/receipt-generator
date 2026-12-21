using ReceiptGenerator.Domain.Entities;

namespace ReceiptGenerator.Application.Abstractions;

public interface ITokenGenerator
{
    /// <summary>Validade dos tokens emitidos por <see cref="Generate"/>.</summary>
    TimeSpan AccessTokenLifetime { get; }

    string Generate(User user);
}
