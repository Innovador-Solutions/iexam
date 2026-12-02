using System.Linq.Expressions;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Files;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Outbox;
using iExam.Infrastructure.Persistence.Platform;
using iExam.SharedKernel.Domain;
using iExam.SharedKernel.Multitenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace iExam.Infrastructure.Persistence;

/// <summary>
/// The single application DbContext. Business entities are configured per module (schema-per-module) via
/// <see cref="ModelRegistry"/>; cross-cutting platform tables (outbox, audit, idempotency, settings) are
/// configured here. One context keeps a business change and its audit/outbox rows in a single transaction.
/// Hot delivery paths bypass this context and use Dapper/stored procedures.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : IdentityUserContext<AppUser, long>(options)
{
    /// <summary>The request's tenant scope. Referenced by automatic query filters (re-evaluated per query).</summary>
    public ITenantContext Tenant { get; } = tenant;

    public DbSet<PlatformAdmin> PlatformAdmins => Set<PlatformAdmin>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();
    public DbSet<FileObject> FileObjects => Set<FileObject>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureIdentityTables(builder);
        ConfigurePlatformTables(builder);

        foreach (var assembly in ModelRegistry.All)
        {
            builder.ApplyConfigurationsFromAssembly(assembly);
        }

        ApplyTenantQueryFilters(builder);
        ApplySoftDeleteQueryFilters(builder);
    }

    /// <summary>
    /// Adds <c>IsBoardScope || InstitutionIds.Contains(e.InstitutionId)</c> to every <see cref="ITenantOwned"/>
    /// entity so no module can accidentally return cross-tenant rows. Combined with SQL Row-Level Security,
    /// this is two independent isolation layers.
    /// </summary>
    private void ApplyTenantQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var isTenantOwned = typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType);
            var isTenantRoot = typeof(ITenantRoot).IsAssignableFrom(entityType.ClrType);
            if (!isTenantOwned && !isTenantRoot)
            {
                continue;
            }

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var tenantAccess = Expression.Property(Expression.Constant(this), nameof(Tenant));
            var isBoard = Expression.Property(tenantAccess, nameof(ITenantContext.IsBoardScope));
            var institutionIds = Expression.Property(tenantAccess, nameof(ITenantContext.InstitutionIds));

            // Tenant root (Institution) filters on its own Id; tenant-owned rows on their InstitutionId column.
            var entityInstitutionId = isTenantRoot
                ? Expression.Property(parameter, nameof(Entity.Id))
                : Expression.Property(parameter, nameof(ITenantOwned.InstitutionId));

            var contains = Expression.Call(
                typeof(Enumerable),
                nameof(Enumerable.Contains),
                [typeof(long)],
                institutionIds,
                entityInstitutionId);

            Expression body = Expression.OrElse(isBoard, contains);

            // Fold soft-delete into the same filter (EF applies one filter per entity).
            if (typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                var notDeleted = Expression.Not(Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)));
                body = Expression.AndAlso(body, notDeleted);
            }

            var lambda = Expression.Lambda(body, parameter);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
        }
    }

    private static void ApplySoftDeleteQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Skip entities that already carry a (tenant) filter combined above; EF allows one filter, so
            // tenant-owned soft-deletables fold the IsDeleted check in their own configuration instead.
            if (!typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType)
                || typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType)
                || typeof(ITenantRoot).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var isDeleted = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
            var body = Expression.Not(isDeleted);
            var lambda = Expression.Lambda(body, parameter);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Unicode everywhere; sensible defaults overridable per property.
        configurationBuilder.Properties<string>().AreUnicode().HaveMaxLength(512);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    private static void ConfigureIdentityTables(ModelBuilder b)
    {
        // Place the ASP.NET Identity tables in the `sec` schema with friendlier names.
        b.Entity<AppUser>(e =>
        {
            e.ToTable("Users", "sec");
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Designation).HasMaxLength(120);
            e.HasIndex(x => x.InstitutionId);
            e.HasIndex(x => x.Status);
        });
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<long>>().ToTable("UserClaims", "sec");
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<long>>().ToTable("UserLogins", "sec");
        b.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<long>>().ToTable("UserTokens", "sec");
        // Passkeys are not used (MFA is TOTP/authenticator app). Exclude the .NET 10 passkey entity.
        b.Ignore<Microsoft.AspNetCore.Identity.IdentityUserPasskey<long>>();

        b.Entity<PlatformAdmin>(e =>
        {
            e.ToTable("PlatformAdmins", "sec");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.HasAlternateKey(x => x.PublicId);
            e.Property(x => x.UserName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.Property(x => x.AuthenticatorKey).HasMaxLength(256);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.UserName).IsUnique();
        });
    }

    private static void ConfigurePlatformTables(ModelBuilder b)
    {
        b.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages", "cfg");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.HasAlternateKey(x => x.MessageId);
            e.Property(x => x.Type).HasMaxLength(200);
            e.Property(x => x.Payload).HasColumnType("nvarchar(max)");
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.Property(x => x.LastError).HasMaxLength(2000);
            // Covering filter for the dispatcher: unprocessed, ordered by id.
            e.HasIndex(x => x.Id).HasFilter("[ProcessedAtUtc] IS NULL").HasDatabaseName("IX_Outbox_Unprocessed");
        });

        b.Entity<AuditLogEntry>(e =>
        {
            e.ToTable("AuditLog", "aud");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.Property(x => x.ActorType).HasMaxLength(20);
            e.Property(x => x.ActorRole).HasMaxLength(100);
            e.Property(x => x.Action).HasMaxLength(120);
            e.Property(x => x.EntityType).HasMaxLength(120);
            e.Property(x => x.EntityPublicId).HasMaxLength(64);
            e.Property(x => x.BeforeJson).HasColumnType("nvarchar(max)");
            e.Property(x => x.AfterJson).HasColumnType("nvarchar(max)");
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.Property(x => x.UserAgent).HasMaxLength(512);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.Property(x => x.PrevHash).HasMaxLength(64);
            e.Property(x => x.Hash).HasMaxLength(64);
            e.HasIndex(x => new { x.EntityType, x.EntityPublicId });
            e.HasIndex(x => x.OccurredAtUtc);
            e.HasIndex(x => new { x.InstitutionId, x.OccurredAtUtc });
        });

        b.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("IdempotencyKeys", "cfg");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.Property(x => x.Key).HasMaxLength(128);
            e.Property(x => x.Endpoint).HasMaxLength(200);
            e.Property(x => x.ResponseJson).HasColumnType("nvarchar(max)");
            e.HasIndex(x => new { x.Key, x.Endpoint }).IsUnique();
            e.HasIndex(x => x.ExpiresAtUtc);
        });

        b.Entity<SystemSetting>(e =>
        {
            e.ToTable("SystemSettings", "cfg");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.Property(x => x.Category).HasMaxLength(60);
            e.Property(x => x.Key).HasMaxLength(120);
            e.Property(x => x.Value).HasColumnType("nvarchar(max)");
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.Category, x.Key }).IsUnique();
        });

        b.Entity<TenantSetting>(e =>
        {
            e.ToTable("TenantSettings", "cfg");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.Property(x => x.Category).HasMaxLength(60);
            e.Property(x => x.Key).HasMaxLength(120);
            e.Property(x => x.Value).HasColumnType("nvarchar(max)");
            e.HasIndex(x => new { x.InstitutionId, x.Category, x.Key }).IsUnique();
        });

        b.Entity<FileObject>(e =>
        {
            e.ToTable("FileObjects", "cfg");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityColumn();
            e.HasAlternateKey(x => x.PublicId);
            e.Property(x => x.Container).HasMaxLength(100);
            e.Property(x => x.StorageKey).HasMaxLength(256);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.HasIndex(x => new { x.Container, x.StorageKey });
        });
    }
}
