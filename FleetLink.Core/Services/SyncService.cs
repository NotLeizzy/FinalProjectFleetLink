using System.Buffers.Binary;
using System.Text.Json;
using FinalProjectFleetLink.Data;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FinalProjectFleetLink.Services;

public enum SyncRunStatus
{
    Offline,
    CloudBlocked,
    Success,
    PartialFailure
}

public sealed record SyncResult(
    SyncRunStatus Status,
    int PushedCount,
    int PulledCount,
    int ConflictCount,
    int FailedCount,
    DateTime TimestampUtc,
    string? Message = null,
    CloudFailureKind FailureKind = CloudFailureKind.None,
    bool IsThrottled = false);

public sealed class SyncService
{
    private static readonly SemaphoreSlim SyncLock = new(1, 1);

    /// <summary>
    /// Strict parent-before-child synchronization order matching foreign-key dependencies.
    /// </summary>
    public static readonly IReadOnlyList<string> TableOrder =
    [
        "Branch",
        "UserAccount",
        "Driver",
        "Vehicle",
        "VehicleAssignment",
        "Shipment",
        "Trip",
        "TripShipment",
        "Dispatch",
        "Maintenance",
        "FuelLog"
    ];

    public bool IsSyncing => SyncLock.CurrentCount == 0;

    public async Task<SyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        await SyncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var probe = await DbContextFactory.ProbeCloudAsync(cancellationToken).ConfigureAwait(false);
            if (!probe.IsReachable)
            {
                var blocked = CloudFailureClassifier.IsBlockedFailure(probe.FailureKind);
                return new SyncResult(
                    blocked ? SyncRunStatus.CloudBlocked : SyncRunStatus.Offline,
                    PushedCount: 0,
                    PulledCount: 0,
                    ConflictCount: 0,
                    FailedCount: 0,
                    TimestampUtc: DateTime.UtcNow,
                    Message: SecretRedactor.Redact(probe.Reason ?? CloudFailureClassifier.GetUserMessage(probe.FailureKind)),
                    FailureKind: probe.FailureKind);
            }

            try
            {
                var push = await PushAsync(cancellationToken).ConfigureAwait(false);
                var pull = await PullAsync(cancellationToken).ConfigureAwait(false);

                var totalFailed = push.FailedCount + pull.FailedCount;
                var totalConflicts = push.ConflictCount + pull.ConflictCount;
                var status = totalFailed > 0 ? SyncRunStatus.PartialFailure : SyncRunStatus.Success;

                return new SyncResult(
                    status,
                    PushedCount: push.ProcessedCount,
                    PulledCount: pull.ProcessedCount,
                    ConflictCount: totalConflicts,
                    FailedCount: totalFailed,
                    TimestampUtc: DateTime.UtcNow);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var kind = CloudFailureClassifier.Classify(ex);
                var blocked = CloudFailureClassifier.IsBlockedFailure(kind);
                return new SyncResult(
                    blocked ? SyncRunStatus.CloudBlocked : SyncRunStatus.Offline,
                    PushedCount: 0,
                    PulledCount: 0,
                    ConflictCount: 0,
                    FailedCount: 0,
                    TimestampUtc: DateTime.UtcNow,
                    Message: SecretRedactor.Redact(CloudFailureClassifier.GetUserMessage(kind)),
                    FailureKind: kind);
            }
        }
        finally
        {
            SyncLock.Release();
        }
    }

    private async Task<SyncPhaseResult> PushAsync(CancellationToken cancellationToken)
    {
        var deviceId = DeviceIdentity.GetDeviceId();
        var fkCache = new SyncIdTranslationCache();
        var totalPushed = 0;
        var totalConflicts = 0;
        var totalFailed = 0;

        foreach (var tableName in TableOrder)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var step = tableName switch
            {
                "Branch" => await PushBranchesAsync(deviceId, cancellationToken).ConfigureAwait(false),
                "UserAccount" => await PushUserAccountsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Driver" => await PushDriversAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Vehicle" => await PushVehiclesAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "VehicleAssignment" => await PushVehicleAssignmentsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Shipment" => await PushShipmentsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Trip" => await PushTripsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "TripShipment" => await PushTripShipmentsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Dispatch" => await PushDispatchesAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "Maintenance" => await PushMaintenancesAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                "FuelLog" => await PushFuelLogsAsync(deviceId, fkCache, cancellationToken).ConfigureAwait(false),
                _ => default
            };

            totalPushed += step.ProcessedCount;
            totalConflicts += step.ConflictCount;
            totalFailed += step.FailedCount;
        }

        await UpdateLastPushUtcAsync(DateTime.UtcNow, cancellationToken).ConfigureAwait(false);
        return new SyncPhaseResult(totalPushed, totalConflicts, totalFailed);
    }

    private async Task<SyncPhaseResult> PullAsync(CancellationToken cancellationToken)
    {
        var deviceId = DeviceIdentity.GetDeviceId();
        var fkCache = new SyncIdTranslationCache();
        var lastPullRowVer = await GetLastPullRowVerAsync(cancellationToken).ConfigureAwait(false);

        var totalPulled = 0;
        var totalConflicts = 0;
        var totalFailed = 0;
        byte[]? highestRowVer = null;

        foreach (var tableName in TableOrder)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (step, tableMaxRowVer) = tableName switch
            {
                "Branch" => await PullBranchesAsync(deviceId, lastPullRowVer, cancellationToken).ConfigureAwait(false),
                "UserAccount" => await PullUserAccountsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Driver" => await PullDriversAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Vehicle" => await PullVehiclesAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "VehicleAssignment" => await PullVehicleAssignmentsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Shipment" => await PullShipmentsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Trip" => await PullTripsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "TripShipment" => await PullTripShipmentsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Dispatch" => await PullDispatchesAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "Maintenance" => await PullMaintenancesAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                "FuelLog" => await PullFuelLogsAsync(deviceId, lastPullRowVer, fkCache, cancellationToken).ConfigureAwait(false),
                _ => (default(SyncPhaseResult), (byte[]?)null)
            };

            totalPulled += step.ProcessedCount;
            totalConflicts += step.ConflictCount;
            totalFailed += step.FailedCount;

            if (tableMaxRowVer is not null && (highestRowVer is null || CompareRowVer(tableMaxRowVer, highestRowVer) > 0))
            {
                highestRowVer = tableMaxRowVer;
            }
        }

        // Only advance the RowVer cursor when all tables pulled without failed rows so missed rows are retried.
        var cursorToStore = totalFailed == 0 ? highestRowVer : null;
        await UpdatePullStateAsync(DateTime.UtcNow, cursorToStore, cancellationToken).ConfigureAwait(false);
        return new SyncPhaseResult(totalPulled, totalConflicts, totalFailed);
    }

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullBranchesAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        CancellationToken ct) =>
        PullTableAsync<Branch>(
            "Branch",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var collision = await FindLocalBranchCollisionAsync(localDb, cloud.BranchCode, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, null, $"Duplicate BranchCode '{cloud.BranchCode}'.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Branch();
                    CopyBranchFields(cloud, localRow);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Branches.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Branch",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () =>
                    {
                        CopyBranchFields(cloud, existingLocal);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullUserAccountsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<UserAccount>(
            "UserAccount",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var (branchResolved, localBranchId) = await fkCache
                    .ResolveLocalOptionalBranchAsync(localDb, cloudDb, cloud.BranchId, token)
                    .ConfigureAwait(false);
                if (!branchResolved)
                {
                    return PullAction.Failed($"Parent cloud BranchId={cloud.BranchId} could not be resolved locally.");
                }

                var collision = await FindLocalUserCollisionAsync(localDb, cloud.Email, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, localBranchId, $"Duplicate Email '{cloud.Email}'.");
                }

                if (existingLocal is null)
                {
                    var localRow = new UserAccount();
                    CopyUserFields(cloud, localRow, localBranchId);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.UserAccounts.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "UserAccount",
                    cloud,
                    existingLocal,
                    localBranchId,
                    applyCloud: () =>
                    {
                        CopyUserFields(cloud, existingLocal, localBranchId);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullDriversAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Driver>(
            "Driver",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localBranchId = await fkCache
                    .ResolveLocalBranchAsync(localDb, cloudDb, cloud.BranchId, token)
                    .ConfigureAwait(false);
                if (!localBranchId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud BranchId={cloud.BranchId} could not be resolved locally.");
                }

                var collision = await FindLocalDriverCollisionAsync(localDb, cloud.LicenseNo, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, localBranchId.Value, $"Duplicate LicenseNo '{cloud.LicenseNo}'.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Driver();
                    CopyDriverFields(cloud, localRow, localBranchId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Drivers.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Driver",
                    cloud,
                    existingLocal,
                    localBranchId.Value,
                    applyCloud: () =>
                    {
                        CopyDriverFields(cloud, existingLocal, localBranchId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullVehiclesAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Vehicle>(
            "Vehicle",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localBranchId = await fkCache
                    .ResolveLocalBranchAsync(localDb, cloudDb, cloud.BranchId, token)
                    .ConfigureAwait(false);
                if (!localBranchId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud BranchId={cloud.BranchId} could not be resolved locally.");
                }

                var collision = await FindLocalVehicleCollisionAsync(localDb, cloud.PlateNo, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, localBranchId.Value, $"Duplicate PlateNo '{cloud.PlateNo}'.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Vehicle();
                    CopyVehicleFields(cloud, localRow, localBranchId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Vehicles.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Vehicle",
                    cloud,
                    existingLocal,
                    localBranchId.Value,
                    applyCloud: () =>
                    {
                        CopyVehicleFields(cloud, existingLocal, localBranchId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullVehicleAssignmentsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<VehicleAssignment>(
            "VehicleAssignment",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localVehicleId = await fkCache
                    .ResolveLocalVehicleAsync(localDb, cloudDb, cloud.VehicleId, token)
                    .ConfigureAwait(false);
                var localDriverId = await fkCache
                    .ResolveLocalDriverAsync(localDb, cloudDb, cloud.DriverId, token)
                    .ConfigureAwait(false);
                if (!localVehicleId.HasValue || !localDriverId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud VehicleId={cloud.VehicleId} or DriverId={cloud.DriverId} missing locally.");
                }

                if (existingLocal is null)
                {
                    var localRow = new VehicleAssignment();
                    CopyVehicleAssignmentFields(cloud, localRow, localVehicleId.Value, localDriverId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.VehicleAssignments.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "VehicleAssignment",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () =>
                    {
                        CopyVehicleAssignmentFields(cloud, existingLocal, localVehicleId.Value, localDriverId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullShipmentsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Shipment>(
            "Shipment",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localBranchId = await fkCache
                    .ResolveLocalBranchAsync(localDb, cloudDb, cloud.BranchId, token)
                    .ConfigureAwait(false);
                if (!localBranchId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud BranchId={cloud.BranchId} could not be resolved locally.");
                }

                var collision = await FindLocalShipmentCollisionAsync(localDb, cloud.ReferenceNo, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, localBranchId.Value, $"Duplicate ReferenceNo '{cloud.ReferenceNo}'.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Shipment();
                    CopyShipmentFields(cloud, localRow, localBranchId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Shipments.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Shipment",
                    cloud,
                    existingLocal,
                    localBranchId.Value,
                    applyCloud: () =>
                    {
                        CopyShipmentFields(cloud, existingLocal, localBranchId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullTripsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Trip>(
            "Trip",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localVehicleId = await fkCache.ResolveLocalVehicleAsync(localDb, cloudDb, cloud.VehicleId, token).ConfigureAwait(false);
                var localDriverId = await fkCache.ResolveLocalDriverAsync(localDb, cloudDb, cloud.DriverId, token).ConfigureAwait(false);
                var localOriginBranchId = await fkCache.ResolveLocalBranchAsync(localDb, cloudDb, cloud.OriginBranchId, token).ConfigureAwait(false);
                var (destResolved, localDestBranchId) = await fkCache.ResolveLocalOptionalBranchAsync(localDb, cloudDb, cloud.DestinationBranchId, token).ConfigureAwait(false);
                var localCreatedById = await fkCache.ResolveLocalUserAsync(localDb, cloudDb, cloud.CreatedByUserId, token).ConfigureAwait(false);

                if (!localVehicleId.HasValue || !localDriverId.HasValue || !localOriginBranchId.HasValue || !destResolved || !localCreatedById.HasValue)
                {
                    return PullAction.Failed($"One or more parent foreign keys for cloud Trip SyncId={cloud.SyncId} could not be resolved locally.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Trip();
                    CopyTripFields(cloud, localRow, localVehicleId.Value, localDriverId.Value, localOriginBranchId.Value, localDestBranchId, localCreatedById.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Trips.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Trip",
                    cloud,
                    existingLocal,
                    localOriginBranchId.Value,
                    applyCloud: () =>
                    {
                        CopyTripFields(cloud, existingLocal, localVehicleId.Value, localDriverId.Value, localOriginBranchId.Value, localDestBranchId, localCreatedById.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullTripShipmentsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<TripShipment>(
            "TripShipment",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localTripId = await fkCache.ResolveLocalTripAsync(localDb, cloudDb, cloud.TripId, token).ConfigureAwait(false);
                var localShipmentId = await fkCache.ResolveLocalShipmentAsync(localDb, cloudDb, cloud.ShipmentId, token).ConfigureAwait(false);
                if (!localTripId.HasValue || !localShipmentId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud TripId={cloud.TripId} or ShipmentId={cloud.ShipmentId} missing locally.");
                }

                var pkCollision = await FindLocalTripShipmentCollisionAsync(localDb, localTripId.Value, localShipmentId.Value, cloud.SyncId, token).ConfigureAwait(false);
                if (pkCollision.HasValue)
                {
                    return PullAction.UniqueCollision(pkCollision.Value, null, "Duplicate TripShipment link.");
                }

                if (existingLocal is null)
                {
                    var localRow = new TripShipment
                    {
                        TripId = localTripId.Value,
                        ShipmentId = localShipmentId.Value
                    };
                    ApplySyncedStamp(localRow, cloud);
                    localDb.TripShipments.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "TripShipment",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () => ApplySyncedStamp(existingLocal, cloud));
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullDispatchesAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Dispatch>(
            "Dispatch",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localTripId = await fkCache.ResolveLocalTripAsync(localDb, cloudDb, cloud.TripId, token).ConfigureAwait(false);
                var localUserId = await fkCache.ResolveLocalUserAsync(localDb, cloudDb, cloud.DispatchedByUserId, token).ConfigureAwait(false);
                if (!localTripId.HasValue || !localUserId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud TripId={cloud.TripId} or UserId={cloud.DispatchedByUserId} missing locally.");
                }

                var collision = await FindLocalDispatchCollisionAsync(localDb, localTripId.Value, cloud.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PullAction.UniqueCollision(collision.Value, null, "Duplicate Dispatch for Trip.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Dispatch();
                    CopyDispatchFields(cloud, localRow, localTripId.Value, localUserId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Dispatches.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Dispatch",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () =>
                    {
                        CopyDispatchFields(cloud, existingLocal, localTripId.Value, localUserId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullMaintenancesAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<Maintenance>(
            "Maintenance",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localVehicleId = await fkCache.ResolveLocalVehicleAsync(localDb, cloudDb, cloud.VehicleId, token).ConfigureAwait(false);
                var localUserId = await fkCache.ResolveLocalUserAsync(localDb, cloudDb, cloud.ScheduledByUserId, token).ConfigureAwait(false);
                if (!localVehicleId.HasValue || !localUserId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud VehicleId={cloud.VehicleId} or UserId={cloud.ScheduledByUserId} missing locally.");
                }

                if (existingLocal is null)
                {
                    var localRow = new Maintenance();
                    CopyMaintenanceFields(cloud, localRow, localVehicleId.Value, localUserId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.Maintenances.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "Maintenance",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () =>
                    {
                        CopyMaintenanceFields(cloud, existingLocal, localVehicleId.Value, localUserId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullFuelLogsAsync(
        Guid deviceId,
        byte[]? lastPullRowVer,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PullTableAsync<FuelLog>(
            "FuelLog",
            deviceId,
            lastPullRowVer,
            async (localDb, cloudDb, cloud, existingLocal, token) =>
            {
                var localVehicleId = await fkCache.ResolveLocalVehicleAsync(localDb, cloudDb, cloud.VehicleId, token).ConfigureAwait(false);
                var (tripResolved, localTripId) = await fkCache.ResolveLocalOptionalTripAsync(localDb, cloudDb, cloud.TripId, token).ConfigureAwait(false);
                var localUserId = await fkCache.ResolveLocalUserAsync(localDb, cloudDb, cloud.RecordedByUserId, token).ConfigureAwait(false);

                if (!localVehicleId.HasValue || !tripResolved || !localUserId.HasValue)
                {
                    return PullAction.Failed($"Parent cloud VehicleId={cloud.VehicleId}, TripId={cloud.TripId}, or UserId={cloud.RecordedByUserId} missing locally.");
                }

                if (existingLocal is null)
                {
                    var localRow = new FuelLog();
                    CopyFuelLogFields(cloud, localRow, localVehicleId.Value, localTripId, localUserId.Value);
                    ApplySyncedStamp(localRow, cloud);
                    localDb.FuelLogs.Add(localRow);
                    return PullAction.Inserted();
                }

                return ResolvePullConflict(
                    "FuelLog",
                    cloud,
                    existingLocal,
                    branchId: null,
                    applyCloud: () =>
                    {
                        CopyFuelLogFields(cloud, existingLocal, localVehicleId.Value, localTripId, localUserId.Value);
                        ApplySyncedStamp(existingLocal, cloud);
                    });
            },
            ct);

    private static PullAction ResolvePullConflict(
        string tableName,
        ISyncableEntity cloud,
        ISyncableEntity existingLocal,
        int? branchId,
        Action applyCloud)
    {
        if (IsCloudNewer(existingLocal, cloud))
        {
            var wasPendingLocal = existingLocal.SyncStatus == (byte)SyncStatus.Pending;
            var discardedLocalJson = wasPendingLocal ? SerializeSafeSnapshot(tableName, existingLocal) : null;
            applyCloud();
            return wasPendingLocal
                ? PullAction.UpdatedWithConflict(existingLocal.SyncId, branchId, discardedLocalJson!)
                : PullAction.Updated();
        }

        if (IsLocalNewer(existingLocal, cloud))
        {
            if (existingLocal.SyncStatus != (byte)SyncStatus.Failed)
            {
                existingLocal.SyncStatus = (byte)SyncStatus.Pending;
            }
            return PullAction.LostToLocal(existingLocal.SyncId, branchId);
        }

        if (existingLocal.SyncStatus == (byte)SyncStatus.Pending)
        {
            existingLocal.SyncStatus = (byte)SyncStatus.Synced;
        }
        return PullAction.NoOpMatch();
    }

    private static async Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullTableAsync<TEntity>(
        string tableName,
        Guid deviceId,
        byte[]? lastPullRowVer,
        Func<FleetLinkDbContext, FleetLinkDbContext, TEntity, TEntity?, CancellationToken, Task<PullAction>> applyRowAsync,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        await using var cloudDb = DbContextFactory.CreateCloud();
        var sql = GetPullSql(tableName, hasCursor: lastPullRowVer is { Length: 8 });
        var cloudQuery = lastPullRowVer is { Length: 8 }
            ? cloudDb.Set<TEntity>().FromSqlRaw(sql, lastPullRowVer)
            : cloudDb.Set<TEntity>().FromSqlRaw(sql);

        var cloudRows = await cloudQuery
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (cloudRows.Count == 0)
        {
            return (new SyncPhaseResult(0, 0, 0), null);
        }

        byte[]? maxRowVer = null;
        foreach (var row in cloudRows)
        {
            if (row.RowVer is { Length: 8 } rv && (maxRowVer is null || CompareRowVer(rv, maxRowVer) > 0))
            {
                maxRowVer = rv;
            }
        }

        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var pulled = 0;
        var conflicts = 0;
        var failed = 0;

        await using var localTx = await localDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var utcNow = DateTime.UtcNow;
            var seenSyncIds = new HashSet<Guid>();
            var rowOutcomes = new List<(TEntity CloudRow, TEntity? ExistingLocal, PullAction Action)>(cloudRows.Count);

            foreach (var cloudRow in cloudRows)
            {
                ct.ThrowIfCancellationRequested();

                TEntity? existingLocal = null;
                if (seenSyncIds.Add(cloudRow.SyncId))
                {
                    existingLocal = await localDb.Set<TEntity>()
                        .IgnoreQueryFilters()
                        .SingleOrDefaultAsync(e => e.SyncId == cloudRow.SyncId, ct)
                        .ConfigureAwait(false);
                }
                else
                {
                    existingLocal = localDb.Set<TEntity>().Local.FirstOrDefault(e => e.SyncId == cloudRow.SyncId);
                }

                var action = await applyRowAsync(localDb, cloudDb, cloudRow, existingLocal, ct).ConfigureAwait(false);
                rowOutcomes.Add((cloudRow, existingLocal, action));
            }

            foreach (var (cloudRow, existingLocal, action) in rowOutcomes)
            {
                RecordPullOutcome(localDb, tableName, deviceId, utcNow, cloudRow, existingLocal, action, ref pulled, ref conflicts, ref failed);
            }

            await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
            await localTx.CommitAsync(ct).ConfigureAwait(false);
            return (new SyncPhaseResult(pulled, conflicts, failed), maxRowVer);
        }
        catch (OperationCanceledException)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            throw;
        }
        catch (DbUpdateException dbEx) when (IsUniqueConstraintViolation(dbEx))
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            return await PullTablePerRowAsync(tableName, deviceId, cloudRows, maxRowVer, applyRowAsync, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            if (IsCloudAbortFailure(ex))
            {
                throw;
            }
            await RecordPullFailureAsync(tableName, deviceId, cloudRows, ex.Message, ct).ConfigureAwait(false);
            return (new SyncPhaseResult(0, 0, cloudRows.Count), null);
        }
    }

    private static async Task<(SyncPhaseResult Result, byte[]? MaxRowVer)> PullTablePerRowAsync<TEntity>(
        string tableName,
        Guid deviceId,
        IReadOnlyList<TEntity> cloudRows,
        byte[]? maxRowVer,
        Func<FleetLinkDbContext, FleetLinkDbContext, TEntity, TEntity?, CancellationToken, Task<PullAction>> applyRowAsync,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        await using var cloudDb = DbContextFactory.CreateCloud();
        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var pulled = 0;
        var conflicts = 0;
        var failed = 0;

        await using var localTx = await localDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var utcNow = DateTime.UtcNow;
            foreach (var cloudRow in cloudRows)
            {
                ct.ThrowIfCancellationRequested();

                var existingLocal = await localDb.Set<TEntity>()
                    .IgnoreQueryFilters()
                    .SingleOrDefaultAsync(e => e.SyncId == cloudRow.SyncId, ct)
                    .ConfigureAwait(false);

                await localTx.CreateSavepointAsync("sync_pull_row", ct).ConfigureAwait(false);
                var action = await applyRowAsync(localDb, cloudDb, cloudRow, existingLocal, ct).ConfigureAwait(false);

                try
                {
                    await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
                    RecordPullOutcome(localDb, tableName, deviceId, utcNow, cloudRow, existingLocal, action, ref pulled, ref conflicts, ref failed);
                    await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
                }
                catch (DbUpdateException dbEx) when (IsUniqueConstraintViolation(dbEx))
                {
                    await localTx.RollbackToSavepointAsync("sync_pull_row", ct).ConfigureAwait(false);
                    DetachPendingEntityChanges(localDb, cloudRow.SyncId);

                    var existingSyncId = await FindTargetUniqueCollisionAsync(localDb, cloudRow, ct).ConfigureAwait(false);
                    var collisionAction = PullAction.UniqueCollision(existingSyncId ?? Guid.Empty, null, TruncateError(dbEx.InnerException?.Message ?? dbEx.Message) ?? "Unique key collision.");
                    if (existingLocal is not null)
                    {
                        var trackedLocal = await localDb.Set<TEntity>().IgnoreQueryFilters().SingleOrDefaultAsync(e => e.SyncId == cloudRow.SyncId, ct).ConfigureAwait(false);
                        if (trackedLocal is not null)
                        {
                            trackedLocal.SyncStatus = (byte)SyncStatus.Failed;
                        }
                    }

                    RecordPullOutcome(localDb, tableName, deviceId, utcNow, cloudRow, existingLocal, collisionAction, ref pulled, ref conflicts, ref failed);
                    await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
                }
            }

            await localTx.CommitAsync(ct).ConfigureAwait(false);
            return (new SyncPhaseResult(pulled, conflicts, failed), maxRowVer);
        }
        catch (OperationCanceledException)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            if (IsCloudAbortFailure(ex))
            {
                throw;
            }
            await RecordPullFailureAsync(tableName, deviceId, cloudRows, ex.Message, ct).ConfigureAwait(false);
            return (new SyncPhaseResult(0, 0, cloudRows.Count), null);
        }
    }

    private static bool IsCloudAbortFailure(Exception ex)
    {
        var kind = CloudFailureClassifier.Classify(ex);
        return CloudFailureClassifier.IsBlockedFailure(kind) || CloudFailureClassifier.IsRetryableFailure(kind);
    }

    private static void RecordPullOutcome<TEntity>(
        FleetLinkDbContext localDb,
        string tableName,
        Guid deviceId,
        DateTime utcNow,
        TEntity cloudRow,
        TEntity? existingLocal,
        PullAction action,
        ref int pulled,
        ref int conflicts,
        ref int failed)
        where TEntity : class, ISyncableEntity
    {
        switch (action.Kind)
        {
            case PullActionKind.Insert:
            case PullActionKind.Update:
                pulled++;
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    Operation = (byte)(cloudRow.IsDeleted
                        ? SyncOperation.PullDelete
                        : action.Kind == PullActionKind.Insert
                            ? SyncOperation.PullInsert
                            : SyncOperation.PullUpdate),
                    Status = (byte)SyncLogStatus.Succeeded,
                    BaseLastModified = EnsureUtc(cloudRow.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow
                });
                break;

            case PullActionKind.UpdatedWithConflict:
                pulled++;
                conflicts++;
                localDb.SyncConflicts.Add(new SyncConflict
                {
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    ExistingSyncId = action.ExistingSyncId,
                    ConflictType = "LastWriteWins",
                    IncomingJson = action.DiscardedJson ?? SerializeSafeSnapshot(tableName, cloudRow),
                    BranchId = action.BranchId,
                    DeviceId = deviceId,
                    CreatedAtUtc = utcNow,
                    Status = (byte)SyncConflictStatus.Resolved,
                    Resolution = (byte)SyncConflictResolution.CloudWon,
                    ResolvedAtUtc = utcNow,
                    Note = "Cloud record had a newer LastModified UTC timestamp; discarded pending local version."
                });
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    Operation = (byte)(cloudRow.IsDeleted ? SyncOperation.PullDelete : SyncOperation.PullUpdate),
                    Status = (byte)SyncLogStatus.Conflict,
                    BaseLastModified = EnsureUtc(cloudRow.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow,
                    ErrorMessage = "Cloud record won Last-Write-Wins conflict."
                });
                break;

            case PullActionKind.LostToLocal:
                conflicts++;
                localDb.SyncConflicts.Add(new SyncConflict
                {
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    ExistingSyncId = action.ExistingSyncId,
                    ConflictType = "LastWriteWins",
                    IncomingJson = SerializeSafeSnapshot(tableName, cloudRow),
                    BranchId = action.BranchId,
                    DeviceId = deviceId,
                    CreatedAtUtc = utcNow,
                    Status = (byte)SyncConflictStatus.Resolved,
                    Resolution = (byte)SyncConflictResolution.LocalWon,
                    ResolvedAtUtc = utcNow,
                    Note = "Local record had a newer LastModified UTC timestamp."
                });
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    Operation = (byte)(cloudRow.IsDeleted ? SyncOperation.PullDelete : SyncOperation.PullUpdate),
                    Status = (byte)SyncLogStatus.Conflict,
                    BaseLastModified = EnsureUtc(cloudRow.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow,
                    ErrorMessage = "Local record won Last-Write-Wins conflict."
                });
                break;

            case PullActionKind.NoOpMatch:
                break;

            case PullActionKind.UniqueCollision:
                if (existingLocal is not null)
                {
                    existingLocal.SyncStatus = (byte)SyncStatus.Failed;
                }
                conflicts++;
                failed++;
                localDb.SyncConflicts.Add(new SyncConflict
                {
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    ExistingSyncId = action.ExistingSyncId,
                    ConflictType = "UniqueKeyCollision",
                    IncomingJson = SerializeSafeSnapshot(tableName, cloudRow),
                    BranchId = action.BranchId,
                    DeviceId = deviceId,
                    CreatedAtUtc = utcNow,
                    Status = (byte)SyncConflictStatus.Open,
                    Note = action.Message
                });
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    Operation = (byte)(cloudRow.IsDeleted ? SyncOperation.PullDelete : SyncOperation.PullUpdate),
                    Status = (byte)SyncLogStatus.Conflict,
                    BaseLastModified = EnsureUtc(cloudRow.LastModified),
                    CreatedAtUtc = utcNow,
                    ErrorMessage = TruncateError(action.Message)
                });
                break;

            case PullActionKind.Failed:
                failed++;
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = cloudRow.SyncId,
                    Operation = (byte)(cloudRow.IsDeleted ? SyncOperation.PullDelete : SyncOperation.PullUpdate),
                    Status = (byte)SyncLogStatus.Failed,
                    BaseLastModified = EnsureUtc(cloudRow.LastModified),
                    CreatedAtUtc = utcNow,
                    ErrorMessage = TruncateError(action.Message)
                });
                break;
        }
    }

    private static async Task RecordPullFailureAsync<TEntity>(
        string tableName,
        Guid deviceId,
        IReadOnlyCollection<TEntity> cloudRows,
        string errorMessage,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        if (cloudRows.Count == 0)
        {
            return;
        }

        await using var errDb = DbContextFactory.CreateLocal();
        errDb.SuppressSyncTracking = true;

        var utcNow = DateTime.UtcNow;
        var truncated = TruncateError(errorMessage);
        foreach (var row in cloudRows)
        {
            errDb.SyncLogs.Add(new SyncLog
            {
                DeviceId = deviceId,
                TableName = tableName,
                RecordSyncId = row.SyncId,
                Operation = (byte)(row.IsDeleted ? SyncOperation.PullDelete : SyncOperation.PullUpdate),
                Status = (byte)SyncLogStatus.Failed,
                BaseLastModified = EnsureUtc(row.LastModified),
                CreatedAtUtc = utcNow,
                ErrorMessage = truncated
            });
        }

        await errDb.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static async Task<byte[]?> GetLastPullRowVerAsync(CancellationToken ct)
    {
        await using var localDb = DbContextFactory.CreateLocal();
        return await localDb.SyncStates
            .AsNoTracking()
            .Where(s => s.StateId == 1)
            .Select(s => s.LastPullRowVer)
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task UpdatePullStateAsync(DateTime utcNow, byte[]? highestRowVer, CancellationToken ct)
    {
        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var state = await localDb.SyncStates
            .SingleOrDefaultAsync(s => s.StateId == 1, ct)
            .ConfigureAwait(false);

        if (state is null)
        {
            localDb.SyncStates.Add(new SyncState
            {
                StateId = 1,
                LastPullUtc = utcNow,
                LastPullRowVer = highestRowVer
            });
        }
        else
        {
            state.LastPullUtc = utcNow;
            if (highestRowVer is not null)
            {
                state.LastPullRowVer = highestRowVer;
            }
        }

        await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static string GetPullSql(string tableName, bool hasCursor) => (tableName, hasCursor) switch
    {
        ("Branch", true) => "SELECT * FROM dbo.[Branch] WHERE RowVer > {0} ORDER BY RowVer",
        ("Branch", false) => "SELECT * FROM dbo.[Branch] ORDER BY RowVer",
        ("UserAccount", true) => "SELECT * FROM dbo.[UserAccount] WHERE RowVer > {0} ORDER BY RowVer",
        ("UserAccount", false) => "SELECT * FROM dbo.[UserAccount] ORDER BY RowVer",
        ("Driver", true) => "SELECT * FROM dbo.[Driver] WHERE RowVer > {0} ORDER BY RowVer",
        ("Driver", false) => "SELECT * FROM dbo.[Driver] ORDER BY RowVer",
        ("Vehicle", true) => "SELECT * FROM dbo.[Vehicle] WHERE RowVer > {0} ORDER BY RowVer",
        ("Vehicle", false) => "SELECT * FROM dbo.[Vehicle] ORDER BY RowVer",
        ("VehicleAssignment", true) => "SELECT * FROM dbo.[VehicleAssignment] WHERE RowVer > {0} ORDER BY RowVer",
        ("VehicleAssignment", false) => "SELECT * FROM dbo.[VehicleAssignment] ORDER BY RowVer",
        ("Shipment", true) => "SELECT * FROM dbo.[Shipment] WHERE RowVer > {0} ORDER BY RowVer",
        ("Shipment", false) => "SELECT * FROM dbo.[Shipment] ORDER BY RowVer",
        ("Trip", true) => "SELECT * FROM dbo.[Trip] WHERE RowVer > {0} ORDER BY RowVer",
        ("Trip", false) => "SELECT * FROM dbo.[Trip] ORDER BY RowVer",
        ("TripShipment", true) => "SELECT * FROM dbo.[TripShipment] WHERE RowVer > {0} ORDER BY RowVer",
        ("TripShipment", false) => "SELECT * FROM dbo.[TripShipment] ORDER BY RowVer",
        ("Dispatch", true) => "SELECT * FROM dbo.[Dispatch] WHERE RowVer > {0} ORDER BY RowVer",
        ("Dispatch", false) => "SELECT * FROM dbo.[Dispatch] ORDER BY RowVer",
        ("Maintenance", true) => "SELECT * FROM dbo.[Maintenance] WHERE RowVer > {0} ORDER BY RowVer",
        ("Maintenance", false) => "SELECT * FROM dbo.[Maintenance] ORDER BY RowVer",
        ("FuelLog", true) => "SELECT * FROM dbo.[FuelLog] WHERE RowVer > {0} ORDER BY RowVer",
        ("FuelLog", false) => "SELECT * FROM dbo.[FuelLog] ORDER BY RowVer",
        _ => throw new ArgumentOutOfRangeException(nameof(tableName), tableName, "Unknown sync table.")
    };

    private static int CompareRowVer(byte[] left, byte[] right)
    {
        var a = BinaryPrimitives.ReadUInt64BigEndian(left);
        var b = BinaryPrimitives.ReadUInt64BigEndian(right);
        return a.CompareTo(b);
    }

    private static Task<SyncPhaseResult> PushBranchesAsync(Guid deviceId, CancellationToken ct) =>
        PushTableAsync<Branch>(
            "Branch",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var collision = await FindLocalBranchCollisionAsync(cloudDb, local.BranchCode, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, null, $"Duplicate BranchCode '{local.BranchCode}'.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Branch();
                    CopyBranchFields(local, cloudRow);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Branches.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyBranchFields(local, existingCloud);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushUserAccountsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<UserAccount>(
            "UserAccount",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var (branchResolved, cloudBranchId) = await fkCache
                    .ResolveOptionalBranchAsync(localDb, cloudDb, local.BranchId, token)
                    .ConfigureAwait(false);
                if (!branchResolved)
                {
                    return PushAction.Failed($"Parent BranchId={local.BranchId} could not be resolved on cloud.");
                }

                var collision = await FindLocalUserCollisionAsync(cloudDb, local.Email, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, local.BranchId, $"Duplicate Email '{local.Email}'.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new UserAccount();
                    CopyUserFields(local, cloudRow, cloudBranchId);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.UserAccounts.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyUserFields(local, existingCloud, cloudBranchId);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, local.BranchId)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushDriversAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Driver>(
            "Driver",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudBranchId = await fkCache
                    .ResolveBranchAsync(localDb, cloudDb, local.BranchId, token)
                    .ConfigureAwait(false);
                if (!cloudBranchId.HasValue)
                {
                    return PushAction.Failed($"Parent BranchId={local.BranchId} could not be resolved on cloud.");
                }

                var collision = await FindLocalDriverCollisionAsync(cloudDb, local.LicenseNo, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, local.BranchId, $"Duplicate LicenseNo '{local.LicenseNo}'.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Driver();
                    CopyDriverFields(local, cloudRow, cloudBranchId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Drivers.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyDriverFields(local, existingCloud, cloudBranchId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, local.BranchId)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushVehiclesAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Vehicle>(
            "Vehicle",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudBranchId = await fkCache
                    .ResolveBranchAsync(localDb, cloudDb, local.BranchId, token)
                    .ConfigureAwait(false);
                if (!cloudBranchId.HasValue)
                {
                    return PushAction.Failed($"Parent BranchId={local.BranchId} could not be resolved on cloud.");
                }

                var collision = await FindLocalVehicleCollisionAsync(cloudDb, local.PlateNo, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, local.BranchId, $"Duplicate PlateNo '{local.PlateNo}'.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Vehicle();
                    CopyVehicleFields(local, cloudRow, cloudBranchId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Vehicles.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyVehicleFields(local, existingCloud, cloudBranchId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, local.BranchId)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushVehicleAssignmentsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<VehicleAssignment>(
            "VehicleAssignment",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudVehicleId = await fkCache
                    .ResolveVehicleAsync(localDb, cloudDb, local.VehicleId, token)
                    .ConfigureAwait(false);
                var cloudDriverId = await fkCache
                    .ResolveDriverAsync(localDb, cloudDb, local.DriverId, token)
                    .ConfigureAwait(false);
                if (!cloudVehicleId.HasValue || !cloudDriverId.HasValue)
                {
                    return PushAction.Failed($"Parent VehicleId={local.VehicleId} or DriverId={local.DriverId} missing on cloud.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new VehicleAssignment();
                    CopyVehicleAssignmentFields(local, cloudRow, cloudVehicleId.Value, cloudDriverId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.VehicleAssignments.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyVehicleAssignmentFields(local, existingCloud, cloudVehicleId.Value, cloudDriverId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushShipmentsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Shipment>(
            "Shipment",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudBranchId = await fkCache
                    .ResolveBranchAsync(localDb, cloudDb, local.BranchId, token)
                    .ConfigureAwait(false);
                if (!cloudBranchId.HasValue)
                {
                    return PushAction.Failed($"Parent BranchId={local.BranchId} could not be resolved on cloud.");
                }

                var collision = await FindLocalShipmentCollisionAsync(cloudDb, local.ReferenceNo, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, local.BranchId, $"Duplicate ReferenceNo '{local.ReferenceNo}'.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Shipment();
                    CopyShipmentFields(local, cloudRow, cloudBranchId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Shipments.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyShipmentFields(local, existingCloud, cloudBranchId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, local.BranchId)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushTripsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Trip>(
            "Trip",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudVehicleId = await fkCache.ResolveVehicleAsync(localDb, cloudDb, local.VehicleId, token).ConfigureAwait(false);
                var cloudDriverId = await fkCache.ResolveDriverAsync(localDb, cloudDb, local.DriverId, token).ConfigureAwait(false);
                var cloudOriginBranchId = await fkCache.ResolveBranchAsync(localDb, cloudDb, local.OriginBranchId, token).ConfigureAwait(false);
                var (destResolved, cloudDestBranchId) = await fkCache.ResolveOptionalBranchAsync(localDb, cloudDb, local.DestinationBranchId, token).ConfigureAwait(false);
                var cloudCreatedById = await fkCache.ResolveUserAsync(localDb, cloudDb, local.CreatedByUserId, token).ConfigureAwait(false);

                if (!cloudVehicleId.HasValue || !cloudDriverId.HasValue || !cloudOriginBranchId.HasValue || !destResolved || !cloudCreatedById.HasValue)
                {
                    return PushAction.Failed($"One or more parent foreign keys for Trip SyncId={local.SyncId} could not be resolved on cloud.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Trip();
                    CopyTripFields(local, cloudRow, cloudVehicleId.Value, cloudDriverId.Value, cloudOriginBranchId.Value, cloudDestBranchId, cloudCreatedById.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Trips.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyTripFields(local, existingCloud, cloudVehicleId.Value, cloudDriverId.Value, cloudOriginBranchId.Value, cloudDestBranchId, cloudCreatedById.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, local.OriginBranchId)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushTripShipmentsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<TripShipment>(
            "TripShipment",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudTripId = await fkCache.ResolveTripAsync(localDb, cloudDb, local.TripId, token).ConfigureAwait(false);
                var cloudShipmentId = await fkCache.ResolveShipmentAsync(localDb, cloudDb, local.ShipmentId, token).ConfigureAwait(false);
                if (!cloudTripId.HasValue || !cloudShipmentId.HasValue)
                {
                    return PushAction.Failed($"Parent TripId={local.TripId} or ShipmentId={local.ShipmentId} missing on cloud.");
                }

                var pkCollision = await FindLocalTripShipmentCollisionAsync(cloudDb, cloudTripId.Value, cloudShipmentId.Value, local.SyncId, token).ConfigureAwait(false);
                if (pkCollision.HasValue)
                {
                    return PushAction.UniqueCollision(pkCollision.Value, null, "Duplicate TripShipment link.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new TripShipment
                    {
                        TripId = cloudTripId.Value,
                        ShipmentId = cloudShipmentId.Value
                    };
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.TripShipments.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushDispatchesAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Dispatch>(
            "Dispatch",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudTripId = await fkCache.ResolveTripAsync(localDb, cloudDb, local.TripId, token).ConfigureAwait(false);
                var cloudUserId = await fkCache.ResolveUserAsync(localDb, cloudDb, local.DispatchedByUserId, token).ConfigureAwait(false);
                if (!cloudTripId.HasValue || !cloudUserId.HasValue)
                {
                    return PushAction.Failed($"Parent TripId={local.TripId} or UserId={local.DispatchedByUserId} missing on cloud.");
                }

                var collision = await FindLocalDispatchCollisionAsync(cloudDb, cloudTripId.Value, local.SyncId, token).ConfigureAwait(false);
                if (collision.HasValue)
                {
                    return PushAction.UniqueCollision(collision.Value, null, "Duplicate Dispatch for Trip.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Dispatch();
                    CopyDispatchFields(local, cloudRow, cloudTripId.Value, cloudUserId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Dispatches.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyDispatchFields(local, existingCloud, cloudTripId.Value, cloudUserId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushMaintenancesAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<Maintenance>(
            "Maintenance",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudVehicleId = await fkCache.ResolveVehicleAsync(localDb, cloudDb, local.VehicleId, token).ConfigureAwait(false);
                var cloudUserId = await fkCache.ResolveUserAsync(localDb, cloudDb, local.ScheduledByUserId, token).ConfigureAwait(false);
                if (!cloudVehicleId.HasValue || !cloudUserId.HasValue)
                {
                    return PushAction.Failed($"Parent VehicleId={local.VehicleId} or UserId={local.ScheduledByUserId} missing on cloud.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new Maintenance();
                    CopyMaintenanceFields(local, cloudRow, cloudVehicleId.Value, cloudUserId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.Maintenances.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyMaintenanceFields(local, existingCloud, cloudVehicleId.Value, cloudUserId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static Task<SyncPhaseResult> PushFuelLogsAsync(
        Guid deviceId,
        SyncIdTranslationCache fkCache,
        CancellationToken ct) =>
        PushTableAsync<FuelLog>(
            "FuelLog",
            deviceId,
            async (localDb, cloudDb, local, existingCloud, token) =>
            {
                var cloudVehicleId = await fkCache.ResolveVehicleAsync(localDb, cloudDb, local.VehicleId, token).ConfigureAwait(false);
                var (tripResolved, cloudTripId) = await fkCache.ResolveOptionalTripAsync(localDb, cloudDb, local.TripId, token).ConfigureAwait(false);
                var cloudUserId = await fkCache.ResolveUserAsync(localDb, cloudDb, local.RecordedByUserId, token).ConfigureAwait(false);

                if (!cloudVehicleId.HasValue || !tripResolved || !cloudUserId.HasValue)
                {
                    return PushAction.Failed($"Parent VehicleId={local.VehicleId}, TripId={local.TripId}, or UserId={local.RecordedByUserId} missing on cloud.");
                }

                if (existingCloud is null)
                {
                    var cloudRow = new FuelLog();
                    CopyFuelLogFields(local, cloudRow, cloudVehicleId.Value, cloudTripId, cloudUserId.Value);
                    ApplySyncedStamp(cloudRow, local);
                    cloudDb.FuelLogs.Add(cloudRow);
                    return PushAction.Inserted();
                }

                if (IsLocalNewer(local, existingCloud))
                {
                    CopyFuelLogFields(local, existingCloud, cloudVehicleId.Value, cloudTripId, cloudUserId.Value);
                    ApplySyncedStamp(existingCloud, local);
                    return PushAction.Updated();
                }

                return IsCloudNewer(local, existingCloud)
                    ? PushAction.LostToCloud(existingCloud.SyncId, null)
                    : PushAction.NoOpMatch();
            },
            ct);

    private static async Task<SyncPhaseResult> PushTableAsync<TEntity>(
        string tableName,
        Guid deviceId,
        Func<FleetLinkDbContext, FleetLinkDbContext, TEntity, TEntity?, CancellationToken, Task<PushAction>> applyRowAsync,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var pendingRows = await localDb.Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(e => e.SyncStatus == (byte)SyncStatus.Pending)
            .OrderBy(e => e.LastModified)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (pendingRows.Count == 0)
        {
            return new SyncPhaseResult(0, 0, 0);
        }

        await using var cloudDb = DbContextFactory.CreateCloud();
        cloudDb.SuppressSyncTracking = true;

        var pushed = 0;
        var conflicts = 0;
        var failed = 0;
        List<(TEntity Row, PushAction Action)> rowOutcomes;

        try
        {
            var strategy = cloudDb.Database.CreateExecutionStrategy();
            rowOutcomes = await strategy.ExecuteAsync(async () =>
            {
                cloudDb.ChangeTracker.Clear();
                var pendingSyncIds = new HashSet<Guid>();
                var outcomes = new List<(TEntity Row, PushAction Action)>(pendingRows.Count);

                await using var cloudTx = await cloudDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
                try
                {
                    foreach (var localRow in pendingRows)
                    {
                        ct.ThrowIfCancellationRequested();

                        TEntity? existingCloud = null;
                        if (pendingSyncIds.Add(localRow.SyncId))
                        {
                            existingCloud = await cloudDb.Set<TEntity>()
                                .IgnoreQueryFilters()
                                .SingleOrDefaultAsync(e => e.SyncId == localRow.SyncId, ct)
                                .ConfigureAwait(false);
                        }
                        else
                        {
                            existingCloud = cloudDb.Set<TEntity>().Local.FirstOrDefault(e => e.SyncId == localRow.SyncId);
                        }

                        var action = await applyRowAsync(localDb, cloudDb, localRow, existingCloud, ct).ConfigureAwait(false);
                        outcomes.Add((localRow, action));
                    }

                    if (outcomes.Any(x => x.Action.Kind is PushActionKind.Insert or PushActionKind.Update))
                    {
                        await cloudDb.SaveChangesAsync(ct).ConfigureAwait(false);
                    }

                    await cloudTx.CommitAsync(ct).ConfigureAwait(false);
                    return outcomes;
                }
                catch
                {
                    await SafeRollbackAsync(cloudTx).ConfigureAwait(false);
                    throw;
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbUpdateException dbEx) when (IsUniqueConstraintViolation(dbEx))
        {
            return await PushTablePerRowAsync(tableName, deviceId, applyRowAsync, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (IsCloudAbortFailure(ex))
            {
                throw;
            }
            await RecordTableFailureAsync<TEntity>(tableName, deviceId, pendingRows.Select(r => r.SyncId).ToList(), ex.Message, ct).ConfigureAwait(false);
            return new SyncPhaseResult(0, 0, pendingRows.Count);
        }

        await using var localTx = await localDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var utcNow = DateTime.UtcNow;
            foreach (var (row, action) in rowOutcomes)
            {
                RecordPushOutcome(localDb, tableName, deviceId, utcNow, row, action, ref pushed, ref conflicts, ref failed);
            }

            await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
            await localTx.CommitAsync(ct).ConfigureAwait(false);
            return new SyncPhaseResult(pushed, conflicts, failed);
        }
        catch (OperationCanceledException)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            await RecordTableFailureAsync<TEntity>(tableName, deviceId, pendingRows.Select(r => r.SyncId).ToList(), ex.Message, ct).ConfigureAwait(false);
            return new SyncPhaseResult(0, 0, pendingRows.Count);
        }
    }

    private static async Task<SyncPhaseResult> PushTablePerRowAsync<TEntity>(
        string tableName,
        Guid deviceId,
        Func<FleetLinkDbContext, FleetLinkDbContext, TEntity, TEntity?, CancellationToken, Task<PushAction>> applyRowAsync,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var pendingRows = await localDb.Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(e => e.SyncStatus == (byte)SyncStatus.Pending)
            .OrderBy(e => e.LastModified)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (pendingRows.Count == 0)
        {
            return new SyncPhaseResult(0, 0, 0);
        }

        await using var cloudDb = DbContextFactory.CreateCloud();
        cloudDb.SuppressSyncTracking = true;

        var pushed = 0;
        var conflicts = 0;
        var failed = 0;
        List<(TEntity Row, PushAction Action)> rowOutcomes;

        try
        {
            var strategy = cloudDb.Database.CreateExecutionStrategy();
            rowOutcomes = await strategy.ExecuteAsync(async () =>
            {
                cloudDb.ChangeTracker.Clear();
                var outcomes = new List<(TEntity Row, PushAction Action)>(pendingRows.Count);

                await using var cloudTx = await cloudDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
                try
                {
                    foreach (var localRow in pendingRows)
                    {
                        ct.ThrowIfCancellationRequested();

                        var existingCloud = await cloudDb.Set<TEntity>()
                            .IgnoreQueryFilters()
                            .SingleOrDefaultAsync(e => e.SyncId == localRow.SyncId, ct)
                            .ConfigureAwait(false);

                        await cloudTx.CreateSavepointAsync("sync_push_row", ct).ConfigureAwait(false);
                        var action = await applyRowAsync(localDb, cloudDb, localRow, existingCloud, ct).ConfigureAwait(false);

                        try
                        {
                            if (action.Kind is PushActionKind.Insert or PushActionKind.Update)
                            {
                                await cloudDb.SaveChangesAsync(ct).ConfigureAwait(false);
                            }
                        }
                        catch (DbUpdateException dbEx) when (IsUniqueConstraintViolation(dbEx))
                        {
                            await cloudTx.RollbackToSavepointAsync("sync_push_row", ct).ConfigureAwait(false);
                            DetachPendingEntityChanges(cloudDb, localRow.SyncId);

                            var existingSyncId = await FindTargetUniqueCollisionAsync(cloudDb, localRow, ct).ConfigureAwait(false);
                            action = PushAction.UniqueCollision(
                                existingSyncId ?? Guid.Empty,
                                null,
                                TruncateError(dbEx.InnerException?.Message ?? dbEx.Message) ?? "Unique key collision.");
                        }

                        outcomes.Add((localRow, action));
                    }

                    await cloudTx.CommitAsync(ct).ConfigureAwait(false);
                    return outcomes;
                }
                catch
                {
                    await SafeRollbackAsync(cloudTx).ConfigureAwait(false);
                    throw;
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (IsCloudAbortFailure(ex))
            {
                throw;
            }
            await RecordTableFailureAsync<TEntity>(tableName, deviceId, pendingRows.Select(r => r.SyncId).ToList(), ex.Message, ct).ConfigureAwait(false);
            return new SyncPhaseResult(0, 0, pendingRows.Count);
        }

        await using var localTx = await localDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            var utcNow = DateTime.UtcNow;
            foreach (var (row, action) in rowOutcomes)
            {
                RecordPushOutcome(localDb, tableName, deviceId, utcNow, row, action, ref pushed, ref conflicts, ref failed);
            }

            await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
            await localTx.CommitAsync(ct).ConfigureAwait(false);
            return new SyncPhaseResult(pushed, conflicts, failed);
        }
        catch (OperationCanceledException)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            await SafeRollbackAsync(localTx).ConfigureAwait(false);
            await RecordTableFailureAsync<TEntity>(tableName, deviceId, pendingRows.Select(r => r.SyncId).ToList(), ex.Message, ct).ConfigureAwait(false);
            return new SyncPhaseResult(0, 0, pendingRows.Count);
        }
    }

    private static void RecordPushOutcome<TEntity>(
        FleetLinkDbContext localDb,
        string tableName,
        Guid deviceId,
        DateTime utcNow,
        TEntity row,
        PushAction action,
        ref int pushed,
        ref int conflicts,
        ref int failed)
        where TEntity : class, ISyncableEntity
    {
        switch (action.Kind)
        {
            case PushActionKind.Insert:
            case PushActionKind.Update:
                row.SyncStatus = (byte)SyncStatus.Synced;
                pushed++;
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    Operation = (byte)(row.IsDeleted
                        ? SyncOperation.PushDelete
                        : action.Kind == PushActionKind.Insert
                            ? SyncOperation.PushInsert
                            : SyncOperation.PushUpdate),
                    Status = (byte)SyncLogStatus.Succeeded,
                    BaseLastModified = EnsureUtc(row.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow
                });
                break;

            case PushActionKind.NoOpMatch:
                row.SyncStatus = (byte)SyncStatus.Synced;
                pushed++;
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    Operation = (byte)(row.IsDeleted ? SyncOperation.PushDelete : SyncOperation.PushUpdate),
                    Status = (byte)SyncLogStatus.Succeeded,
                    BaseLastModified = EnsureUtc(row.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow
                });
                break;

            case PushActionKind.LostToCloud:
                row.SyncStatus = (byte)SyncStatus.Synced;
                conflicts++;
                localDb.SyncConflicts.Add(new SyncConflict
                {
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    ExistingSyncId = action.ExistingSyncId,
                    ConflictType = "LastWriteWins",
                    IncomingJson = SerializeSafeSnapshot(tableName, row),
                    BranchId = action.BranchId,
                    DeviceId = deviceId,
                    CreatedAtUtc = utcNow,
                    Status = (byte)SyncConflictStatus.Resolved,
                    Resolution = (byte)SyncConflictResolution.CloudWon,
                    ResolvedAtUtc = utcNow,
                    Note = "Cloud record had a newer LastModified UTC timestamp."
                });
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    Operation = (byte)(row.IsDeleted ? SyncOperation.PushDelete : SyncOperation.PushUpdate),
                    Status = (byte)SyncLogStatus.Conflict,
                    BaseLastModified = EnsureUtc(row.LastModified),
                    CreatedAtUtc = utcNow,
                    SyncedAtUtc = utcNow,
                    ErrorMessage = "Cloud record won Last-Write-Wins conflict."
                });
                break;

            case PushActionKind.UniqueCollision:
                row.SyncStatus = (byte)SyncStatus.Failed;
                conflicts++;
                failed++;
                localDb.SyncConflicts.Add(new SyncConflict
                {
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    ExistingSyncId = action.ExistingSyncId,
                    ConflictType = "UniqueKeyCollision",
                    IncomingJson = SerializeSafeSnapshot(tableName, row),
                    BranchId = action.BranchId,
                    DeviceId = deviceId,
                    CreatedAtUtc = utcNow,
                    Status = (byte)SyncConflictStatus.Open,
                    Note = action.Message
                });
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    Operation = (byte)(row.IsDeleted ? SyncOperation.PushDelete : SyncOperation.PushUpdate),
                    Status = (byte)SyncLogStatus.Conflict,
                    BaseLastModified = EnsureUtc(row.LastModified),
                    CreatedAtUtc = utcNow,
                    ErrorMessage = TruncateError(action.Message)
                });
                break;

            case PushActionKind.Failed:
                row.SyncStatus = (byte)SyncStatus.Failed;
                failed++;
                localDb.SyncLogs.Add(new SyncLog
                {
                    DeviceId = deviceId,
                    TableName = tableName,
                    RecordSyncId = row.SyncId,
                    Operation = (byte)(row.IsDeleted ? SyncOperation.PushDelete : SyncOperation.PushUpdate),
                    Status = (byte)SyncLogStatus.Failed,
                    BaseLastModified = EnsureUtc(row.LastModified),
                    CreatedAtUtc = utcNow,
                    ErrorMessage = TruncateError(action.Message)
                });
                break;
        }
    }

    private static async Task RecordTableFailureAsync<TEntity>(
        string tableName,
        Guid deviceId,
        IReadOnlyCollection<Guid> syncIds,
        string errorMessage,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity
    {
        if (syncIds.Count == 0)
        {
            return;
        }

        await using var errDb = DbContextFactory.CreateLocal();
        errDb.SuppressSyncTracking = true;
        await using var tx = await errDb.Database.BeginTransactionAsync(ct).ConfigureAwait(false);

        var rows = await errDb.Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(e => syncIds.Contains(e.SyncId))
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var utcNow = DateTime.UtcNow;
        var truncated = TruncateError(errorMessage);
        foreach (var row in rows)
        {
            row.SyncStatus = (byte)SyncStatus.Failed;
            errDb.SyncLogs.Add(new SyncLog
            {
                DeviceId = deviceId,
                TableName = tableName,
                RecordSyncId = row.SyncId,
                Operation = (byte)(row.IsDeleted ? SyncOperation.PushDelete : SyncOperation.PushUpdate),
                Status = (byte)SyncLogStatus.Failed,
                BaseLastModified = EnsureUtc(row.LastModified),
                CreatedAtUtc = utcNow,
                ErrorMessage = truncated
            });
        }

        await errDb.SaveChangesAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static async Task UpdateLastPushUtcAsync(DateTime utcNow, CancellationToken ct)
    {
        await using var localDb = DbContextFactory.CreateLocal();
        localDb.SuppressSyncTracking = true;

        var state = await localDb.SyncStates
            .SingleOrDefaultAsync(s => s.StateId == 1, ct)
            .ConfigureAwait(false);

        if (state is null)
        {
            localDb.SyncStates.Add(new SyncState
            {
                StateId = 1,
                LastPushUtc = utcNow
            });
        }
        else
        {
            state.LastPushUtc = utcNow;
        }

        await localDb.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static bool IsLocalNewer(ISyncableEntity local, ISyncableEntity cloud) =>
        EnsureUtc(local.LastModified) > EnsureUtc(cloud.LastModified);

    private static bool IsCloudNewer(ISyncableEntity local, ISyncableEntity cloud) =>
        EnsureUtc(cloud.LastModified) > EnsureUtc(local.LastModified);

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static void ApplySyncedStamp(ISyncableEntity target, ISyncableEntity source)
    {
        target.SyncId = source.SyncId;
        target.LastModified = EnsureUtc(source.LastModified);
        target.IsDeleted = source.IsDeleted;
        target.SyncStatus = (byte)SyncStatus.Synced;
    }

    private static void CopyBranchFields(Branch source, Branch target)
    {
        target.BranchCode = source.BranchCode;
        target.BranchName = source.BranchName;
        target.Address = source.Address;
        target.IsActive = source.IsActive;
    }

    private static void CopyUserFields(UserAccount source, UserAccount target, int? cloudBranchId)
    {
        target.BranchId = cloudBranchId;
        target.Email = source.Email;
        target.PasswordHash = source.PasswordHash;
        target.FullName = source.FullName;
        target.Role = source.Role;
        target.IsActive = source.IsActive;
        target.CreatedAt = source.CreatedAt;
    }

    private static void CopyDriverFields(Driver source, Driver target, int cloudBranchId)
    {
        target.BranchId = cloudBranchId;
        target.FullName = source.FullName;
        target.LicenseNo = source.LicenseNo;
        target.LicenseExpiry = source.LicenseExpiry;
        target.ContactNo = source.ContactNo;
        target.Status = source.Status;
    }

    private static void CopyVehicleFields(Vehicle source, Vehicle target, int cloudBranchId)
    {
        target.BranchId = cloudBranchId;
        target.PlateNo = source.PlateNo;
        target.VehicleType = source.VehicleType;
        target.MakeModel = source.MakeModel;
        target.CapacityKg = source.CapacityKg;
        target.RegistrationExpiry = source.RegistrationExpiry;
        target.ExpectedKmPerLiter = source.ExpectedKmPerLiter;
        target.CurrentOdometer = source.CurrentOdometer;
        target.Status = source.Status;
    }

    private static void CopyVehicleAssignmentFields(
        VehicleAssignment source,
        VehicleAssignment target,
        int cloudVehicleId,
        int cloudDriverId)
    {
        target.VehicleId = cloudVehicleId;
        target.DriverId = cloudDriverId;
        target.StartDate = source.StartDate;
        target.EndDate = source.EndDate;
    }

    private static void CopyShipmentFields(Shipment source, Shipment target, int cloudBranchId)
    {
        target.BranchId = cloudBranchId;
        target.ReferenceNo = source.ReferenceNo;
        target.Description = source.Description;
        target.WeightKg = source.WeightKg;
        target.CargoType = source.CargoType;
        target.Origin = source.Origin;
        target.Destination = source.Destination;
        target.Status = source.Status;
        target.CreatedAt = source.CreatedAt;
    }

    private static void CopyTripFields(
        Trip source,
        Trip target,
        int cloudVehicleId,
        int cloudDriverId,
        int cloudOriginBranchId,
        int? cloudDestBranchId,
        int cloudCreatedByUserId)
    {
        target.VehicleId = cloudVehicleId;
        target.DriverId = cloudDriverId;
        target.OriginBranchId = cloudOriginBranchId;
        target.DestinationBranchId = cloudDestBranchId;
        target.Origin = source.Origin;
        target.Destination = source.Destination;
        target.PlannedDeparture = source.PlannedDeparture;
        target.PlannedArrival = source.PlannedArrival;
        target.ActualDeparture = source.ActualDeparture;
        target.ActualArrival = source.ActualArrival;
        target.DistanceKm = source.DistanceKm;
        target.Status = source.Status;
        target.CreatedByUserId = cloudCreatedByIdOrThrow(cloudCreatedByUserId);

        static int cloudCreatedByIdOrThrow(int id) => id;
    }

    private static void CopyDispatchFields(
        Dispatch source,
        Dispatch target,
        int cloudTripId,
        int cloudDispatchedByUserId)
    {
        target.TripId = cloudTripId;
        target.DispatchedByUserId = cloudDispatchedByUserId;
        target.DispatchedAt = source.DispatchedAt;
        target.CheckSummary = source.CheckSummary;
    }

    private static void CopyMaintenanceFields(
        Maintenance source,
        Maintenance target,
        int cloudVehicleId,
        int cloudScheduledByUserId)
    {
        target.VehicleId = cloudVehicleId;
        target.MaintenanceType = source.MaintenanceType;
        target.ScheduledDate = source.ScheduledDate;
        target.DueOdometer = source.DueOdometer;
        target.Status = source.Status;
        target.CompletedDate = source.CompletedDate;
        target.OdometerAtService = source.OdometerAtService;
        target.Cost = source.Cost;
        target.Notes = source.Notes;
        target.ScheduledByUserId = cloudScheduledByUserId;
    }

    private static void CopyFuelLogFields(
        FuelLog source,
        FuelLog target,
        int cloudVehicleId,
        int? cloudTripId,
        int cloudRecordedByUserId)
    {
        target.VehicleId = cloudVehicleId;
        target.TripId = cloudTripId;
        target.FuelDate = source.FuelDate;
        target.Liters = source.Liters;
        target.TotalCost = source.TotalCost;
        target.Odometer = source.Odometer;
        target.KmPerLiter = source.KmPerLiter;
        target.IsAbnormal = source.IsAbnormal;
        target.RecordedByUserId = cloudRecordedByUserId;
    }

    private static string SerializeSafeSnapshot(string tableName, ISyncableEntity row)
    {
        object payload = row switch
        {
            Branch b => new { tableName, b.SyncId, b.BranchCode, b.BranchName, b.Address, b.IsActive, b.LastModified, b.IsDeleted },
            UserAccount u => new { tableName, u.SyncId, u.Email, u.FullName, u.Role, u.IsActive, u.LastModified, u.IsDeleted },
            Driver d => new { tableName, d.SyncId, d.FullName, d.LicenseNo, d.LicenseExpiry, d.ContactNo, d.Status, d.LastModified, d.IsDeleted },
            Vehicle v => new { tableName, v.SyncId, v.PlateNo, v.VehicleType, v.MakeModel, v.CapacityKg, v.RegistrationExpiry, v.ExpectedKmPerLiter, v.CurrentOdometer, v.Status, v.LastModified, v.IsDeleted },
            VehicleAssignment va => new { tableName, va.SyncId, va.StartDate, va.EndDate, va.LastModified, va.IsDeleted },
            Shipment s => new { tableName, s.SyncId, s.ReferenceNo, s.Description, s.WeightKg, s.CargoType, s.Origin, s.Destination, s.Status, s.LastModified, s.IsDeleted },
            Trip t => new { tableName, t.SyncId, t.Origin, t.Destination, t.PlannedDeparture, t.PlannedArrival, t.ActualDeparture, t.ActualArrival, t.DistanceKm, t.Status, t.LastModified, t.IsDeleted },
            TripShipment ts => new { tableName, ts.SyncId, ts.TripId, ts.ShipmentId, ts.LastModified, ts.IsDeleted },
            Dispatch dp => new { tableName, dp.SyncId, dp.DispatchedAt, dp.CheckSummary, dp.LastModified, dp.IsDeleted },
            Maintenance m => new { tableName, m.SyncId, m.MaintenanceType, m.ScheduledDate, m.DueOdometer, m.Status, m.CompletedDate, m.OdometerAtService, m.Cost, m.Notes, m.LastModified, m.IsDeleted },
            FuelLog f => new { tableName, f.SyncId, f.FuelDate, f.Liters, f.TotalCost, f.Odometer, f.KmPerLiter, f.IsAbnormal, f.LastModified, f.IsDeleted },
            _ => new { tableName, row.SyncId, row.LastModified, row.IsDeleted }
        };

        return JsonSerializer.Serialize(payload);
    }

    private static string? TruncateError(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var redacted = SecretRedactor.Redact(message.Trim());
        return redacted.Length <= 1000 ? redacted : redacted[..1000];
    }

    private static async Task SafeRollbackAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
    {
        try
        {
            await tx.RollbackAsync().ConfigureAwait(false);
        }
        catch
        {
            // Ignore rollback exceptions if the connection already dropped.
        }
    }

    private readonly record struct SyncPhaseResult(int ProcessedCount, int ConflictCount, int FailedCount);

    private enum PushActionKind
    {
        Insert,
        Update,
        NoOpMatch,
        LostToCloud,
        UniqueCollision,
        Failed
    }

    private readonly record struct PushAction(
        PushActionKind Kind,
        Guid? ExistingSyncId = null,
        int? BranchId = null,
        string? Message = null)
    {
        public static PushAction Inserted() => new(PushActionKind.Insert);
        public static PushAction Updated() => new(PushActionKind.Update);
        public static PushAction NoOpMatch() => new(PushActionKind.NoOpMatch);
        public static PushAction LostToCloud(Guid existingSyncId, int? branchId) => new(PushActionKind.LostToCloud, existingSyncId, branchId);
        public static PushAction UniqueCollision(Guid existingSyncId, int? branchId, string message) => new(PushActionKind.UniqueCollision, existingSyncId, branchId, message);
        public static PushAction Failed(string message) => new(PushActionKind.Failed, Message: message);
    }

    private enum PullActionKind
    {
        Insert,
        Update,
        UpdatedWithConflict,
        NoOpMatch,
        LostToLocal,
        UniqueCollision,
        Failed
    }

    private readonly record struct PullAction(
        PullActionKind Kind,
        Guid? ExistingSyncId = null,
        int? BranchId = null,
        string? Message = null,
        string? DiscardedJson = null)
    {
        public static PullAction Inserted() => new(PullActionKind.Insert);
        public static PullAction Updated() => new(PullActionKind.Update);
        public static PullAction UpdatedWithConflict(Guid existingSyncId, int? branchId, string discardedJson) =>
            new(PullActionKind.UpdatedWithConflict, existingSyncId, branchId, DiscardedJson: discardedJson);
        public static PullAction NoOpMatch() => new(PullActionKind.NoOpMatch);
        public static PullAction LostToLocal(Guid existingSyncId, int? branchId) => new(PullActionKind.LostToLocal, existingSyncId, branchId);
        public static PullAction UniqueCollision(Guid existingSyncId, int? branchId, string message) => new(PullActionKind.UniqueCollision, existingSyncId, branchId, message);
        public static PullAction Failed(string message) => new(PullActionKind.Failed, Message: message);
    }

    private sealed class SyncIdTranslationCache
    {
        private readonly Dictionary<(string Table, int LocalId), int> _localToCloud = new();
        private readonly Dictionary<(string Table, int CloudId), int> _cloudToLocal = new();

        public Task<int?> ResolveBranchAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localBranchId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "Branch",
                localBranchId,
                id => localDb.Branches.IgnoreQueryFilters().Where(b => b.BranchId == id).Select(b => (Guid?)b.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.Branches.IgnoreQueryFilters().Where(b => b.SyncId == syncId).Select(b => (int?)b.BranchId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalBranchAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudBranchId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "Branch",
                cloudBranchId,
                id => cloudDb.Branches.IgnoreQueryFilters().Where(b => b.BranchId == id).Select(b => (Guid?)b.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.Branches.IgnoreQueryFilters().Where(b => b.SyncId == syncId).Select(b => (int?)b.BranchId).SingleOrDefaultAsync(ct));

        public async Task<(bool Resolved, int? CloudId)> ResolveOptionalBranchAsync(
            FleetLinkDbContext localDb,
            FleetLinkDbContext cloudDb,
            int? localBranchId,
            CancellationToken ct)
        {
            if (!localBranchId.HasValue)
            {
                return (true, null);
            }

            var resolved = await ResolveBranchAsync(localDb, cloudDb, localBranchId.Value, ct).ConfigureAwait(false);
            return (resolved.HasValue, resolved);
        }

        public async Task<(bool Resolved, int? LocalId)> ResolveLocalOptionalBranchAsync(
            FleetLinkDbContext localDb,
            FleetLinkDbContext cloudDb,
            int? cloudBranchId,
            CancellationToken ct)
        {
            if (!cloudBranchId.HasValue)
            {
                return (true, null);
            }

            var resolved = await ResolveLocalBranchAsync(localDb, cloudDb, cloudBranchId.Value, ct).ConfigureAwait(false);
            return (resolved.HasValue, resolved);
        }

        public Task<int?> ResolveUserAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localUserId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "UserAccount",
                localUserId,
                id => localDb.UserAccounts.IgnoreQueryFilters().Where(u => u.UserId == id).Select(u => (Guid?)u.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.UserAccounts.IgnoreQueryFilters().Where(u => u.SyncId == syncId).Select(u => (int?)u.UserId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalUserAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudUserId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "UserAccount",
                cloudUserId,
                id => cloudDb.UserAccounts.IgnoreQueryFilters().Where(u => u.UserId == id).Select(u => (Guid?)u.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.UserAccounts.IgnoreQueryFilters().Where(u => u.SyncId == syncId).Select(u => (int?)u.UserId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveDriverAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localDriverId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "Driver",
                localDriverId,
                id => localDb.Drivers.IgnoreQueryFilters().Where(d => d.DriverId == id).Select(d => (Guid?)d.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.Drivers.IgnoreQueryFilters().Where(d => d.SyncId == syncId).Select(d => (int?)d.DriverId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalDriverAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudDriverId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "Driver",
                cloudDriverId,
                id => cloudDb.Drivers.IgnoreQueryFilters().Where(d => d.DriverId == id).Select(d => (Guid?)d.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.Drivers.IgnoreQueryFilters().Where(d => d.SyncId == syncId).Select(d => (int?)d.DriverId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveVehicleAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localVehicleId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "Vehicle",
                localVehicleId,
                id => localDb.Vehicles.IgnoreQueryFilters().Where(v => v.VehicleId == id).Select(v => (Guid?)v.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.Vehicles.IgnoreQueryFilters().Where(v => v.SyncId == syncId).Select(v => (int?)v.VehicleId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalVehicleAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudVehicleId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "Vehicle",
                cloudVehicleId,
                id => cloudDb.Vehicles.IgnoreQueryFilters().Where(v => v.VehicleId == id).Select(v => (Guid?)v.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.Vehicles.IgnoreQueryFilters().Where(v => v.SyncId == syncId).Select(v => (int?)v.VehicleId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveShipmentAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localShipmentId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "Shipment",
                localShipmentId,
                id => localDb.Shipments.IgnoreQueryFilters().Where(s => s.ShipmentId == id).Select(s => (Guid?)s.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.Shipments.IgnoreQueryFilters().Where(s => s.SyncId == syncId).Select(s => (int?)s.ShipmentId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalShipmentAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudShipmentId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "Shipment",
                cloudShipmentId,
                id => cloudDb.Shipments.IgnoreQueryFilters().Where(s => s.ShipmentId == id).Select(s => (Guid?)s.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.Shipments.IgnoreQueryFilters().Where(s => s.SyncId == syncId).Select(s => (int?)s.ShipmentId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveTripAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int localTripId, CancellationToken ct) =>
            ResolveAsync(
                _localToCloud,
                "Trip",
                localTripId,
                id => localDb.Trips.IgnoreQueryFilters().Where(t => t.TripId == id).Select(t => (Guid?)t.SyncId).SingleOrDefaultAsync(ct),
                syncId => cloudDb.Trips.IgnoreQueryFilters().Where(t => t.SyncId == syncId).Select(t => (int?)t.TripId).SingleOrDefaultAsync(ct));

        public Task<int?> ResolveLocalTripAsync(FleetLinkDbContext localDb, FleetLinkDbContext cloudDb, int cloudTripId, CancellationToken ct) =>
            ResolveAsync(
                _cloudToLocal,
                "Trip",
                cloudTripId,
                id => cloudDb.Trips.IgnoreQueryFilters().Where(t => t.TripId == id).Select(t => (Guid?)t.SyncId).SingleOrDefaultAsync(ct),
                syncId => localDb.Trips.IgnoreQueryFilters().Where(t => t.SyncId == syncId).Select(t => (int?)t.TripId).SingleOrDefaultAsync(ct));

        public async Task<(bool Resolved, int? CloudId)> ResolveOptionalTripAsync(
            FleetLinkDbContext localDb,
            FleetLinkDbContext cloudDb,
            int? localTripId,
            CancellationToken ct)
        {
            if (!localTripId.HasValue)
            {
                return (true, null);
            }

            var resolved = await ResolveTripAsync(localDb, cloudDb, localTripId.Value, ct).ConfigureAwait(false);
            return (resolved.HasValue, resolved);
        }

        public async Task<(bool Resolved, int? LocalId)> ResolveLocalOptionalTripAsync(
            FleetLinkDbContext localDb,
            FleetLinkDbContext cloudDb,
            int? cloudTripId,
            CancellationToken ct)
        {
            if (!cloudTripId.HasValue)
            {
                return (true, null);
            }

            var resolved = await ResolveLocalTripAsync(localDb, cloudDb, cloudTripId.Value, ct).ConfigureAwait(false);
            return (resolved.HasValue, resolved);
        }

        private static async Task<int?> ResolveAsync(
            Dictionary<(string Table, int SourceId), int> cache,
            string table,
            int sourceId,
            Func<int, Task<Guid?>> getSourceSyncIdAsync,
            Func<Guid, Task<int?>> getTargetIdAsync)
        {
            var key = (table, sourceId);
            if (cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var syncId = await getSourceSyncIdAsync(sourceId).ConfigureAwait(false);
            if (!syncId.HasValue || syncId.Value == Guid.Empty)
            {
                return null;
            }

            var targetId = await getTargetIdAsync(syncId.Value).ConfigureAwait(false);
            if (targetId.HasValue)
            {
                cache[key] = targetId.Value;
            }

            return targetId;
        }
    }

    private static async Task<Guid?> FindLocalBranchCollisionAsync(FleetLinkDbContext db, string branchCode, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.Branches.Local.FirstOrDefault(b =>
            string.Equals(b.BranchCode, branchCode, StringComparison.OrdinalIgnoreCase) && b.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.BranchCode == branchCode && b.SyncId != syncId)
            .Select(b => (Guid?)b.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalUserCollisionAsync(FleetLinkDbContext db, string email, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.UserAccounts.Local.FirstOrDefault(u =>
            string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase) && u.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.UserAccounts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Email == email && u.SyncId != syncId)
            .Select(u => (Guid?)u.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalDriverCollisionAsync(FleetLinkDbContext db, string licenseNo, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.Drivers.Local.FirstOrDefault(d =>
            string.Equals(d.LicenseNo, licenseNo, StringComparison.OrdinalIgnoreCase) && d.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.Drivers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.LicenseNo == licenseNo && d.SyncId != syncId)
            .Select(d => (Guid?)d.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalVehicleCollisionAsync(FleetLinkDbContext db, string plateNo, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.Vehicles.Local.FirstOrDefault(v =>
            string.Equals(v.PlateNo, plateNo, StringComparison.OrdinalIgnoreCase) && v.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.Vehicles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.PlateNo == plateNo && v.SyncId != syncId)
            .Select(v => (Guid?)v.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalShipmentCollisionAsync(FleetLinkDbContext db, string referenceNo, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.Shipments.Local.FirstOrDefault(s =>
            string.Equals(s.ReferenceNo, referenceNo, StringComparison.OrdinalIgnoreCase) && s.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.Shipments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ReferenceNo == referenceNo && s.SyncId != syncId)
            .Select(s => (Guid?)s.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalTripShipmentCollisionAsync(FleetLinkDbContext db, int tripId, int shipmentId, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.TripShipments.Local.FirstOrDefault(ts =>
            ts.TripId == tripId && ts.ShipmentId == shipmentId && ts.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.TripShipments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ts => ts.TripId == tripId && ts.ShipmentId == shipmentId && ts.SyncId != syncId)
            .Select(ts => (Guid?)ts.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static async Task<Guid?> FindLocalDispatchCollisionAsync(FleetLinkDbContext db, int tripId, Guid syncId, CancellationToken ct)
    {
        var batchMatch = db.Dispatches.Local.FirstOrDefault(d =>
            d.TripId == tripId && d.SyncId != syncId);
        if (batchMatch is not null)
        {
            return batchMatch.SyncId;
        }

        return await db.Dispatches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.TripId == tripId && d.SyncId != syncId)
            .Select(d => (Guid?)d.SyncId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static Task<Guid?> FindTargetUniqueCollisionAsync<TEntity>(
        FleetLinkDbContext targetDb,
        TEntity sourceRow,
        CancellationToken ct)
        where TEntity : class, ISyncableEntity =>
        sourceRow switch
        {
            Branch b => FindLocalBranchCollisionAsync(targetDb, b.BranchCode, b.SyncId, ct),
            UserAccount u => FindLocalUserCollisionAsync(targetDb, u.Email, u.SyncId, ct),
            Driver d => FindLocalDriverCollisionAsync(targetDb, d.LicenseNo, d.SyncId, ct),
            Vehicle v => FindLocalVehicleCollisionAsync(targetDb, v.PlateNo, v.SyncId, ct),
            Shipment s => FindLocalShipmentCollisionAsync(targetDb, s.ReferenceNo, s.SyncId, ct),
            TripShipment ts => FindLocalTripShipmentCollisionAsync(targetDb, ts.TripId, ts.ShipmentId, ts.SyncId, ct),
            Dispatch dp => FindLocalDispatchCollisionAsync(targetDb, dp.TripId, dp.SyncId, ct),
            _ => Task.FromResult<Guid?>(null)
        };

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                return true;
            }
        }
        return false;
    }

    private static void DetachPendingEntityChanges(FleetLinkDbContext db, Guid syncId)
    {
        foreach (var entry in db.ChangeTracker.Entries<ISyncableEntity>().Where(e => e.Entity.SyncId == syncId).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }
}
