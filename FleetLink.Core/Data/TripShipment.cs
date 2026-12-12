using System;

namespace FinalProjectFleetLink.Data;

public partial class TripShipment : ISyncableEntity
{
    public int TripId { get; set; }

    public int ShipmentId { get; set; }

    public Guid SyncId { get; set; }

    public DateTime LastModified { get; set; }

    public bool IsDeleted { get; set; }

    public byte SyncStatus { get; set; }

    public byte[] RowVer { get; set; } = [];

    public virtual Trip Trip { get; set; } = null!;

    public virtual Shipment Shipment { get; set; } = null!;
}
