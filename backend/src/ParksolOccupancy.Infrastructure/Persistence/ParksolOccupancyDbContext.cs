using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ParksolOccupancy.Domain.Entities;

namespace ParksolOccupancy.Infrastructure.Persistence;

public sealed class ParksolOccupancyDbContext : DbContext
{
    public ParksolOccupancyDbContext(DbContextOptions<ParksolOccupancyDbContext> options)
        : base(options)
    {
    }

    public DbSet<ParkingProject> ParkingProjects => Set<ParkingProject>();
    public DbSet<ParkingFloor> ParkingFloors => Set<ParkingFloor>();
    public DbSet<ParksolSpaceGroup> ParksolSpaceGroups => Set<ParksolSpaceGroup>();
    public DbSet<ParksolSpaceGroupSensor> ParksolSpaceGroupSensors => Set<ParksolSpaceGroupSensor>();
    public DbSet<SpaceGroupFloorMapping> SpaceGroupFloorMappings => Set<SpaceGroupFloorMapping>();
    public DbSet<SpaceGroupOccupancySnapshot> SpaceGroupOccupancySnapshots => Set<SpaceGroupOccupancySnapshot>();
    public DbSet<SyncExecutionLog> SyncExecutionLogs => Set<SyncExecutionLog>();
    public DbSet<ParksolConcentrator> ParksolConcentrators => Set<ParksolConcentrator>();
    public DbSet<ParksolConcentratorSensor> ParksolConcentratorSensors => Set<ParksolConcentratorSensor>();
    public DbSet<ConcentratorFloorMapping> ConcentratorFloorMappings => Set<ConcentratorFloorMapping>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ParkingProject>(entity =>
        {
            entity.ToTable("ParkingProjects");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.Property(x => x.Location).HasMaxLength(300);
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<ParkingFloor>(entity =>
        {
            entity.ToTable("ParkingFloors");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);

            entity.HasIndex(x => new { x.ParkingProjectId, x.Code }).IsUnique();

            entity.HasOne(x => x.ParkingProject)
                .WithMany(p => p.Floors)
                .HasForeignKey(x => x.ParkingProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ParksolSpaceGroup>(entity =>
        {
            entity.ToTable("ParksolSpaceGroups");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ParksolSourceKey).HasMaxLength(64).IsRequired().HasDefaultValue("default");
            entity.HasIndex(x => new { x.ParksolSourceKey, x.ParksolSpaceGroupId }).IsUnique();

            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.LogicalAddress).HasMaxLength(200);
            entity.Property(x => x.SpaceGroupType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.DataSourceMode).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<ParksolSpaceGroupSensor>(entity =>
        {
            entity.ToTable("ParksolSpaceGroupSensors");
            entity.HasKey(x => x.Id);

            // Sensor identity is (concentrator, SensorDetector.id): the same id may legitimately exist under two ZCs.
            entity.HasIndex(x => new { x.ParksolSpaceGroupEntityId, x.ConcentratorId, x.ParksolSensorDetectorId }).IsUnique();
            entity.HasIndex(x => new { x.ConcentratorId, x.ParksolSensorDetectorId });

            entity.Property(x => x.Address).HasMaxLength(64);
            entity.Property(x => x.LogicalAddress).HasMaxLength(200);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.SensorMode).HasMaxLength(64);
            entity.Property(x => x.SensorType).HasMaxLength(64);

            entity.HasOne(x => x.ParksolSpaceGroup)
                .WithMany(g => g.Sensors)
                .HasForeignKey(x => x.ParksolSpaceGroupEntityId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SpaceGroupFloorMapping>(entity =>
        {
            entity.ToTable("SpaceGroupFloorMappings");
            entity.HasKey(x => x.Id);

            // Enforce 1-to-1 mapping so a Parksol SpaceGroup can NEVER be mapped to two floors/projects.
            entity.HasIndex(x => x.ParksolSpaceGroupEntityId).IsUnique();

            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.ConfiguredBy).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ConfirmedBy).HasMaxLength(200);

            entity.HasOne(x => x.ParksolSpaceGroup)
                .WithOne(g => g.Mapping)
                .HasForeignKey<SpaceGroupFloorMapping>(x => x.ParksolSpaceGroupEntityId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.ParkingFloor)
                .WithMany(f => f.SpaceGroupMappings)
                .HasForeignKey(x => x.ParkingFloorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SpaceGroupOccupancySnapshot>(entity =>
        {
            entity.ToTable("SpaceGroupOccupancySnapshots");
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.ParksolSpaceGroupEntityId).IsUnique();
            entity.Property(x => x.DataSourceMode).HasConversion<string>().HasMaxLength(16);

            entity.HasOne(x => x.ParksolSpaceGroup)
                .WithOne(g => g.LatestSnapshot)
                .HasForeignKey<SpaceGroupOccupancySnapshot>(x => x.ParksolSpaceGroupEntityId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SyncExecutionLog>(entity =>
        {
            entity.ToTable("SyncExecutionLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TriggerSource).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DataSourceMode).HasConversion<string>().HasMaxLength(16);
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.Property(x => x.ErrorCategory).HasMaxLength(32);

            entity.HasIndex(x => x.StartedAtUtc);
            entity.HasIndex(x => new { x.Succeeded, x.CompletedAtUtc });
        });

        modelBuilder.Entity<ParksolConcentrator>(entity =>
        {
            entity.ToTable("ParksolConcentrators");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ParksolSourceKey).HasMaxLength(64).IsRequired().HasDefaultValue("default");
            entity.HasIndex(x => new { x.ParksolSourceKey, x.ParksolConcentratorId }).IsUnique();

            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.LogicalAddress).HasMaxLength(200);
            entity.Property(x => x.IpAddress).HasMaxLength(64);
            entity.Property(x => x.ConcentratorType).HasMaxLength(64);
            entity.Property(x => x.StatusError).HasMaxLength(500);
            entity.Property(x => x.DataSourceMode).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<ParksolConcentratorSensor>(entity =>
        {
            entity.ToTable("ParksolConcentratorSensors");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ConcentratorEntityId, x.ParksolSensorDetectorId }).IsUnique();

            entity.Property(x => x.Address).HasMaxLength(64);
            entity.Property(x => x.LogicalAddress).HasMaxLength(200);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.SensorMode).HasMaxLength(64);
            entity.Property(x => x.SensorType).HasMaxLength(64);

            entity.HasOne(x => x.Concentrator)
                .WithMany(c => c.Sensors)
                .HasForeignKey(x => x.ConcentratorEntityId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConcentratorFloorMapping>(entity =>
        {
            entity.ToTable("ConcentratorFloorMappings");
            entity.HasKey(x => x.Id);

            // One concentrator (ZC) belongs to exactly one floor.
            entity.HasIndex(x => x.ConcentratorEntityId).IsUnique();

            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.ConfiguredBy).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ConfirmedBy).HasMaxLength(200);

            entity.HasOne(x => x.Concentrator)
                .WithOne(c => c.Mapping)
                .HasForeignKey<ConcentratorFloorMapping>(x => x.ConcentratorEntityId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.ParkingFloor)
                .WithMany(f => f.ConcentratorMappings)
                .HasForeignKey(x => x.ParkingFloorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // SQL Server supports native datetimeoffset ORDER BY; apply binary conversion only for SQLite integration tests.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            var converter = new DateTimeOffsetToBinaryConverter();
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var properties = entityType.ClrType.GetProperties()
                    .Where(p => p.PropertyType == typeof(DateTimeOffset) || p.PropertyType == typeof(DateTimeOffset?));

                foreach (var property in properties)
                {
                    modelBuilder.Entity(entityType.Name)
                        .Property(property.Name)
                        .HasConversion(converter);
                }
            }
        }
    }
}
