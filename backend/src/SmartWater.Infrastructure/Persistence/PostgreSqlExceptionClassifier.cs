using Npgsql;
using SmartWater.Application.Abstractions.Persistence;

namespace SmartWater.Infrastructure.Persistence;

public sealed class PostgreSqlExceptionClassifier
    : IDatabaseExceptionClassifier
{
    public bool IsUniqueConstraintViolation(
        Exception exception,
        string constraintName)
    {
        for (Exception? current = exception;
             current is not null;
             current = current.InnerException)
        {
            if (current is PostgresException postgresException &&
                postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
                postgresException.ConstraintName == constraintName)
            {
                return true;
            }
        }

        return false;
    }
}