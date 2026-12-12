using System;
using System.Collections.Generic;

namespace FinalProjectFleetLink.Data;

public partial class Dispatch : ISyncableEntity
{
    public int DispatchId { get; set; }

    public int TripId { get; set; }

    public int DispatchedByUserId { get; set; }

    public DateTime DispatchedAt { get; set; }

    public string? CheckSummary { get; set; }

    public Guid SyncId { get; set; }

    public DateTime LastModified { get; set; }

    public bool IsDeleted { get; set; }

    public byte SyncStatus { get; set; }

    public byte[] RowVer { get; set; } = [];

    public virtual UserAccount DispatchedByUser { get; set; } = null!;

    public virtual Trip Trip { get; set; } = null!;
}
