using CorralPro.Application.Common;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Persistence;

public static class DemoDataSeeder
{
    public const string DemoOwnerEmail = "demo@haciendasantacruz.bo";

    public static async Task SeedAsync(
        CorralDbContext dbContext,
        IPasswordHasher passwordHasher,
        CancellationToken cancellationToken = default)
    {
        var alreadySeeded = await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Email == DemoOwnerEmail, cancellationToken);
        if (alreadySeeded) return;

        var now = DateTime.UtcNow;
        var farmId = Guid.NewGuid();
        const decimal corralLat = -17.783300m;
        const decimal corralLng = -63.182100m;
        const int allowedRadiusMeters = 500;

        var farm = new Farm
        {
            Id = farmId,
            Name = "Hacienda Santa Cruz S.R.L.",
            Nickname = "Santa Cruz",
            OwnerName = "Roberto Méndez",
            Phone = "+59171234567",
            CountryCode = "BO",
            Timezone = "America/La_Paz",
            CurrencyCode = "BOB",
            CorralLat = corralLat,
            CorralLng = corralLng,
            AllowedRadiusMeters = allowedRadiusMeters,
            TrialEndsAt = now.AddDays(7),
            SubscriptionStatus = SubscriptionStatus.Trial,
            PlanStatus = "TRIAL",
            PlanType = "FREE",
            CreatedAt = now,
            UpdatedAt = now
        };

        var defaultRoles = DefaultFarmRolesCatalog.CreateDefaultsForFarm(farmId, now);
        var defaultAnimalTypes = DefaultAnimalTypesCatalog.CreateDefaultsForFarm(farmId, now);
        var tamberaType = defaultAnimalTypes.First(t => t.Code == "TAMBERA");
        var ownerRole = defaultRoles.First(r => r.Code == "OWNER");
        var milkerRole = defaultRoles.First(r => r.Code == "MILKER");
        var vetRole = defaultRoles.First(r => r.Code == "VETERINARIAN");

        var owner = new User
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            FullName = "Roberto Méndez",
            Email = DemoOwnerEmail,
            Phone = "+59171234567",
            PasswordHash = passwordHasher.Hash("Demo1234!"),
            Role = UserRole.Owner,
            FarmRoleId = ownerRole.Id,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var milker = new User
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            FullName = "Mateo Quispe",
            Email = "vaquero@haciendasantacruz.bo",
            Phone = "+59172345678",
            PasswordHash = passwordHasher.Hash("Demo1234!"),
            Role = UserRole.Milker,
            FarmRoleId = milkerRole.Id,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var vet = new User
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            FullName = "Dra. Sofía Vargas",
            Email = "vet@haciendasantacruz.bo",
            Phone = "+59173456789",
            PasswordHash = passwordHasher.Hash("Demo1234!"),
            Role = UserRole.Veterinarian,
            FarmRoleId = vetRole.Id,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var paddockNorte = new Paddock
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = "P-01",
            Name = "Potrero Norte",
            AreaHectares = 4.5m,
            ForageType = "Brachiaria Brizantha",
            TargetRestDays = 28,
            Status = PaddockStatus.Occupied,
            LastEntryAt = now.AddDays(-1),
            CreatedAt = now,
            UpdatedAt = now
        };

        var cow1 = new Animal
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            CurrentPaddockId = paddockNorte.Id,
            AnimalTypeId = tamberaType.Id,
            EarTag = "BO-001",
            Name = "Estrella",
            Breed = "Girolando",
            Sex = AnimalSex.F,
            Stage = AnimalStage.MilkingCow,
            ProductiveStatus = ProductiveStatus.MILKING,
            WeightKg = 465m,
            CreatedAt = now,
            UpdatedAt = now
        };

        // Relative GPS coordinates: valid inside allowed_radius_meters (+0.0003°) and alert outside (~800m at +0.007°)
        var insideLat = corralLat + 0.000300m;
        var insideLng = corralLng + 0.000300m;
        var outsideLat = corralLat + 0.007000m;
        var outsideLng = corralLng + 0.007000m;

        var validMilking = new MilkingRecord
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AnimalId = cow1.Id,
            RecordedByUserId = milker.Id,
            SessionShift = MilkingShift.AM,
            MilkedAt = now.AddHours(-2),
            Liters = 16.8m,
            CaptureMethod = CaptureMethod.Voice,
            VoiceTranscript = "Vaca BO-001 dieciseis punto ocho litros",
            Latitude = insideLat,
            Longitude = insideLng,
            IsOutsideFarm = GeoFenceHelper.IsOutsideFarm(corralLat, corralLng, allowedRadiusMeters, insideLat, insideLng)
        };

        var validAudit = new FarmAudit
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AuditorUserId = owner.Id,
            PaddockId = paddockNorte.Id,
            AuditType = AuditType.MilkingHygiene,
            ScorePercent = 95m,
            Status = AuditStatus.Approved,
            FindingsSummary = "Sala de ordeño dentro de geocerca autorizada.",
            ChecklistJson = "{\"Higiene\":true}",
            PhotoUrlsJson = "[]",
            Latitude = insideLat,
            Longitude = insideLng,
            IsOutsideFarm = GeoFenceHelper.IsOutsideFarm(corralLat, corralLng, allowedRadiusMeters, insideLat, insideLng),
            AuditedAt = now.AddDays(-1)
        };

        var outsideAlertAudit = new FarmAudit
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AuditorUserId = milker.Id,
            PaddockId = paddockNorte.Id,
            AuditType = AuditType.Biosecurity,
            ScorePercent = 72m,
            Status = AuditStatus.Submitted,
            FindingsSummary = "Alerta: registro capturado fuera del radio permitido (~800m).",
            ChecklistJson = "{\"Cerca\":false}",
            PhotoUrlsJson = "[]",
            Latitude = outsideLat,
            Longitude = outsideLng,
            IsOutsideFarm = GeoFenceHelper.IsOutsideFarm(corralLat, corralLng, allowedRadiusMeters, outsideLat, outsideLng),
            AuditedAt = now.AddHours(-1)
        };

        var relativeFarmEvent = new FarmEvent
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            WorkerId = vet.Id,
            AnimalId = cow1.Id,
            PaddockId = paddockNorte.Id,
            EventCategory = FarmEventCategory.GENERAL,
            Title = "Control sanitario en corral central",
            Notes = "Sin novedades clínicas.",
            RecordedAt = now.AddMinutes(-30),
            GpsLat = insideLat,
            GpsLng = insideLng,
            IsOutsideFarm = GeoFenceHelper.IsOutsideFarm(corralLat, corralLng, allowedRadiusMeters, insideLat, insideLng)
        };

        if (!dbContext.Database.IsRelational())
        {
            await dbContext.Farms.AddAsync(farm, cancellationToken);
            await dbContext.FarmRoles.AddRangeAsync(defaultRoles, cancellationToken);
            await dbContext.AnimalTypes.AddRangeAsync(defaultAnimalTypes, cancellationToken);
            await dbContext.Users.AddRangeAsync([owner, milker, vet], cancellationToken);
            await dbContext.Paddocks.AddAsync(paddockNorte, cancellationToken);
            await dbContext.Animals.AddAsync(cow1, cancellationToken);
            await dbContext.MilkingRecords.AddAsync(validMilking, cancellationToken);
            await dbContext.FarmAudits.AddRangeAsync([validAudit, outsideAlertAudit], cancellationToken);
            await dbContext.FarmEvents.AddAsync(relativeFarmEvent, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.farm_id', {farmId.ToString()}, true);",
                cancellationToken);

            await dbContext.Farms.AddAsync(farm, cancellationToken);
            await dbContext.FarmRoles.AddRangeAsync(defaultRoles, cancellationToken);
            await dbContext.AnimalTypes.AddRangeAsync(defaultAnimalTypes, cancellationToken);
            await dbContext.Users.AddRangeAsync([owner, milker, vet], cancellationToken);
            await dbContext.Paddocks.AddAsync(paddockNorte, cancellationToken);
            await dbContext.Animals.AddAsync(cow1, cancellationToken);
            await dbContext.MilkingRecords.AddAsync(validMilking, cancellationToken);
            await dbContext.FarmAudits.AddRangeAsync([validAudit, outsideAlertAudit], cancellationToken);
            await dbContext.FarmEvents.AddAsync(relativeFarmEvent, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });
    }
}
