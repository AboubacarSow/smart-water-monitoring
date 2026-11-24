namespace SmartWater.Application.Abstractions.Persistence;

public interface IDatabaseExceptionClassifier
{
    bool IsUniqueConstraintViolation(
        Exception exception,
        string constraintName);
}
