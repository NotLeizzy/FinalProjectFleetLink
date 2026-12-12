using System;

namespace FinalProjectFleetLink.Data;

public partial class SyncLog
{
    public long SyncLogId { get; set; }

    public Guid DeviceId { get; set; }

    public string TableName { get; set; } = null!;

    public Guid RecordSyncId { get; set; }

    public byte Operation { get; set; }

    public byte Status { get; set; }

    public DateTime? BaseLastModified { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? SyncedAtUtc { get; set; }

    public string? ErrorMessage { get; set; }
}
