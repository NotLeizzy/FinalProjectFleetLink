using System;

namespace FinalProjectFleetLink.Data;

public interface ISyncableEntity
{
    Guid SyncId { get; set; }

    DateTime LastModified { get; set; }

    bool IsDeleted { get; set; }

    byte SyncStatus { get; set; }

    byte[] RowVer { get; set; }
}
