# FleetLink WPF Migration Status (R0)

## 1. Windows, Pages, and UserControls in `FleetLink.Wpf`

| Type | Name | Status | Notes |
|---|---|---|---|
| Window | `LoginWindow` | Complete | Async `AuthService.LoginAsync`, lockout countdown, show/hide password, email-only remember preference, opens `MainWindow` |
| Window | `MainWindow` | Complete | Sidebar built via `Permissions.CanAccess`, header/user/branch/sign out, refresh button, routes `Dashboard`, Admin `Users`/`Branches`, and stubs |
| Window | `DialogWindow` | Complete | Reusable modal dialog shell in `Controls/` |
| Window | `AdminEditorDialog` | Partial | Add/Edit User and Add/Edit Branch; missing User activate/deactivate, password reset, and hides/ignores password fields on edit |
| Page (`UserControl`) | `DashboardPage` | Complete | Admin & Fleet Manager dashboard: branch filter, 14 KPIs, vehicle status bar chart, expiring items & abnormal fuel grids |
| Page (`UserControl`) | `RoleDashboardPage` | Complete | Dispatcher, Maintenance Officer & Fuel/Finance Clerk dashboards: branch filter, 6 KPIs, 2 role-specific grids |
| Page (`UserControl`) | `AdminListPage` | Partial | Users & Branches list + search + Add/Edit; missing User `SetActiveAsync`, `ResetPasswordAsync`, branch/role filters; missing Branch `ActivateAsync`/`DeactivateAsync` |
| Page (`UserControl`) | `InProgressPage` | Stub | `"<Module> is not available in the WPF host yet."` placeholder card |
| Control (`UserControl`) | `BusyOverlay` | Complete | Reusable loading overlay |
| Control (`UserControl`) | `EmptyState` | Complete | Reusable empty-state display |
| Control (`UserControl`) | `PageHeader` | Complete | Reusable page title/subtitle header |
| Control (`UserControl`) | `SearchBox` | Complete | Reusable search input |
| Control (`UserControl`) | `StatCard` | Complete | Reusable KPI stat card |
| Control (`UserControl`) | `StatusChip` | Complete | Reusable status badge |

## 2. Sidebar Menu Items per Role (`MainWindow` / `Permissions.CanAccess`)

| Role | Sidebar Menu Item | Access Level | WPF Target | Status |
|---|---|---|---|---|
| **Administrator** | Dashboard | Full | `DashboardPage` | Complete |
| | Users | Full | `AdminListPage(true)` | Partial |
| | Branches | Full | `AdminListPage(false)` | Partial |
| | Vehicles | ReadOnly | `InProgressPage` | Stub |
| | Drivers | ReadOnly | `InProgressPage` | Stub |
| | Reports | Full | `InProgressPage` | Stub |
| **Fleet Manager** | Dashboard | Full | `DashboardPage` | Complete |
| | Vehicles | Full | `InProgressPage` | Stub |
| | Drivers | Full | `InProgressPage` | Stub |
| | Assignments | Full | `InProgressPage` | Stub |
| | Maintenance | ScheduleOnly | `InProgressPage` | Stub |
| | Fuel Monitor | ReadOnly | `InProgressPage` | Stub |
| | Reports | Full | `InProgressPage` | Stub |
| **Dispatcher** | Dashboard | Full | `RoleDashboardPage(Dispatcher)` | Complete |
| | Shipments | Full | `InProgressPage` | Stub |
| | Trips | Full | `InProgressPage` | Stub |
| | Dispatch | Full | `InProgressPage` | Stub |
| **Maintenance Officer** | Dashboard | Full | `RoleDashboardPage(MaintenanceOfficer)` | Complete |
| | Maintenance | Full | `InProgressPage` | Stub |
| | Reports | Full | `InProgressPage` | Stub |
| **Fuel/Finance Clerk** | Dashboard | Full | `RoleDashboardPage(FuelFinanceClerk)` | Complete |
| | Fuel Monitor | Full | `InProgressPage` | Stub |
| | Reports | Full | `InProgressPage` | Stub |

## 3. Missing Screens and Actions Compared to WinForms (`Design/MIGRATION_AUDIT.md`)

- **Administrator**
  - `UsersControl` / `PasswordResetForm`: `BranchFilterService.GetOptionsAsync` filter, `UserService.SetActiveAsync` (activate/deactivate), `UserService.ResetPasswordAsync`.
  - `BranchesControl`: `BranchService.ActivateAsync`, `BranchService.DeactivateAsync`.
  - `VehiclesControl`: Read-only vehicle list + branch/status filters.
  - `DriversControl`: Read-only driver list + branch/status filters.
  - `ReportsControl`: Branch/vehicle filters + `ReportsService.GetReportAsync` (and export/print if applicable).
- **Fleet Manager**
  - `VehiclesControl` + `VehicleForm`: List, branch filter, `CreateAsync`, `UpdateAsync`, `ActivateAsync`, `DeactivateAsync`, `DeleteAsync`.
  - `DriversControl` + `DriverForm`: List, branch filter, `CreateAsync`, `UpdateAsync`, `ActivateAsync`, `DeactivateAsync`, `DeleteAsync`.
  - `AssignmentsControl` + `AssignmentForm`: Current assignments, history, `AssignAsync`, `ReassignAsync`, `EndAssignmentAsync`.
  - `MaintenanceControl` (ScheduleOnly / view-only): View maintenance list, branch filter, schedule maintenance (`MaintenanceService.ScheduleAsync` if permitted by `ScheduleOnly`).
  - `FuelMonitorControl` (ReadOnly) + `VehicleFuelHistoryForm`: View fuel logs, branch/vehicle/trip filters, view vehicle fuel history.
  - `ReportsControl`: Full reports view.
- **Dispatcher**
  - `ShipmentsControl` + `ShipmentForm`: List, branch filter, `CreateAsync`, `UpdateAsync`, `CancelAsync`, `GetSuggestedReferenceAsync`.
  - `TripsControl` + `TripForm` + `TripShipmentsForm`: List, branch/vehicle filters, `CreateAsync`, `UpdateAsync`, `CancelAsync`, `TripStatusService.GetDetailsAsync`, manage trip shipments (`TripShipmentService.GetViewAsync`, `AddAsync`, `RemoveAsync`).
  - `Dispatch`: `DispatchService` dispatch/check workflow dialogs/controls.
- **Maintenance Officer**
  - `MaintenanceControl` + `MaintenanceForm` + `RecordServiceForm`: List, branch filter, `ScheduleAsync`, `EditAsync`, `CancelAsync`, `StartWorkAsync`, `RecordServiceAsync`.
  - `ReportsControl`: Reports view.
- **Fuel/Finance Clerk**
  - `FuelMonitorControl` + `FuelLogForm` + `VehicleFuelHistoryForm`: List, branch/vehicle/trip filters, `AddAsync`, `UpdateAsync`, `GetPreviousFuelLogAsync`, `GetVehicleHistoryAsync`.
  - `ReportsControl`: Fuel and cost reports.

## 4. Solution Build Result

- Command: `dotnet build FinalProjectFleetLink.slnx --no-restore -nodeReuse:false -m:1` (with `DOTNET_CLI_TELEMETRY_OPTOUT=1`)
- Result: **Succeeded with 0 errors** (6 `NU1701` warnings for `OpenTK 3.1.0` / `OpenTK.GLControl 3.1.0` in `FinalProjectFleetLink`, `FleetLink.Tests`, and `FuelEfficiencyTests`).

## 5. `MIGRATION_PROGRESS.md` & Remaining Steps (R1–R13)

- **Last recorded step in `MIGRATION_PROGRESS.md`**: `W4 done` (WPF `LoginWindow` + placeholder `MainWindow`).
- **Remaining steps**: All of **R1 through R13** are still needed:
  - R1 FM Vehicles+Drivers
  - R2 FM Assignments
  - R3 FM Maintenance (view-only)
  - R4 FM Fuel Monitor
  - R5 FM Reports
  - R6 Dispatcher Shipments
  - R7 Dispatcher Trips
  - R8 Dispatcher Dispatch
  - R9 Maintenance Officer Maintenance
  - R10 Clerk Fuel Logs
  - R11 Clerk Fuel and cost reports
  - R12 parity and tests (also covers missing Admin Users/Branches actions)
  - R13 switch over
