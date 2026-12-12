using System;
using System.Collections.Generic;

namespace FinalProjectFleetLink.Data;

public partial class Maintenance : ISyncableEntity
{
    public int MaintenanceId { get; set; }

    public int VehicleId { get; set; }

    public int MaintenanceType { get; set; }

    public DateOnly ScheduledDate { get; set; }

    public int? DueOdometer { get; set; }

    public int Status { get; set; }

    public DateOnly? CompletedDate { get; set; }

    public int? OdometerAtService { get; set; }

    public decimal? Cost { get; set; }

    public string? Notes { get; set; }

    public int ScheduledByUserId { get; set; }

    public Guid SyncId { get; set; }

    public DateTime LastModified { get; set; }

    public bool IsDeleted { get; set; }

    public byte SyncStatus { get; set; }

    public byte[] RowVer { get; set; } = [];

    public virtual UserAccount ScheduledByUser { get; set; } = null!;

    public virtual Vehicle Vehicle { get; set; } = null!;
}
