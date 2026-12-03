using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ParksolOccupancy.Infrastructure.Persistence;

/// <summary>
/// Additive SQL Server schema updates for databases created by EnsureCreated before newer columns/tables existed.
/// EnsureCreated never alters an existing database, which is why the dashboard 500s with
/// "Invalid column name 'ConcentratorsProcessed'".
/// </summary>
internal static class SchemaCompatibility
{
    public static async Task ApplyAsync(
        ParksolOccupancyDbContext db,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (db.Database.ProviderName != "Microsoft.EntityFrameworkCore.SqlServer")
        {
            return;
        }

        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await Exec(db, """
                IF COL_LENGTH('dbo.SyncExecutionLogs', 'ErrorCategory') IS NULL
                    ALTER TABLE dbo.SyncExecutionLogs ADD ErrorCategory nvarchar(32) NULL;
                """, cancellationToken);

            await Exec(db, """
                IF COL_LENGTH('dbo.SyncExecutionLogs', 'ConcentratorsProcessed') IS NULL
                    ALTER TABLE dbo.SyncExecutionLogs ADD ConcentratorsProcessed int NOT NULL CONSTRAINT DF_SyncExecutionLogs_ConcentratorsProcessed DEFAULT 0;
                """, cancellationToken);

            await Exec(db, """
                IF COL_LENGTH('dbo.ParksolSpaceGroupSensors', 'ConcentratorId') IS NULL
                    ALTER TABLE dbo.ParksolSpaceGroupSensors ADD ConcentratorId int NULL;
                """, cancellationToken);

            await Exec(db, """
                IF OBJECT_ID('dbo.ParksolConcentrators', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ParksolConcentrators (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        ParksolSourceKey nvarchar(64) NOT NULL CONSTRAINT DF_ParksolConcentrators_Source DEFAULT N'default',
                        ParksolConcentratorId int NOT NULL,
                        Description nvarchar(500) NULL,
                        LogicalAddress nvarchar(200) NULL,
                        IpAddress nvarchar(64) NULL,
                        Port int NULL,
                        ConcentratorType nvarchar(64) NULL,
                        Active bit NOT NULL,
                        ReportedInLatestInventory bit NOT NULL,
                        DataSourceMode nvarchar(16) NOT NULL,
                        FirstDiscoveredAtUtc datetimeoffset NOT NULL,
                        InventoryReadAtUtc datetimeoffset NULL,
                        StatusActive bit NULL,
                        StatusServiceMode bit NULL,
                        StatusReadErrorCount int NULL,
                        StatusChangeTimestampUtc datetimeoffset NULL,
                        StatusReadAtUtc datetimeoffset NULL,
                        StatusError nvarchar(500) NULL
                    );
                    CREATE UNIQUE INDEX IX_ParksolConcentrators_ParksolSourceKey_ParksolConcentratorId
                        ON dbo.ParksolConcentrators (ParksolSourceKey, ParksolConcentratorId);
                END
                """, cancellationToken);

            await Exec(db, """
                IF OBJECT_ID('dbo.ParksolConcentratorSensors', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ParksolConcentratorSensors (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        ConcentratorEntityId uniqueidentifier NOT NULL,
                        ParksolSensorDetectorId int NOT NULL,
                        Address nvarchar(64) NOT NULL,
                        LogicalAddress nvarchar(200) NULL,
                        Description nvarchar(500) NULL,
                        SensorType nvarchar(64) NOT NULL,
                        SensorMode nvarchar(64) NOT NULL,
                        Active bit NOT NULL,
                        SensorActive bit NOT NULL,
                        LastSyncedAtUtc datetimeoffset NOT NULL,
                        CONSTRAINT FK_ParksolConcentratorSensors_ParksolConcentrators
                            FOREIGN KEY (ConcentratorEntityId) REFERENCES dbo.ParksolConcentrators (Id) ON DELETE CASCADE
                    );
                    CREATE UNIQUE INDEX IX_ParksolConcentratorSensors_ConcentratorEntityId_ParksolSensorDetectorId
                        ON dbo.ParksolConcentratorSensors (ConcentratorEntityId, ParksolSensorDetectorId);
                END
                """, cancellationToken);

            await Exec(db, """
                IF OBJECT_ID('dbo.ConcentratorFloorMappings', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ConcentratorFloorMappings (
                        Id uniqueidentifier NOT NULL PRIMARY KEY,
                        ConcentratorEntityId uniqueidentifier NOT NULL,
                        ParkingFloorId uniqueidentifier NOT NULL,
                        Status nvarchar(32) NOT NULL,
                        Notes nvarchar(1000) NULL,
                        ConfiguredBy nvarchar(200) NOT NULL,
                        ConfiguredAtUtc datetimeoffset NOT NULL,
                        ConfirmedBy nvarchar(200) NULL,
                        ConfirmedAtUtc datetimeoffset NULL,
                        CONSTRAINT FK_ConcentratorFloorMappings_ParksolConcentrators
                            FOREIGN KEY (ConcentratorEntityId) REFERENCES dbo.ParksolConcentrators (Id) ON DELETE CASCADE,
                        CONSTRAINT FK_ConcentratorFloorMappings_ParkingFloors
                            FOREIGN KEY (ParkingFloorId) REFERENCES dbo.ParkingFloors (Id) ON DELETE NO ACTION
                    );
                    CREATE UNIQUE INDEX IX_ConcentratorFloorMappings_ConcentratorEntityId
                        ON dbo.ConcentratorFloorMappings (ConcentratorEntityId);
                END
                """, cancellationToken);

            logger.LogInformation("SQL Server schema compatibility checks completed.");
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static Task<int> Exec(ParksolOccupancyDbContext db, string sql, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
}
