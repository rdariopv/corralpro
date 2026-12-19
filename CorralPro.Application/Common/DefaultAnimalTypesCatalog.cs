using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Common;

public static class DefaultAnimalTypesCatalog
{
    public static IReadOnlyList<AnimalType> CreateDefaultsForFarm(Guid farmId, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        return
        [
            Create(farmId, "VACA", "Vaca", AnimalStage.Cow, AnimalSex.F, now),
            Create(farmId, "TAMBERA", "Tambera (En Ordeño)", AnimalStage.MilkingCow, AnimalSex.F, now),
            Create(farmId, "VACA_SECA", "Vaca Seca", AnimalStage.DryCow, AnimalSex.F, now),
            Create(farmId, "VAQUILLA", "Vaquilla", AnimalStage.Heifer, AnimalSex.F, now),
            Create(farmId, "TERNERO", "Ternero/a", AnimalStage.Calf, null, now),
            Create(farmId, "TORO", "Toro", AnimalStage.Bull, AnimalSex.M, now),
            Create(farmId, "TORILLO", "Torillo", AnimalStage.YoungBull, AnimalSex.M, now),
            Create(farmId, "OVEJO", "Ovejo", AnimalStage.Sheep, null, now)
        ];
    }

    private static AnimalType Create(
        Guid farmId,
        string code,
        string name,
        AnimalStage stage,
        AnimalSex? sex,
        DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        FarmId = farmId,
        Code = code,
        Name = name,
        DefaultStage = stage,
        DefaultSex = sex,
        IsSystemDefault = true,
        IsActive = true,
        CreatedAt = now,
        UpdatedAt = now
    };
}
