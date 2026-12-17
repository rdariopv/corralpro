using System.Text.Json;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Common;

public sealed record LatamCountryCatalogItem(
    string Code,
    string Name,
    string PhoneDialCode,
    string PhonePlaceholder,
    string? PhoneRegex,
    string DefaultTimeZone,
    string CurrencyCode);

public static class LatamCountriesCatalog
{
    public static readonly IReadOnlyList<LatamCountryCatalogItem> All =
    [
        new("BO", "Bolivia", "+591", "71234567", "^[67]\\d{7}$", "America/La_Paz", "BOB"),
        new("PY", "Paraguay", "+595", "981123456", "^9\\d{8}$", "America/Asuncion", "PYG"),
        new("AR", "Argentina", "+54", "91112345678", "^9?\\d{10}$", "America/Argentina/Buenos_Aires", "ARS"),
        new("UY", "Uruguay", "+598", "99123456", "^9\\d{7}$", "America/Montevideo", "UYU"),
        new("BR", "Brasil", "+55", "11912345678", "^\\d{10,11}$", "America/Sao_Paulo", "BRL"),
        new("CL", "Chile", "+56", "912345678", "^9\\d{8}$", "America/Santiago", "CLP"),
        new("PE", "Perú", "+51", "987654321", "^9\\d{8}$", "America/Lima", "PEN"),
        new("CO", "Colombia", "+57", "3001234567", "^3\\d{9}$", "America/Bogota", "COP"),
        new("EC", "Ecuador", "+593", "991234567", "^9\\d{8}$", "America/Guayaquil", "USD"),
        new("VE", "Venezuela", "+58", "4121234567", "^4\\d{9}$", "America/Caracas", "VES"),
        new("MX", "México", "+52", "5512345678", "^\\d{10}$", "America/Mexico_City", "MXN"),
        new("CR", "Costa Rica", "+506", "88881234", "^[5-8]\\d{7}$", "America/Costa_Rica", "CRC"),
        new("PA", "Panamá", "+507", "61234567", "^6\\d{7}$", "America/Panama", "PAB"),
        new("DO", "Rep. Dominicana", "+1", "8091234567", "^8[024]9\\d{7}$", "America/Santo_Domingo", "DOP"),
        new("GT", "Guatemala", "+502", "51234567", "^[345]\\d{7}$", "America/Guatemala", "GTQ")
    ];

    public static LatamCountryCatalogItem? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return All.FirstOrDefault(c => c.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

public static class DefaultFarmRolesCatalog
{
    public static readonly string[] PermissionKeys =
    [
        "can_manage_farm",
        "can_manage_users",
        "can_manage_animals",
        "can_record_milk",
        "can_record_feed",
        "can_move_paddock",
        "can_record_events",
        "can_view_reports",
        "can_manage_billing"
    ];

    public static IReadOnlyList<FarmRole> CreateDefaultsForFarm(Guid farmId, DateTime now) =>
    [
        new FarmRole
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = "OWNER",
            Name = "Dueño / Administrador",
            Description = "Acceso total a configuración, personal, operación y facturación de la finca.",
            PermissionsJson = Serialize(BuildPermissions(true, true, true, true, true, true, true, true, true)),
            IsSystemDefault = true,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new FarmRole
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = "MANAGER",
            Name = "Encargado / Capataz",
            Description = "Gestión operativa del hato, potreros, equipo de corral y reportes diarios.",
            PermissionsJson = Serialize(BuildPermissions(false, true, true, true, true, true, true, true, false)),
            IsSystemDefault = true,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new FarmRole
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = "MILKER",
            Name = "Ordeñador / Vaquero",
            Description = "Captura offline de ordeños, raciones, rotación de potreros y novedades de campo.",
            PermissionsJson = Serialize(BuildPermissions(false, false, false, true, true, true, true, false, false)),
            IsSystemDefault = true,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new FarmRole
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = "VETERINARIAN",
            Name = "Veterinario",
            Description = "Control sanitario, kardex animal, novedades de salud/pariciones y reportes.",
            PermissionsJson = Serialize(BuildPermissions(false, false, true, false, false, false, true, true, false)),
            IsSystemDefault = true,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        }
    ];

    public static Dictionary<string, bool> BuildPermissions(
        bool canManageFarm,
        bool canManageUsers,
        bool canManageAnimals,
        bool canRecordMilk,
        bool canRecordFeed,
        bool canMovePaddock,
        bool canRecordEvents,
        bool canViewReports,
        bool canManageBilling) => new()
    {
        ["can_manage_farm"] = canManageFarm,
        ["can_manage_users"] = canManageUsers,
        ["can_manage_animals"] = canManageAnimals,
        ["can_record_milk"] = canRecordMilk,
        ["can_record_feed"] = canRecordFeed,
        ["can_move_paddock"] = canMovePaddock,
        ["can_record_events"] = canRecordEvents,
        ["can_view_reports"] = canViewReports,
        ["can_manage_billing"] = canManageBilling
    };

    public static Dictionary<string, bool> NormalizePermissions(IReadOnlyDictionary<string, bool>? raw)
    {
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in PermissionKeys)
        {
            result[key] = raw is not null && raw.TryGetValue(key, out var val) && val;
        }
        return result;
    }

    public static string Serialize(IReadOnlyDictionary<string, bool>? raw)
        => JsonSerializer.Serialize(NormalizePermissions(raw));

    public static Dictionary<string, bool> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return NormalizePermissions(null);
        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
            return NormalizePermissions(dict);
        }
        catch
        {
            return NormalizePermissions(null);
        }
    }

    public static Dictionary<string, bool> FallbackForUserRole(UserRole role) => role switch
    {
        UserRole.Owner => BuildPermissions(true, true, true, true, true, true, true, true, true),
        UserRole.Manager => BuildPermissions(false, true, true, true, true, true, true, true, false),
        UserRole.Veterinarian => BuildPermissions(false, false, true, false, false, false, true, true, false),
        UserRole.Auditor => BuildPermissions(false, false, false, false, false, false, true, true, false),
        _ => BuildPermissions(false, false, false, true, true, true, true, false, false)
    };

    public static UserRole MapCodeToUserRole(string? code, UserRole fallback = UserRole.Milker)
    {
        if (string.IsNullOrWhiteSpace(code)) return fallback;
        return code.Trim().ToUpperInvariant() switch
        {
            "OWNER" => UserRole.Owner,
            "MANAGER" => UserRole.Manager,
            "MILKER" => UserRole.Milker,
            "VETERINARIAN" => UserRole.Veterinarian,
            "AUDITOR" => UserRole.Auditor,
            _ => fallback
        };
    }
}
