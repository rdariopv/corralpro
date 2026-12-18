using System.Globalization;
using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface ISystemSettingsCache
{
    bool TryGet(out SystemSettingsSnapshot snapshot, out IReadOnlyList<SystemSettingDto> items);
    void Set(SystemSettingsSnapshot snapshot, IReadOnlyList<SystemSettingDto> items);
    void Invalidate();
}

public sealed class InMemorySystemSettingsCache : ISystemSettingsCache
{
    private readonly Lock _sync = new();
    private SystemSettingsSnapshot? _snapshot;
    private IReadOnlyList<SystemSettingDto>? _items;
    private DateTime _expiresAtUtc = DateTime.MinValue;

    public bool TryGet(out SystemSettingsSnapshot snapshot, out IReadOnlyList<SystemSettingDto> items)
    {
        lock (_sync)
        {
            if (_snapshot is not null && _items is not null && DateTime.UtcNow < _expiresAtUtc)
            {
                snapshot = _snapshot;
                items = _items;
                return true;
            }
        }

        snapshot = null!;
        items = [];
        return false;
    }

    public void Set(SystemSettingsSnapshot snapshot, IReadOnlyList<SystemSettingDto> items)
    {
        lock (_sync)
        {
            _snapshot = snapshot;
            _items = items;
            _expiresAtUtc = DateTime.UtcNow.AddMinutes(5);
        }
    }

    public void Invalidate()
    {
        lock (_sync)
        {
            _snapshot = null;
            _items = null;
            _expiresAtUtc = DateTime.MinValue;
        }
    }
}

public interface ISystemSettingsService
{
    Task<SystemSettingsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SystemSettingDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SystemSettingDto>> UpdateManyAsync(
        UpdateSystemSettingsRequest request,
        string? updatedBy = null,
        CancellationToken cancellationToken = default);
    void InvalidateCache();
}

public sealed class SystemSettingsService(
    ISystemSettingsRepository repository,
    SupportWhatsAppOptions? whatsAppOptions = null,
    ISystemSettingsCache? cache = null) : ISystemSettingsService
{
    private readonly ISystemSettingsCache _cache = cache ?? new InMemorySystemSettingsCache();

    public async Task<SystemSettingsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var (snapshot, _) = await LoadCachedAsync(cancellationToken);
        return snapshot;
    }

    public async Task<IReadOnlyList<SystemSettingDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var (_, items) = await LoadCachedAsync(cancellationToken);
        return items;
    }

    public async Task<IReadOnlyList<SystemSettingDto>> UpdateManyAsync(
        UpdateSystemSettingsRequest request,
        string? updatedBy = null,
        CancellationToken cancellationToken = default)
    {
        if (request.Settings is null || request.Settings.Count == 0)
            throw new BadRequestAppException("At least one system setting must be provided.");

        var existingRows = await repository.ListAllAsync(cancellationToken);
        var byKey = existingRows.ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);
        var seedMap = SystemSettingsDefaults.CreateSeedSettings(whatsAppOptions)
            .ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var actor = string.IsNullOrWhiteSpace(updatedBy) ? "SuperAdmin" : updatedBy.Trim();
        var toUpsert = new List<SystemSetting>(request.Settings.Count);

        foreach (var item in request.Settings)
        {
            if (string.IsNullOrWhiteSpace(item.Key))
                throw new BadRequestAppException("Setting key is required.");

            var normalizedKey = item.Key.Trim().ToUpperInvariant();
            byKey.TryGetValue(normalizedKey, out var existing);
            seedMap.TryGetValue(normalizedKey, out var seed);

            var valueType = existing?.ValueType ?? seed?.ValueType ?? SystemSettingValueType.STRING;
            var description = existing?.Description ?? seed?.Description ?? normalizedKey;
            var validatedValue = ValidateAndNormalize(normalizedKey, item.Value, valueType);

            toUpsert.Add(new SystemSetting
            {
                Key = existing?.Key ?? seed?.Key ?? normalizedKey,
                Value = validatedValue,
                ValueType = valueType,
                Description = description,
                UpdatedAt = now,
                UpdatedBy = actor
            });
        }

        await repository.UpsertManyAsync(toUpsert, cancellationToken);
        _cache.Invalidate();

        return await GetAllAsync(cancellationToken);
    }

    public void InvalidateCache() => _cache.Invalidate();

    private async Task<(SystemSettingsSnapshot Snapshot, IReadOnlyList<SystemSettingDto> Items)> LoadCachedAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGet(out var cachedSnapshot, out var cachedItems))
            return (cachedSnapshot, cachedItems);

        var dbRows = await repository.ListAllAsync(cancellationToken);
        var defaults = SystemSettingsDefaults.CreateSeedSettings(whatsAppOptions);
        var merged = new Dictionary<string, SystemSetting>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in defaults)
            merged[def.Key] = def;

        foreach (var row in dbRows)
            merged[row.Key] = row;

        var orderedItems = merged.Values
            .OrderBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SystemSettingDto(
                s.Key,
                s.Value,
                s.ValueType.ToString(),
                s.Description,
                s.UpdatedAt,
                s.UpdatedBy))
            .ToList();

        var snapshot = BuildSnapshot(merged, whatsAppOptions);
        _cache.Set(snapshot, orderedItems);
        return (snapshot, orderedItems);
    }

    private static SystemSettingsSnapshot BuildSnapshot(
        IReadOnlyDictionary<string, SystemSetting> map,
        SupportWhatsAppOptions? options)
    {
        var fallbackPhone = SystemSettingsDefaults.NormalizePhoneDigits(options?.Phone, SystemSettingsDefaults.DefaultPhone);
        var phone = map.TryGetValue(SystemSettingKeys.SupportWhatsappPhone, out var phoneSetting)
            ? SystemSettingsDefaults.NormalizePhoneDigits(phoneSetting.Value, fallbackPhone)
            : fallbackPhone;

        var template = map.TryGetValue(SystemSettingKeys.SupportWhatsappTemplate, out var templateSetting) &&
                       !string.IsNullOrWhiteSpace(templateSetting.Value)
            ? templateSetting.Value
            : SystemSettingsDefaults.DefaultTemplate;

        var trialDays = ParsePositiveInt(map, SystemSettingKeys.DefaultTrialDays, SystemSettingsDefaults.DefaultTrialDays);
        var expiringDays = ParsePositiveInt(map, SystemSettingKeys.ExpiringWarningDays, SystemSettingsDefaults.DefaultExpiringWarningDays);
        var radiusMeters = ParsePositiveInt(map, SystemSettingKeys.DefaultAllowedRadiusMeters, SystemSettingsDefaults.DefaultAllowedRadiusMeters);

        var defaultPrice = options is { DefaultPlanPriceBob: > 0 }
            ? options.DefaultPlanPriceBob
            : SystemSettingsDefaults.DefaultPlanPriceBob;
        if (map.TryGetValue(SystemSettingKeys.DefaultPlanPriceBob, out var priceSetting) &&
            decimal.TryParse(priceSetting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedPrice) &&
            parsedPrice > 0)
        {
            defaultPrice = parsedPrice;
        }

        var lockCheckEnabled = SystemSettingsDefaults.DefaultLockCheckEnabled;
        if (map.TryGetValue(SystemSettingKeys.LockCheckEnabled, out var lockSetting) &&
            bool.TryParse(lockSetting.Value, out var parsedLock))
        {
            lockCheckEnabled = parsedLock;
        }

        return new SystemSettingsSnapshot(
            phone,
            template,
            trialDays,
            expiringDays,
            defaultPrice,
            radiusMeters,
            lockCheckEnabled);
    }

    private static int ParsePositiveInt(IReadOnlyDictionary<string, SystemSetting> map, string key, int fallback)
    {
        if (map.TryGetValue(key, out var setting) &&
            int.TryParse(setting.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
            parsed >= 1)
        {
            return parsed;
        }
        return fallback;
    }

    private static string ValidateAndNormalize(string key, string rawValue, SystemSettingValueType valueType)
    {
        var trimmed = (rawValue ?? string.Empty).Trim();

        switch (valueType)
        {
            case SystemSettingValueType.INT:
                if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal) || intVal < 1)
                    throw new BadRequestAppException($"Setting '{key}' must be an integer greater than or equal to 1.");
                return intVal.ToString(CultureInfo.InvariantCulture);

            case SystemSettingValueType.DECIMAL:
                if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var decVal) || decVal <= 0)
                    throw new BadRequestAppException($"Setting '{key}' must be a decimal number greater than 0.");
                return decVal.ToString("0.##", CultureInfo.InvariantCulture);

            case SystemSettingValueType.BOOL:
                if (!bool.TryParse(trimmed, out var boolVal))
                    throw new BadRequestAppException($"Setting '{key}' must be 'true' or 'false'.");
                return boolVal ? "true" : "false";

            default:
                if (string.IsNullOrWhiteSpace(trimmed))
                    throw new BadRequestAppException($"Setting '{key}' cannot be empty.");
                if (key == SystemSettingKeys.SupportWhatsappPhone)
                {
                    var digits = new string(trimmed.Where(char.IsDigit).ToArray());
                    if (digits.Length < 6)
                        throw new BadRequestAppException("SUPPORT_WHATSAPP_PHONE must contain at least 6 digits.");
                    return digits;
                }
                return trimmed;
        }
    }
}
