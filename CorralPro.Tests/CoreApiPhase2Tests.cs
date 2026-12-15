using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Application.Mappings;
using CorralPro.Application.Services;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using CorralPro.Infrastructure.Outbox;
using CorralPro.Infrastructure.Persistence;
using CorralPro.Infrastructure.Repositories;
using CorralPro.Infrastructure.Security;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CorralPro.Tests;

public sealed class CoreApiPhase2Tests
{
    private sealed class MutableTenantContext : ITenantContext
    {
        public Guid? FarmId { get; set; }
        public Guid? UserId { get; set; }
        public string? Role { get; set; } = "Owner";
        public bool HasTenant => FarmId.HasValue && FarmId.Value != Guid.Empty;
    }

    private static IMapper CreateMapper()
    {
        var config = new TypeAdapterConfig();
        config.Scan(typeof(MappingConfig).Assembly);
        return new Mapper(config);
    }

    private static IConfiguration CreateTestConfiguration()
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "CorralPro_UnitTest_Jwt_Secret_Key_AtLeast_32_Bytes!",
                ["Jwt:Issuer"] = "CorralPro.Api",
                ["Jwt:Audience"] = "CorralPro.Clients",
                ["Jwt:ExpiryMinutes"] = "60"
            })
            .Build();

    private static CorralDbContext CreateDbContext(string dbName, ITenantContext tenant)
    {
        var options = new DbContextOptionsBuilder<CorralDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new CorralDbContext(options, tenant);
    }

    [Fact]
    public async Task RegisterFarm_Initializes_45Day_Trial_And_Issues_Jwt_With_FarmId()
    {
        var dbName = nameof(RegisterFarm_Initializes_45Day_Trial_And_Issues_Jwt_With_FarmId);
        var tenant = new MutableTenantContext();
        await using var db = CreateDbContext(dbName, tenant);

        var authService = new AuthService(
            new AuthLookupRepository(db),
            new Pbkdf2PasswordHasher(),
            new JwtTokenGenerator(CreateTestConfiguration()),
            CreateMapper());

        var before = DateTime.UtcNow;
        var response = await authService.RegisterFarmAsync(new RegisterFarmRequest(
            "Hacienda El Roble",
            "El Roble",
            "Ana María",
            "ana@elroble.com",
            "StrongPass123!"));

        Assert.Equal("Trial", response.Farm.SubscriptionStatus.ToString());
        Assert.InRange((response.Farm.TrialEndsAt - before).TotalDays, 44.9, 45.1);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Equal(response.Farm.Id.ToString(), jwt.Claims.First(c => c.Type == "farm_id").Value);

        await Assert.ThrowsAsync<ConflictAppException>(() => authService.RegisterFarmAsync(new RegisterFarmRequest(
            "Otra Finca", "Otra", "Pedro", "ana@elroble.com", "StrongPass123!")));
    }

    [Fact]
    public async Task SyncBatch_Is_Idempotent_When_Sent_Twice_And_Emits_Single_Outbox_Event()
    {
        var dbName = nameof(SyncBatch_Is_Idempotent_When_Sent_Twice_And_Emits_Single_Outbox_Event);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        var milkingId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Sync", Nickname = "Sync", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(45) });
        db.Animals.Add(new Animal { Id = animalId, FarmId = farmId, EarTag = "104", Sex = AnimalSex.F, CostCenterCode = "CC-DAIRY" });
        await db.SaveChangesAsync();

        var syncService = new SyncService(
            tenant,
            new EfRepository<Farm>(db),
            new EfRepository<Animal>(db),
            new EfRepository<Paddock>(db),
            new EfRepository<PaddockMovement>(db),
            new EfRepository<MilkingRecord>(db),
            new EfRepository<FeedingRation>(db),
            new EfRepository<AnimalKardexEvent>(db),
            new EfRepository<FarmAudit>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db,
            CreateMapper());

        var payload = JsonSerializer.SerializeToElement(new
        {
            id = milkingId,
            animalId,
            sessionShift = "AM",
            milkedAt = DateTime.UtcNow,
            liters = 16.5m,
            captureMethod = "Voice",
            voiceTranscript = "Vaca 104 dieciséis punto cinco"
        });

        var batch = new SyncBatchRequest("device-1", new[]
        {
            new SyncBatchItemRequest(Guid.NewGuid(), "MilkingRecord", "CREATE", payload)
        });

        var firstResponse = await syncService.ProcessBatchAsync(batch);
        var secondResponse = await syncService.ProcessBatchAsync(batch);

        Assert.Equal("Applied", firstResponse.Results[0].Status);
        Assert.Equal("AlreadyProcessed", secondResponse.Results[0].Status);
        Assert.Single(await db.MilkingRecords.ToListAsync());
        Assert.Single(await db.IntegrationEvents.Where(e => e.EventType == "MILK_RECORDED").ToListAsync());
    }

    [Fact]
    public async Task PaddockMove_Updates_Occupation_Calculates_RestDays_And_Emits_Outbox_Event()
    {
        var dbName = nameof(PaddockMove_Updates_Occupation_Calculates_RestDays_And_Emits_Outbox_Event);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var paddockId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        db.Paddocks.Add(new Paddock
        {
            Id = paddockId,
            FarmId = farmId,
            Code = "P-04",
            Name = "Potrero Norte",
            AreaHectares = 3.2m,
            TargetRestDays = 30,
            Status = PaddockStatus.Resting,
            CostCenterCode = "CC-PASTURE-P04",
            LastExitAt = DateTime.UtcNow.AddDays(-18)
        });
        db.Animals.Add(new Animal { Id = animalId, FarmId = farmId, EarTag = "205", Sex = AnimalSex.F });
        await db.SaveChangesAsync();

        var paddocksService = new PaddocksService(
            tenant,
            new EfRepository<Paddock>(db),
            new EfRepository<PaddockMovement>(db),
            new EfRepository<Animal>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

        var moveResult = await paddocksService.MoveAsync(paddockId, new MovePaddockRequest(
            animalId, MovementType.Entry, 1, 2.4m, 6.24m, -75.58m, "Ingreso temprano", DateTime.UtcNow));

        Assert.Equal("Occupied", moveResult.PaddockStatus);
        Assert.True(moveResult.EarlyEntryWarning);
        Assert.Equal(18, moveResult.RestDaysAchieved);

        var updatedAnimal = await db.Animals.FirstAsync(a => a.Id == animalId);
        Assert.Equal(paddockId, updatedAnimal.CurrentPaddockId);

        var outboxEvt = await db.IntegrationEvents.SingleAsync();
        Assert.Equal("ANIMAL_MOVED", outboxEvt.EventType);
        Assert.Equal("CC-PASTURE-P04", outboxEvt.CostCenterCode);
    }

    [Fact]
    public async Task Payments_Approve_Activates_Subscription_And_OutboxWorker_Publishes_Events()
    {
        var dbName = nameof(Payments_Approve_Activates_Subscription_And_OutboxWorker_Publishes_Events);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        db.Farms.Add(new Farm
        {
            Id = farmId,
            Name = "Finca Trial",
            Nickname = "Trial",
            OwnerName = "Owner",
            TrialEndsAt = DateTime.UtcNow.AddDays(-1),
            SubscriptionStatus = SubscriptionStatus.Trial
        });
        await db.SaveChangesAsync();

        var farmService = new FarmService(new EfRepository<Farm>(db), tenant, db, CreateMapper());
        await Assert.ThrowsAsync<PaymentRequiredAppException>(() => farmService.EnsureActiveSubscriptionForWriteAsync());

        var paymentsService = new PaymentsService(
            tenant,
            new EfRepository<Farm>(db),
            new EfRepository<SubscriptionPayment>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

        var intent = await paymentsService.CreateQrIntentAsync(new CreateQrIntentRequest("MONTHLY_PRO"));
        var approved = await paymentsService.ApproveAsync(intent.Id);

        Assert.Equal("Approved", approved.Status);
        await farmService.EnsureActiveSubscriptionForWriteAsync();

        var services = new ServiceCollection();
        services.AddScoped<IOutboxRepository>(_ => new OutboxRepository(db));
        services.AddScoped<IErpEventDispatcher>(_ => new LoggingErpEventDispatcher(NullLogger<LoggingErpEventDispatcher>.Instance));
        var provider = services.BuildServiceProvider();

        var worker = new OutboxProcessorWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OutboxProcessorWorker>.Instance);
        var published = await worker.ProcessBatchOnceAsync();

        Assert.Equal(1, published);
        var evt = await db.IntegrationEvents.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(IntegrationEventStatus.Published, evt.Status);
    }

    [Fact]
    public async Task Dashboard_Detects_LowMilkDrop_And_Kardex_Aggregates_Timeline()
    {
        var dbName = nameof(Dashboard_Detects_LowMilkDrop_And_Kardex_Aggregates_Timeline);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var animalId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        var today = DateTime.UtcNow.Date.AddHours(6);
        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Kardex", Nickname = "Kardex", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(30) });
        db.Animals.Add(new Animal { Id = animalId, FarmId = farmId, EarTag = "309", Sex = AnimalSex.F, CostCenterCode = "CC-DAIRY" });
        db.MilkingRecords.Add(new MilkingRecord { FarmId = farmId, AnimalId = animalId, RecordedByUserId = userId, SessionShift = MilkingShift.AM, MilkedAt = today.AddDays(-2), Liters = 20m, CaptureMethod = CaptureMethod.Manual });
        db.MilkingRecords.Add(new MilkingRecord { FarmId = farmId, AnimalId = animalId, RecordedByUserId = userId, SessionShift = MilkingShift.AM, MilkedAt = today, Liters = 10m, CaptureMethod = CaptureMethod.OcrPhoto });
        db.FeedingRations.Add(new FeedingRation { FarmId = farmId, AnimalId = animalId, RecordedByUserId = userId, FeedName = "Concentrado", QuantityKg = 4m, UnitCost = 1500m, TotalCost = 6000m, GivenAt = today });
        db.AnimalKardexEvents.Add(new AnimalKardexEvent { FarmId = farmId, AnimalId = animalId, RecordedByUserId = userId, EventType = KardexEventType.Vaccine, Title = "Aftosa", OccurredAt = today.AddDays(-1) });
        await db.SaveChangesAsync();

        var dashboard = new DashboardService(
            tenant,
            new EfRepository<Farm>(db),
            new EfRepository<Animal>(db),
            new EfRepository<Paddock>(db),
            new EfRepository<MilkingRecord>(db),
            new EfRepository<FarmAudit>(db),
            CreateMapper());

        var summary = await dashboard.GetSummaryAsync(DateOnly.FromDateTime(today));
        Assert.Equal(10m, summary.TodayLiters);
        Assert.Single(summary.Alerts);
        Assert.Equal("LowMilkDrop", summary.Alerts[0].Type);
        Assert.Equal("309", summary.Alerts[0].AnimalEarTag);

        var animalsService = new AnimalsService(
            tenant,
            new AnimalQueryRepository(db),
            new EfRepository<Animal>(db),
            new EfRepository<AnimalKardexEvent>(db),
            new EfRepository<MilkingRecord>(db),
            new EfRepository<FeedingRation>(db),
            new EfRepository<PaddockMovement>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

        var kardex = await animalsService.GetKardexAsync(animalId);
        Assert.Equal(4, kardex.Timeline.Count);
    }
}
