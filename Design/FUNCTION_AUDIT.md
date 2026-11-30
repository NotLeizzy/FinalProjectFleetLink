# FleetLink Functional & Security Audit (`FIX A3a`)

Read-only audit across all five roles, screens, and services.

## Cross-Cutting Findings
- **No global exception handler** ([Program.cs](file:///c:/Users/omene/source/repos/FinalProjectFleetLink/Program.cs)): Missing `Application.ThreadException` and `AppDomain.CurrentDomain.UnhandledException`. Unhandled exceptions in `async void` handlers crash the application.
- **Database errors not mapped in services**: Only `DispatchService` catches `DbUpdateException` / `SqlException`. All other services (`BranchService`, `UserService`, `VehicleService`, `DriverService`, `AssignmentService`, `ShipmentService`, `TripService`, `TripShipmentService`, `TripStatusService`, `MaintenanceService`, `MaintenanceWorkService`, `FuelMonitorService`, `ReportsService`, `AuthService`) let raw EF/SQL exceptions (`DbUpdateException`, `SqlException` timeout/connection/FK/unique) bubble to UI `catch` blocks that display `ex.Message`.
- **Unguarded `async void` action handlers**: Several click handlers call `await service.*Async(...)` without `try/catch` (`ShipmentsControl.CancelShipmentButton_Click`, `TripsControl.CancelButton_Click`, `TripShipmentsForm.AddButton_Click`/`RemoveButton_Click`, `TripStatusForm.StartButton_Click`/`CompleteButton_Click`, `MaintenanceControl.Cancel_Click`/`Start_Click`/`Record_Click`).
- **Role/Branch checks in services**: Enforced in all services (`Ensure*`, `Permissions.GetAccessLevel`, `BranchScope.ForCurrentBranch()`, `ValidateBranch`).

---

## 1. Administrator
Screens: `DashboardControl`, `BranchesControl` / `BranchForm`, `UsersControl` / `UserForm` / `PasswordResetForm`, `VehiclesControl`, `DriversControl`, `ReportsControl`.

| Screen / Action | Problem Found | Severity |
|---|---|---|
| Global / All screens | No `Application.ThreadException` / `UnhandledException` handler in `Program.cs`. | High |
| Branches: Add / Edit / Deactivate / Activate | `BranchService` does not catch `DbUpdateException` / `SqlException` (connection/timeout/race unique); UI shows raw `ex.Message`. | Medium |
| Users: Add / Edit / Deactivate / Reset Password | `UserService` does not catch `DbUpdateException` / `SqlException`; UI shows raw `ex.Message`. | Medium |
| Vehicles & Drivers (Read-Only) | View/search/filter work; write buttons hidden & blocked by `VehicleService`/`DriverService`. DB errors show raw `ex.Message`. | Low |
| Reports: View / Export CSV | `ReportsService` does not catch `SqlException` (timeout/connection); UI shows raw `ex.Message`. | Low |
| Dashboard: Filter / Refresh | `DashboardService` does not catch `SqlException`; UI shows raw `ex.Message`. | Low |

---

## 2. Fleet Manager
Screens: `DashboardControl`, `VehiclesControl` / `VehicleForm`, `DriversControl` / `DriverForm`, `AssignmentsControl` / `AssignmentForm`, `MaintenanceControl` (view-only), `FuelMonitorControl` (view-only), `ReportsControl`.

| Screen / Action | Problem Found | Severity |
|---|---|---|
| Vehicles: Add / Edit / Deactivate / Delete | `VehicleService` does not catch `DbUpdateException` / `SqlException` (unique plate race, FK, timeout); UI shows raw `ex.Message`. | Medium |
| Drivers: Add / Edit / Deactivate / Delete | `DriverService` does not catch `DbUpdateException` / `SqlException` (unique license race, FK, timeout); UI shows raw `ex.Message`. | Medium |
| Assignments: Assign / Reassign / End | `AssignmentService` does not catch `DbUpdateException` / `SqlException`; UI shows raw `ex.Message`. | Medium |
| Maintenance (View-only) | Fixed in `FIX A2b` (branch filter populated, edit buttons hidden, inline error shown). `MaintenanceService` still lets `SqlException` bubble. | Low |
| Fuel Monitor (View-only) | `FuelMonitorService` does not catch `SqlException`; UI shows raw `ex.Message`. | Low |
| Reports: View / Export CSV | Same as Administrator (`SqlException` shows raw `ex.Message`). | Low |

---

## 3. Dispatcher
Screens: `DispatcherDashboardControl`, `ShipmentsControl` / `ShipmentForm`, `TripsControl` / `TripForm`, `TripShipmentsForm`, `TripStatusForm`, `DispatchForm`.

| Screen / Action | Problem Found | Severity |
|---|---|---|
| Shipments: Cancel | `ShipmentsControl.CancelShipmentButton_Click` is `async void` with no `try/catch`; DB/unexpected errors crash the app. | High |
| Trips: Cancel | `TripsControl.CancelButton_Click` is `async void` with no `try/catch`; DB/unexpected errors crash the app. | High |
| Trip Shipments: Add / Remove | `TripShipmentsForm.AddButton_Click` and `RemoveButton_Click` are `async void` with no `try/catch`; DB/unexpected errors crash the app. | High |
| Trip Status: Start / Complete | `TripStatusForm.StartButton_Click` and `CompleteButton_Click` are `async void` with no `try/catch`; DB/unexpected errors crash the app. | High |
| Shipments / Trips: Add / Edit | `ShipmentService` and `TripService` do not catch `DbUpdateException` / `SqlException`; UI shows raw `ex.Message`. | Medium |
| Dispatch: Check C1–C7 / Dispatch | `DispatchService` checks C1–C7 and catches unique `DbUpdateException`, but other `SqlException` (timeout/connection) show raw `ex.Message`. | Low |

---

## 4. Maintenance Officer
Screens: `MaintenanceDashboardControl`, `MaintenanceControl`, `MaintenanceForm`, `RecordServiceForm`, `VehicleHistoryForm`, `ReportsControl`.

| Screen / Action | Problem Found | Severity |
|---|---|---|
| Maintenance: Cancel / Start Work / Record Service | `MaintenanceControl.Cancel_Click`, `Start_Click`, and `Record_Click` are `async void` with no `try/catch`; DB/unexpected errors crash the app. | High |
| Maintenance: Schedule / Edit / Complete | `MaintenanceService` and `MaintenanceWorkService` do not catch `DbUpdateException` / `SqlException`; UI shows raw `ex.Message`. | Medium |
| Vehicle History & Dashboard | `SqlException` bubbles as raw `ex.Message`. | Low |
| Reports: View / Export CSV | `SqlException` bubbles as raw `ex.Message`. | Low |

---

## 5. Fuel/Finance Clerk
Screens: `FuelDashboardControl`, `FuelMonitorControl`, `FuelLogForm`, `VehicleFuelHistoryForm`, `ReportsControl`.

| Screen / Action | Problem Found | Severity |
|---|---|---|
| Fuel Monitor: Add / Edit Fuel Log | `FuelMonitorService` does not catch `DbUpdateException` / `SqlException` (connection/timeout/FK); `FuelLogForm` shows raw `ex.Message`. | Medium |
| Fuel Dashboard & Vehicle Fuel History | `SqlException` bubbles as raw `ex.Message`. | Low |
| Reports: Fuel & Cost Reports / Export | `ReportsService` does not catch `SqlException`; UI shows raw `ex.Message`. | Low |
