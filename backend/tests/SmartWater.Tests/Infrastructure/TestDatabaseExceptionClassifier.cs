using SmartWater.Application.Abstractions.Persistence;

namespace SmartWater.Tests.Infrastructure;

public sealed class TestDatabaseExceptionClassifier
    : IDatabaseExceptionClassifier
{
    public bool IsUniqueConstraintViolation(
        Exception exception,
        string constraintName)
        => false;
}