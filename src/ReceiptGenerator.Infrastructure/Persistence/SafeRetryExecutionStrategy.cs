using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL;

namespace ReceiptGenerator.Infrastructure.Persistence;

/// <summary>
/// Repete operações após falhas transitórias do banco, mas só quando é certo que nada foi gravado.
/// Se a conexão cai no meio do comando, o commit pode ter ocorrido; repetir duplicaria um recibo.
/// </summary>
public sealed class SafeRetryExecutionStrategy : NpgsqlRetryingExecutionStrategy
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(2);

    public SafeRetryExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : base(dependencies, MaxRetries, MaxDelay, errorCodesToAdd: null)
    {
    }

    protected override bool ShouldRetryOn(Exception? exception)
    {
        return IsSafeToRetry(exception) && base.ShouldRetryOn(exception);
    }

    public static bool IsSafeToRetry(Exception? exception) => exception switch
    {
        // O servidor respondeu com erro: a instrução foi rejeitada
        PostgresException postgres => postgres.IsTransient
            && postgres.SqlState != PostgresErrorCodes.TransactionResolutionUnknown,
        // Não chegou a conectar. Queda no meio do comando vem como IOException e não é repetida
        NpgsqlException { InnerException: SocketException } npgsql => npgsql.IsTransient,
        _ => false
    };
}
