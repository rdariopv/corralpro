using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Tests;

public sealed class MultiTenantIsolationTests
{
    private sealed class TestTenantContext(Guid? farmId) : ITenantContext
    {
        public Guid? FarmId => farmId;
        public Guid? UserId => Guid.NewGuid();
        public string? Role => "Owner";
        public bool HasTenant => farmId.HasValue && farmId.Value != Guid.Empty;
    }

    private static DbContextOptions<CorralDbContext> CreateInMemoryOptions(string dbName)
        => new DbContextOptionsBuilder<CorralDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

    [Fact]
    public void DbContext_Registers_All_Thirteen_Official_Tables()
    {
        var options = CreateInMemoryOptions(nameof(DbContext_Registers_All_Thirteen_Official_Tables));
        using var context = new CorralDbContext(options, new TestTenantContext(null));

        var tableNames = context.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(t => t is not null)
            .Distinct()
            .OrderBy(t => t)
            .ToList();

        var expectedTables = new[]
        {
            "animal_kardex_events",
            "animal_types",
            "animals",
            "farm_audits",
            "farm_events",
            "farm_roles",
            "farms",
            "feeding_rations",
            "integration_events",
            "milking_records",
            "paddock_movements",
            "paddocks",
            "subscription_payments",
            "system_settings",
            "users"
        };

        Assert.Equal(expectedTables, tableNames);
    }

    [Fact]
    public async Task GlobalQueryFilter_Isolates_Animals_And_MilkingRecords_By_FarmId()
    {
        var dbName = nameof(GlobalQueryFilter_Isolates_Animals_And_MilkingRecords_By_FarmId);
        var options = CreateInMemoryOptions(dbName);
        var farmA = Guid.NewGuid();
        var farmB = Guid.NewGuid();
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        await using (var seedA = new CorralDbContext(options, new TestTenantContext(farmA)))
        {
            var animalA = new Animal
            {
                FarmId = farmA,
                EarTag = "A-101",
                Sex = AnimalSex.F,
                Stage = AnimalStage.MilkingCow
            };
            seedA.Farms.Add(new Farm { Id = farmA, Name = "Finca A", Nickname = "A", OwnerName = "Owner A", TrialEndsAt = DateTime.UtcNow.AddDays(45) });
            seedA.Animals.Add(animalA);
            seedA.MilkingRecords.Add(new MilkingRecord
            {
                FarmId = farmA,
                AnimalId = animalA.Id,
                RecordedByUserId = userA,
                SessionShift = MilkingShift.AM,
                Liters = 15.5m,
                CaptureMethod = CaptureMethod.Voice
            });
            await seedA.SaveChangesAsync();
        }

        await using (var seedB = new CorralDbContext(options, new TestTenantContext(farmB)))
        {
            var animalB = new Animal
            {
                FarmId = farmB,
                EarTag = "B-202",
                Sex = AnimalSex.F,
                Stage = AnimalStage.MilkingCow
            };
            seedB.Farms.Add(new Farm { Id = farmB, Name = "Finca B", Nickname = "B", OwnerName = "Owner B", TrialEndsAt = DateTime.UtcNow.AddDays(45) });
            seedB.Animals.Add(animalB);
            seedB.MilkingRecords.Add(new MilkingRecord
            {
                FarmId = farmB,
                AnimalId = animalB.Id,
                RecordedByUserId = userB,
                SessionShift = MilkingShift.PM,
                Liters = 18.0m,
                CaptureMethod = CaptureMethod.OcrPhoto
            });
            await seedB.SaveChangesAsync();
        }

        await using (var queryAsFarmA = new CorralDbContext(options, new TestTenantContext(farmA)))
        {
            var animals = await queryAsFarmA.Animals.ToListAsync();
            var milkings = await queryAsFarmA.MilkingRecords.ToListAsync();

            Assert.Single(animals);
            Assert.Equal("A-101", animals[0].EarTag);
            Assert.Single(milkings);
            Assert.Equal(15.5m, milkings[0].Liters);
        }

        await using (var queryWithoutTenant = new CorralDbContext(options, new TestTenantContext(null)))
        {
            Assert.Empty(await queryWithoutTenant.Animals.ToListAsync());
            Assert.Empty(await queryWithoutTenant.MilkingRecords.ToListAsync());
            Assert.Empty(await queryWithoutTenant.IntegrationEvents.ToListAsync());
        }
    }

    [Fact]
    public async Task GlobalQueryFilter_Excludes_SoftDeleted_Entities()
    {
        var dbName = nameof(GlobalQueryFilter_Excludes_SoftDeleted_Entities);
        var options = CreateInMemoryOptions(dbName);
        var farmId = Guid.NewGuid();

        await using (var ctx = new CorralDbContext(options, new TestTenantContext(farmId)))
        {
            ctx.Paddocks.Add(new Paddock { FarmId = farmId, Code = "P01", Name = "Potrero 1", AreaHectares = 2.5m });
            ctx.Paddocks.Add(new Paddock { FarmId = farmId, Code = "P02", Name = "Potrero 2", AreaHectares = 3.0m, DeletedAt = DateTime.UtcNow });
            await ctx.SaveChangesAsync();
        }

        await using (var queryCtx = new CorralDbContext(options, new TestTenantContext(farmId)))
        {
            var activePaddocks = await queryCtx.Paddocks.ToListAsync();
            Assert.Single(activePaddocks);
            Assert.Equal("P01", activePaddocks[0].Code);
        }
    }
}
