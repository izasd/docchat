using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DocChat.Infra.Dados;

public static class DbUpdateExceptionExtensions
{
    public static bool EhViolacaoDeUnicidade(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
