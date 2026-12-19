using System.Linq.Expressions;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Common;
using CorralPro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Persistence;

public sealed class CorralDbContext(
    DbContextOptions<CorralDbContext> options,
    ITenantContext tenantContext) : DbContext(options), IUnitOfWork
{
    public DbSet<Farm> Farms => Set<Farm>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Paddock> Paddocks => Set<Paddock>();
    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<PaddockMovement> PaddockMovements => Set<PaddockMovement>();
    public DbSet<MilkingRecord> MilkingRecords => Set<MilkingRecord>();
    public DbSet<FeedingRation> FeedingRations => Set<FeedingRation>();
    public DbSet<AnimalKardexEvent> AnimalKardexEvents => Set<AnimalKardexEvent>();
    public DbSet<FarmAudit> FarmAudits => Set<FarmAudit>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<IntegrationEvent> IntegrationEvents => Set<IntegrationEvent>();
    public DbSet<FarmEvent> FarmEvents => Set<FarmEvent>();
    public DbSet<FarmRole> FarmRoles => Set<FarmRole>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AnimalType> AnimalTypes => Set<AnimalType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureFarms(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigurePaddocks(modelBuilder);
        ConfigureAnimals(modelBuilder);
        ConfigurePaddockMovements(modelBuilder);
        ConfigureMilkingRecords(modelBuilder);
        ConfigureFeedingRations(modelBuilder);
        ConfigureAnimalKardexEvents(modelBuilder);
        ConfigureFarmAudits(modelBuilder);
        ConfigureSubscriptionPayments(modelBuilder);
        ConfigureIntegrationEvents(modelBuilder);
        ConfigureFarmEvents(modelBuilder);
        ConfigureFarmRoles(modelBuilder);
        ConfigureSystemSettings(modelBuilder);
        ConfigureAnimalTypes(modelBuilder);

        ApplyGlobalTenantFilters(modelBuilder);
    }

    private void ApplyGlobalTenantFilters(ModelBuilder modelBuilder)
    {
        // Note: tenantContext is captured via closure referencing the scoped DbContext instance
        // so EF Core evaluates _tenantContext.FarmId dynamically per query execution.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var farmIdProp = Expression.Property(parameter, nameof(ITenantEntity.FarmId));

                var contextExpr = Expression.Property(Expression.Constant(this), nameof(CurrentFarmId));
                var hasTenantExpr = Expression.Property(Expression.Constant(this), nameof(HasCurrentFarm));

                // When HasCurrentFarm is true, require e.FarmId == CurrentFarmId;
                // when false (e.g., anonymous login/worker with explicit filter), fail closed for ITenantEntity unless explicitly ignored.
                var equalExpr = Expression.Equal(farmIdProp, contextExpr);
                var body = Expression.AndAlso(hasTenantExpr, equalExpr);

                if (typeof(TenantSoftDeleteEntity).IsAssignableFrom(entityType.ClrType))
                {
                    var deletedProp = Expression.Property(parameter, nameof(TenantSoftDeleteEntity.DeletedAt));
                    var notDeleted = Expression.Equal(deletedProp, Expression.Constant(null, typeof(DateTime?)));
                    body = Expression.AndAlso(body, notDeleted);
                }

                var lambda = Expression.Lambda(body, parameter);
                entityType.SetQueryFilter(lambda);
            }
        }

        // Farm is the tenant root (id == CurrentFarmId when scoped)
        modelBuilder.Entity<Farm>().HasQueryFilter(f =>
            f.DeletedAt == null && (!HasCurrentFarm || f.Id == CurrentFarmId));
    }

    public Guid CurrentFarmId => tenantContext.FarmId ?? Guid.Empty;
    public bool HasCurrentFarm => tenantContext.HasTenant;

    private static void ConfigureFarms(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Farm>(e =>
        {
            e.ToTable("farms");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Nickname).HasColumnName("nickname").HasMaxLength(60).IsRequired();
            e.Property(x => x.LogoUrl).HasColumnName("logo_url").HasMaxLength(500);
            e.Property(x => x.OwnerName).HasColumnName("owner_name").HasMaxLength(120).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30);
            e.Property(x => x.CountryCode).HasColumnName("country_code").HasMaxLength(2).HasDefaultValue("BO").IsRequired();
            e.Property(x => x.DefaultCostCenterCode).HasColumnName("default_cost_center_code").HasMaxLength(50).IsRequired();
            e.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
            e.Property(x => x.Timezone).HasColumnName("time_zone").HasMaxLength(60).HasDefaultValue("America/La_Paz").IsRequired();
            e.Property(x => x.CorralLat).HasColumnName("corral_lat").HasPrecision(9, 6);
            e.Property(x => x.CorralLng).HasColumnName("corral_lng").HasPrecision(9, 6);
            e.Property(x => x.PolygonGeojson).HasColumnName("polygon_geojson").HasColumnType("jsonb");
            e.Property(x => x.AllowedRadiusMeters).HasColumnName("allowed_radius_meters").HasDefaultValue(500).IsRequired();
            e.Property(x => x.TrialEndsAt).HasColumnName("trial_ends_at").IsRequired();
            e.Property(x => x.SubscriptionStatus).HasColumnName("subscription_status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.SubscriptionExpiresAt).HasColumnName("subscription_expires_at");
            e.Property(x => x.SubscriptionEndDate).HasColumnName("subscription_end_date");
            e.Property(x => x.PlanStatus).HasColumnName("plan_status").HasMaxLength(20).HasDefaultValue("TRIAL").IsRequired();
            e.Property(x => x.PlanType).HasColumnName("plan_type").HasMaxLength(30).HasDefaultValue("FREE").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            e.Property(x => x.DeletedAt).HasColumnName("deleted_at");
        });
    }

    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(120).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(160).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30);
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
            e.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.FarmRoleId).HasColumnName("farm_role_id");
            e.Property(x => x.IsActive).HasColumnName("is_active").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            e.Property(x => x.DeletedAt).HasColumnName("deleted_at");

            e.HasIndex(x => new { x.FarmId, x.Email }).IsUnique().HasFilter("deleted_at IS NULL");
            e.HasIndex(x => new { x.FarmId, x.Role });
            e.HasIndex(x => new { x.FarmId, x.FarmRoleId });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FarmRole>().WithMany().HasForeignKey(x => x.FarmRoleId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigurePaddocks(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Paddock>(e =>
        {
            e.ToTable("paddocks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            e.Property(x => x.AreaHectares).HasColumnName("area_hectares").HasPrecision(8, 3).IsRequired();
            e.Property(x => x.ForageType).HasColumnName("forage_type").HasMaxLength(100);
            e.Property(x => x.TargetRestDays).HasColumnName("target_rest_days").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.CostCenterCode).HasColumnName("cost_center_code").HasMaxLength(50).IsRequired();
            e.Property(x => x.PolygonGeojson).HasColumnName("polygon_geojson").HasColumnType("jsonb");
            e.Property(x => x.LastEntryAt).HasColumnName("last_entry_at");
            e.Property(x => x.LastExitAt).HasColumnName("last_exit_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            e.Property(x => x.DeletedAt).HasColumnName("deleted_at");

            e.HasIndex(x => new { x.FarmId, x.Code }).IsUnique().HasFilter("deleted_at IS NULL");
            e.HasIndex(x => new { x.FarmId, x.Status });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAnimals(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Animal>(e =>
        {
            e.ToTable("animals");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.CurrentPaddockId).HasColumnName("current_paddock_id");
            e.Property(x => x.AnimalTypeId).HasColumnName("animal_type_id");
            e.Property(x => x.EarTag).HasColumnName("ear_tag").HasMaxLength(60).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(100);
            e.Property(x => x.Breed).HasColumnName("breed").HasMaxLength(80);
            e.Property(x => x.Sex).HasColumnName("sex").HasConversion<string>().HasMaxLength(1).IsRequired();
            e.Property(x => x.BirthDate).HasColumnName("birth_date");
            e.Property(x => x.WeightKg).HasColumnName("weight_kg").HasPrecision(7, 2);
            e.Property(x => x.Stage).HasColumnName("stage").HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.ProductiveStatus).HasColumnName("productive_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Domain.Enums.ProductiveStatus.MILKING).IsRequired();
            e.Property(x => x.BatchCode).HasColumnName("batch_code").HasMaxLength(60);
            e.Property(x => x.BirthCount).HasColumnName("birth_count").HasDefaultValue(0).IsRequired();
            e.Property(x => x.LastBirthDate).HasColumnName("last_birth_date");
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.CostCenterCode).HasColumnName("cost_center_code").HasMaxLength(50).IsRequired();
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            e.Property(x => x.DeletedAt).HasColumnName("deleted_at");

            e.HasIndex(x => new { x.FarmId, x.EarTag }).IsUnique().HasFilter("deleted_at IS NULL");
            e.HasIndex(x => new { x.FarmId, x.CurrentPaddockId });
            e.HasIndex(x => new { x.FarmId, x.UpdatedAt });
            e.HasIndex(x => new { x.FarmId, x.BatchCode }).HasFilter("batch_code IS NOT NULL");
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Paddock>().WithMany().HasForeignKey(x => x.CurrentPaddockId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<AnimalType>().WithMany().HasForeignKey(x => x.AnimalTypeId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigurePaddockMovements(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaddockMovement>(e =>
        {
            e.ToTable("paddock_movements");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.PaddockId).HasColumnName("paddock_id").IsRequired();
            e.Property(x => x.AnimalId).HasColumnName("animal_id");
            e.Property(x => x.MovedByUserId).HasColumnName("moved_by_user_id").IsRequired();
            e.Property(x => x.MovementType).HasColumnName("movement_type").HasConversion<string>().HasMaxLength(15).IsRequired();
            e.Property(x => x.HeadCount).HasColumnName("head_count").IsRequired();
            e.Property(x => x.RestDaysAchieved).HasColumnName("rest_days_achieved");
            e.Property(x => x.ForageKgSqm).HasColumnName("forage_kg_sqm").HasPrecision(6, 3);
            e.Property(x => x.Latitude).HasColumnName("latitude").HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasColumnName("longitude").HasPrecision(9, 6);
            e.Property(x => x.IsOutsideFarm).HasColumnName("is_outside_farm").HasDefaultValue(false).IsRequired();
            e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(300);
            e.Property(x => x.MovedAt).HasColumnName("moved_at").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.PaddockId, x.MovedAt });
            e.HasIndex(x => new { x.FarmId, x.AnimalId, x.MovedAt });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Paddock>().WithMany().HasForeignKey(x => x.PaddockId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.MovedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureMilkingRecords(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MilkingRecord>(e =>
        {
            e.ToTable("milking_records");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.AnimalId).HasColumnName("animal_id").IsRequired();
            e.Property(x => x.RecordedByUserId).HasColumnName("recorded_by_user_id").IsRequired();
            e.Property(x => x.SessionShift).HasColumnName("session_shift").HasConversion<string>().HasMaxLength(15).IsRequired();
            e.Property(x => x.MilkedAt).HasColumnName("milked_at").IsRequired();
            e.Property(x => x.Liters).HasColumnName("liters").HasPrecision(7, 2).IsRequired();
            e.Property(x => x.CaptureMethod).HasColumnName("capture_method").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.VoiceTranscript).HasColumnName("voice_transcript").HasMaxLength(250);
            e.Property(x => x.OcrRawText).HasColumnName("ocr_raw_text").HasMaxLength(250);
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
            e.Property(x => x.FatPercent).HasColumnName("fat_percent").HasPrecision(4, 2);
            e.Property(x => x.ProteinPercent).HasColumnName("protein_percent").HasPrecision(4, 2);
            e.Property(x => x.Latitude).HasColumnName("latitude").HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasColumnName("longitude").HasPrecision(9, 6);
            e.Property(x => x.IsOutsideFarm).HasColumnName("is_outside_farm").HasDefaultValue(false).IsRequired();
            e.Property(x => x.IsAdjusted).HasColumnName("is_adjusted").IsRequired();
            e.Property(x => x.AdjustmentReason).HasColumnName("adjustment_reason").HasMaxLength(250);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.MilkedAt });
            e.HasIndex(x => new { x.FarmId, x.AnimalId, x.MilkedAt });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFeedingRations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FeedingRation>(e =>
        {
            e.ToTable("feeding_rations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.AnimalId).HasColumnName("animal_id");
            e.Property(x => x.PaddockId).HasColumnName("paddock_id");
            e.Property(x => x.RecordedByUserId).HasColumnName("recorded_by_user_id").IsRequired();
            e.Property(x => x.CostCenterCode).HasColumnName("cost_center_code").HasMaxLength(50).IsRequired();
            e.Property(x => x.FeedName).HasColumnName("feed_name").HasMaxLength(120).IsRequired();
            e.Property(x => x.QuantityKg).HasColumnName("quantity_kg").HasPrecision(8, 2).IsRequired();
            e.Property(x => x.UnitCost).HasColumnName("unit_cost").HasPrecision(12, 2).IsRequired();
            e.Property(x => x.TotalCost).HasColumnName("total_cost").HasPrecision(14, 2).IsRequired();
            e.Property(x => x.GivenAt).HasColumnName("given_at").IsRequired();
            e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(300);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.GivenAt });
            e.HasIndex(x => new { x.FarmId, x.AnimalId });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Paddock>().WithMany().HasForeignKey(x => x.PaddockId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAnimalKardexEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AnimalKardexEvent>(e =>
        {
            e.ToTable("animal_kardex_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.AnimalId).HasColumnName("animal_id").IsRequired();
            e.Property(x => x.RecordedByUserId).HasColumnName("recorded_by_user_id").IsRequired();
            e.Property(x => x.EventType).HasColumnName("event_type").HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.QuantityValue).HasColumnName("quantity_value").HasPrecision(10, 2);
            e.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(20);
            e.Property(x => x.CostAmount).HasColumnName("cost_amount").HasPrecision(14, 2).IsRequired();
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
            e.Property(x => x.Latitude).HasColumnName("latitude").HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasColumnName("longitude").HasPrecision(9, 6);
            e.Property(x => x.OccurredAt).HasColumnName("occurred_at").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.AnimalId, x.OccurredAt });
            e.HasIndex(x => new { x.FarmId, x.EventType });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFarmAudits(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FarmAudit>(e =>
        {
            e.ToTable("farm_audits");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.AuditorUserId).HasColumnName("auditor_user_id").IsRequired();
            e.Property(x => x.PaddockId).HasColumnName("paddock_id");
            e.Property(x => x.AuditType).HasColumnName("audit_type").HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.ScorePercent).HasColumnName("score_percent").HasPrecision(5, 2).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.FindingsSummary).HasColumnName("findings_summary");
            e.Property(x => x.ChecklistJson).HasColumnName("checklist_json").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.PhotoUrlsJson).HasColumnName("photo_urls_json").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.Latitude).HasColumnName("latitude").HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasColumnName("longitude").HasPrecision(9, 6);
            e.Property(x => x.IsOutsideFarm).HasColumnName("is_outside_farm").HasDefaultValue(false).IsRequired();
            e.Property(x => x.AuditedAt).HasColumnName("audited_at").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.AuditedAt });
            e.HasIndex(x => new { x.FarmId, x.Status });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AuditorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Paddock>().WithMany().HasForeignKey(x => x.PaddockId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureSubscriptionPayments(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SubscriptionPayment>(e =>
        {
            e.ToTable("subscription_payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.PlanCode).HasColumnName("plan_code").HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(12, 2).IsRequired();
            e.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
            e.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(30).IsRequired();
            e.Property(x => x.ReferenceCode).HasColumnName("reference_code").HasMaxLength(80).IsRequired();
            e.Property(x => x.QrPayload).HasColumnName("qr_payload").IsRequired();
            e.Property(x => x.ReceiptUrl).HasColumnName("receipt_url").HasMaxLength(500);
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.PaidAt).HasColumnName("paid_at");
            e.Property(x => x.PeriodStart).HasColumnName("period_start");
            e.Property(x => x.PeriodEnd).HasColumnName("period_end");
            e.Property(x => x.Notes).HasColumnName("notes");
            e.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasMaxLength(100);
            e.Property(x => x.VerifiedByUserId).HasColumnName("verified_by_user_id");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => x.ReferenceCode).IsUnique();
            e.HasIndex(x => new { x.FarmId, x.Status, x.CreatedAt });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureIntegrationEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IntegrationEvent>(e =>
        {
            e.ToTable("integration_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(60).IsRequired();
            e.Property(x => x.EventVersion).HasColumnName("event_version").HasMaxLength(10).IsRequired();
            e.Property(x => x.CostCenterCode).HasColumnName("cost_center_code").HasMaxLength(50).IsRequired();
            e.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(50).IsRequired();
            e.Property(x => x.AggregateId).HasColumnName("aggregate_id").IsRequired();
            e.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.RetryCount).HasColumnName("retry_count").IsRequired();
            e.Property(x => x.LastError).HasColumnName("last_error");
            e.Property(x => x.OccurredAt).HasColumnName("occurred_at").IsRequired();
            e.Property(x => x.PublishedAt).HasColumnName("published_at");

            e.HasIndex(x => new { x.Status, x.OccurredAt }).HasFilter("status = 'Pending'");
            e.HasIndex(x => new { x.FarmId, x.EventType, x.OccurredAt });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFarmEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FarmEvent>(e =>
        {
            e.ToTable("farm_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.WorkerId).HasColumnName("worker_id").IsRequired();
            e.Property(x => x.AnimalId).HasColumnName("animal_id");
            e.Property(x => x.PaddockId).HasColumnName("paddock_id");
            e.Property(x => x.EventCategory).HasColumnName("event_category").HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
            e.Property(x => x.Notes).HasColumnName("notes");
            e.Property(x => x.CalfGender).HasColumnName("calf_gender").HasMaxLength(10);
            e.Property(x => x.CalfTagNumber).HasColumnName("calf_tag_number").HasMaxLength(60);
            e.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
            e.Property(x => x.RecordedAt).HasColumnName("recorded_at").IsRequired();
            e.Property(x => x.GpsLat).HasColumnName("gps_lat").HasPrecision(9, 6);
            e.Property(x => x.GpsLng).HasColumnName("gps_lng").HasPrecision(9, 6);
            e.Property(x => x.IsOutsideFarm).HasColumnName("is_outside_farm").HasDefaultValue(false).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.RecordedAt });
            e.HasIndex(x => new { x.FarmId, x.EventCategory, x.RecordedAt });
            e.HasIndex(x => new { x.FarmId, x.AnimalId });
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.WorkerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Paddock>().WithMany().HasForeignKey(x => x.PaddockId).OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureFarmRoles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FarmRole>(e =>
        {
            e.ToTable("farm_roles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(30).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(60).IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.PermissionsJson).HasColumnName("permissions_json").HasColumnType("jsonb").IsRequired();
            e.Property(x => x.IsSystemDefault).HasColumnName("is_system_default").HasDefaultValue(false).IsRequired();
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.Code }).IsUnique();
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureSystemSettings(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.ToTable("system_settings");
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasColumnName("key").HasMaxLength(80).IsRequired();
            e.Property(x => x.Value).HasColumnName("value").IsRequired();
            e.Property(x => x.ValueType).HasColumnName("value_type").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Domain.Enums.SystemSettingValueType.STRING).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();
            e.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
        });
    }

    private static void ConfigureAnimalTypes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AnimalType>(e =>
        {
            e.ToTable("animal_types");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FarmId).HasColumnName("farm_id").IsRequired();
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(60).IsRequired();
            e.Property(x => x.DefaultStage).HasColumnName("default_stage").HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.DefaultSex).HasColumnName("default_sex").HasConversion<string>().HasMaxLength(1);
            e.Property(x => x.IsSystemDefault).HasColumnName("is_system_default").HasDefaultValue(false).IsRequired();
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").IsRequired();
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").IsRequired();

            e.HasIndex(x => new { x.FarmId, x.Code }).IsUnique();
            e.HasOne<Farm>().WithMany().HasForeignKey(x => x.FarmId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
