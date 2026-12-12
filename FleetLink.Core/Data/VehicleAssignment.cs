using System;
using System.Collections.Generic;

namespace FinalProjectFleetLink.Data;

public partial class VehicleAssignment : ISyncableEntity
{
    public int AssignmentId { get; set; }

    public int VehicleId { get; set; }

    public int DriverId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public Guid SyncId { get; set; }

    public DateTime LastModified { get; set; }

    public bool IsDeleted { get; set; }

    public byte SyncStatus { get; set; }

    public byte[] RowVer { get; set; } = [];

    public virtual Driver Driver { get; set; } = null!;

    public virtual Vehicle Vehicle { get; set; } = null!;
}
