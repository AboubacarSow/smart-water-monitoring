using SmartWater.Application.Devices.Get;
using SmartWater.Tests.Infrastructure;

namespace SmartWater.Tests.Application.Devices.Get;

public sealed class GetDeviceHandlerTests
{
    [Fact]
    public async Task Handle_WhenDeviceDoesNotExist_ReturnsNotFoundStatus()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var result = await new GetDeviceQueryHandler(database.DbContext)
            .Handle(
                new GetDeviceQuery("missing"),
                CancellationToken.None);

        Assert.Equal(GetDeviceStatus.NotFound, result.Status);
        Assert.Null(result.Device);
    }
}
