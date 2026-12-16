using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using MapsterMapper;

namespace CorralPro.Application.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(DateOnly? date, CancellationToken cancellationToken = default);
}

public sealed class DashboardService(
    ITenantContext tenantContext,
    IRepository<Farm> farmRepository,
    IRepository<Animal> animalRepository,
    IRepository<Paddock> paddockRepository,
    IRepository<MilkingRecord> milkingRepository,
    IRepository<FarmAudit> auditRepository,
    IRepository<User> userRepository,
    IRepository<FarmEvent> farmEventRepository,
    IRepository<PaddockMovement> movementRepository,
    IMapper mapper) : IDashboardService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(DateOnly? date, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var farm = await farmRepository.GetByIdAsync(tenantContext.FarmId!.Value, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var dayStart = targetDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        var weekStart = dayStart.AddDays(-7);

        var animals = await animalRepository.ListAsync(a => a.Status == AnimalStatus.Active, cancellationToken);
        var paddocks = await paddockRepository.ListAsync(null, cancellationToken);
        var recentMilkings = await milkingRepository.ListAsync(
            m => m.MilkedAt >= weekStart && m.MilkedAt < dayEnd, cancellationToken);
        var recentAudits = await auditRepository.ListAsync(
            a => a.AuditedAt >= dayStart.AddDays(-30), cancellationToken);
        var users = await userRepository.ListAsync(u => u.IsActive, cancellationToken);
        var todayEvents = await farmEventRepository.ListAsync(
            e => e.RecordedAt >= dayStart && e.RecordedAt < dayEnd, cancellationToken);
        var todayMovements = await movementRepository.ListAsync(
            m => m.MovedAt >= dayStart && m.MovedAt < dayEnd, cancellationToken);

        var todayMilkings = recentMilkings.Where(m => m.MilkedAt >= dayStart && m.MilkedAt < dayEnd).ToList();
        var todayLiters = todayMilkings.Sum(m => m.Liters);
        var milkingCowsCount = todayMilkings.Select(m => m.AnimalId).Distinct().Count();
        var avgLitersPerCow = milkingCowsCount > 0 ? Math.Round(todayLiters / milkingCowsCount, 2) : 0m;

        var alerts = ComputeMilkDropAlerts(animals, recentMilkings, todayMilkings, dayStart);
        var workerTrackings = BuildWorkerTrackings(users, todayMilkings, todayEvents, todayMovements);

        var trialDaysRemaining = Math.Max(0, (int)Math.Ceiling((farm.TrialEndsAt - DateTime.UtcNow).TotalDays));
        var paddocksReadyCount = paddocks.Count(p => p.Status == PaddockStatus.Resting &&
            (!p.LastExitAt.HasValue || (DateTime.UtcNow - p.LastExitAt.Value).TotalDays >= p.TargetRestDays));
        var paddocksOccupiedCount = paddocks.Count(p => p.Status == PaddockStatus.Occupied);
        var avgAuditScore = recentAudits.Count > 0 ? Math.Round(recentAudits.Average(a => a.ScorePercent), 1) : 0m;

        return new DashboardSummaryDto(
            mapper.Map<FarmBrandingDto>(farm),
            trialDaysRemaining,
            farm.SubscriptionStatus.ToString(),
            todayLiters,
            milkingCowsCount,
            avgLitersPerCow,
            animals.Count,
            paddocksReadyCount,
            paddocksOccupiedCount,
            avgAuditScore,
            alerts,
            workerTrackings);
    }

    private static List<WorkerTrackingDto> BuildWorkerTrackings(
        IReadOnlyList<User> users,
        IReadOnlyList<MilkingRecord> todayMilkings,
        IReadOnlyList<FarmEvent> todayEvents,
        IReadOnlyList<PaddockMovement> todayMovements)
    {
        var milkingsByUser = todayMilkings
            .GroupBy(m => m.RecordedByUserId)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), Liters: g.Sum(x => x.Liters)));
        var eventsByUser = todayEvents
            .GroupBy(e => e.WorkerId)
            .ToDictionary(g => g.Key, g => g.Count());
        var movementsByUser = todayMovements
            .GroupBy(m => m.MovedByUserId)
            .ToDictionary(g => g.Key, g => g.Count());

        return users
            .Select(u =>
            {
                var milk = milkingsByUser.GetValueOrDefault(u.Id);
                var evts = eventsByUser.GetValueOrDefault(u.Id);
                var moves = movementsByUser.GetValueOrDefault(u.Id);
                return new WorkerTrackingDto(
                    u.Id,
                    u.FullName,
                    u.Role.ToString(),
                    milk.Count,
                    milk.Liters,
                    evts,
                    moves);
            })
            .OrderByDescending(w => w.LitersMilked)
            .ThenBy(w => w.FullName)
            .ToList();
    }

    private static List<DashboardAlertDto> ComputeMilkDropAlerts(
        IReadOnlyList<Animal> animals,
        IReadOnlyList<MilkingRecord> recentMilkings,
        IReadOnlyList<MilkingRecord> todayMilkings,
        DateTime dayStart)
    {
        var alerts = new List<DashboardAlertDto>();
        var animalMap = animals.ToDictionary(a => a.Id);

        var todayByAnimal = todayMilkings.GroupBy(m => m.AnimalId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Liters));

        var priorDailyAvgByAnimal = recentMilkings
            .Where(m => m.MilkedAt < dayStart)
            .GroupBy(m => m.AnimalId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(x => x.MilkedAt.Date).Average(d => d.Sum(x => x.Liters)));

        foreach (var (animalId, todayTotal) in todayByAnimal)
        {
            if (!priorDailyAvgByAnimal.TryGetValue(animalId, out var baseline) || baseline <= 0)
                continue;

            var dropPct = ((baseline - todayTotal) / baseline) * 100m;
            if (dropPct >= 25m && animalMap.TryGetValue(animalId, out var animal))
            {
                alerts.Add(new DashboardAlertDto(
                    "LowMilkDrop",
                    animal.EarTag,
                    $"Production dropped {Math.Round(dropPct, 0)}% vs 7-day average."));
            }
        }

        return alerts;
    }
}
