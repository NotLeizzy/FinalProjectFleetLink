using System;

namespace FinalProjectFleetLink.Data;

public partial class SyncState
{
    public int StateId { get; set; }

    public DateTime? LastPullUtc { get; set; }

    public DateTime? LastPushUtc { get; set; }

    public byte[]? LastPullRowVer { get; set; }
}
