using System.Net.NetworkInformation;
using System.Windows;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Microsoft.EntityFrameworkCore;

namespace FleetLink.Wpf.Helpers;

public enum SyncConnectionState
{
    Offline,
    Online,
    Syncing,
    CloudBlocked
}

public sealed record SyncStatusSnapshot(
    SyncConnectionState ConnectionState,
    bool IsSyncing,
    DateTime? LastSyncedUtc,
    int ConflictCount,
    SyncRunStatus? LastRunStatus,
    CloudFailureKind FailureKind,
    string? Reason);

public sealed class SyncCoordinator : IDisposable
{
    private static readonly TimeSpan BlockedRetryCooldown = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ReconnectDebounce = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ExitSyncCap = TimeSpan.FromSeconds(5);

    private readonly Func<CancellationToken, Task<SyncResult>> _syncExecutor;
    private readonly Func<CancellationToken, Task<(DateTime? LastSyncedUtc, int OpenConflicts)?>> _metadataReader;
    private readonly Func<DateTime> _utcNowProvider;
    private readonly bool _hookNetworkEvents;
    private readonly object _stateLock = new();

    private CancellationTokenSource? _shutdownCts;
    private DateTime? _lastBlockedAttemptUtc;
    private DateTime _lastReconnectTriggerUtc = DateTime.MinValue;
    private bool _started;
    private bool _disposed;

    private SyncStatusSnapshot _currentState = new(
        SyncConnectionState.Offline,
        IsSyncing: false,
        LastSyncedUtc: null,
        ConflictCount: 0,
        LastRunStatus: null,
        FailureKind: CloudFailureKind.None,
        Reason: null);

    public SyncCoordinator()
        : this(
            ct => new SyncService().SyncAsync(ct),
            ReadLocalSyncMetadataSafeAsync,
            () => DateTime.UtcNow,
            hookNetworkEvents: true)
    {
    }

    internal SyncCoordinator(
        Func<CancellationToken, Task<SyncResult>> syncExecutor,
        Func<CancellationToken, Task<(DateTime? LastSyncedUtc, int OpenConflicts)?>> metadataReader,
        Func<DateTime> utcNowProvider,
        bool hookNetworkEvents = false)
    {
        _syncExecutor = syncExecutor ?? throw new ArgumentNullException(nameof(syncExecutor));
        _metadataReader = metadataReader ?? throw new ArgumentNullException(nameof(metadataReader));
        _utcNowProvider = utcNowProvider ?? throw new ArgumentNullException(nameof(utcNowProvider));
        _hookNetworkEvents = hookNetworkEvents;
    }

    public SyncStatusSnapshot CurrentState
    {
        get
        {
            lock (_stateLock)
            {
                return _currentState;
            }
        }
    }

    public event EventHandler<SyncStatusSnapshot>? StateChanged;
    public event EventHandler? Online;
    public event EventHandler? Offline;
    public event EventHandler? Syncing;
    public event EventHandler? CloudBlocked;
    public event EventHandler<DateTime>? LastSynced;
    public event EventHandler<int>? ConflictCountChanged;

    public void Start()
    {
        lock (_stateLock)
        {
            if (_disposed || _started)
            {
                return;
            }

            _started = true;
            _shutdownCts = new CancellationTokenSource();
            var ct = _shutdownCts.Token;

            if (_hookNetworkEvents)
            {
                NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
                NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
            }

            _ = Task.Run(() => InitializeMetadataAsync(ct), ct);
        }
    }

    public bool TriggerSyncAfterLogin()
    {
        if (IsAutoSyncBlocked())
        {
            return false;
        }

        TriggerBackgroundSync();
        return true;
    }

    public bool TriggerSyncOnExit()
    {
        if (IsAutoSyncBlocked())
        {
            return false;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                using var exitCts = new CancellationTokenSource(ExitSyncCap);
                await RunSyncCoreAsync(isManual: false, exitCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort exit sync is capped at 5s and never blocks closing the app.
            }
        });
        return true;
    }

    public bool HandleConnectivityReturned()
    {
        lock (_stateLock)
        {
            if (_disposed || _currentState.ConnectionState == SyncConnectionState.CloudBlocked)
            {
                return false;
            }

            if (_currentState.ConnectionState != SyncConnectionState.Offline)
            {
                return false;
            }

            var now = _utcNowProvider();
            if ((now - _lastReconnectTriggerUtc) < ReconnectDebounce)
            {
                return false;
            }

            _lastReconnectTriggerUtc = now;
        }

        TriggerBackgroundSync();
        return true;
    }

    public Task<SyncResult> SyncNowAsync(CancellationToken cancellationToken = default)
    {
        var shutdownToken = GetShutdownToken();
        return Task.Run(async () =>
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, shutdownToken);
            return await RunSyncCoreAsync(isManual: true, linkedCts.Token).ConfigureAwait(false);
        }, CancellationToken.None);
    }

    public void Shutdown()
    {
        CancellationTokenSource? cts;

        lock (_stateLock)
        {
            if (!_started && _disposed)
            {
                return;
            }

            _disposed = true;
            _started = false;
            cts = _shutdownCts;
            _shutdownCts = null;
        }

        if (_hookNetworkEvents)
        {
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
            NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
        }

        try
        {
            cts?.Cancel();
        }
        catch
        {
            // Ignore cancellation errors during shutdown.
        }

        cts?.Dispose();
    }

    public void Dispose() => Shutdown();

    private void TriggerBackgroundSync()
    {
        var token = GetShutdownToken();
        if (token.IsCancellationRequested)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await RunSyncCoreAsync(isManual: false, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected during shutdown.
            }
            catch
            {
                // Failure state is captured in CurrentState.
            }
        }, token);
    }

    private bool IsAutoSyncBlocked()
    {
        lock (_stateLock)
        {
            return _disposed || _currentState.ConnectionState == SyncConnectionState.CloudBlocked;
        }
    }

    private CancellationToken GetShutdownToken()
    {
        lock (_stateLock)
        {
            return _shutdownCts?.Token ?? CancellationToken.None;
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
        {
            HandleConnectivityReturned();
        }
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        try
        {
            if (NetworkInterface.GetIsNetworkAvailable())
            {
                HandleConnectivityReturned();
            }
        }
        catch
        {
            // Ignore transient OS network query errors.
        }
    }

    private async Task InitializeMetadataAsync(CancellationToken ct)
    {
        try
        {
            var meta = await _metadataReader(ct).ConfigureAwait(false);
            if (!meta.HasValue)
            {
                return;
            }

            UpdateSnapshot(prev => prev with
            {
                LastSyncedUtc = meta.Value.LastSyncedUtc ?? prev.LastSyncedUtc,
                ConflictCount = meta.Value.OpenConflicts
            });
        }
        catch (OperationCanceledException)
        {
            // Shutdown in progress.
        }
        catch
        {
            // Ignore startup metadata read errors.
        }
    }

    private async Task<SyncResult> RunSyncCoreAsync(bool isManual, CancellationToken ct)
    {
        var nowUtc = _utcNowProvider();
        lock (_stateLock)
        {
            if (_currentState.ConnectionState == SyncConnectionState.CloudBlocked)
            {
                if (!isManual)
                {
                    return new SyncResult(
                        SyncRunStatus.CloudBlocked,
                        0,
                        0,
                        0,
                        0,
                        nowUtc,
                        _currentState.Reason,
                        _currentState.FailureKind);
                }

                if (_lastBlockedAttemptUtc.HasValue)
                {
                    var elapsed = nowUtc - _lastBlockedAttemptUtc.Value;
                    if (elapsed < BlockedRetryCooldown)
                    {
                        var remainingMinutes = Math.Max(1, (int)Math.Ceiling((BlockedRetryCooldown - elapsed).TotalMinutes));
                        return new SyncResult(
                            SyncRunStatus.CloudBlocked,
                            0,
                            0,
                            0,
                            0,
                            nowUtc,
                            $"Please wait {remainingMinutes} minutes.",
                            _currentState.FailureKind,
                            IsThrottled: true);
                    }
                }

                _lastBlockedAttemptUtc = nowUtc;
            }
        }

        UpdateSnapshot(prev => prev with
        {
            ConnectionState = SyncConnectionState.Syncing,
            IsSyncing = true
        });

        try
        {
            var result = await _syncExecutor(ct).ConfigureAwait(false);
            var meta = await _metadataReader(ct).ConfigureAwait(false);
            var safeMessage = SecretRedactor.Redact(result.Message);

            if (result.Status == SyncRunStatus.CloudBlocked || CloudFailureClassifier.IsBlockedFailure(result.FailureKind))
            {
                lock (_stateLock)
                {
                    _lastBlockedAttemptUtc = _utcNowProvider();
                }

                var blockedReason = !string.IsNullOrWhiteSpace(safeMessage)
                    ? safeMessage
                    : CloudFailureClassifier.GetUserMessage(result.FailureKind);

                UpdateSnapshot(prev => prev with
                {
                    ConnectionState = SyncConnectionState.CloudBlocked,
                    IsSyncing = false,
                    LastSyncedUtc = meta?.LastSyncedUtc ?? prev.LastSyncedUtc,
                    ConflictCount = meta?.OpenConflicts ?? prev.ConflictCount,
                    LastRunStatus = SyncRunStatus.CloudBlocked,
                    FailureKind = result.FailureKind,
                    Reason = blockedReason
                });

                return result with { Status = SyncRunStatus.CloudBlocked, Message = blockedReason };
            }

            if (result.Status == SyncRunStatus.Offline)
            {
                var offlineReason = !string.IsNullOrWhiteSpace(safeMessage)
                    ? safeMessage
                    : CloudFailureClassifier.GetUserMessage(result.FailureKind);

                UpdateSnapshot(prev => prev with
                {
                    ConnectionState = SyncConnectionState.Offline,
                    IsSyncing = false,
                    LastSyncedUtc = meta?.LastSyncedUtc ?? prev.LastSyncedUtc,
                    ConflictCount = meta?.OpenConflicts ?? prev.ConflictCount,
                    LastRunStatus = result.Status,
                    FailureKind = result.FailureKind,
                    Reason = offlineReason
                });

                return result with { Message = offlineReason };
            }

            lock (_stateLock)
            {
                _lastBlockedAttemptUtc = null;
            }

            var effectiveLastSynced = result.Status == SyncRunStatus.Success
                ? result.TimestampUtc
                : meta?.LastSyncedUtc ?? result.TimestampUtc;

            var onlineReason = result.Status == SyncRunStatus.PartialFailure
                ? (!string.IsNullOrWhiteSpace(safeMessage) ? safeMessage : "Some records failed to sync.")
                : "Connected to cloud database.";

            UpdateSnapshot(prev => prev with
            {
                ConnectionState = SyncConnectionState.Online,
                IsSyncing = false,
                LastSyncedUtc = effectiveLastSynced,
                ConflictCount = meta?.OpenConflicts ?? result.ConflictCount,
                LastRunStatus = result.Status,
                FailureKind = CloudFailureKind.None,
                Reason = onlineReason
            });

            return result with { Message = safeMessage };
        }
        catch (OperationCanceledException)
        {
            UpdateSnapshot(prev => prev with
            {
                ConnectionState = prev.LastRunStatus switch
                {
                    SyncRunStatus.CloudBlocked => SyncConnectionState.CloudBlocked,
                    SyncRunStatus.Offline => SyncConnectionState.Offline,
                    _ => SyncConnectionState.Online
                },
                IsSyncing = false
            });
            throw;
        }
        catch (Exception ex)
        {
            var kind = CloudFailureClassifier.Classify(ex);
            var blocked = CloudFailureClassifier.IsBlockedFailure(kind);
            var reason = SecretRedactor.Redact(CloudFailureClassifier.GetUserMessage(kind));

            if (blocked)
            {
                lock (_stateLock)
                {
                    _lastBlockedAttemptUtc = _utcNowProvider();
                }
            }

            UpdateSnapshot(prev => prev with
            {
                ConnectionState = blocked ? SyncConnectionState.CloudBlocked : SyncConnectionState.Offline,
                IsSyncing = false,
                LastRunStatus = blocked ? SyncRunStatus.CloudBlocked : SyncRunStatus.Offline,
                FailureKind = kind,
                Reason = reason
            });

            return new SyncResult(
                blocked ? SyncRunStatus.CloudBlocked : SyncRunStatus.Offline,
                0,
                0,
                0,
                0,
                _utcNowProvider(),
                reason,
                kind);
        }
    }

    private static async Task<(DateTime? LastSyncedUtc, int OpenConflicts)?> ReadLocalSyncMetadataSafeAsync(CancellationToken ct)
    {
        try
        {
            await using var db = DbContextFactory.CreateLocal();
            var state = await db.SyncStates
                .AsNoTracking()
                .SingleOrDefaultAsync(s => s.StateId == 1, ct)
                .ConfigureAwait(false);

            DateTime? lastSyncedUtc = (state?.LastPullUtc, state?.LastPushUtc) switch
            {
                (DateTime pull, DateTime push) => pull >= push ? pull : push,
                (DateTime pull, null) => pull,
                (null, DateTime push) => push,
                _ => null
            };

            var openConflicts = await db.SyncConflicts
                .AsNoTracking()
                .CountAsync(c => c.Status == (byte)SyncConflictStatus.Open, ct)
                .ConfigureAwait(false);

            return (lastSyncedUtc, openConflicts);
        }
        catch
        {
            return null;
        }
    }

    private void UpdateSnapshot(Func<SyncStatusSnapshot, SyncStatusSnapshot> updater)
    {
        SyncStatusSnapshot previous;
        SyncStatusSnapshot next;

        lock (_stateLock)
        {
            previous = _currentState;
            next = updater(previous);
            _currentState = next;
        }

        RaiseEvents(previous, next);
    }

    private void RaiseEvents(SyncStatusSnapshot previous, SyncStatusSnapshot next)
    {
        void DispatchAll()
        {
            StateChanged?.Invoke(this, next);

            if (next.ConnectionState != previous.ConnectionState)
            {
                switch (next.ConnectionState)
                {
                    case SyncConnectionState.Online:
                        Online?.Invoke(this, EventArgs.Empty);
                        break;
                    case SyncConnectionState.Offline:
                        Offline?.Invoke(this, EventArgs.Empty);
                        break;
                    case SyncConnectionState.Syncing:
                        Syncing?.Invoke(this, EventArgs.Empty);
                        break;
                    case SyncConnectionState.CloudBlocked:
                        CloudBlocked?.Invoke(this, EventArgs.Empty);
                        break;
                }
            }

            if (next.LastSyncedUtc.HasValue && next.LastSyncedUtc != previous.LastSyncedUtc)
            {
                LastSynced?.Invoke(this, next.LastSyncedUtc.Value);
            }

            if (next.ConflictCount != previous.ConflictCount)
            {
                ConflictCountChanged?.Invoke(this, next.ConflictCount);
            }
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.HasShutdownStarted && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(DispatchAll);
            return;
        }

        DispatchAll();
    }
}
