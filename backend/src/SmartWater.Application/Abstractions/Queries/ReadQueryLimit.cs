namespace SmartWater.Application.Abstractions.Queries;

internal static class ReadQueryLimit
{
    public static int Normalize(int? limit) =>
        Math.Clamp(limit ?? 100, 1, 500);
}
