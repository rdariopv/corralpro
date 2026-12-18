using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Common;

public static class SystemSettingKeys
{
    public const string SupportWhatsappPhone = "SUPPORT_WHATSAPP_PHONE";
    public const string SupportWhatsappTemplate = "SUPPORT_WHATSAPP_TEMPLATE";
    public const string DefaultTrialDays = "DEFAULT_TRIAL_DAYS";
    public const string ExpiringWarningDays = "EXPIRING_WARNING_DAYS";
    public const string DefaultPlanPriceBob = "DEFAULT_PLAN_PRICE_BOB";
    public const string DefaultAllowedRadiusMeters = "DEFAULT_ALLOWED_RADIUS_METERS";
    public const string LockCheckEnabled = "LOCK_CHECK_ENABLED";
}

public static class SystemSettingsDefaults
{
    public const string DefaultPhone = "59169663125";
    public const string DefaultTemplate = "Hola soporte CorralPro, deseo activar la licencia de mi finca: {farmName} (ID: {farmId}). País: {countryCode}.";
    public const int DefaultTrialDays = 7;
    public const int DefaultExpiringWarningDays = 5;
    public const decimal DefaultPlanPriceBob = 100m;
    public const int DefaultAllowedRadiusMeters = 150;
    public const bool DefaultLockCheckEnabled = true;

    public static IReadOnlyList<SystemSetting> CreateSeedSettings(SupportWhatsAppOptions? options = null, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var phoneDigits = NormalizePhoneDigits(options?.Phone, DefaultPhone);
        var price = options is { DefaultPlanPriceBob: > 0 }
            ? options.DefaultPlanPriceBob.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            : DefaultPlanPriceBob.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        return
        [
            new SystemSetting
            {
                Key = SystemSettingKeys.SupportWhatsappPhone,
                Value = phoneDigits,
                ValueType = SystemSettingValueType.STRING,
                Description = "Número de WhatsApp de soporte para activación y cobranza (solo dígitos con código de país).",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.SupportWhatsappTemplate,
                Value = DefaultTemplate,
                ValueType = SystemSettingValueType.STRING,
                Description = "Plantilla de mensaje WhatsApp con variables {farmName}, {farmId} y {countryCode}.",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.DefaultTrialDays,
                Value = DefaultTrialDays.ToString(),
                ValueType = SystemSettingValueType.INT,
                Description = "Días de prueba silenciosa asignados automáticamente a cada nueva finca registrada.",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.ExpiringWarningDays,
                Value = DefaultExpiringWarningDays.ToString(),
                ValueType = SystemSettingValueType.INT,
                Description = "Ventana en días previos al vencimiento para clasificar una finca como 'Por vencer'.",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.DefaultPlanPriceBob,
                Value = price,
                ValueType = SystemSettingValueType.DECIMAL,
                Description = "Precio mensual sugerido del plan PRO en Bolivianos (BOB).",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.DefaultAllowedRadiusMeters,
                Value = DefaultAllowedRadiusMeters.ToString(),
                ValueType = SystemSettingValueType.INT,
                Description = "Radio de geocerca por defecto (en metros) cuando una finca nueva no especifica otro.",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            },
            new SystemSetting
            {
                Key = SystemSettingKeys.LockCheckEnabled,
                Value = "true",
                ValueType = SystemSettingValueType.BOOL,
                Description = "Habilita o deshabilita el bloqueo automático HTTP 402 en escrituras cuando vence una licencia.",
                UpdatedAt = now,
                UpdatedBy = "SystemSeed"
            }
        ];
    }

    public static string NormalizePhoneDigits(string? raw, string fallback = DefaultPhone)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (!string.IsNullOrWhiteSpace(digits))
                return digits;
        }
        return fallback;
    }
}
