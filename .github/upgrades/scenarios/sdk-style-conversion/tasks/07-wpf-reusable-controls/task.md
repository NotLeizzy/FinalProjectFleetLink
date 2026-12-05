# 07-wpf-reusable-controls: Add reusable WPF controls and async error handling

## Research Findings
- Affects one SDK-style WPF project: `FleetLink.Wpf/FleetLink.Wpf.csproj`, targeting `net10.0-windows`, referencing `FleetLink.Core`, with no additional package references.
- Existing shared status enums are in `FleetLink.Core/Models/Enums.cs`: `VehicleStatus`, `DriverStatus`, `ShipmentStatus`, `TripStatus`, and `MaintenanceStatus`; all persisted values are explicit and must remain unchanged.
- Existing friendly error behavior is `FinalProjectFleetLink.Helpers.ExceptionHelper.ToFriendlyMessage(Exception)` and `GenericFriendlyMessage`; the WPF helper will reference this Core API and call `ExceptionHelper.Log` before displaying errors.
- Existing WPF theme resources include `CardStyle`, `StatusChipStyle`, `NavyBrush`, `MutedBrush`, `AccentOrangeBrush`, `ErrorBrush`, `SuccessBrush`, `WarningBrush`, and `InfoBrush`. New controls will consume these resources and remain package-free.
- `UI.Ui` is WinForms-only and will not be referenced from WPF; `MessageDialog` will return WPF `MessageBoxResult` values directly.
- WPF requires Visual Studio MSBuild for XAML validation; targeted WPF build precedes full solution validation.

## Implementation Scope
- Add reusable XAML controls under `FleetLink.Wpf/Controls`: `PageHeader`, `StatCard`, `SearchBox`, `EmptyState`, `StatusChip`, `DialogWindow`, and `BusyOverlay`.
- Add status converters and a `MessageDialog` helper with Info, Success, Warning, Error, and Confirm methods.
- Add an async service-call helper that owns busy state and uses `ExceptionHelper` for friendly error text and logging.
- Preserve all Core enum names and integer values; no Core source changes are planned.
