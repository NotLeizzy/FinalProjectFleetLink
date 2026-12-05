# FleetLink WPF vs WinForms Parity & Test Report (R12)

## 1. Screen & Action Parity by Role

| Role | Module / Screen | WinForms Actions | WPF Page / Dialog | Status | Notes |
|---|---|---|---|---|---|
| **All Roles** | Login | Email/password sign-in, lockout countdown, show/hide password, email remember | `LoginWindow` | Present | Matches WinForms |
| | Shell / Sidebar | Role-based menu via `Permissions.CanAccess`, branch badge, sign out | `MainWindow` | Present | All 12 `Module` values wired; no `InProgressPage` stubs reachable |
| **Administrator** | Dashboard | Branch filter, 14 KPIs, vehicle status chart, expiring items & abnormal fuel grids | `DashboardPage` | Present | Matches WinForms |
| | Users | List, search, include inactive, Add, Edit, Activate/Deactivate (`SetActiveAsync`), Reset Password (`ResetPasswordAsync`) | `AdminListPage(true)`, `AdminEditorDialog`, `ResetPasswordDialog` | Present | `SetActiveAsync`, `ResetPasswordAsync`, and `IncludeInactive` ported in R12; branch/role dropdown filters omitted (covered by search) |
| | Branches | List, search, include inactive, Add, Edit, Activate/Deactivate (`DeactivateAsync` with active-users warning) | `AdminListPage(false)`, `AdminEditorDialog` | Present | `ActivateAsync`/`DeactivateAsync` ported in R12 |
| | Vehicles (ReadOnly) | List, search, status/branch/inactive filters, no edit/add/delete | `VehiclesPage` | Present | Controlled by `Permissions.GetAccessLevel` |
| | Drivers (ReadOnly) | List, search, status/branch/inactive filters, no edit/add/delete | `DriversPage` | Present | Controlled by `Permissions.GetAccessLevel` |
| | Reports | Report selector, branch/date/expiry/vehicle/maintenance filters, grid, totals, CSV export | `ReportsPage` | Present | Matches WinForms |
| **Fleet Manager** | Dashboard | Branch filter, 14 KPIs, vehicle status chart, expiring items & abnormal fuel grids | `DashboardPage` | Present | Matches WinForms |
| | Vehicles | List, search, status/branch/inactive filters, Add, Edit, Activate/Deactivate, Delete | `VehiclesPage`, `VehicleEditorDialog` | Present | Branch-scoped via `BranchFilterService` |
| | Drivers | List, search, status/branch/inactive filters, Add, Edit, Activate/Deactivate, Delete | `DriversPage`, `DriverEditorDialog` | Present | Branch-scoped via `BranchFilterService` |
| | Assignments | List (Current/Ended/All), search, branch filter, Assign, Reassign, End Assignment, expiry warnings | `AssignmentsPage`, `AssignmentEditorDialog`, `EndAssignmentDialog` | Present | Matches WinForms |
| | Maintenance (View-only) | List, search, type/status/branch/date/due/closed filters, details panel, totals, vehicle history, no edit buttons | `MaintenancePage`, `VehicleMaintenanceHistoryDialog` | Present | Inline error banner on branch/load errors |
| | Fuel Monitor (View-only) | List, plate search, branch/date/abnormal filters, summary cards, abnormal pill, vehicle history, no edit buttons | `FuelMonitorPage`, `VehicleFuelHistoryDialog` | Present | Matches WinForms |
| | Reports | Operational + fuel reports, branch/date/expiry/vehicle/maintenance filters, CSV export | `ReportsPage` | Present | Matches WinForms |
| **Dispatcher** | Dashboard | Branch filter, 6 KPIs, trips needing dispatch, late trips | `RoleDashboardPage(Dispatcher)` | Present | Matches WinForms |
| | Shipments | List, search, status/cargo/branch filters, Add, Edit (Pending), Cancel (Pending), `StatusChip` | `ShipmentsPage`, `ShipmentEditorDialog` | Present | Matches WinForms |
| | Trips | List, search, status/vehicle/branch/date filters, New/Edit/Cancel Trip, Manage Shipments, Update Status (Start/Complete), details | `TripsPage`, `TripEditorDialog`, `TripShipmentsDialog`, `TripStatusDialog` | Present | Matches WinForms |
| | Dispatch | Scheduled trip selector, C0–C8 checklist (`DispatchService`), Dispatch button, Dispatched trips list | `DispatchPage` | Present | Matches WinForms |
| **Maintenance Officer** | Dashboard | Branch filter, 6 KPIs, vehicles to service, currently in workshop | `RoleDashboardPage(MaintenanceOfficer)` | Present | Matches WinForms |
| | Maintenance | List, filters, Schedule, Edit, Start Work (trip warning), Record Service (date + odometer), Cancel (reason), Vehicle History | `MaintenancePage`, `MaintenanceDialogs` | Present | Matches WinForms |
| | Reports | Operational & maintenance reports, filters, CSV export | `ReportsPage` | Present | Matches WinForms |
| **Fuel/Finance Clerk** | Dashboard | Branch filter, 6 KPIs, recent fuel entries, abnormal fuel entries | `RoleDashboardPage(FuelFinanceClerk)` | Present | Matches WinForms |
| | Fuel Monitor | List, filters, summary cards, Record Fuel, Edit (within `MaxEditAgeDays`), abnormal flag & warnings, Vehicle History | `FuelMonitorPage`, `FuelLogEditorDialog` | Present | Matches WinForms |
| | Reports | Fuel & cost reports, filters, CSV export | `ReportsPage` | Present | Matches WinForms |

## 2. Build & Test Verification (`FleetLink.Tests` + `testsettings.local.json`)

- **Solution Build**: `dotnet build FinalProjectFleetLink.slnx --no-restore -nodeReuse:false -m:1` — **0 errors** (`FleetLink.Wpf` 0 warnings, 0 errors; 6 `NU1701` warnings from `OpenTK 3.1.0` in WinForms/test projects).
- **Test Suite** (`FleetLink.Tests` against `FleetLinkDB_Test`): **228 passed**, 2 pre-existing Core failures, 11 pre-existing skipped stubs.

| Area / Role Check | Test Suite(s) | Result | Notes |
|---|---|---|---|
| Authentication & Lockout | `AccountTests`, `AccountDiscoveryTests` | **PASS** | Configured accounts verified without logging passwords |
| Role Permissions & Blocked Actions | `PermissionTests` | **PASS** | Verifies allowed & blocked service calls for all 5 roles |
| Branch Scoping (Head Office vs Branch) | `ScopeTests`, `BranchTests` | **PASS** | Verifies branch isolation across services |
| Administrator (Users, Branches) | `BranchTests`, `AccountTests`, `PermissionTests` | **PASS** | |
| Fleet Manager (Vehicles, Drivers, Assignments, Maintenance, Fuel, Reports) | `VehicleDriverTests`, `FleetTests`, `MaintenanceTests`, `FuelTests`, `ReportTests` | **PASS** | |
| Dispatcher (Shipments, Trips, Dispatch Checks, Status Flow) | `DispatchShipmentTripTests`, `DispatchCheckTests`, `TripStatusTests` | **PASS** | |
| Maintenance Officer (Schedule, Start, Record Service, Cancel) | `MaintenanceTests` | **PASS** | |
| Fuel/Finance Clerk (Normal/Abnormal Fuel Logs, Validations, Reports) | `FuelTests`, `ReportTests` | **PASS** | |
| Core Reflection Rule K3 (`DeleteAsync` in `DriverService`/`VehicleService`) | `GeneralTests.K3`, `ReportTests.K3` | **PRE-EXISTING FAIL** | Existing `FleetLink.Core` methods (`DriverService.DeleteAsync`, `VehicleService.DeleteAsync`); left untouched per rules |
