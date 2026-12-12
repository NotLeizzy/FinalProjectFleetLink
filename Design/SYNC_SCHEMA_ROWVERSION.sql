-- ============================================================================
-- FleetLink Sync Schema Proposal (S1 -> S2 Prerequisite)
-- Target: Apply identically to Local (FleetLinkDB, FleetLinkDB_Test) and Cloud (db81959)
-- Purpose:
--   1. Add SQL Server rowversion + index on all 11 data tables for reliable pull cursors
--      (so offline-pushed rows with older LastModified timestamps are never missed).
--   2. Add LastPullRowVersion binary(8) NULL to SyncState.
--   Keep LastModified (datetime2(3) UTC) strictly for Last-Write-Wins conflict resolution.
-- ============================================================================

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.Branch', 'RowVersion') IS NULL
    ALTER TABLE dbo.Branch ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Branch') AND name = 'IX_Branch_RowVersion')
    CREATE INDEX IX_Branch_RowVersion ON dbo.Branch (RowVersion);

IF COL_LENGTH('dbo.Dispatch', 'RowVersion') IS NULL
    ALTER TABLE dbo.Dispatch ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Dispatch') AND name = 'IX_Dispatch_RowVersion')
    CREATE INDEX IX_Dispatch_RowVersion ON dbo.Dispatch (RowVersion);

IF COL_LENGTH('dbo.Driver', 'RowVersion') IS NULL
    ALTER TABLE dbo.Driver ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Driver') AND name = 'IX_Driver_RowVersion')
    CREATE INDEX IX_Driver_RowVersion ON dbo.Driver (RowVersion);

IF COL_LENGTH('dbo.FuelLog', 'RowVersion') IS NULL
    ALTER TABLE dbo.FuelLog ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.FuelLog') AND name = 'IX_FuelLog_RowVersion')
    CREATE INDEX IX_FuelLog_RowVersion ON dbo.FuelLog (RowVersion);

IF COL_LENGTH('dbo.Maintenance', 'RowVersion') IS NULL
    ALTER TABLE dbo.Maintenance ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Maintenance') AND name = 'IX_Maintenance_RowVersion')
    CREATE INDEX IX_Maintenance_RowVersion ON dbo.Maintenance (RowVersion);

IF COL_LENGTH('dbo.Shipment', 'RowVersion') IS NULL
    ALTER TABLE dbo.Shipment ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Shipment') AND name = 'IX_Shipment_RowVersion')
    CREATE INDEX IX_Shipment_RowVersion ON dbo.Shipment (RowVersion);

IF COL_LENGTH('dbo.Trip', 'RowVersion') IS NULL
    ALTER TABLE dbo.Trip ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Trip') AND name = 'IX_Trip_RowVersion')
    CREATE INDEX IX_Trip_RowVersion ON dbo.Trip (RowVersion);

IF COL_LENGTH('dbo.TripShipment', 'RowVersion') IS NULL
    ALTER TABLE dbo.TripShipment ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.TripShipment') AND name = 'IX_TripShipment_RowVersion')
    CREATE INDEX IX_TripShipment_RowVersion ON dbo.TripShipment (RowVersion);

IF COL_LENGTH('dbo.UserAccount', 'RowVersion') IS NULL
    ALTER TABLE dbo.UserAccount ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.UserAccount') AND name = 'IX_UserAccount_RowVersion')
    CREATE INDEX IX_UserAccount_RowVersion ON dbo.UserAccount (RowVersion);

IF COL_LENGTH('dbo.Vehicle', 'RowVersion') IS NULL
    ALTER TABLE dbo.Vehicle ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.Vehicle') AND name = 'IX_Vehicle_RowVersion')
    CREATE INDEX IX_Vehicle_RowVersion ON dbo.Vehicle (RowVersion);

IF COL_LENGTH('dbo.VehicleAssignment', 'RowVersion') IS NULL
    ALTER TABLE dbo.VehicleAssignment ADD RowVersion rowversion NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.VehicleAssignment') AND name = 'IX_VehicleAssignment_RowVersion')
    CREATE INDEX IX_VehicleAssignment_RowVersion ON dbo.VehicleAssignment (RowVersion);

IF COL_LENGTH('dbo.SyncState', 'LastPullRowVersion') IS NULL
    ALTER TABLE dbo.SyncState ADD LastPullRowVersion binary(8) NULL;

COMMIT TRANSACTION;
