using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using CorralPro.Api.Security;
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
using Microsoft.AspNetCore.Http;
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
    public async Task RegisterFarm_Initializes_7Day_SilentTrial_And_Issues_Jwt_With_FarmId()
    {
        var dbName = nameof(RegisterFarm_Initializes_7Day_SilentTrial_And_Issues_Jwt_With_FarmId);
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
        Assert.InRange((response.Farm.TrialEndsAt - before).TotalDays, 6.9, 7.1);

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

        var farmEventsService = new FarmEventsService(
            tenant,
            new EfRepository<FarmEvent>(db),
            new EfRepository<Farm>(db),
            new EfRepository<Animal>(db),
            new EfRepository<Paddock>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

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
            new EfRepository<FarmEvent>(db),
            farmEventsService,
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
            new EfRepository<Farm>(db),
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
        db.Users.Add(new User { Id = userId, FarmId = farmId, FullName = "Carlos Vaquero", Email = "carlos@finca.com", PasswordHash = "hash", Role = UserRole.Milker, IsActive = true });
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
            new EfRepository<User>(db),
            new EfRepository<FarmEvent>(db),
            new EfRepository<PaddockMovement>(db),
            CreateMapper());

        var summary = await dashboard.GetSummaryAsync(DateOnly.FromDateTime(today));
        Assert.Equal(10m, summary.TodayLiters);
        Assert.Single(summary.Alerts);
        Assert.Equal("LowMilkDrop", summary.Alerts[0].Type);
        Assert.Equal("309", summary.Alerts[0].AnimalEarTag);
        Assert.NotNull(summary.WorkerTrackings);
        Assert.Single(summary.WorkerTrackings);
        Assert.Equal("Carlos Vaquero", summary.WorkerTrackings[0].FullName);
        Assert.Equal(10m, summary.WorkerTrackings[0].LitersMilked);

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

    [Fact]
    public async Task BatchLoad_Creates_N_Animals_With_Shared_BatchCode_And_Emits_Outbox_Event()
    {
        var dbName = nameof(BatchLoad_Creates_N_Animals_With_Shared_BatchCode_And_Emits_Outbox_Event);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var paddockId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        db.Paddocks.Add(new Paddock { Id = paddockId, FarmId = farmId, Code = "P-01", Name = "Potrero 1", AreaHectares = 3m });
        await db.SaveChangesAsync();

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

        var result = await animalsService.BatchLoadAsync(new BatchLoadAnimalsRequest(
            Quantity: 5,
            TagPrefix: "VACA",
            StartNumber: 1,
            Gender: "FEMALE",
            GroupType: "MILK_COW",
            ProductiveStatus: ProductiveStatus.MILKING,
            Breed: "Girolando",
            EstimatedAgeMonths: 36,
            AverageWeightKg: 460m,
            PaddockId: paddockId));

        Assert.Equal(5, result.CreatedCount);
        Assert.StartsWith("VACA-", result.BatchCode);
        Assert.Equal(new[] { "VACA-001", "VACA-002", "VACA-003", "VACA-004", "VACA-005" },
            result.Animals.Select(a => a.EarTag).ToArray());
        Assert.All(result.Animals, a =>
        {
            Assert.Equal(result.BatchCode, a.BatchCode);
            Assert.Equal("MILKING", a.ProductiveStatus);
            Assert.Equal(460m, a.WeightKg);
        });

        var outboxEvt = await db.IntegrationEvents.SingleAsync();
        Assert.Equal("ANIMALS_BATCH_CREATED", outboxEvt.EventType);
    }

    [Fact]
    public async Task FarmEvent_Birth_And_Death_Apply_Business_Rules_And_Sync_Is_Idempotent()
    {
        var dbName = nameof(FarmEvent_Birth_And_Death_Apply_Business_Rules_And_Sync_Is_Idempotent);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var motherId = Guid.NewGuid();
        var sickCowId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId };

        await using var db = CreateDbContext(dbName, tenant);
        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Bitácora", Nickname = "Bitácora", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(30) });
        db.Animals.Add(new Animal
        {
            Id = motherId,
            FarmId = farmId,
            EarTag = "VACA-010",
            Sex = AnimalSex.F,
            Stage = AnimalStage.DryCow,
            ProductiveStatus = ProductiveStatus.PREGNANT,
            BirthCount = 1
        });
        db.Animals.Add(new Animal
        {
            Id = sickCowId,
            FarmId = farmId,
            EarTag = "VACA-020",
            Sex = AnimalSex.F,
            Stage = AnimalStage.MilkingCow,
            ProductiveStatus = ProductiveStatus.MILKING
        });
        await db.SaveChangesAsync();

        var outbox = new OutboxWriter(new EfRepository<IntegrationEvent>(db));
        var farmEventsService = new FarmEventsService(
            tenant,
            new EfRepository<FarmEvent>(db),
            new EfRepository<Farm>(db),
            new EfRepository<Animal>(db),
            new EfRepository<Paddock>(db),
            outbox,
            db);

        var birthResult = await farmEventsService.CreateAsync(new CreateFarmEventRequest(
            null, motherId, null, FarmEventCategory.BIRTH, "Parto normal", "Cría vigorosa",
            "FEMALE", "CRIA-010", null, DateTime.UtcNow, 6.25m, -75.56m));

        var mother = await db.Animals.FirstAsync(a => a.Id == motherId);
        Assert.Equal(2, mother.BirthCount);
        Assert.NotNull(mother.LastBirthDate);
        Assert.Equal(ProductiveStatus.MILKING, mother.ProductiveStatus);
        Assert.Equal(AnimalStage.MilkingCow, mother.Stage);
        Assert.True(await db.Animals.AnyAsync(a => a.EarTag == "CRIA-010"));
        Assert.Equal("BIRTH", birthResult.EventCategory);

        var deathEventId = Guid.NewGuid();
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
            new EfRepository<FarmEvent>(db),
            farmEventsService,
            outbox,
            db,
            CreateMapper());

        var deathPayload = JsonSerializer.SerializeToElement(new
        {
            id = deathEventId,
            animalId = sickCowId,
            eventCategory = "DEATH",
            title = "Deceso por timpanismo",
            notes = "Timpanismo agudo en potrero",
            recordedAt = DateTime.UtcNow,
            gpsLat = 6.251m,
            gpsLng = -75.562m
        });

        var batch = new SyncBatchRequest("device-1", new[]
        {
            new SyncBatchItemRequest(Guid.NewGuid(), "FarmEvent", "CREATE", deathPayload)
        });

        var firstSync = await syncService.ProcessBatchAsync(batch);
        var secondSync = await syncService.ProcessBatchAsync(batch);

        Assert.Equal("Applied", firstSync.Results[0].Status);
        Assert.Equal("AlreadyProcessed", secondSync.Results[0].Status);

        var deadCow = await db.Animals.FirstAsync(a => a.Id == sickCowId);
        Assert.False(deadCow.IsActive);
        Assert.Equal(AnimalStatus.Dead, deadCow.Status);
        Assert.Single(await db.IntegrationEvents.Where(e => e.EventType == "ANIMAL_DEATH").ToListAsync());
    }

    [Fact]
    public async Task Owner_Can_Create_Employee_Who_Can_Log_In_And_Be_Monitored()
    {
        var dbName = nameof(Owner_Can_Create_Employee_Who_Can_Log_In_And_Be_Monitored);
        var tenant = new MutableTenantContext();
        await using var db = CreateDbContext(dbName, tenant);

        var hasher = new Pbkdf2PasswordHasher();
        var authRepo = new AuthLookupRepository(db);
        var authService = new AuthService(
            authRepo,
            hasher,
            new JwtTokenGenerator(CreateTestConfiguration()),
            CreateMapper());

        var farmResp = await authService.RegisterFarmAsync(new RegisterFarmRequest(
            "Hacienda El Pinar",
            "El Pinar",
            "Laura Dueña",
            "laura@elpinar.com",
            "StrongPass123!"));

        tenant.FarmId = farmResp.Farm.Id;
        tenant.UserId = farmResp.User.Id;
        tenant.Role = "Owner";

        var usersService = new UsersService(
            tenant,
            new EfRepository<User>(db),
            new EfRepository<FarmRole>(db),
            authRepo,
            hasher,
            db);

        var milker = await usersService.CreateAsync(new CreateFarmUserRequest(
            "Mateo Vaquero",
            "mateo@elpinar.com",
            "+573001112233",
            "Vaquero123!",
            UserRole.Milker));

        Assert.Equal("Milker", milker.Role);
        Assert.True(milker.IsActive);

        var milkerLogin = await authService.LoginAsync(new LoginRequest("mateo@elpinar.com", "Vaquero123!"));
        Assert.Equal(farmResp.Farm.Id, milkerLogin.Farm.Id);
        Assert.Equal("Milker", milkerLogin.User.Role);

        // Non-owner/non-manager cannot create employee users
        var milkerTenant = new MutableTenantContext { FarmId = farmResp.Farm.Id, UserId = milker.Id, Role = "Milker" };
        var restrictedUsersService = new UsersService(milkerTenant, new EfRepository<User>(db), new EfRepository<FarmRole>(db), authRepo, hasher, db);
        await Assert.ThrowsAsync<ForbiddenAppException>(() => restrictedUsersService.CreateAsync(new CreateFarmUserRequest(
            "Otro", "otro@elpinar.com", null, "Password123!", UserRole.Milker)));
    }

    [Fact]
    public async Task LatamCatalog_FarmRoles_And_DemoDataSeeder_Work_As_Specified()
    {
        Assert.Equal(15, LatamCountriesCatalog.All.Count);
        var bo = LatamCountriesCatalog.Find("BO");
        Assert.NotNull(bo);
        Assert.Equal("+591", bo!.PhoneDialCode);
        Assert.Equal("America/La_Paz", bo.DefaultTimeZone);

        var dbName = nameof(LatamCatalog_FarmRoles_And_DemoDataSeeder_Work_As_Specified);
        var tenant = new MutableTenantContext();
        await using var db = CreateDbContext(dbName, tenant);
        var hasher = new Pbkdf2PasswordHasher();

        await DemoDataSeeder.SeedAsync(db, hasher);
        var demoUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == DemoDataSeeder.DemoOwnerEmail);
        var farmId = demoUser.FarmId;
        tenant.FarmId = farmId;
        tenant.UserId = demoUser.Id;
        tenant.Role = "Owner";

        var rolesService = new FarmRolesService(
            tenant,
            new EfRepository<FarmRole>(db),
            new EfRepository<User>(db),
            db);
        var roles = await rolesService.ListAsync();
        Assert.Equal(4, roles.Count);
        Assert.Contains(roles, r => r.Code == "OWNER");
        Assert.Contains(roles, r => r.Code == "MANAGER");
        Assert.Contains(roles, r => r.Code == "MILKER");
        Assert.Contains(roles, r => r.Code == "VETERINARIAN");

        // Cannot delete a role assigned to an active user
        var milkerRole = roles.First(r => r.Code == "MILKER");
        await Assert.ThrowsAsync<ConflictAppException>(() => rolesService.DeleteAsync(milkerRole.Id));

        // Create and delete custom role without active users
        var custom = await rolesService.CreateAsync(new CreateFarmRoleRequest(
            "TRAINEE",
            "Aprendiz",
            "Solo lectura",
            DefaultFarmRolesCatalog.BuildPermissions(false, false, false, false, false, false, false, true, false)));
        await rolesService.DeleteAsync(custom.Id);

        // Relative GPS checks from DemoDataSeeder
        var audits = await db.FarmAudits.ToListAsync();
        Assert.Contains(audits, a => !a.IsOutsideFarm);
        Assert.Contains(audits, a => a.IsOutsideFarm);
    }

    [Fact]
    public async Task SilentTrial_AutoLocks_With_WhatsAppUrl_And_AdminConfirm_Verifies_License()
    {
        var dbName = nameof(SilentTrial_AutoLocks_With_WhatsAppUrl_And_AdminConfirm_Verifies_License);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId, Role = "Owner" };
        var config = new SupportWhatsAppOptions
        {
            Phone = "59171230000",
            DefaultPlanPriceBob = 100m
        };

        await using var db = CreateDbContext(dbName, tenant);
        db.Farms.Add(new Farm
        {
            Id = farmId,
            Name = "Finca El Chaco",
            Nickname = "El Chaco",
            OwnerName = "Owner",
            CountryCode = "BO",
            TrialEndsAt = DateTime.UtcNow.AddDays(5),
            SubscriptionStatus = SubscriptionStatus.Trial,
            PlanStatus = "TRIAL",
            PlanType = "FREE"
        });
        await db.SaveChangesAsync();

        var farmService = new FarmService(new EfRepository<Farm>(db), tenant, db, CreateMapper(), config);

        // Silent trial: not locked, not verified, verifiedUntil must be null (never leaks trial end date)
        var trialStatus = await farmService.GetSubscriptionStatusAsync();
        Assert.False(trialStatus.IsLocked);
        Assert.Equal("TRIAL", trialStatus.Status);
        Assert.False(trialStatus.IsVerified);
        Assert.Null(trialStatus.VerifiedUntil);
        Assert.Contains("https://wa.me/59171230000?text=", trialStatus.WhatsappUrl);

        // Expire trial -> auto-locks farm and throws 402 with SUBSCRIPTION_REQUIRED + whatsappUrl
        var farmEntity = await db.Farms.IgnoreQueryFilters().FirstAsync(f => f.Id == farmId);
        farmEntity.TrialEndsAt = DateTime.UtcNow.AddMinutes(-5);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<PaymentRequiredAppException>(() => farmService.EnsureActiveSubscriptionForWriteAsync());
        Assert.Equal("SUBSCRIPTION_REQUIRED", ex.Code);
        Assert.NotNull(ex.WhatsappUrl);
        Assert.Contains("Finca%20El%20Chaco", ex.WhatsappUrl);

        var lockedStatus = await farmService.GetSubscriptionStatusAsync();
        Assert.True(lockedStatus.IsLocked);
        Assert.Equal("LOCKED", lockedStatus.Status);

        // Admin confirms payment -> farm becomes ACTIVE / PRO / isVerified = true
        var adminService = new AdminLicensesService(new AdminLicenseRepository(db), config);
        var confirm = await adminService.ConfirmPaymentAsync(
            new ConfirmAdminPaymentRequest(farmId, 100m, 1, "WHATSAPP_QR", "QR-BOB-100", "Pago verificado"),
            "SuperAdmin");

        Assert.Equal("ACTIVE", confirm.Farm.PlanStatus);
        Assert.True(confirm.Farm.IsVerified);
        Assert.False(confirm.Farm.IsLocked);
        Assert.Equal("PAID", confirm.Payment.Status);

        var verifiedStatus = await farmService.GetSubscriptionStatusAsync();
        Assert.False(verifiedStatus.IsLocked);
        Assert.Equal("ACTIVE", verifiedStatus.Status);
        Assert.True(verifiedStatus.IsVerified);
        Assert.NotNull(verifiedStatus.VerifiedUntil);
        await farmService.EnsureActiveSubscriptionForWriteAsync();
    }

    [Fact]
    public async Task SuperAdmin_SystemSettings_Cache_Filters_StatusToggle_And_Payments_Work_EndToEnd()
    {
        var dbName = nameof(SuperAdmin_SystemSettings_Cache_Filters_StatusToggle_And_Payments_Work_EndToEnd);
        var tenant = new MutableTenantContext { FarmId = null, UserId = Guid.NewGuid(), Role = "SuperAdmin" };
        await using var db = CreateDbContext(dbName, tenant);

        var cache = new InMemorySystemSettingsCache();
        var settingsRepo = new SystemSettingsRepository(db);
        var options = new SupportWhatsAppOptions { Phone = "59169663125", DefaultPlanPriceBob = 100m };
        var settingsService = new SystemSettingsService(settingsRepo, options, cache);

        // Initial defaults + cache update reflected in RegisterFarmAsync & FarmService
        var initial = await settingsService.GetAllAsync();
        Assert.Equal(7, initial.Count);

        await settingsService.UpdateManyAsync(
            new UpdateSystemSettingsRequest([
                new UpdateSystemSettingItemRequest(SystemSettingKeys.DefaultTrialDays, "14"),
                new UpdateSystemSettingItemRequest(SystemSettingKeys.ExpiringWarningDays, "5"),
                new UpdateSystemSettingItemRequest(SystemSettingKeys.SupportWhatsappPhone, "59177778888"),
                new UpdateSystemSettingItemRequest(SystemSettingKeys.DefaultAllowedRadiusMeters, "200")
            ]),
            "SuperAdmin");

        var snapshotAfter = await settingsService.GetSnapshotAsync();
        Assert.Equal(14, snapshotAfter.DefaultTrialDays);
        Assert.Equal("59177778888", snapshotAfter.SupportWhatsappPhone);
        Assert.Equal(200, snapshotAfter.DefaultAllowedRadiusMeters);

        var authService = new AuthService(
            new AuthLookupRepository(db),
            new Pbkdf2PasswordHasher(),
            new JwtTokenGenerator(CreateTestConfiguration()),
            CreateMapper(),
            settingsService);

        var createdTrial = await authService.RegisterFarmAsync(new RegisterFarmRequest(
            "Hacienda Beni",
            "Beni",
            "Carlos Rojas",
            "carlos@beni.bo",
            "Secure123!"));

        var createdFarmEntity = await db.Farms.IgnoreQueryFilters().FirstAsync(f => f.OwnerName == "Carlos Rojas");
        Assert.Equal(200, createdFarmEntity.AllowedRadiusMeters);
        Assert.True((createdFarmEntity.TrialEndsAt - DateTime.UtcNow).TotalDays >= 13);

        // Seed an expiring ACTIVE farm, an expired LOCKED farm, and verify SuperAdmin filtering + actions
        var now = DateTime.UtcNow;
        var expiringFarm = new Farm
        {
            Id = Guid.NewGuid(),
            Name = "Estancia Pando",
            Nickname = "Pando",
            OwnerName = "Lucía Suárez",
            Phone = "+59171112222",
            CountryCode = "BO",
            TrialEndsAt = now.AddDays(-10),
            SubscriptionStatus = SubscriptionStatus.Active,
            PlanStatus = "ACTIVE",
            PlanType = "PRO",
            SubscriptionEndDate = now.AddDays(3),
            SubscriptionExpiresAt = now.AddDays(3)
        };
        var lockedFarm = new Farm
        {
            Id = Guid.NewGuid(),
            Name = "Cabana Tarija",
            Nickname = "Tarija",
            OwnerName = "Mario Paz",
            Phone = "+59173334444",
            CountryCode = "BO",
            TrialEndsAt = now.AddDays(-2),
            SubscriptionStatus = SubscriptionStatus.Expired,
            PlanStatus = "LOCKED",
            PlanType = "FREE"
        };
        db.Farms.AddRange(expiringFarm, lockedFarm);
        await db.SaveChangesAsync();

        var adminRepo = new AdminLicenseRepository(db);
        var adminService = new AdminLicensesService(adminRepo, options);
        var superAdmin = new SuperAdminService(adminRepo, adminService, settingsService, options);

        var overview = await superAdmin.GetOverviewAsync();
        Assert.Equal(3, overview.TotalFarms);
        Assert.Equal(1, overview.ActiveCount);
        Assert.Equal(1, overview.ExpiringSoonCount);
        Assert.Equal(1, overview.TrialCount);
        Assert.Equal(1, overview.LockedCount);

        var expiringList = await superAdmin.ListFarmsAsync("EXPIRING_SOON");
        var expiringDto = Assert.Single(expiringList);
        Assert.Equal(expiringFarm.Id, expiringDto.Id);
        Assert.True(expiringDto.IsExpiringSoon);
        Assert.Contains("https://wa.me/59171112222?text=", expiringDto.RenewalWhatsappUrl);
        Assert.Contains("Estancia%20Pando", expiringDto.RenewalWhatsappUrl);

        // Activate locked farm -> creates payment and shows in payments list
        await superAdmin.ActivateFarmAsync(
            lockedFarm.Id,
            new ConfirmAdminPaymentRequest(lockedFarm.Id, 150m, 1, "TRANSFER", "TRF-900", "Pago mensual"),
            "SuperAdmin");

        var activeFarms = await superAdmin.ListFarmsAsync("ACTIVE");
        Assert.Equal(2, activeFarms.Count);

        var payments = await superAdmin.ListPaymentsAsync(farmId: lockedFarm.Id);
        var payment = Assert.Single(payments);
        Assert.Equal(150m, payment.Amount);
        Assert.Equal("PAID", payment.Status);

        // Manually lock & extend
        var lockedAgain = await superAdmin.UpdateFarmStatusAsync(lockedFarm.Id, new UpdateFarmLicenseStatusRequest("LOCK", null, "Test"));
        Assert.True(lockedAgain.IsLocked);
        Assert.Equal("LOCKED", lockedAgain.PlanStatus);

        var extended = await superAdmin.UpdateFarmStatusAsync(lockedFarm.Id, new UpdateFarmLicenseStatusRequest("EXTEND", 10, "Cortesía"));
        Assert.False(extended.IsLocked);
        Assert.True(extended.DaysRemaining >= 9);

        // LOCK_CHECK_ENABLED = false disables 402 write lock
        await settingsService.UpdateManyAsync(
            new UpdateSystemSettingsRequest([new UpdateSystemSettingItemRequest(SystemSettingKeys.LockCheckEnabled, "false")]),
            "SuperAdmin");

        var lockedFarmAfter = await db.Farms.IgnoreQueryFilters().FirstAsync(f => f.Id == lockedFarm.Id);
        lockedFarmAfter.PlanStatus = "LOCKED";
        lockedFarmAfter.SubscriptionStatus = SubscriptionStatus.Suspended;
        await db.SaveChangesAsync();

        var lockedTenant = new MutableTenantContext { FarmId = lockedFarm.Id, UserId = Guid.NewGuid(), Role = "Owner" };
        var lockedFarmService = new FarmService(new EfRepository<Farm>(db), lockedTenant, db, CreateMapper(), options, settingsService);
        await lockedFarmService.EnsureActiveSubscriptionForWriteAsync();
    }

    [Fact]
    public void SuperAdminAuthHelper_Blocks_Owner_And_Milker_Allows_SuperAdmin_And_AdminKey()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SuperAdminApiKey"] = "TestSuperSecretKey_2026"
            })
            .Build();

        var ownerUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Owner")], "Bearer"));
        var milkerUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Milker")], "Bearer"));
        var superAdminUser = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "Bearer"));

        var noHeaderHttp = new DefaultHttpContext();
        Assert.False(SuperAdminAuthHelper.IsAuthorizedSuperAdmin(ownerUser, noHeaderHttp, config));
        Assert.False(SuperAdminAuthHelper.IsAuthorizedSuperAdmin(milkerUser, noHeaderHttp, config));
        Assert.True(SuperAdminAuthHelper.IsAuthorizedSuperAdmin(superAdminUser, noHeaderHttp, config));

        var wrongHeaderHttp = new DefaultHttpContext();
        wrongHeaderHttp.Request.Headers["X-Admin-Key"] = "wrong-key";
        Assert.False(SuperAdminAuthHelper.IsAuthorizedSuperAdmin(ownerUser, wrongHeaderHttp, config));

        var validHeaderHttp = new DefaultHttpContext();
        validHeaderHttp.Request.Headers["X-Admin-Key"] = "TestSuperSecretKey_2026";
        Assert.True(SuperAdminAuthHelper.IsAuthorizedSuperAdmin(new ClaimsPrincipal(), validHeaderHttp, config));
    }

    [Fact]
    public async Task UpdateAnimal_Updates_Fields_And_Enforces_UniqueEarTag_PerFarm()
    {
        var dbName = nameof(UpdateAnimal_Updates_Fields_And_Enforces_UniqueEarTag_PerFarm);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId, Role = "Owner" };
        await using var db = CreateDbContext(dbName, tenant);

        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Edit", Nickname = "Edit", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(7) });
        await db.SaveChangesAsync();

        var service = new AnimalsService(
            tenant,
            new AnimalQueryRepository(db),
            new EfRepository<Animal>(db),
            new EfRepository<AnimalKardexEvent>(db),
            new EfRepository<MilkingRecord>(db),
            new EfRepository<FeedingRation>(db),
            new EfRepository<PaddockMovement>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

        var first = await service.CreateAsync(new CreateAnimalRequest(
            "BO-101", "Estrella", "Girolando", AnimalSex.F, null, 450m, AnimalStage.MilkingCow, null, null, ProductiveStatus.MILKING));
        var second = await service.CreateAsync(new CreateAnimalRequest(
            "BO-102", "Luna", "Holstein", AnimalSex.F, null, 410m, AnimalStage.DryCow, null, null, ProductiveStatus.DRY));

        // Non-Owner cannot edit animals
        tenant.Role = "Milker";
        await Assert.ThrowsAsync<ForbiddenAppException>(() => service.UpdateAsync(first.Id, new UpdateAnimalRequest(
            "BO-101", "Estrella", "Girolando", AnimalSex.F, null, 450m, AnimalStage.MilkingCow, ProductiveStatus.MILKING, null)));

        tenant.Role = "Owner";
        var updated = await service.UpdateAsync(first.Id, new UpdateAnimalRequest(
            "BO-101A", "Estrella Mayor", "Jersey", AnimalSex.F, new DateOnly(2023, 5, 10), 475m,
            AnimalStage.MilkingCow, ProductiveStatus.PREGNANT, null, AnimalStatus.Active, true));

        Assert.Equal("BO-101A", updated.EarTag);
        Assert.Equal("Estrella Mayor", updated.Name);
        Assert.Equal("Jersey", updated.Breed);
        Assert.Equal("PREGNANT", updated.ProductiveStatus);
        Assert.Equal(475m, updated.WeightKg);

        await Assert.ThrowsAsync<ConflictAppException>(() => service.UpdateAsync(second.Id, new UpdateAnimalRequest(
            "BO-101A", "Luna", "Holstein", AnimalSex.F, null, 410m, AnimalStage.DryCow, ProductiveStatus.DRY, null)));
    }

    [Fact]
    public async Task AnimalTypesCatalog_Seeds_Defaults_Allows_Custom_Inventory_And_Links_Animals()
    {
        var dbName = nameof(AnimalTypesCatalog_Seeds_Defaults_Allows_Custom_Inventory_And_Links_Animals);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId, Role = "Owner" };
        await using var db = CreateDbContext(dbName, tenant);

        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Inventario", Nickname = "Inv", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(7) });
        await db.SaveChangesAsync();

        var typesRepo = new EfRepository<AnimalType>(db);
        var animalsRepo = new EfRepository<Animal>(db);
        var typesService = new AnimalTypesService(tenant, typesRepo, animalsRepo, db);

        var defaults = await typesService.ListAsync();
        Assert.Equal(8, defaults.Count);
        Assert.Contains(defaults, t => t.Code == "VACA");
        Assert.Contains(defaults, t => t.Code == "TORO");
        Assert.Contains(defaults, t => t.Code == "TORILLO" && t.DefaultStage == "YoungBull");
        Assert.Contains(defaults, t => t.Code == "TERNERO");
        Assert.Contains(defaults, t => t.Code == "VAQUILLA");
        Assert.Contains(defaults, t => t.Code == "TAMBERA" && t.DefaultStage == "MilkingCow");
        Assert.Contains(defaults, t => t.Code == "OVEJO" && t.DefaultStage == "Sheep");

        var custom = await typesService.CreateAsync(new CreateAnimalTypeRequest("Buey de Trabajo", AnimalStage.Bull, AnimalSex.M));
        Assert.Equal("BUEY_DE_TRABAJO", custom.Code);

        var animalsService = new AnimalsService(
            tenant,
            new AnimalQueryRepository(db),
            animalsRepo,
            new EfRepository<AnimalKardexEvent>(db),
            new EfRepository<MilkingRecord>(db),
            new EfRepository<FeedingRation>(db),
            new EfRepository<PaddockMovement>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db,
            typesRepo);

        var torillo = await animalsService.CreateAsync(new CreateAnimalRequest(
            "TOR-001", "Pampa", "Nelore", AnimalSex.M, null, 280m, AnimalStage.YoungBull, null, null,
            ProductiveStatus.GROWING, null, defaults.First(t => t.Code == "TORILLO").Id));

        Assert.Equal("Torillo", torillo.AnimalTypeName);
        Assert.Equal("YoungBull", torillo.Stage);

        var ovejoBatch = await animalsService.BatchLoadAsync(new BatchLoadAnimalsRequest(
            3, "OVE", 1, "FEMALE", "OVEJO", ProductiveStatus.GROWING, "Dorper", 8, 35m, null,
            null, defaults.First(t => t.Code == "OVEJO").Id));

        Assert.Equal(3, ovejoBatch.CreatedCount);
        Assert.All(ovejoBatch.Animals, a => Assert.Equal("Sheep", a.Stage));
        Assert.All(ovejoBatch.Animals, a => Assert.Equal("Ovejo", a.AnimalTypeName));
    }

    [Fact]
    public async Task UpdatePaddock_Allows_Only_Owner_And_Updates_Fields()
    {
        var dbName = nameof(UpdatePaddock_Allows_Only_Owner_And_Updates_Fields);
        var farmId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new MutableTenantContext { FarmId = farmId, UserId = userId, Role = "Owner" };
        await using var db = CreateDbContext(dbName, tenant);

        db.Farms.Add(new Farm { Id = farmId, Name = "Finca Potreros", Nickname = "Pot", OwnerName = "Owner", TrialEndsAt = DateTime.UtcNow.AddDays(7) });
        await db.SaveChangesAsync();

        var service = new PaddocksService(
            tenant,
            new EfRepository<Paddock>(db),
            new EfRepository<PaddockMovement>(db),
            new EfRepository<Animal>(db),
            new EfRepository<Farm>(db),
            new OutboxWriter(new EfRepository<IntegrationEvent>(db)),
            db);

        var created = await service.CreateAsync(new CreatePaddockRequest(
            "P-01", "Potrero Sur", 3.5m, "Brachiaria", 28, "GRAZING", null));

        // Non-Owner (Milker / Manager) must be forbidden
        tenant.Role = "Milker";
        await Assert.ThrowsAsync<ForbiddenAppException>(() => service.UpdateAsync(created.Id, new UpdatePaddockRequest(
            "P-01", "Potrero Editado", 4.0m, "Kikuyo", 30)));

        tenant.Role = "Manager";
        await Assert.ThrowsAsync<ForbiddenAppException>(() => service.UpdateAsync(created.Id, new UpdatePaddockRequest(
            "P-01", "Potrero Editado", 4.0m, "Kikuyo", 30)));

        // Owner updates successfully
        tenant.Role = "Owner";
        var updated = await service.UpdateAsync(created.Id, new UpdatePaddockRequest(
            "p-01a", "Potrero Sur Renovado", 5.2m, "Kikuyo", 35, PaddockStatus.Renovating, "PASTURE", "{\"type\":\"Point\",\"coordinates\":[-63.1,-17.7]}"));

        Assert.Equal("P-01A", updated.Code);
        Assert.Equal("Potrero Sur Renovado", updated.Name);
        Assert.Equal(5.2m, updated.AreaHectares);
        Assert.Equal("Kikuyo", updated.ForageType);
        Assert.Equal(35, updated.TargetRestDays);
        Assert.Equal("Renovating", updated.Status);
        Assert.Equal("PASTURE", updated.CostCenterCode);
    }

    [Fact]
    public async Task RegisterFarm_And_UpdateBranding_Persist_Property_PolygonGeojson()
    {
        var dbName = nameof(RegisterFarm_And_UpdateBranding_Persist_Property_PolygonGeojson);
        var tenant = new MutableTenantContext();
        await using var db = CreateDbContext(dbName, tenant);

        var authService = new AuthService(
            new AuthLookupRepository(db),
            new Pbkdf2PasswordHasher(),
            new JwtTokenGenerator(CreateTestConfiguration()),
            CreateMapper());

        const string fivePointPolygon = "{\"type\":\"Polygon\",\"coordinates\":[[[-63.18,-17.78],[-63.17,-17.78],[-63.165,-17.785],[-63.175,-17.79],[-63.182,-17.786],[-63.18,-17.78]]]}";

        var reg = await authService.RegisterFarmAsync(new RegisterFarmRequest(
            "Estancia Cinco Puntos",
            "5 Puntos",
            "Andrés Silva",
            "andres@5puntos.bo",
            "StrongPass123!",
            "BOB",
            "America/La_Paz",
            "BO",
            "+59170001122",
            -17.784m,
            -63.174m,
            300,
            fivePointPolygon));

        Assert.Equal(fivePointPolygon, reg.Farm.PolygonGeojson);

        tenant.FarmId = reg.Farm.Id;
        tenant.UserId = reg.User.Id;
        tenant.Role = "Owner";

        var farmService = new FarmService(new EfRepository<Farm>(db), tenant, db, CreateMapper());
        const string sixPointPolygon = "{\"type\":\"Polygon\",\"coordinates\":[[[-63.18,-17.78],[-63.17,-17.78],[-63.16,-17.785],[-63.165,-17.79],[-63.178,-17.792],[-63.182,-17.786],[-63.18,-17.78]]]}";
        var updated = await farmService.UpdateBrandingAsync(new UpdateFarmBrandingRequest(
            "Estancia Seis Puntos",
            "6 Puntos",
            null,
            "BO",
            "America/La_Paz",
            "+59170001122",
            -17.785m,
            -63.173m,
            350,
            sixPointPolygon));

        Assert.Equal(sixPointPolygon, updated.PolygonGeojson);
        Assert.Equal(350, updated.AllowedRadiusMeters);
    }
}
