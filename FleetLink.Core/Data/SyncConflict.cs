using System;

namespace FinalProjectFleetLink.Data;

public partial class SyncConflict
{
    public int ConflictId { get; set; }

    public string TableName { get; set; } = null!;

    public Guid RecordSyncId { get; set; }

    public Guid? ExistingSyncId { get; set; }

    public string ConflictType { get; set; } = null!;

    public string IncomingJson { get; set; } = null!;

    public int? BranchId { get; set; }

    public Guid? DeviceId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public byte Status { get; set; }

    public byte? Resolution { get; set; }

    public int? ResolvedByUserId { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }

    public string? Note { get; set; }
}
