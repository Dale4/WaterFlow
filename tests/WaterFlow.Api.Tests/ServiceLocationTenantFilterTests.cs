using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Data;

namespace WaterFlow.Api.Tests;

public class ServiceLocationTenantFilterTests : IClassFixture<WaterFlowApiFactory>
{
    private readonly WaterFlowApiFactory _factory;

    public ServiceLocationTenantFilterTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Query_ReturnsOnlyTheCurrentTenant()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        await using (var writeScope = _factory.Services.CreateAsyncScope())
        {
            var db = writeScope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
            db.Tenants.AddRange(
                new Tenant { Id = firstId, Name = $"First {firstId:N}" },
                new Tenant { Id = secondId, Name = $"Second {secondId:N}" });
            db.ServiceLocations.AddRange(
                new ServiceLocation
                {
                    TenantId = firstId,
                    LocationCode = "NA-101",
                    LocationType = "residential",
                    Status = "active"
                },
                new ServiceLocation
                {
                    TenantId = secondId,
                    LocationCode = "NA-102",
                    LocationType = "residential",
                    Status = "active"
                });
            await db.SaveChangesAsync();
        }

        await using var readScope = _factory.Services.CreateAsyncScope();
        var current = readScope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var readDb = readScope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = firstId;

        var rows = await readDb.ServiceLocations.ToListAsync();

        var row = Assert.Single(rows);
        Assert.Equal(firstId, row.TenantId);
        Assert.Equal("NA-101", row.LocationCode);
        Assert.NotEqual(default, row.CreatedAt);
        Assert.Equal(row.CreatedAt, row.UpdatedAt);
    }
}
