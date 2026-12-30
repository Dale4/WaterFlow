using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Identity;

namespace WaterFlow.Api.Data;

public class WaterFlowDbContext : IdentityDbContext<ApplicationUser>
{
    private const string CurrentLink = "\"EndAt\" IS NULL";

    private const string CurrentAccountService = "\"EndDate\" IS NULL";

    private readonly CurrentTenant _currentTenant;

    public WaterFlowDbContext(DbContextOptions<WaterFlowDbContext> options, CurrentTenant currentTenant)
        : base(options)
    {
        _currentTenant = currentTenant;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<PlatformAdmin> PlatformAdmins => Set<PlatformAdmin>();

    public DbSet<ServiceLocation> ServiceLocations => Set<ServiceLocation>();

    public DbSet<Meter> Meters => Set<Meter>();

    public DbSet<Radio> Radios => Set<Radio>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Reading> Readings => Set<Reading>();

    public DbSet<MeterInstallation> MeterInstallations => Set<MeterInstallation>();

    public DbSet<RadioAssignment> RadioAssignments => Set<RadioAssignment>();

    public DbSet<AccountService> AccountServices => Set<AccountService>();

    public DbSet<SiteDocument> SiteDocuments => Set<SiteDocument>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAuditTimes();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAuditTimes();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Tenant>(entity =>
        {
            entity.Property(tenant => tenant.Slug).HasMaxLength(TenantSlug.MaxLength);
            entity.HasIndex(tenant => tenant.Name).IsUnique();
            entity.HasIndex(tenant => tenant.Slug).IsUnique();
        });

        builder.Entity<PlatformAdmin>(entity =>
        {
            entity.HasKey(admin => admin.UserId);
            entity.HasOne(admin => admin.User)
                .WithMany()
                .HasForeignKey(admin => admin.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Membership>(entity =>
        {
            entity.Property(membership => membership.Role)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.HasIndex(membership => new { membership.UserId, membership.TenantId })
                .IsUnique();
            entity.HasOne(membership => membership.User)
                .WithMany()
                .HasForeignKey(membership => membership.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(membership => membership.Tenant)
                .WithMany(tenant => tenant.Memberships)
                .HasForeignKey(membership => membership.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        ConfigureServiceLocation(builder);
        ConfigureMeter(builder);
        ConfigureRadio(builder);
        ConfigureAccount(builder);
        ConfigureReading(builder);
        ConfigureMeterInstallation(builder);
        ConfigureRadioAssignment(builder);
        ConfigureAccountService(builder);
        ConfigureSiteDocument(builder);
        ConfigureAuditEvent(builder);

        foreach (var type in typeof(WaterFlowDbContext).Assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract || !typeof(ITenantOwned).IsAssignableFrom(type))
                continue;

            GetType()
                .GetMethod(nameof(ApplyTenantFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(type)
                .Invoke(this, [builder]);
        }
    }

    private void StampAuditTimes()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added && entry.Entity is IHasCreatedAt created && created.CreatedAt == default)
                created.CreatedAt = now;

            if (entry.Entity is not IHasUpdatedAt updated)
                continue;

            if (entry.State == EntityState.Added && updated.UpdatedAt == default)
                updated.UpdatedAt = now;
            else if (entry.State == EntityState.Modified)
                updated.UpdatedAt = now;
        }
    }

    private static void ConfigureServiceLocation(ModelBuilder builder)
    {
        builder.Entity<ServiceLocation>(entity =>
        {
            entity.Property(location => location.Latitude).HasPrecision(9, 6);
            entity.Property(location => location.Longitude).HasPrecision(9, 6);
            entity.HasIndex(location => new { location.TenantId, location.LocationCode }).IsUnique();
            entity.HasOne(location => location.Tenant)
                .WithMany()
                .HasForeignKey(location => location.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureMeter(ModelBuilder builder)
    {
        builder.Entity<Meter>(entity =>
        {
            entity.Property(meter => meter.Multiplier).HasPrecision(18, 4);
            entity.HasIndex(meter => new { meter.TenantId, meter.Make, meter.SerialNoNormalized }).IsUnique();
            entity.HasOne(meter => meter.Tenant)
                .WithMany()
                .HasForeignKey(meter => meter.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureRadio(ModelBuilder builder)
    {
        builder.Entity<Radio>(entity =>
        {
            entity.Property(radio => radio.DevEui).HasMaxLength(16).IsFixedLength();
            entity.Property(radio => radio.JoinEui).HasMaxLength(16).IsFixedLength();
            entity.HasIndex(radio => radio.DevEui).IsUnique();
            entity.HasOne(radio => radio.Tenant)
                .WithMany()
                .HasForeignKey(radio => radio.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAccount(ModelBuilder builder)
    {
        builder.Entity<Account>(entity =>
        {
            entity.HasIndex(account => new { account.TenantId, account.AccountNumber }).IsUnique();
            entity.HasOne(account => account.Tenant)
                .WithMany()
                .HasForeignKey(account => account.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureReading(ModelBuilder builder)
    {
        builder.Entity<Reading>(entity =>
        {
            entity.Property(reading => reading.RegisterValue).HasPrecision(18, 4);
            entity.Property(reading => reading.Multiplier).HasPrecision(18, 4);
            entity.HasIndex(reading => new { reading.ServiceLocationId, reading.ReadAt });
            entity.HasIndex(reading => new { reading.MeterId, reading.ReadAt });
            entity.HasOne(reading => reading.Tenant)
                .WithMany()
                .HasForeignKey(reading => reading.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reading => reading.ServiceLocation)
                .WithMany(location => location.Readings)
                .HasForeignKey(reading => reading.ServiceLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reading => reading.Meter)
                .WithMany(meter => meter.Readings)
                .HasForeignKey(reading => reading.MeterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(reading => reading.ReplacedBy)
                .WithMany()
                .HasForeignKey(reading => reading.ReplacedByReadingId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureMeterInstallation(ModelBuilder builder)
    {
        builder.Entity<MeterInstallation>(entity =>
        {
            entity.Property(installation => installation.InstallReading).HasPrecision(18, 4);
            entity.Property(installation => installation.FinalReading).HasPrecision(18, 4);
            entity.HasIndex(installation => installation.MeterId).IsUnique().HasFilter(CurrentLink);
            entity.HasIndex(installation => installation.ServiceLocationId).IsUnique().HasFilter(CurrentLink);
            entity.HasOne(installation => installation.Tenant)
                .WithMany()
                .HasForeignKey(installation => installation.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(installation => installation.ServiceLocation)
                .WithMany(location => location.MeterInstallations)
                .HasForeignKey(installation => installation.ServiceLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(installation => installation.Meter)
                .WithMany(meter => meter.Installations)
                .HasForeignKey(installation => installation.MeterId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureRadioAssignment(ModelBuilder builder)
    {
        builder.Entity<RadioAssignment>(entity =>
        {
            entity.HasIndex(assignment => assignment.MeterId).IsUnique().HasFilter(CurrentLink);
            entity.HasIndex(assignment => assignment.RadioId).IsUnique().HasFilter(CurrentLink);
            entity.HasOne(assignment => assignment.Tenant)
                .WithMany()
                .HasForeignKey(assignment => assignment.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(assignment => assignment.Meter)
                .WithMany(meter => meter.RadioAssignments)
                .HasForeignKey(assignment => assignment.MeterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(assignment => assignment.Radio)
                .WithMany(radio => radio.Assignments)
                .HasForeignKey(assignment => assignment.RadioId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAccountService(ModelBuilder builder)
    {
        builder.Entity<AccountService>(entity =>
        {
            entity.Property(link => link.StartReading).HasPrecision(18, 4);
            entity.Property(link => link.EndReading).HasPrecision(18, 4);
            entity.HasIndex(link => link.ServiceLocationId).IsUnique().HasFilter(CurrentAccountService);
            entity.HasOne(link => link.Tenant)
                .WithMany()
                .HasForeignKey(link => link.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(link => link.ServiceLocation)
                .WithMany(location => location.AccountServices)
                .HasForeignKey(link => link.ServiceLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(link => link.Account)
                .WithMany(account => account.AccountServices)
                .HasForeignKey(link => link.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureSiteDocument(ModelBuilder builder)
    {
        builder.Entity<SiteDocument>(entity =>
        {
            entity.Property(document => document.Category)
                .HasConversion<string>()
                .HasMaxLength(40);
            entity.Property(document => document.Title).HasMaxLength(200);
            entity.Property(document => document.FileName).HasMaxLength(260);
            entity.Property(document => document.ContentType).HasMaxLength(200);
            entity.HasIndex(document => new { document.TenantId, document.Category, document.DocumentDate });
            entity.HasOne(document => document.Tenant)
                .WithMany()
                .HasForeignKey(document => document.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAuditEvent(ModelBuilder builder)
    {
        builder.Entity<AuditEvent>(entity =>
        {
            entity.Property(item => item.UserId).HasMaxLength(64);
            entity.Property(item => item.UserEmail).HasMaxLength(256);
            entity.Property(item => item.Action).HasMaxLength(80);
            entity.Property(item => item.RecordType).HasMaxLength(40);
            entity.Property(item => item.RecordId).HasMaxLength(64);
            entity.Property(item => item.RecordLabel).HasMaxLength(200);
            entity.Property(item => item.Detail).HasMaxLength(400);
            entity.Property(item => item.CorrelationId).HasMaxLength(128);
            entity.HasIndex(item => new { item.TenantId, item.OccurredAt });
            entity.HasIndex(item => new { item.TenantId, item.RecordType, item.RecordId });
            entity.HasOne(item => item.Tenant)
                .WithMany()
                .HasForeignKey(item => item.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantOwned
    {
        builder.Entity<TEntity>().HasQueryFilter(entity => entity.TenantId == _currentTenant.Id);
    }
}
