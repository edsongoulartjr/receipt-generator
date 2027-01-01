using System.Net.Sockets;
using AwesomeAssertions;
using Npgsql;
using ReceiptGenerator.Infrastructure.Persistence;

namespace ReceiptGenerator.Tests.Infrastructure;

public sealed class SafeRetryExecutionStrategyTests
{
    [Fact]
    public void Repete_quando_nao_conseguiu_conectar()
    {
        var exception = new NpgsqlException("Failed to connect", new SocketException((int)SocketError.ConnectionRefused));

        SafeRetryExecutionStrategy.IsSafeToRetry(exception).Should().BeTrue();
    }

    [Fact]
    public void Nao_repete_quando_a_conexao_cai_no_meio_do_comando()
    {
        var exception = new NpgsqlException("Exception while reading from stream",
            new IOException("reset", new SocketException((int)SocketError.ConnectionReset)));

        SafeRetryExecutionStrategy.IsSafeToRetry(exception).Should().BeFalse();
    }

    [Theory]
    [InlineData(PostgresErrorCodes.TooManyConnections, true)]
    [InlineData(PostgresErrorCodes.CannotConnectNow, true)]
    [InlineData(PostgresErrorCodes.TransactionResolutionUnknown, false)]
    [InlineData(PostgresErrorCodes.UniqueViolation, false)]
    public void Erro_do_servidor_so_repete_se_for_transitorio_e_sem_gravacao(string sqlState, bool expected)
    {
        var exception = new PostgresException("erro", "ERROR", "ERROR", sqlState);

        SafeRetryExecutionStrategy.IsSafeToRetry(exception).Should().Be(expected);
    }
}
