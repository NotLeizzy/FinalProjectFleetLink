# FleetLink Role & Permissions Code Audit

Scope: Read-only code audit of `FleetLink.Core` and `FleetLink.Wpf` against actual source files. No runtime execution, SQL, or code modifications were performed.

---

## 1. Administrator (`Role.Administrator = 1`)

### 1.1 Navigation
Built in `MainWindow.BuildMenu` (`FleetLink.Wpf/MainWindow.xaml.cs`) by iterating `Enum.GetValues<Module>()` and checking `Permissions.CanAccess(Role.Administrator, module)` (`FleetLink.Core/Helpers/Permissions.cs:L12-49`):
1. **Dashboard** (`Module.Dashboard` -> `DashboardPage` via `MainWindow.CreateDashboardPage`, `FleetLink.Wpf/MainWindow.xaml.cs:L443`)
2. **Users** (`Module.Users` -> `AdminListPage(true)` via `MainWindow.SelectModule`, `FleetLink.Wpf/MainWindow.xaml.cs`)
3. **Branches** (`Module.Branches` -> `AdminListPage(false)` via `MainWindow.SelectModule`, `FleetLink.Wpf/MainWindow.xaml.cs`)
4. **Vehicles** (`Module.Vehicles` -> `VehiclesPage`, read-only UI)
5. **Drivers** (`Module.Drivers` -> `DriversPage`, read-only UI)
6. **Reports** (`Module.Reports` -> `ReportsPage`)

Sidebar footer controls shared across all roles (`MainWindow.xaml` / `MainWindow.xaml.cs`): sync status pill, **Sync now** button (`SyncNowButton_Click`), and **Sign out** (`SignOutButton_Click`).

### 1.2 Actions
- **Dashboard (`DashboardPage`, `FleetLink.Wpf/Pages/DashboardPage.xaml.cs`)**:
  - Change branch filter (`BranchComboBox_SelectionChanged` -> `DashboardService.GetSnapshotAsync`).
  - **Refresh** (`RefreshButton_Click` -> `DashboardService.GetSnapshotAsync`).
  - Click KPI cards (`KpiCard_MouseLeftButtonUp` -> `NavigateRequested`) to jump to `Vehicles`, `Drivers` (filtered `Active`), `Reports` (`TripsSummary`), or `Reports` (`OverdueUpcomingMaintenance`).
  - Quick action buttons: **Users**, **Branches**, **Reports** (`AddQuickAction`).
- **Users (`AdminListPage(true)`, `FleetLink.Wpf/Pages/AdminListPage.xaml.cs`)**:
  - Search & toggle **Include inactive** (client-side filter in `ApplyFilter` after `UserService.GetUsersAsync(null, null, null, includeInactive: true)`).
  - **Add user** (`PrimaryButton_Click` -> `AdminEditorDialog` -> `UserService.CreateAsync`).
  - **Edit** / row double-click (`EditButton_Click` / `Grid_MouseDoubleClick` -> `AdminEditorDialog` -> `UserService.UpdateAsync`).
  - **Deactivate** / **Activate** (`StateButton_Click` -> `UserService.SetActiveAsync`).
  - **Reset Password** (`ResetPasswordButton_Click` -> `ResetPasswordDialog` -> `UserService.ResetPasswordAsync`).
- **Branches (`AdminListPage(false)`, `FleetLink.Wpf/Pages/AdminListPage.xaml.cs`)**:
  - Search & toggle **Include inactive** (`BranchService.GetBranchesAsync`).
  - **Add branch** (`PrimaryButton_Click` -> `AdminEditorDialog` -> `BranchService.CreateAsync`).
  - **Edit** / row double-click (`EditButton_Click` / `Grid_MouseDoubleClick` -> `AdminEditorDialog` -> `BranchService.UpdateAsync`).
  - **Deactivate** / **Activate** (`StateButton_Click` -> `BranchService.DeactivateAsync(branchId, allowActiveUsers: false)` then optionally `allowActiveUsers: true`, or `BranchService.ActivateAsync`).
- **Vehicles (`VehiclesPage`, `FleetLink.Wpf/Pages/VehiclesPage.xaml.cs:L53-61`)**:
  - Search, status filter, branch filter, **Include inactive** (`VehicleService.GetVehiclesAsync`).
  - `Add vehicle`, `Edit`, `Deactivate`/`Activate`, `Delete` buttons are `Visibility.Collapsed` because `Permissions.GetAccessLevel(Role.Administrator, Module.Vehicles) == AccessLevel.ReadOnly`; double-click returns early (`if (!_canEdit ...) return;`).
- **Drivers (`DriversPage`, `FleetLink.Wpf/Pages/DriversPage.xaml.cs:L53-61`)**:
  - Search, status filter, branch filter, **Include inactive** (`DriverService.GetDriversAsync`).
  - `Add driver`, `Edit`, `Deactivate`/`Activate`, `Delete` buttons are `Visibility.Collapsed` (`AccessLevel.ReadOnly`).
- **Reports (`ReportsPage`, `FleetLink.Wpf/Pages/ReportsPage.xaml.cs`)**:
  - Select report and filters -> **Run report** (`RunButton_Click` -> `ReportsService.GetReportAsync`).
  - **Export PDF** (`ExportButton_Click` -> `ReportPdfExporter.Export`).

### 1.3 Enforcement
- **Users (`UserService`, `FleetLink.Core/Services/UserService.cs:L338-346`)**: Enforced both in UI (`MainWindow.SelectModule` checks `Role == Role.Administrator`) and in service (`EnsureAdministrator()` checks `Permissions.CanAccess(user.Role, Module.Users)` on `GetUsersAsync`, `CreateAsync`, `UpdateAsync`, `SetActiveAsync`, `ResetPasswordAsync`).
- **Branches (`BranchService`, `FleetLink.Core/Services/BranchService.cs:L294-309`)**:
  - `GetBranchesAsync`: checks `EnsureAdministrator()` (`Role == Role.Administrator`).
  - `GetActiveBranchesAsync`: checks only `Session.CurrentUser is not null` (allows any logged-in role).
  - `CreateAsync`, `UpdateAsync`, `CheckDeactivationAsync`, `DeactivateAsync`, `ActivateAsync`: check `EnsureHeadOfficeAdministrator()` (`Role == Role.Administrator && IsHeadOffice`).
  - **UI gap**: `AdminListPage(false)` does not hide **Add branch**, **Edit**, or **Deactivate/Activate** when the signed-in Administrator belongs to a specific branch (`!IsHeadOffice`), so clicking those buttons lets the user open the dialog and only fails in `BranchService` with `UnauthorizedAccessException`.
- **Vehicles & Drivers (`VehicleService`, `DriverService`)**: Both UI (`_canEdit` in `VehiclesPage` / `DriversPage`) and service (`EnsureCanEdit()` checking `AccessLevel.Full`, `VehicleService.cs:L377-383`, `DriverService.cs:L335-341`) block Administrator mutations.
- **Reports (`ReportsService`, `FleetLink.Core/Services/ReportsService.cs:L689-707`)**:
  - `EnsureAccess()` checks only `Permissions.CanAccess(user.Role, Module.Reports)`. Fuel reports additionally call `EnsureFuelReportAccess()` (`Module.FuelMonitor`), which blocks Administrator (and Maintenance Officer) even at the service layer.
  - Conversely, `UserAccounts` and all other non-fuel reports have **no** Administrator-specific check in `ReportsService` or `ReportsPage`: `FleetManager`, `MaintenanceOfficer`, and (if calling `ReportsService` directly) `FuelFinanceClerk` can also generate `UserAccounts`.
- **Dashboard (`DashboardService.cs:L165-173`)**: Checks `Permissions.CanAccess(user.Role, Module.Dashboard)` (true for all 5 roles); any role could invoke `DashboardService.GetSnapshotAsync` directly for their branch scope.

### 1.4 Branch Scope
- **Default branch filter**:
  - For Head Office Administrator (`BranchId == null`, `Session.IsHeadOffice == true`): `BranchFilterService.GetOptionsAsync` (`FleetLink.Core/Services/BranchFilterService.cs:L25-39`) prepends `"All branches"` (`BranchId = null`), selected by default (`SelectedIndex = 0`) on `DashboardPage`, `VehiclesPage`, `DriversPage`, and `ReportsPage`. `AdminListPage` shows all users/branches by default (`GetUsersAsync(..., branchId: null, ...)` and `GetBranchesAsync`).
  - For a branch-assigned Administrator (`BranchId != null`, `!IsHeadOffice`): sees only their own branch in `BranchFilterService`, `AdminListPage` (`UserService.GetScopedUserAsync` and `BranchService.GetBranchesAsync` filter `BranchId == currentUser.BranchId`), `VehiclesPage`, `DriversPage`, and `ReportsPage` (`BranchComboBox` collapsed on `ReportsPage.xaml.cs:L41-45`).
- **What Head Office vs branch user sees / cross-branch actions**:
  - Head Office Administrator sees all branches and can create/edit/deactivate/reset users in any branch, and create/edit/deactivate branches (`BranchService`).
  - Branch Administrator can only read/manage users in their own `BranchId` (`UserService.EnsureBranchScope`, `L348-355`), cannot create/edit/deactivate branches (`EnsureHeadOfficeAdministrator`), and cannot perform cross-branch queries (`DashboardService.cs:L51`, `ReportsService.cs:L51`, `UserService.cs:L41` throw `UnauthorizedAccessException`).
  - **UI defect in user editor**: `AdminEditorDialog.LoadBranchesAsync` (`FleetLink.Wpf/Pages/AdminEditorDialog.cs:L62`) unconditionally prepends `Head Office (all branches)` (`BranchId = null`) to the branch dropdown; a branch Administrator can pick it in the UI, which is then rejected by `UserService.EnsureBranchScope`.

### 1.5 Dashboard (`DashboardPage` + `DashboardService`)
- Subtitle: `"Calm system-wide overview across branches"` (`DashboardPage.xaml.cs:L72`).
- **4 KPI StatCards** (`DashboardPage.xaml.cs:L149-156`, `DashboardService.GetSnapshotAsync:L83-109`):
  1. `"Total Vehicles"`: `vehicles.CountAsync()` (non-deleted vehicles; click -> `VehiclesPage`).
  2. `"Active Drivers"`: `drivers.CountAsync(d => d.Status != DriverStatus.Inactive)` (includes `Active`, `OnTrip`, and `OnLeave`, not only `Active`; click -> `DriversPage(DriverStatus.Active)`).
  3. `"Trips Today"`: `trips.CountAsync(t => t.PlannedDeparture >= today && t.PlannedDeparture < today.AddDays(1))` (click -> `ReportsPage(ReportType.TripsSummary)`).
  4. `"Maintenance Due"`: `maintenance.CountAsync(m => m.Status != Completed && m.Status != Cancelled && m.ScheduledDate <= todayDate.AddDays(7))` (click -> `ReportsPage(ReportType.OverdueUpcomingMaintenance)`). Note: uses scheduled date <= 7 days only, not odometer due rules.
- **Quick actions panel** (`DashboardPage.xaml.cs:L73-75`): `"Users"`, `"Branches"`, `"Reports"`.
- **Chart `"Vehicles by status"`** (`DashboardPage.xaml.cs:L200-267`): Bar chart over `Enum.GetValues<VehicleStatus>()` (`Available`, `On Trip`, `In Maintenance`, `Inactive`).
- **List `"Expiring soon"`** (`DashboardPage.xaml.cs:L33-64`, `DashboardService.cs:L120-143`): DataGrid (`Type`, `Name`, `Branch`, `Expiry`) combining `Vehicle.RegistrationExpiry` and `Driver.LicenseExpiry` between `today` and `today + 30 days`, ordered ascending by `ExpiryDate`.

### 1.6 Reports
- **Format**: **PDF only** (`ExportButton_Click` -> `ReportPdfExporter.Export`, `FleetLink.Wpf/Helpers/ReportPdfExporter.cs:L50`). No CSV export exists anywhere in the project.
- **Reports available in UI** (`ReportsPage.BuildReportOptions`, `FleetLink.Wpf/Pages/ReportsPage.xaml.cs:L106-141`):
  1. `Vehicle list` (`VehicleList`)
  2. `Driver list` (`DriverList`)
  3. `Trips summary` (`TripsSummary`)
  4. `Maintenance history` (`MaintenanceHistory`)
  5. `Maintenance cost per vehicle` (`MaintenanceCostPerVehicle`)
  6. `Overdue and upcoming maintenance` (`OverdueUpcomingMaintenance`)
  7. `Vehicles without maintenance in 6 months` (`VehiclesWithoutRecentMaintenance`)
  8. `User accounts` (`UserAccounts`)
  9. `Current assignments` (`CurrentAssignments`)
  10. `Assignment history` (`AssignmentHistory`)
  11. `Expiring documents` (`ExpiringDocuments`)
  - Excluded: all 5 fuel reports (`FuelUsage`, `FuelConsumptionSummary`, `MonthlyFuelCostPerBranch`, `AbnormalFuelReport`, `FuelCostPerTrip`).
- **Branch coverage**: All branches (`branchId = null`) or any single active branch when Head Office (`IsHeadOffice`); own branch only when branch-assigned.

### 1.7 Validation
- **User create/edit/reset (`UserService.cs:L244-336`, `AdminEditorDialog.cs:L65-73`)**:
  - `Email`: required, trimmed, lowercased, max 100 chars, valid `MailAddress` with `.` in host, unique across `db.UserAccounts.IgnoreQueryFilters()`, immutable on update (`Email cannot be changed after the account is created.`).
  - `FullName`: required, trimmed, max 100 chars.
  - `Role`: must be defined in `Role`; cannot change own `Role` (`You cannot change your own role.`); cannot demote or deactivate the last active `Administrator`.
  - `BranchId`: optional (`null` = Head Office; UI shows confirmation dialog if assigning a non-Admin to Head Office, `AdminEditorDialog.cs:L68`). When non-null, branch must exist and have `IsActive == true`.
  - `Password` / `ConfirmPassword` (required on create and reset; skipped on edit): length >= 8, contains at least one `[A-Za-z]` and one `[0-9]`, and `Password == ConfirmPassword`.
  - Deactivate (`SetActiveAsync`): cannot deactivate own account.
- **Branch create/edit/deactivate (`BranchService.cs:L136-292`)**:
  - `BranchCode`: required, trimmed/uppercased, 1–10 chars, `^[A-Z0-9]+$`, unique across `db.Branches.IgnoreQueryFilters()`, immutable on update (`BranchCode cannot be changed after creation.`).
  - `BranchName`: required, trimmed, 1–100 chars.
  - `Address`: optional, trimmed, max 200 chars.
  - Deactivate (`DeactivateAsync`): cannot deactivate Head Office (`BranchCode` equals `"HO"`, case-insensitive, `L244`); blocked if `ActiveVehicles > 0 || ActiveDrivers > 0 || UnfinishedTrips > 0`; if `ActiveUsers > 0`, requires confirmation (`allowActiveUsers: true`).

### 1.8 Offline / Sync Behaviour
- **Allowed offline**: All Administrator UI pages and services (`UserService`, `BranchService`, `VehicleService`, `DriverService`, `DashboardService`, `ReportsService`, `BranchFilterService`) call `DbContextFactory.Create()` (local `FleetLinkDB`) and never check cloud reachability or block when offline or `CloudBlocked`.
- **Sync metadata**: Saves go through `FleetLinkDbContext.SaveChangesAsync()`, which stamps `SyncId`, `LastModified` (UTC), `IsDeleted = false`, and `SyncStatus = Pending (1)` (`FleetLinkDbContext.ApplySyncMetadata`). Background sync is handled independently by `App.SyncCoordinator` (`MainWindow.xaml.cs`).

---

## 2. Fleet Manager (`Role.FleetManager = 2`)

### 2.1 Navigation
Built in `MainWindow.BuildMenu` via `Permissions.CanAccess(Role.FleetManager, module)` (`FleetLink.Core/Helpers/Permissions.cs:L22-32`):
1. **Dashboard** (`Module.Dashboard` -> `DashboardPage`)
2. **Vehicles** (`Module.Vehicles` -> `VehiclesPage`, full access)
3. **Drivers** (`Module.Drivers` -> `DriversPage`, full access)
4. **Assignments** (`Module.Assignments` -> `AssignmentsPage`, full access)
5. **Maintenance** (`Module.Maintenance` -> `MaintenancePage`, view-only UI despite `AccessLevel.ScheduleOnly` in `Permissions.cs:L29`)
6. **Fuel Monitor** (`Module.FuelMonitor` -> `FuelMonitorPage`, read-only UI, `AccessLevel.ReadOnly`)
7. **Reports** (`Module.Reports` -> `ReportsPage`, full access)

### 2.2 Actions
- **Dashboard (`DashboardPage`, `FleetLink.Wpf/Pages/DashboardPage.xaml.cs`)**:
  - Change branch filter (enabled only if `IsHeadOffice`) / **Refresh** (`DashboardService.GetSnapshotAsync`).
  - Click KPI cards -> jump to `Vehicles` (filtered `Available`, `OnTrip`, or `InMaintenance`), `Assignments`, or `FuelMonitor` (`initialAbnormalOnly: true`).
  - Quick actions (`L77-83`): **Vehicles**, **Assignments**, **Reports**.
- **Vehicles (`VehiclesPage`, `FleetLink.Wpf/Pages/VehiclesPage.xaml.cs`, `VehicleEditorDialog.cs`)**:
  - Filter by search text, status, branch, **Include inactive** (`VehicleService.GetVehiclesAsync`).
  - **Add vehicle** (`PrimaryButton_Click` -> `VehicleEditorDialog` -> `VehicleService.CreateAsync`).
  - **Edit** / row double-click (`EditButton_Click` / `Grid_MouseDoubleClick` -> `VehicleEditorDialog` -> `VehicleService.UpdateAsync`).
  - **Deactivate** / **Activate** (`StateButton_Click` -> `VehicleService.DeactivateAsync` / `VehicleService.ActivateAsync`).
  - **Delete** (`DeleteButton_Click` -> `VehicleService.DeleteAsync`).
- **Drivers (`DriversPage`, `FleetLink.Wpf/Pages/DriversPage.xaml.cs`, `DriverEditorDialog.cs`)**:
  - Filter by search text, status, branch, **Include inactive** (`DriverService.GetDriversAsync`).
  - **Add driver** (`PrimaryButton_Click` -> `DriverEditorDialog` -> `DriverService.CreateAsync`).
  - **Edit** / row double-click (`EditButton_Click` / `Grid_MouseDoubleClick` -> `DriverEditorDialog` -> `DriverService.UpdateAsync`).
  - **Deactivate** / **Activate** (`StateButton_Click` -> `DriverService.DeactivateAsync` / `DriverService.ActivateAsync`).
  - **Delete** (`DeleteButton_Click` -> `DriverService.DeleteAsync`).
- **Assignments (`AssignmentsPage`, `FleetLink.Wpf/Pages/AssignmentsPage.xaml.cs`, `AssignmentEditorDialog.cs`, `EndAssignmentDialog`)**:
  - Filter by search text, status (`Current`, `Ended`, `All`), branch (`AssignmentService.GetCurrentAssignmentsAsync` / `GetHistoryAsync`).
  - **Assign** (`PrimaryButton_Click` -> `AssignmentEditorDialog(reassign: false)` -> `AssignmentService.AssignAsync`).
  - **Reassign** / double-click on Current row (`ReassignButton_Click` / `Grid_MouseDoubleClick` -> `AssignmentEditorDialog(reassign: true)` -> `AssignmentService.ReassignAsync`).
  - **End Assignment** on Current row (`EndButton_Click` -> `EndAssignmentDialog` -> `AssignmentService.EndAssignmentAsync`).
- **Maintenance (`MaintenancePage`, `FleetLink.Wpf/Pages/MaintenancePage.xaml.cs:L62-70`)**:
  - Filter by search text, type, status, branch, From/To date, **Overdue / due soon**, **Show completed & cancelled** (`MaintenanceService.GetMaintenanceAsync`), inspect **Maintenance Details** side panel, and click **Vehicle History** / double-click row (`HistoryButton_Click` / `Grid_MouseDoubleClick` -> `MaintenanceService.GetVehicleHistoryAsync`).
  - **Schedule**, **Edit**, **Start Work**, **Record Service**, and **Cancel** buttons are `Visibility.Collapsed` because `MaintenancePage` checks `_isOfficer = user.Role == Role.MaintenanceOfficer` (`L62`).
- **Fuel Monitor (`FuelMonitorPage`, `FleetLink.Wpf/Pages/FuelMonitorPage.xaml.cs:L36-41`)**:
  - Filter by search text, branch, From/To date, **Abnormal only** (`FuelMonitorService.GetAsync`), view 4 summary cards, and click **Vehicle History** / double-click row (`FuelMonitorService.GetVehicleHistoryAsync`).
  - **Record Fuel** and **Edit** buttons are `Visibility.Collapsed` (`_canEdit` requires `AccessLevel.Full`).
- **Reports (`ReportsPage`)**: Run and **Export PDF** (`ReportsService.GetReportAsync`, `ReportPdfExporter.Export`).

### 2.3 Enforcement
- **Vehicles & Drivers (`VehicleService.cs:L369-383`, `DriverService.cs:L327-341`)**: `EnsureCanEdit()` enforces `AccessLevel.Full` (blocks Admin/other roles, permits FleetManager) and `EnsureBranchScope(branchId)` enforces `BranchId == Session.CurrentUser!.BranchId` when `!IsHeadOffice`.
- **Assignments (`AssignmentService.cs:L437-445`)**: `EnsureAccess()` enforces `Permissions.GetAccessLevel(user.Role, Module.Assignments) == AccessLevel.Full` (only FleetManager). Queries use `.ForCurrentBranch()` and `ValidateBranchSelection`.
- **Maintenance (`MaintenanceService.cs:L563-590`, `MaintenanceWorkService.cs:L183-191`)**:
  - `MaintenancePage` hides **Schedule**, **Edit**, and **Cancel** for `FleetManager` (`L62-67`).
  - **Service mismatch**: `MaintenanceService.EnsureScheduleAccess()` (`L572-580`) allows `AccessLevel.ScheduleOnly` as well as `AccessLevel.Full`, so a direct caller with `Role.FleetManager` **can** invoke `ScheduleAsync`, `EditAsync`, `UpdateInProgressNotesAsync`, and `CancelAsync`.
  - `MaintenanceWorkService.StartWorkAsync` and `RecordServiceAsync` strictly require `Role.MaintenanceOfficer` (`EnsureMaintenanceOfficer`, `L183-191`).
- **Fuel Monitor (`FuelMonitorService.cs:L503-520`)**: `EnsureAccess()` allows `AccessLevel.ReadOnly` (`FleetManager`) for `GetAsync` and `GetVehicleHistoryAsync`; `EnsureClerkAccess()` strictly checks `user.Role == Role.FuelFinanceClerk && AccessLevel.Full` on `RecordAsync`, `GetForEditAsync`, `UpdateAsync`.
- **Reports (`ReportsService.cs:L689-707`)**: `EnsureAccess()` checks `Module.Reports`; `EnsureFuelReportAccess()` checks `Module.FuelMonitor` (so FleetManager is allowed all 5 fuel report queries too, except `GetMonthlyFuelCostPerBranchReportAsync` checks `Session.IsHeadOffice` at `L205`). **No service or UI check stops FleetManager from running `UserAccounts` report.**

### 2.4 Branch Scope
- **Default branch filter**: Own branch when `BranchId != null` (`!IsHeadOffice`), or `"All branches"` (`null`) when `IsHeadOffice == true` (`BranchFilterService.GetOptionsAsync`).
- **UI specifics**:
  - `DashboardPage.xaml.cs:L111-114`: explicitly disables `BranchComboBox` (`IsEnabled = false`) when `FleetManager && !IsHeadOffice`.
  - `MaintenancePage.xaml.cs:L83-86` and `FuelMonitorPage.xaml.cs:L54-57` and `ReportsPage.xaml.cs:L41-45`: collapse branch filter combo when `!Session.IsHeadOffice`.
  - `VehiclesPage`, `DriversPage`, `AssignmentsPage`: keep branch filter visible with single own-branch item for branch users.
- **What branch user vs no-branch user sees**:
  - Branch Fleet Manager (`BranchId != null`): restricted to own `BranchId` via `.ForCurrentBranch()` (`FleetLink.Core/Helpers/BranchScope.cs`) and `EnsureBranchScope` / `ValidateBranch` checks across all services. Cannot view or mutate another branch's vehicles, drivers, assignments, maintenance, fuel logs, or reports.
  - Head Office Fleet Manager (`BranchId == null`): `Session.IsHeadOffice == true`, sees **all** branches (`ForCurrentBranch()` returns unfiltered query) and can create/edit/assign/reassign/report across all branches, including `MonthlyFuelCostPerBranch` report (`ReportsPage.xaml.cs:L132-135`, `ReportsService.cs:L205`).
- **Cross-branch action gaps**:
  - `DashboardService.GetSnapshotAsync` (`L63-70`): does not call `.ForCurrentBranch()` on `vehicles`, `drivers`, `trips`, `currentAssignments`, relying on `if (!user.IsHeadOffice && branchId != user.BranchId)` (`L51`) + `if (branchId.HasValue)` (`L72`).
  - `ReportsService`: `GetVehicleReportAsync`, `GetDriverReportAsync`, `GetTripReportAsync`, `GetAssignmentReportAsync`, `GetExpiringDocumentsReportAsync`, `GetUserReportAsync` omit `.ForCurrentBranch()`, relying on `ReportsService.GetReportAsync` (`L51`) rejecting `branchId != user.BranchId` when `!user.IsHeadOffice`.

### 2.5 Dashboard (`DashboardPage` + `DashboardService`)
- Subtitle: `"Branch operations overview | " + (Session.IsHeadOffice ? "All branches" : Session.CurrentUser?.FullName)` (`DashboardPage.xaml.cs:L79`).
- **5 KPI StatCards** (`DashboardPage.xaml.cs:L157-164`, `DashboardService.GetSnapshotAsync:L85-98`):
  1. `"Available"`: `vehicles.CountAsync(v => v.Status == Available)` -> `VehiclesPage(VehicleStatus.Available)`.
  2. `"On Trip"`: `vehicles.CountAsync(v => v.Status == OnTrip)` -> `VehiclesPage(VehicleStatus.OnTrip)`.
  3. `"In Maintenance"`: `vehicles.CountAsync(v => v.Status == InMaintenance)` -> `VehiclesPage(VehicleStatus.InMaintenance)`.
  4. `"Vehicles Without Driver"`: `vehicles.CountAsync(v => v.Status != Inactive && !currentAssignments.Any(a => a.VehicleId == v.VehicleId))` -> `AssignmentsPage`.
  5. `"Abnormal Fuel Flags"`: `fuelLogs.CountAsync(l => l.IsAbnormal && l.FuelDate >= today.AddDays(-30))` -> `FuelMonitorPage(initialAbnormalOnly: true)`.
- **Quick actions panel** (`DashboardPage.xaml.cs:L80-82`): `"Vehicles"`, `"Assignments"`, `"Reports"`.
- **Chart `"Vehicles by status"`**: Bar chart of `VehicleStatus` counts (`Available`, `On Trip`, `In Maintenance`, `Inactive`).
- **List `"Expiring soon"`**: Vehicle registrations and driver licenses expiring between `today` and `today + 30 days`.

### 2.6 Reports
- **Format**: **PDF only** (`ReportPdfExporter.Export`). No CSV export exists.
- **Reports available in UI** (`ReportsPage.BuildReportOptions`, `FleetLink.Wpf/Pages/ReportsPage.xaml.cs:L106-141`):
  - All 11 non-fuel reports (`VehicleList`, `DriverList`, `TripsSummary`, `MaintenanceHistory`, `MaintenanceCostPerVehicle`, `OverdueUpcomingMaintenance`, `VehiclesWithoutRecentMaintenance`, `UserAccounts`, `CurrentAssignments`, `AssignmentHistory`, `ExpiringDocuments`).
  - Plus fuel reports (`FuelUsage`, `FuelConsumptionSummary`, `AbnormalFuelReport`, `FuelCostPerTrip`, and `MonthlyFuelCostPerBranch` only if `Session.IsHeadOffice`).
- **Branch coverage**: Own branch if assigned to a branch; all branches (default) or selected branch if Head Office (`BranchId == null`).

### 2.7 Validation
- **Vehicle form (`VehicleEditorDialog.cs`, `VehicleService.Validate`, `CreateAsync`, `UpdateAsync`, `DeactivateAsync`)**:
  - `PlateNo`: required, trimmed/uppercased, 1–15 chars, unique across `Vehicles.IgnoreQueryFilters()`.
  - `VehicleType`, `Status`: must be defined enum values (create always sets `VehicleStatus.Available`).
  - `MakeModel`: optional, max 100 chars.
  - `CapacityKg`: `> 0`; `ExpectedKmPerLiter`: `> 0`; `CurrentOdometer`: `>= 0`.
  - `RegistrationExpiry`: required (`!= default`); cannot be `< today` unless `Status == Inactive`.
  - `BranchId`: required (`> 0`), branch must exist and `IsActive == true`, within branch scope.
  - Update/Deactivate blocks (`VehicleService.GetBlockingReason`): cannot change branch, set `Inactive`, or `DeactivateAsync` if vehicle has `Scheduled`/`Dispatched`/`InTransit` trips or `InProgress` maintenance.
  - Delete (`VehicleService.DeleteAsync`): if related trips, assignments, maintenances, or fuel logs exist, falls back to setting `Status = Inactive` (unless blocked by `GetBlockingReason`); only calls `db.Vehicles.Remove` (soft-deleted by `DbContext`) when no related records exist.
- **Driver form (`DriverEditorDialog.cs`, `DriverService.Validate`, `CreateAsync`, `UpdateAsync`, `DeactivateAsync`, `DeleteAsync`)**:
  - `FullName`: required, trimmed, 1–100 chars.
  - `LicenseNo`: required, trimmed/uppercased, 1–30 chars, unique across `Drivers.IgnoreQueryFilters()`.
  - `ContactNo`: optional, max 20 chars.
  - `LicenseExpiry`: required; cannot be `< today` unless `Status == Inactive`.
  - `BranchId`: required (`> 0`), active branch within scope; `Status` defined enum (create sets `DriverStatus.Active`).
  - Blocks branch change, setting `Inactive`, or `DeactivateAsync` if driver has `Scheduled`/`Dispatched`/`InTransit` trips (`DriverService.GetBlockingReason`). `DeleteAsync` sets `Inactive` if related trips or assignments exist, else `db.Drivers.Remove` (soft-deleted by `DbContext`).
- **Assignment forms (`AssignmentEditorDialog.cs`, `EndAssignmentDialog`, `AssignmentService.cs`)**:
  - `AssignAsync` / `ReassignAsync`: valid `VehicleId > 0`, `DriverId > 0`, `StartDate != default` and `<= today + 30 days`; vehicle and driver must exist in scope, neither `Inactive`, and both must have the **same `BranchId`** (`vehicle.BranchId != driver.BranchId` rejected).
  - Uniqueness/concurrency rules: vehicle and driver cannot already have another active (`EndDate == null`) assignment (`HasCurrentVehicleAssignmentAsync`, `HasCurrentDriverAssignmentAsync`).
  - Reassign / End rules: `EnsureNoUnfinishedTripAsync` blocks reassigning or ending an assignment if vehicle or current driver has any `Scheduled`/`Dispatched`/`InTransit` trip (`InvalidOperationException`); new driver must differ from current driver; `EndAssignmentAsync` requires `EndDate >= assignment.StartDate` and `EndDate <= today`; `ReassignAsync` sets old assignment `EndDate` to `StartDate - 1` (clamped so it is not before `current.StartDate`).
  - Expiry confirmation: if `vehicle.RegistrationExpiry < StartDate` or `driver.LicenseExpiry < StartDate`, requires `confirmWarnings: true` (UI shows `Expiry Warning` confirmation dialog).

### 2.8 Offline / Sync Behaviour
- **Allowed offline**: All Fleet Manager pages and services (`VehicleService`, `DriverService`, `AssignmentService`, `MaintenanceService`, `FuelMonitorService`, `DashboardService`, `ReportsService`) read/write only local `FleetLinkDB` via `DbContextFactory.Create()`. None check cloud reachability. All mutations stamp `SyncId`, `LastModified` (UTC), `SyncStatus = Pending (1)` (and `IsDeleted = true` for `Remove` in `DeleteAsync` when no child rows exist).

---

## 3. Dispatcher (`Role.Dispatcher = 3`)

### 3.1 Navigation
Built in `MainWindow.BuildMenu` via `Permissions.CanAccess(Role.Dispatcher, module)` (`FleetLink.Core/Helpers/Permissions.cs:L33-38`):
1. **Dashboard** (`Module.Dashboard` -> `RoleDashboardPage(Role.Dispatcher)` via `MainWindow.CreateDashboardPage`, `FleetLink.Wpf/MainWindow.xaml.cs:L437-441`)
2. **Shipments** (`Module.Shipments` -> `ShipmentsPage`)
3. **Trips** (`Module.Trips` -> `TripsPage`)
4. **Dispatch** (`Module.Dispatch` -> `DispatchPage`)

Excluded: `Users`, `Branches`, `Vehicles`, `Drivers`, `Assignments`, `Maintenance`, `FuelMonitor`, and `Reports`.

### 3.2 Actions
- **Dashboard (`RoleDashboardPage(Role.Dispatcher)`, `FleetLink.Wpf/Pages/RoleDashboardPage.xaml.cs`)**:
  - Change branch filter (enabled only if `IsHeadOffice`) / **Refresh** (`DispatcherDashboardService.GetSnapshotAsync`).
  - Click KPI cards -> all 4 cards navigate to `Module.Trips` (`Trips In Transit` passes `TripStatus.InTransit` filter; the other 3 pass no filter).
  - Quick actions (`L47-53`): **Shipments**, **Trips**, **Dispatch**.
- **Shipments (`ShipmentsPage`, `FleetLink.Wpf/Pages/ShipmentsPage.xaml.cs`, `ShipmentEditorDialog.cs`)**:
  - Filter by search text, status, cargo type, branch (`ShipmentService.GetShipmentsAsync`).
  - **Add shipment** (`PrimaryButton_Click` -> `ShipmentEditorDialog` -> `ShipmentService.CreateAsync`; pre-fills reference via `ShipmentService.GetSuggestedReferenceAsync`).
  - **Edit** / row double-click on Pending shipment (`EditButton_Click` / `Grid_MouseDoubleClick` -> `ShipmentService.GetByIdAsync` -> `ShipmentEditorDialog` -> `ShipmentService.UpdateAsync`).
  - **Cancel Shipment** on Pending shipment (`CancelShipmentButton_Click` -> `ShipmentService.CancelAsync`).
- **Trips (`TripsPage`, `FleetLink.Wpf/Pages/TripsPage.xaml.cs`, `TripEditorDialog.cs`, `TripShipmentsDialog.cs`, `TripStatusDialog`)**:
  - Filter by search text, status, vehicle (`LookupService.GetAvailableVehiclesAsync`), branch, From/To planned departure dates, **Show completed/cancelled** (`TripService.GetTripsAsync`), and view **Trip Details** panel (`TripStatusService.GetDetailsAsync`).
  - **New Trip** (`NewTripButton_Click` -> `TripEditorDialog` -> `TripService.CreateAsync`).
  - **Edit** / double-click on Scheduled trip (`EditButton_Click` / `Grid_MouseDoubleClick` -> `TripService.GetByIdAsync` -> `TripEditorDialog` -> `TripService.UpdateAsync`).
  - **Cancel Trip** on Scheduled or Dispatched trip (`CancelTripButton_Click` -> `TripService.CancelAsync`).
  - **Manage Shipments** on any selected trip (`ManageShipmentsButton_Click` -> `TripShipmentsDialog` -> `TripShipmentService.GetViewAsync`, `AddAsync`, `RemoveAsync`; buttons disabled unless trip is `Scheduled`).
  - **Update Status** on `Dispatched` or `InTransit` trip (`UpdateStatusButton_Click` -> `TripStatusDialog` -> `TripStatusService.StartAsync` or `CompleteAsync`).
- **Dispatch (`DispatchPage`, `FleetLink.Wpf/Pages/DispatchPage.xaml.cs`)**:
  - Filter branch (`BranchFilter_SelectionChanged`), select Scheduled trip (`TripComboBox_SelectionChanged` -> `DispatchService.RunChecksAsync`), click **Re-check** (`RecheckButton_Click` -> `DispatchService.RunChecksAsync`), click **Dispatch** (`DispatchButton_Click` -> `DispatchService.DispatchAsync`), view **Dispatched Trips** bottom grid (`TripService.GetTripsAsync(TripStatus.Dispatched, ...)`).

### 3.3 Enforcement
- **Dashboard (`DispatcherDashboardService.cs:L113-122`)**: Enforces `Permissions.GetAccessLevel(user.Role, Module.Dashboard) == AccessLevel.Full && user.Role == Role.Dispatcher`.
- **Shipments (`ShipmentService.cs:L322-330`)**: `EnsureDispatcherAccess()` enforces `Permissions.GetAccessLevel(user.Role, Module.Shipments) == AccessLevel.Full` (Dispatcher only).
- **Trips & Trip Shipments & Trip Status & Lookups (`TripService.cs:L366-374`, `TripShipmentService.cs:L279-287`, `TripStatusService.cs:L188-196`, `LookupService.cs:L135-143`)**: All enforce `Permissions.GetAccessLevel(user.Role, Module.Trips) == AccessLevel.Full` (or `!= None` in `LookupService`), permitting Dispatcher only.
- **Dispatch (`DispatchService.cs:L216-224`)**: Enforces `Permissions.GetAccessLevel(user.Role, Module.Dispatch) == AccessLevel.Full` (Dispatcher only).

### 3.4 Branch Scope
- **Default branch filter**: Own branch when `BranchId != null` (`BranchComboBox` disabled on `RoleDashboardPage.xaml.cs:L124`, `BranchFilter` collapsed on `ShipmentsPage`, `TripsPage`, `DispatchPage` when `!Session.IsHeadOffice`), or `"All branches"` (`null`) when `IsHeadOffice`.
- **What branch user vs no-branch user sees**:
  - Branch Dispatcher (`BranchId != null`): `BranchScope.ForCurrentBranch()` (`FleetLink.Core/Helpers/BranchScope.cs:L31-45`) restricts `Shipment` to `shipment.BranchId == BranchId` and `Trip` to `trip.OriginBranchId == BranchId`. A branch Dispatcher **cannot** see trips incoming from another branch (even if `DestinationBranchId` is their branch). `LookupService.GetActiveBranchesAsync` (`L109-125`) also returns only their own branch, so `DestinationBranch` in `TripEditorDialog` can only be set to their own branch or `"None / outside the branch network"`.
  - Head Office Dispatcher (`BranchId == null`): sees and manages shipments, trips, and dispatches across all branches.
- **Cross-branch action safeguards**:
  - `ShipmentService.CreateAsync` / `UpdateAsync` calls `ValidateBranch(normalized.BranchId)` (`L137, L169`).
  - `TripService.CreateAsync` / `UpdateAsync` does not call `ValidateBranch(request.OriginBranchId)` directly, but `ValidateResourcesAsync` (`L253-266`) loads vehicle/driver with `.ForCurrentBranch()` and enforces `vehicle.BranchId == request.OriginBranchId && driver.BranchId == request.OriginBranchId`, preventing cross-branch trip creation.
  - `TripShipmentService.AddAsync` (`L141`) checks `shipment.BranchId == trip.OriginBranchId` so cross-branch shipments cannot be loaded onto a trip even by a Head Office Dispatcher.

### 3.5 Dashboard (`RoleDashboardPage` + `DispatcherDashboardService`)
- Title: `"Dispatch dashboard"`; Subtitle: `"Current operational activity"` (Head Office) or `"Branch operations | {FullName}"` (`RoleDashboardPage.xaml.cs:L31-37`).
- **4 KPI StatCards shown in UI** (`RoleDashboardPage.xaml.cs:L155-163`, `DispatcherDashboardService.cs:L62-72`):
  1. `"Trips Today"`: `trips.CountAsync(t => t.Status == Scheduled && t.PlannedDeparture >= today && t.PlannedDeparture < tomorrow)` -> `TripsPage`.
  2. `"Trips In Transit"`: `trips.CountAsync(t => t.Status == InTransit)` -> `TripsPage(TripStatus.InTransit)`.
  3. `"Available Vehicles"`: `vehicles.CountAsync(v => v.Status == Available)` -> `TripsPage`.
  4. `"Active Drivers"`: `drivers.CountAsync(d => d.Status == Active)` -> `TripsPage`.
- **Quick actions**: `"Shipments"`, `"Trips"`, `"Dispatch"`.
- **UI omission**: `DispatcherDashboardService` also queries `PendingShipments`, `CompletedToday`, `TripsNeedingDispatch` (Scheduled departing within next 24h), and `LateTrips` (InTransit with `PlannedArrival < now`), but `RoleDashboardPage` (`L49`) collapses `ListCard` for Dispatcher and never displays those 2 KPIs or 2 lists.

### 3.6 Reports
- **None**: `Role.Dispatcher` has `AccessLevel.None` on `Module.Reports` (`Permissions.cs:L33-38`) and no report navigation or export UI.

### 3.7 Validation
- **Shipment (`ShipmentEditorDialog.cs`, `ShipmentService.cs:L133-286`, `ReferenceNumberGenerator.cs`)**:
  - `BranchId`: must be an active branch within branch scope.
  - `ReferenceNo`: required, trimmed/uppercased, max 30 chars, unique across `Shipments.IgnoreQueryFilters()` (note: `ReferenceNumberGenerator.IsValidFormat` enforces `SH-yyyyMMdd-<DEVICE>-0001` or `SH-yyyyMMdd-0001`, **but** `ShipmentService.ValidateRequest` does **not** call `ReferenceNumberGenerator.Normalize` or `IsValidFormat` — any non-empty `<=30` char string is accepted).
  - `Description`: optional, max 200 chars; `WeightKg`: `> 0` and `<= 99999999.99m`.
  - `CargoType`: defined enum; `Origin` & `Destination`: required, max 150 chars each.
  - Edit / Cancel: only allowed when `Status == ShipmentStatus.Pending`.
- **Trip (`TripEditorDialog.cs`, `TripService.cs:L135-338`)**:
  - `OriginBranchId`: `> 0`, active branch; `Origin` & `Destination`: required, max 150 chars.
  - `VehicleId > 0`, `DriverId > 0`: neither `Inactive`, both must belong to `OriginBranchId`, and no overlapping `Scheduled`/`Dispatched`/`InTransit` trip for either resource (`trip.PlannedDeparture < request.PlannedArrival && request.PlannedDeparture < trip.PlannedArrival`). Note: `OnLeave` drivers and `OnTrip`/`InMaintenance` vehicles are **not** blocked from scheduling (returns `Warning = vehicle.Status != Available`, prompting confirmation in `TripEditorDialog.cs:L226-229`).
  - `PlannedDeparture`: must be `>= DateTime.Now.AddMinutes(-5)`; `PlannedArrival`: must be `> PlannedDeparture`.
  - `DistanceKm`: optional, `>= 0` and `<= 999999.99m`. (UI quirk in `TripEditorDialog.cs:L65`: opening Edit Trip resets the distance box to `"0"` and saves `<= 0` as `null`.)
  - Edit: only `Scheduled` trips; Cancel: only `Scheduled` or `Dispatched` trips (clears `trip.Shipments`, resets shipments to `Pending`, and if `Dispatched` resets vehicle to `Available` and driver to `Active`).
- **Trip Shipments (`TripShipmentService.cs:L126-259`)**:
  - Trip must be `Scheduled`; shipment must be `Pending`, in `trip.OriginBranchId`, not already on another active trip.
  - Enforces **C5** (`TotalWeightKg + shipment.WeightKg <= vehicle.CapacityKg`) and **C6** (`ColdChain` -> `Refrigerated` vehicle only; `Oversized` -> `WingVan` or `TrailerTruck` only).
  - Re-adding a previously removed shipment restores the soft-deleted `TripShipment.IsDeleted = false` (`L172-178`).
- **Trip Status (`TripStatusService.cs:L35-128`)**:
  - `StartAsync`: `Dispatched` -> `InTransit` (sets `ActualDeparture = DateTime.Now` and all trip shipments -> `InTransit`).
  - `CompleteAsync`: `InTransit` -> `Completed` (requires `distanceKm` either `null` or `> 0 && <= 999999.99m`, requires `DateTime.Now > ActualDeparture`, sets `ActualArrival = DateTime.Now`, shipments -> `Delivered`, vehicle -> `Available`, driver -> `Active`).
- **Dispatch (`DispatchService.cs`)**: Runs checks `C0`–`C8` inside a DB transaction (details in Section C).

### 3.8 Offline / Sync Behaviour
- **Allowed offline**: All Dispatcher services (`ShipmentService`, `TripService`, `TripShipmentService`, `TripStatusService`, `DispatchService`, `LookupService`, `DispatcherDashboardService`) read/write local `FleetLinkDB` only via `DbContextFactory.Create()`. No cloud check blocks any operation.
- **Sync ID collision mitigation**: `ReferenceNumberGenerator` (`FleetLink.Core/Services/ReferenceNumberGenerator.cs:L29-46`) includes `DeviceIdentity.GetDeviceTag()` (`SH-yyyyMMdd-<DEVICETAG>-0001`) to avoid cross-device reference collisions while offline.

---

## 4. Maintenance Officer (`Role.MaintenanceOfficer = 4`)

### 4.1 Navigation
Built in `MainWindow.BuildMenu` via `Permissions.CanAccess(Role.MaintenanceOfficer, module)` (`FleetLink.Core/Helpers/Permissions.cs:L39-41`):
1. **Dashboard** (`Module.Dashboard` -> `RoleDashboardPage(Role.MaintenanceOfficer)`)
2. **Maintenance** (`Module.Maintenance` -> `MaintenancePage`, full officer controls enabled)
3. **Reports** (`Module.Reports` -> `ReportsPage`, full access)

Excluded: `Users`, `Branches`, `Vehicles`, `Drivers`, `Assignments`, `Shipments`, `Trips`, `Dispatch`, `FuelMonitor`.

### 4.2 Actions
- **Dashboard (`RoleDashboardPage(Role.MaintenanceOfficer)`, `FleetLink.Wpf/Pages/RoleDashboardPage.xaml.cs`)**:
  - Change branch filter (enabled only if `IsHeadOffice`) / **Refresh** (`MaintenanceDashboardService.GetSnapshotAsync`).
  - Click KPI cards -> jump to `MaintenancePage(MaintenanceStatus.InProgress)` or `MaintenancePage(initialDueOnly: true)`.
  - Quick actions (`L62`): **Maintenance**.
- **Maintenance (`MaintenancePage`, `FleetLink.Wpf/Pages/MaintenancePage.xaml.cs`, `MaintenanceDialogs.cs`)**:
  - Filter by search text, type (`MaintenanceType`), status (`MaintenanceStatus`), branch, From/To `ScheduledDate`, **Overdue / due soon**, **Show completed & cancelled** (`MaintenanceService.GetMaintenanceAsync`).
  - **Schedule** (`ScheduleButton_Click` -> `MaintenanceEditorDialog` -> `MaintenanceService.ScheduleAsync`).
  - **Edit** on `Scheduled` record (`EditButton_Click` -> `MaintenanceEditorDialog` -> `MaintenanceService.EditAsync`).
  - **Start Work** on `Scheduled` record (`StartButton_Click` -> `MaintenanceWorkService.StartWorkAsync`, showing a warning dialog if the vehicle has `Scheduled` trips within `MaintenanceDueSettings.DueSoonDays` = 7 days).
  - **Record Service** on `InProgress` record (`RecordButton_Click` -> `RecordServiceDialog` -> `MaintenanceWorkService.RecordServiceAsync`; if `MaintenanceType.Preventive`, prompts to schedule next preventive service pre-filled `+3 months` and `+5000 km`).
  - **Cancel** on `Scheduled` or `InProgress` record (`CancelButton_Click` -> `CancelMaintenanceDialog` -> `MaintenanceService.CancelAsync`).
  - **Vehicle History** / double-click row (`HistoryButton_Click` / `Grid_MouseDoubleClick` -> `MaintenanceService.GetVehicleHistoryAsync` -> `VehicleMaintenanceHistoryDialog`).
- **Reports (`ReportsPage`)**: Run and **Export PDF** (`ReportsService.GetReportAsync`, `ReportPdfExporter.Export`).

### 4.3 Enforcement
- **Dashboard (`MaintenanceDashboardService.cs:L119-126`)**: Checks `Permissions.GetAccessLevel(user.Role, Module.Maintenance) != AccessLevel.None` (allows both `MaintenanceOfficer` and `FleetManager` to call `MaintenanceDashboardService.GetSnapshotAsync` directly).
- **Maintenance (`MaintenanceService.cs:L563-590`, `MaintenanceWorkService.cs:L183-191`)**:
  - `GetMaintenanceAsync`, `GetByIdAsync`, `GetVehicleHistoryAsync`: `EnsureViewAccess()` (`Module.Maintenance != None`, allows `MaintenanceOfficer` and `FleetManager`).
  - `GetVehicleOptionsAsync`, `ScheduleAsync`, `EditAsync`, `UpdateInProgressNotesAsync`, `CancelAsync`: `EnsureScheduleAccess()` (`AccessLevel.Full or AccessLevel.ScheduleOnly` — permits `MaintenanceOfficer` **and** `FleetManager` at the service layer, even though UI hides those buttons from `FleetManager`).
  - `MaintenanceWorkService.StartWorkAsync` & `RecordServiceAsync` (used by `MaintenancePage`) and `MaintenanceService.StartWorkAsync` & `RecordServiceAsync` (legacy duplicate methods): enforce `user.Role == Role.MaintenanceOfficer && AccessLevel == Full`.
- **Reports (`ReportsService.cs:L689-707`)**:
  - `EnsureFuelReportAccess()` blocks Maintenance Officer from the 5 fuel reports (`Module.FuelMonitor == None`).
  - **Overly broad report access**: `ReportsPage.BuildReportOptions` (`L110-126`) only excludes `FuelFinanceClerk`, so Maintenance Officer sees and can export all 11 non-fuel reports in UI — **including `UserAccounts`, `VehicleList`, `DriverList`, `TripsSummary`, `CurrentAssignments`, `AssignmentHistory`, and `ExpiringDocuments`** — and `ReportsService` enforces no per-report role restriction on them.

### 4.4 Branch Scope
- **Default branch filter**: Own branch when `BranchId != null` (`BranchComboBox` disabled on `RoleDashboardPage.xaml.cs:L124`, `BranchFilter` collapsed on `MaintenancePage.xaml.cs:L83-86` and `ReportsPage.xaml.cs:L41-45`), or `"All branches"` (`null`) when `IsHeadOffice == true`.
- **What branch user vs no-branch user sees**:
  - Branch Maintenance Officer (`BranchId != null`): `Maintenance.ForCurrentBranch()` filters `maintenance.Vehicle.BranchId == BranchId` (`BranchScope.cs:L47-53`); `ValidateBranch` rejects any other `branchId`.
  - Head Office Maintenance Officer (`BranchId == null`): sees and manages maintenance across all branches, and can run the 11 non-fuel reports for `"All branches"` or any selected branch (note: `UserAccounts` report for a Head Office Maintenance Officer returns users across all branches).

### 4.5 Dashboard (`RoleDashboardPage` + `MaintenanceDashboardService`)
- Title: `"Maintenance dashboard"`; Subtitle: `"Current operational activity"` (Head Office) or `"Branch operations | {FullName}"`.
- **2 KPI StatCards shown in UI** (`RoleDashboardPage.xaml.cs:L165-174`, `MaintenanceDashboardService.cs:L62-99`):
  1. `"In Maintenance"`: `records.Count(m => m.Status == InProgress)` -> `MaintenancePage(MaintenanceStatus.InProgress)`.
  2. `"Maintenance Due"`: `VehiclesToService.Count` (active `Scheduled`/`InProgress` records that are `IsBlocking` now, scheduled `<= today + 7 days`, or `DueOdometer <= CurrentOdometer + 500 km`) -> `MaintenancePage(initialDueOnly: true)`.
- **Quick actions**: `"Maintenance"`.
- **List `"Vehicles with maintenance due"`**: Columns `Plate No`, `What is Due` (`MaintenanceType`), `Due State` (`Overdue` / `DueSoon` / `Ok`), `Due Date` (`ScheduledDate`), `Branch` (`BranchName`), sorted by `DueState == Overdue` desc, `Max(DaysOverdue, KmOverdue)` desc, `ScheduledDate` asc.
- **Service data unused by UI**: `MaintenanceDashboardService` also calculates `Overdue`, `DueWithinSevenDays`, `DueWithinFiveHundredKm`, `CompletedThisMonth`, `CostThisMonth`, `CurrentlyInWorkshop`, and `MonthlyCosts` (last 6 months), which `RoleDashboardPage` never displays.

### 4.6 Reports
- **Format**: **PDF only** (`ReportPdfExporter.Export`). No CSV export exists.
- **Reports available in UI** (`ReportsPage.BuildReportOptions`, `FleetLink.Wpf/Pages/ReportsPage.xaml.cs:L110-126`):
  - All 11 non-fuel reports: `VehicleList`, `DriverList`, `TripsSummary`, `MaintenanceHistory`, `MaintenanceCostPerVehicle`, `OverdueUpcomingMaintenance`, `VehiclesWithoutRecentMaintenance`, `UserAccounts`, `CurrentAssignments`, `AssignmentHistory`, `ExpiringDocuments`. (Excludes the 5 fuel reports.)
- **Branch coverage**: Own branch when branch-assigned; all branches or chosen branch when Head Office (`BranchId == null`).

### 4.7 Validation
- **Schedule / Edit Maintenance (`MaintenanceEditorDialog.cs`, `MaintenanceService.cs:L223-300, L498-538`)**:
  - `VehicleId > 0`: vehicle must exist in scope and not be `Inactive` (`VehicleStatus.Inactive` rejected).
  - `MaintenanceType`: valid enum (`Preventive`, `Repair`, `Inspection`).
  - `ScheduledDate`: required; when creating (`creating: true`), cannot be `< today` (`DateOnly.FromDateTime(DateTime.Now)`).
  - `DueOdometer`: optional; UI rejects `<= 0` (`Due odometer must be a positive whole number.`); service checks `>= 0` (`ValidateRequest`) and `> vehicle.CurrentOdometer` (`ValidateVehicleRequest`).
  - `Notes`: optional, trimmed, max 500 chars.
  - Uniqueness: `HasDuplicateAsync` blocks creating/editing if another `Scheduled` or `InProgress` record exists for the same `(VehicleId, MaintenanceType, ScheduledDate)`.
  - Edit scope: only `Scheduled` records can be edited via `EditAsync` (`InProgress` has `UpdateInProgressNotesAsync`, not exposed in WPF UI).
- **Start Work (`MaintenanceWorkService.StartWorkAsync:L24-91`)**:
  - Record must exist in scope with `Status == Scheduled`; vehicle must not be `Inactive`, not `VehicleStatus.OnTrip`, and have no `Dispatched` or `InTransit` trip. Sets `Maintenance.Status = InProgress` and `Vehicle.Status = InMaintenance` in a transaction.
- **Record Service (`RecordServiceDialog.cs`, `MaintenanceWorkService.RecordServiceAsync:L93-169`)**:
  - Record must exist in scope with `Status == InProgress`.
  - `CompletedDate`: required (`!= default`) and `<= today`.
  - `OdometerAtService`: required, `>= 0`. If `< vehicle.CurrentOdometer`, UI asks confirmation (`Confirm back-dated odometer`) and service allows saving while preserving `vehicle.CurrentOdometer` (if `> vehicle.CurrentOdometer`, updates `vehicle.CurrentOdometer`); note duplicate unused `MaintenanceService.RecordServiceAsync` (`L440-443`) rejects `< CurrentOdometer`.
  - `Cost`: optional, `>= 0` and `<= 99999999.99m`.
  - `Notes`: optional, max 500 chars.
  - Completes maintenance (`Completed`) and sets `Vehicle.Status = Available` if it was `InMaintenance` and has no other `InProgress` maintenance.
- **Cancel (`CancelMaintenanceDialog`, `MaintenanceService.CancelAsync:L326-369`)**:
  - Record must be `Scheduled` or `InProgress`.
  - `Reason`: required (`!string.IsNullOrWhiteSpace`), appended to `Notes` as `Cancellation reason: <reason>` (blocked if combined length > 500 chars).
  - If `InProgress` and no other `InProgress` maintenance exists, sets `Vehicle.Status = Available` (if it was `InMaintenance`).

### 4.8 Offline / Sync Behaviour
- **Allowed offline**: `MaintenanceService`, `MaintenanceWorkService`, `MaintenanceDashboardService`, and `ReportsService` all use `DbContextFactory.Create()` (local `FleetLinkDB`) with no cloud reachability checks. Creates/updates stamp `SyncId`, `LastModified` (UTC), and `SyncStatus = Pending (1)`. (Cancelling sets `Status = Cancelled`, preserving `IsDeleted = false`.)

---

## 5. Fuel/Finance Clerk (`Role.FuelFinanceClerk = 5`)

### 5.1 Navigation
Built in `MainWindow.BuildMenu` via `Permissions.CanAccess(Role.FuelFinanceClerk, module)` (`FleetLink.Core/Helpers/Permissions.cs:L42-46`):
1. **Dashboard** (`Module.Dashboard` -> `RoleDashboardPage(Role.FuelFinanceClerk)`)
2. **Fuel Monitor** (`Module.FuelMonitor` -> `FuelMonitorPage`, full access)
3. **Reports** (`Module.Reports` -> `ReportsPage`, full access)

Excluded: `Users`, `Branches`, `Vehicles`, `Drivers`, `Assignments`, `Shipments`, `Trips`, `Dispatch`, `Maintenance`.

### 5.2 Actions
- **Dashboard (`RoleDashboardPage(Role.FuelFinanceClerk)`, `FleetLink.Wpf/Pages/RoleDashboardPage.xaml.cs`)**:
  - Change branch filter (enabled only if `IsHeadOffice`) / **Refresh** (`FuelDashboardService.GetSnapshotAsync`).
  - Click KPI cards -> jump to `FuelMonitorPage` (`Abnormal Fuel Flags` passes `initialAbnormalOnly: true`).
  - Quick actions (`L73-74`): **Fuel Logs** (`Module.FuelMonitor`), **Reports** (`Module.Reports`).
- **Fuel Monitor (`FuelMonitorPage`, `FleetLink.Wpf/Pages/FuelMonitorPage.xaml.cs`, `FuelLogEditorDialog.cs`)**:
  - Filter by plate search text, branch, From/To `FuelDate`, **Abnormal only** (`FuelMonitorService.GetAsync`).
  - **Record Fuel** (`RecordButton_Click` -> `FuelLogEditorDialog` -> `FuelMonitorService.AddAsync`).
  - **Edit** (enabled if selected log `FuelDate >= DateTime.Now.AddDays(-7)`, `EditButton_Click` -> `FuelMonitorService.GetForEditAsync` -> `FuelLogEditorDialog` -> `FuelMonitorService.UpdateAsync`).
  - **Vehicle History** / double-click row (`HistoryButton_Click` / `Grid_MouseDoubleClick` -> `FuelMonitorService.GetVehicleHistoryAsync` -> `VehicleFuelHistoryDialog`).
- **Reports (`ReportsPage`)**: Run and **Export PDF** (`ReportsService.GetReportAsync`, `ReportPdfExporter.Export`).

### 5.3 Enforcement
- **Dashboard (`FuelDashboardService.cs:L174-183`)**: Enforces `user.Role == Role.FuelFinanceClerk && Permissions.GetAccessLevel(user.Role, Module.FuelMonitor) == AccessLevel.Full`.
- **Fuel Monitor (`FuelMonitorService.cs:L503-520`)**:
  - `GetAsync`, `GetVehicleHistoryAsync`, `GetVehicleOptionsAsync`, `GetTripFilterOptionsAsync`: `EnsureAccess()` (`Permissions.CanAccess(user.Role, Module.FuelMonitor)`, allows `FuelFinanceClerk` and `FleetManager`).
  - `GetFuelLogVehicleOptionsAsync`, `GetFuelLogTripOptionsAsync`, `GetPreviousFuelLogAsync`, `AddAsync`, `GetForEditAsync`, `UpdateAsync`: `EnsureClerkAccess()` strictly enforces `user.Role == Role.FuelFinanceClerk && AccessLevel.Full`.
- **Reports (`ReportsService.cs:L689-707`, `L204-208`)**:
  - `ReportsPage.BuildReportOptions` (`L110-138`) hides the 11 non-fuel reports from `FuelFinanceClerk` and hides `MonthlyFuelCostPerBranch` unless `Session.IsHeadOffice`.
  - **Service enforcement gap**: `ReportsService.GetReportAsync` only checks `Permissions.CanAccess(user.Role, Module.Reports)`. Because `FuelFinanceClerk` has `Module.Reports = AccessLevel.Full`, **no service check stops a direct caller with `Role.FuelFinanceClerk` from generating `UserAccounts`, `VehicleList`, `DriverList`, `TripsSummary`, `MaintenanceHistory`, `MaintenanceCostPerVehicle`, etc.** (`GetMonthlyFuelCostPerBranchReportAsync` enforces `Session.IsHeadOffice` at `L205`).

### 5.4 Branch Scope
- **Default branch filter**: Own branch when `BranchId != null` (`BranchComboBox` disabled on `RoleDashboardPage.xaml.cs:L124`, `BranchFilter` collapsed on `FuelMonitorPage.xaml.cs:L54-57` and `ReportsPage.xaml.cs:L41-45`), or `"All branches"` (`null`) when `IsHeadOffice == true`.
- **What branch user vs no-branch user sees**:
  - Branch Fuel/Finance Clerk (`BranchId != null`): `FuelLog.ForCurrentBranch()` and `Vehicle.ForCurrentBranch()` (`BranchScope.cs`) restrict fuel logs, vehicles, linked trips (`Trip.ForCurrentBranch()`), and reports to `BranchId == Session.CurrentUser!.BranchId`. `ValidateBranch` rejects cross-branch requests. Cannot see or run `MonthlyFuelCostPerBranch`.
  - Head Office Fuel/Finance Clerk (`BranchId == null`): views and records fuel logs across all branches, and can run `MonthlyFuelCostPerBranch` across all branches or a selected branch.

### 5.5 Dashboard (`RoleDashboardPage` + `FuelDashboardService`)
- Title: `"Fuel dashboard"`; Subtitle: `"Current operational activity"` (Head Office) or `"Branch operations | {FullName}"`.
- **3 KPI StatCards shown in UI** (`RoleDashboardPage.xaml.cs:L178-186`, `FuelDashboardService.cs:L72-86`):
  1. `"Abnormal Fuel Flags"`: `logs.CountAsync(l => l.IsAbnormal && l.FuelDate >= today.AddDays(-30))` -> `FuelMonitorPage(initialAbnormalOnly: true)`.
  2. `"Liters This Month"`: sum of `Liters` in `[monthStart, nextMonthStart)` -> `FuelMonitorPage`.
  3. `"Fuel Cost This Month"`: sum of `TotalCost` in `[monthStart, nextMonthStart)` -> `FuelMonitorPage`.
- **Quick actions**: `"Fuel Logs"`, `"Reports"`.
- **List `"Recent abnormal fuel logs"`**: Top 10 `FuelLog` records where `IsAbnormal == true` (all dates, ordered by `FuelDate` desc, `FuelLogId` desc), showing `Date`, `Plate No`, `Branch`, `Liters`, `Total Cost`, `Actual Km/L`.
- **Service data unused by UI**: `FuelDashboardService` also returns `FuelEntriesToday`, `AverageKmPerLiterThisMonth`, `VehiclesWithoutRecentFuel`, `RecentEntries`, and 6-month `MonthlyCosts`, which `RoleDashboardPage` does not display.

### 5.6 Reports
- **Format**: **PDF only** (`ReportPdfExporter.Export`). No CSV export exists.
- **Reports available in UI** (`ReportsPage.BuildReportOptions`, `FleetLink.Wpf/Pages/ReportsPage.xaml.cs:L128-138`):
  1. `Fuel log list` (`FuelUsage`)
  2. `Fuel cost summary per vehicle` (`FuelConsumptionSummary`)
  3. `Monthly fuel cost per branch` (`MonthlyFuelCostPerBranch` — shown and permitted **only** if `Session.IsHeadOffice`)
  4. `Abnormal fuel report` (`AbnormalFuelReport`)
  5. `Fuel cost per trip` (`FuelCostPerTrip`)
- **Branch coverage**: Own branch when branch-assigned; all branches (default) or selected branch when Head Office (`BranchId == null`).

### 5.7 Validation
- **Record / Edit Fuel Log (`FuelLogEditorDialog.cs`, `FuelMonitorService.cs:L165-383`)**:
  - `VehicleId > 0`: vehicle must exist in scope and not be `VehicleStatus.Inactive`; vehicle cannot be changed on `UpdateAsync`.
  - `FuelDate`: required (`!= default`) and `<= DateTime.Now.AddMinutes(5)`.
  - `Liters`: `> 0` and `<= 999999.99m`.
  - `TotalCost`: `>= 0`, `<= 99999999.99m`, and at most 2 decimal places (`decimal.Round(TotalCost, 2) == TotalCost`).
  - `Odometer`: `>= 0`; must be strictly greater than `previous` (`FuelDate < request.FuelDate`) odometer and strictly less than `next` (`FuelDate > request.FuelDate`) odometer. (Note: logs with the exact same timestamp `FuelDate == request.FuelDate` are excluded from `previous` and `next`.)
  - `TripId` (optional): if provided, trip must belong to same `VehicleId`, be in branch scope, and have `Status` in `{Dispatched, InTransit, Completed}`.
  - **7-day edit window**: `UpdateAsync` rejects logs where `item.FuelDate < now.AddDays(-7)` (`FuelSettings.MaxEditAgeDays = 7`); `FuelMonitorPage` also disables **Edit** after 7 days.
  - **Confirmable warnings (`FuelMonitorService.BuildWarnings`, `L353-383`)**: odometer `< vehicle.CurrentOdometer`; jump from previous log `> 2000 km` (`LargeOdometerJumpWarnKm`); cost per liter outside `₱20.00–₱150.00`; possible duplicate `(FuelDate, Liters)` on same vehicle; or `FuelDate` outside `[PlannedDeparture - 1 day, (ActualArrival ?? PlannedArrival) + 1 day]`. UI asks confirmation before retrying with `confirmWarnings: true`, and afterwards shows a warning if `IsAbnormal` (`FuelLogEditorDialog.cs:L291-294`).
  - Side effects: updates `vehicle.CurrentOdometer` if `request.Odometer > vehicle.CurrentOdometer`, and recalculates `KmPerLiter`/`IsAbnormal` on `next` (and `oldNext` on edit if the log moved in time).

### 5.8 Offline / Sync Behaviour
- **Allowed offline**: `FuelMonitorService`, `FuelDashboardService`, and `ReportsService` all use `DbContextFactory.Create()` (local `FleetLinkDB`) without cloud checks. Added/updated fuel logs (and updated `Vehicle.CurrentOdometer` / neighboring `FuelLog` rows) stamp `SyncId`, `LastModified` (UTC), and `SyncStatus = Pending (1)` via `FleetLinkDbContext.ApplySyncMetadata()`. There is no fuel log delete operation.

---

## Shared Audit Sections

### A. Enum Reference
Defined in `FleetLink.Core/Models/Enums.cs` (`L3-99`). Unless noted, dropdowns and `StatusChip` (`FleetLink.Wpf/Controls/StatusChip.xaml.cs:L55-63`) display `Enum.ToString()` (no spaces between PascalCase words).

| Enum | Code | Name | UI Display |
| :--- | :---: | :--- | :--- |
| **Role** | 1 | `Administrator` | `"Administrator"` (`FriendlyRoleConverter`, `MainWindow.GetRoleName`, `ReportsPage`, `ReportsService`) |
| | 2 | `FleetManager` | `"Fleet Manager"` |
| | 3 | `Dispatcher` | `"Dispatcher"` |
| | 4 | `MaintenanceOfficer` | `"Maintenance Officer"` |
| | 5 | `FuelFinanceClerk` | `"Fuel/Finance Clerk"` |
| **VehicleStatus** | 1 | `Available` | `"Available"` (`VehicleService.ToStatusName`, `VehiclesPage`, `DashboardService`, `ReportsService`, `StatusChip`) |
| | 2 | `OnTrip` | `"On Trip"` (`VehicleService`, `VehiclesPage`, `DashboardService`, `ReportsService`); `"OnTrip"` (`StatusChip` grid cell) |
| | 3 | `InMaintenance` | `"Under Maintenance"` (`VehicleService`, `VehiclesPage`, `VehicleEditorDialog`); `"In Maintenance"` (`DashboardService`, `ReportsService`); `"InMaintenance"` (`StatusChip` grid cell) |
| | 4 | `Inactive` | `"Inactive"` (all) |
| **DriverStatus** | 1 | `Active` | `"Active"` (all) |
| | 2 | `OnTrip` | `"On Trip"` (`DriverService.ToStatusName`, `DriversPage`, `DriverEditorDialog`); `"OnTrip"` (`StatusChip`, `ReportsService`) |
| | 3 | `OnLeave` | `"On Leave"` (`DriverService.ToStatusName`, `DriversPage`, `DriverEditorDialog`); `"OnLeave"` (`StatusChip`, `ReportsService`) |
| | 4 | `Inactive` | `"Inactive"` (all) |
| **ShipmentStatus** | 1 | `Pending` | `"Pending"` (`ShipmentsPage`, `StatusChip`, `TripsPage`) |
| | 2 | `Assigned` | `"Assigned"` |
| | 3 | `InTransit` | `"InTransit"` |
| | 4 | `Delivered` | `"Delivered"` |
| | 5 | `Cancelled` | `"Cancelled"` |
| **TripStatus** | 1 | `Scheduled` | `"Scheduled"` (`TripsPage`, `StatusChip`, `ReportsService`) |
| | 2 | `Dispatched` | `"Dispatched"` |
| | 3 | `InTransit` | `"InTransit"` |
| | 4 | `Completed` | `"Completed"` |
| | 5 | `Cancelled` | `"Cancelled"` |
| **MaintenanceStatus** | 1 | `Scheduled` | `"Scheduled"` (`MaintenancePage`, `StatusChip`, `ReportsService`) |
| | 2 | `InProgress` | `"InProgress"` |
| | 3 | `Completed` | `"Completed"` |
| | 4 | `Cancelled` | `"Cancelled"` |
| **MaintenanceType** | 1 | `Preventive` | `"Preventive"` (`MaintenancePage`, `MaintenanceDialogs`, `ReportsService`) |
| | 2 | `Repair` | `"Repair"` |
| | 3 | `Inspection` | `"Inspection"` |
| **CargoType** | 1 | `General` | `"General"` (`ShipmentsPage`, `ShipmentEditorDialog`, `TripShipmentsDialog`) |
| | 2 | `ColdChain` | `"ColdChain"` |
| | 3 | `Fragile` | `"Fragile"` |
| | 4 | `Oversized` | `"Oversized"` |
| **VehicleType** | 1 | `Van` | `"Van"` (`VehicleService.ToVehicleTypeName`); `"Van"` (`AssignmentsPage`, `ReportsService`) |
| | 2 | `LightTruck` | `"Light Truck"` (`VehicleService`); `"LightTruck"` (`AssignmentsPage`, `ReportsService`) |
| | 3 | `WingVan` | `"Wing Van"` (`VehicleService`); `"WingVan"` (`AssignmentsPage`, `ReportsService`) |
| | 4 | `Refrigerated` | `"Refrigerated"` (all) |
| | 5 | `TrailerTruck` | `"Trailer Truck"` (`VehicleService`); `"TrailerTruck"` (`AssignmentsPage`, `ReportsService`) |

---

### B. Trip Status Flow
Enforced in `TripService` (`FleetLink.Core/Services/TripService.cs`), `DispatchService` (`FleetLink.Core/Services/DispatchService.cs`), and `TripStatusService` (`FleetLink.Core/Services/TripStatusService.cs`):

1. **Create -> `Scheduled (1)`**: `TripService.CreateAsync` (`L158`) always creates trips as `Scheduled`. Shipments can only be added/removed while `Scheduled` (`TripShipmentService.AddAsync:L129`, `RemoveAsync:L205`), and trips can only be edited while `Scheduled` (`TripService.UpdateAsync:L181`).
2. **`Scheduled (1)` -> `Dispatched (2)`**: `DispatchService.DispatchAsync` (`L39-68`) validates `C0`–`C8` inside a transaction, inserts `Dispatch`, and sets `Trip.Status = Dispatched`, `Vehicle.Status = OnTrip`, `Driver.Status = OnTrip`.
3. **`Dispatched (2)` -> `InTransit (3)`**: `TripStatusService.StartAsync` (`L48-64`) checks `Status == Dispatched`, sets `Trip.Status = InTransit`, `ActualDeparture = DateTime.Now`, and sets every attached shipment to `ShipmentStatus.InTransit`.
4. **`InTransit (3)` -> `Completed (4)`**: `TripStatusService.CompleteAsync` (`L96-120`) checks `Status == InTransit` and `DateTime.Now > ActualDeparture`, sets `Trip.Status = Completed`, `ActualArrival = DateTime.Now`, optional `DistanceKm`, sets every attached shipment to `ShipmentStatus.Delivered`, and resets `Vehicle.Status = Available` and `Driver.Status = Active`.
5. **`Scheduled (1)` or `Dispatched (2)` -> `Cancelled (5)`**: `TripService.CancelAsync` (`L221-245`) rejects any other status (`InTransit`, `Completed`, `Cancelled`). It sets `Trip.Status = Cancelled`, resets attached shipments to `ShipmentStatus.Pending`, clears `trip.Shipments` (soft-deleting `TripShipment` rows), and if `wasDispatched` resets `Vehicle.Status = Available` and `Driver.Status = Active`.
6. **Terminal states**: `Completed (4)` and `Cancelled (5)` allow no transitions (`TripsPage.UpdateActionButtons` disables Edit, Cancel Trip, Update Status, and `TripShipmentsDialog` disables Add/Remove).

---

### C. Dispatch Checks (`DispatchService.RunChecksAsync`, `FleetLink.Core/Services/DispatchService.cs:L93-190`)
If the trip is not found in branch scope, returns a single failed check (`"TRIP"`, `"Trip"`, `"The trip was not found or is outside your branch scope."`). Otherwise all 9 checks execute in the exact order below (and `DispatchAsync` re-runs them inside a transaction before writing `Dispatch`):

1. **`C0` — `"Trip status"`**: `trip.Status == (int)TripStatus.Scheduled`
   - Fail: `"Trip status is {TripStatus}; only Scheduled trips can be dispatched."`
2. **`C1` — `"Vehicle availability"`**: `trip.Vehicle.Status == Available` AND no other active trip (`Scheduled`, `Dispatched`, `InTransit`) on `VehicleId` overlapping `[PlannedDeparture, PlannedArrival)` (`other.PlannedDeparture < trip.PlannedArrival && trip.PlannedDeparture < other.PlannedArrival`)
   - Fail: `"Vehicle status is {VehicleStatus}, not Available."` or `"The vehicle has another active trip with an overlapping planned window."`
3. **`C2` — `"Driver availability"`**: `trip.Driver.Status == Active` AND no other active trip on `DriverId` overlapping `[PlannedDeparture, PlannedArrival)`
   - Fail: `"Driver status is {DriverStatus}, not Active."` or `"The driver has another active trip with an overlapping planned window."`
4. **`C3` — `"Registration"`**: `trip.Vehicle.RegistrationExpiry >= DateOnly.FromDateTime(trip.PlannedArrival)`
   - Fail: `"Registration expires {RegistrationExpiry:yyyy-MM-dd}, before the planned arrival {PlannedArrival:yyyy-MM-dd}."`
5. **`C4` — `"License"`**: `trip.Driver.LicenseExpiry >= DateOnly.FromDateTime(trip.PlannedArrival)`
   - Fail: `"License expires {LicenseExpiry:yyyy-MM-dd}, before the planned arrival {PlannedArrival:yyyy-MM-dd}."`
6. **`C5` — `"Capacity"`**: `trip.Shipments.Sum(WeightKg) <= trip.Vehicle.CapacityKg`
   - Fail (note: identical template string to pass): `"{total:0.##} kg on the trip, vehicle capacity is {CapacityKg:0.##} kg."`
7. **`C6` — `"Cargo type"`**: `ColdChain` requires `VehicleType.Refrigerated`; `Oversized` requires `VehicleType.WingVan` or `VehicleType.TrailerTruck`
   - Fail: `"Cold Chain cargo requires a Refrigerated vehicle."` / `"Oversized cargo requires a Wing Van or Trailer Truck."`
8. **`C7` — `"Maintenance"`**: `!maintenance.Any(m => MaintenanceDueRules.IsBlocking(m, trip.Vehicle, trip.PlannedDeparture))`
   - Fail: `"The vehicle has scheduled or in-progress maintenance due before departure or by odometer."`
9. **`C8` — `"At least one shipment"`**: `trip.Shipments.Count > 0`
   - Fail: `"The trip must have at least one shipment."`

Additionally, `DispatchAsync` (`L71-75`) catches `UQ_Dispatch_TripId` SQL unique violations (`2601`/`2627`) and returns `"This trip was already dispatched"`.

---

### D. Fuel Rules
- **`KmPerLiter` calculation (`FuelEfficiencyCalculator.ComputeKmPerLiter`, `FleetLink.Core/Services/FuelEfficiencyCalculator.cs:L5-23`)**:
  - Returns `null` when `previousOdometer` is `null` (first fuel log before `request.FuelDate`).
  - Otherwise computes `decimal.Round((odometer - previousOdometer.Value) / liters, 2, MidpointRounding.AwayFromZero)`.
  - In `FuelMonitorService.AddAsync` (`L182-183, L220-224`) and `UpdateAsync` (`L265-301`), `previous` is the latest log for that vehicle with `FuelDate < request.FuelDate` and `next` is the earliest log with `FuelDate > request.FuelDate`. Saving inserts/updates recalculates `next.KmPerLiter`/`next.IsAbnormal` (and `oldNext` on edit if the date shifted).
- **Abnormal tolerance (`FuelSettings.cs:L5`, `FuelEfficiencyCalculator.IsAbnormal:L25-44`)**:
  - Configured as compile-time constant `FuelSettings.AbnormalTolerance = 0.20m` (20%) in `FleetLink.Core/Helpers/FuelSettings.cs` (not user/DB-configurable).
  - Returns `true` when `kmPerLiter.HasValue && kmPerLiter.Value < expectedKmPerLiter * (1m - tolerance)`. Note: only **low** efficiency (`< 80%` of expected) is flagged as abnormal; abnormally high km/L is never flagged.
- **Odometer rule (`FuelMonitorService.cs:L184-191, L268-269, L362-365`)**:
  - Must be `>= 0`, strictly `> previous.Odometer` (if a strictly earlier log exists), and strictly `< next.Odometer` (if a strictly later log exists). Note: logs with an identical `FuelDate == request.FuelDate` are excluded by `<` / `>`, so same-timestamp entries bypass monotonic comparison against each other.
  - Entering an odometer `< vehicle.CurrentOdometer` (e.g., an earlier back-dated log or lower value without a conflicting prior fuel log) triggers a confirmable warning rather than a hard block. If `request.Odometer > vehicle.CurrentOdometer`, `vehicle.CurrentOdometer` is updated to `request.Odometer`.

---

### E. Maintenance Rules
- **Overdue & DueSoon (`MaintenanceDueRules`, `FleetLink.Core/Helpers/MaintenanceDueRules.cs:L8-30`, `MaintenanceDueSettings.cs`)**:
  - Only `Scheduled` and `InProgress` records can be `DueSoon` or `Overdue`; `Completed` and `Cancelled` are `Ok`.
  - **Overdue (`IsBlocking`)**: `ScheduledDate <= today` **OR** (`DueOdometer.HasValue && DueOdometer.Value <= vehicle.CurrentOdometer`). Either condition alone makes it Overdue.
  - **DueSoon**: not Overdue, and `ScheduledDate <= today + 7 days` (`DueSoonDays = 7`) **OR** (`DueOdometer.HasValue && DueOdometer.Value <= vehicle.CurrentOdometer + 500 km` (`DueSoonOdometerKm = 500`)).
  - Note discrepancy: `DashboardService` (`L99-102`) counts `MaintenanceDue` using only `ScheduledDate <= today + 7 days` (ignores `DueOdometer`), unlike `MaintenanceDashboardService` (`L63-70`).
- **What blocks dispatch (`DispatchService.CheckMaintenanceAsync:L179-190`)**:
  - Any `Scheduled` or `InProgress` maintenance on the trip's vehicle where `ScheduledDate <= DateOnly.FromDateTime(trip.PlannedDeparture)` **OR** (`DueOdometer.HasValue && DueOdometer.Value <= trip.Vehicle.CurrentOdometer`). Separately, `C1` blocks dispatch if `Vehicle.Status == InMaintenance`.
- **Fleet Manager capabilities on Maintenance**:
  - **UI (`MaintenancePage.xaml.cs:L62-70`)**: Fleet Manager is **view-only** (`Schedule`, `Edit`, `Start Work`, `Record Service`, and `Cancel` are `Visibility.Collapsed`; only filtering, details pane, and `Vehicle History` are accessible).
  - **Service (`Permissions.cs:L28-29`, `MaintenanceService.cs:L572-580`)**: `Permissions.GetAccessLevel(Role.FleetManager, Module.Maintenance)` returns `AccessLevel.ScheduleOnly`, and `MaintenanceService.EnsureScheduleAccess()` **permits** `FleetManager` to invoke `ScheduleAsync`, `EditAsync`, `UpdateInProgressNotesAsync`, and `CancelAsync`. Only `StartWorkAsync` and `RecordServiceAsync` (`MaintenanceWorkService` and legacy `MaintenanceService`) block `FleetManager`.

---

### F. Accounts
- **Login rules (`AuthService.cs:L13-38`, `LoginWindow.xaml.cs:L14-185`)**:
  - Email is trimmed and lowercased; password verified via `PasswordHasher.Verify`.
  - Inactive accounts (`!user.IsActive`) fail login with `"This account is deactivated"` (and do not increment failed-attempt lockout).
  - **Lockout**: Client-side in-memory only in `LoginWindow` (`MaxFailedAttempts = 5`, `LockoutDurationSeconds = 30`). No DB column or `AuthService` lockout exists, so restarting the app resets the counter.
  - **Forced password change**: `Session.Login` (`FleetLink.Core/Helpers/Session.cs:L41`) sets `Session.MustChangePassword = true` if `password == DatabaseSeeder.DefaultPassword` (`"Admin@123"`), **but no UI or service ever checks `Session.MustChangePassword`**, and there is no user-facing self-service password change feature.
- **Password hashing (`FleetLink.Core/Helpers/PasswordHasher.cs:L5-16`)**: `BCrypt.Net.BCrypt.EnhancedHashPassword(password, BCrypt.Net.HashType.SHA512)` and `EnhancedVerify(..., HashType.SHA512)`.
- **Default admin seeding (`FleetLink.Core/Helpers/DatabaseSeeder.cs:L10-68`)**: Seeds Branch `"HO"` (`"Head Office"`) if `Branches` is empty and `"admin@fleetlink.local"` / `"Admin@123"` (`Role.Administrator`, `BranchId = null`) if `UserAccounts` is empty; aborts if database is `db81959` or server contains `databaseasp.net`. **Note**: `FleetLink.Wpf/App.xaml.cs` does not call `DatabaseSeeder.SeedAsync()` on startup.
- **Deactivate & Reset (`UserService.cs:L147-188`)**:
  - **Deactivate**: `SetActiveAsync(userId, false)` sets `UserAccount.IsActive = false` (blocks self-deactivation and deactivating the last active `Administrator`).
  - **Reset**: `ResetPasswordAsync(userId, password, confirmPassword)` validates length `>= 8`, `>= 1` letter, `>= 1` digit, and confirmation match, then overwrites `user.PasswordHash`.

---

### G. Sync (`FleetLinkDbContext`, `FleetLink.Core/Data/FleetLinkDbContext.cs:L48-107, L372-407`)
- **Save metadata stamping (`ApplySyncMetadata`)**: All **11 data tables** implement `ISyncableEntity` and are configured identically via `ConfigureSyncableEntity<TEntity>`:
  - Tables: `Branch`, `Dispatch`, `Driver`, `FuelLog`, `Maintenance`, `Shipment`, `Trip`, `TripShipment`, `UserAccount`, `Vehicle`, `VehicleAssignment`.
  - Unless `SuppressSyncTracking == true` (used by `SyncService` when applying synced rows), `SaveChanges`/`SaveChangesAsync` stamps every `Added`, `Modified`, or `Deleted` entry:
    - `Added`: `SyncId = Guid.NewGuid()` (if empty), `LastModified = DateTime.UtcNow` (ms precision), `IsDeleted = false`, `SyncStatus = Pending (1)`.
    - `Modified`: `LastModified = DateTime.UtcNow`, `SyncStatus = Pending (1)`.
    - `Deleted`: converts `EntityState.Deleted` to `EntityState.Unchanged` while setting `IsDeleted = true`, `LastModified = DateTime.UtcNow`, `SyncStatus = Pending (1)` (persisted as an `UPDATE` on save via EF change detection).
  - Non-syncable tables (`SyncConflict`, `SyncLog`, `SyncState`) are not stamped.
- **Services that soft-delete (call EF `Remove` / collection removal)**:
  - `VehicleService.DeleteAsync`: removes `Vehicle` (`IsDeleted = true`) **only** if no related trips, assignments, maintenances, or fuel logs exist (otherwise sets `Status = Inactive`).
  - `DriverService.DeleteAsync`: removes `Driver` (`IsDeleted = true`) **only** if no related trips or assignments exist (otherwise sets `Status = Inactive`).
  - `TripShipmentService.RemoveAsync`: calls `trip.Shipments.Remove(shipment)`, soft-deleting the `TripShipment` join row (`AddAsync` restores `IsDeleted = false` via `IgnoreQueryFilters()`).
  - `TripService.CancelAsync`: calls `trip.Shipments.Clear()`, soft-deleting all `TripShipment` join rows on that trip.
  - `BranchService`, `UserService`, `AssignmentService`, `ShipmentService`, `MaintenanceService`, and `FuelMonitorService` never call `Remove`.

---

### Mismatch Table

| Design / Rule | Documented | Actual Code | Verdict |
| :--- | :--- | :--- | :--- |
| **Administrator** | Manages branches and user accounts, views all branches, generates reports. Does not dispatch or record fuel. | Manages users (`UserService`) and branches (mutations require `IsHeadOffice` in `BranchService`, though `AdminListPage` shows branch buttons to branch admins); views Vehicles & Drivers read-only; runs 11 non-fuel reports; blocked from Dispatch, Fuel, Shipments, Trips, Assignments, Maintenance. | **matches** *(with minor branch-admin UI/scope nuances)* |
| **Fleet Manager** | Manages vehicles and drivers, assigns drivers to vehicles, generates reports, monitors fuel and maintenance (view only), limited to own branch. | Manages Vehicles, Drivers, Assignments; Fuel Monitor is read-only; `MaintenancePage` UI is view-only **but** `Permissions.cs:L29` grants `ScheduleOnly` and `MaintenanceService.EnsureScheduleAccess` lets Fleet Manager schedule/edit/cancel in code; Head Office (`BranchId = null`) Fleet Manager sees all branches; `ReportsPage` also exposes `UserAccounts` report. | **code differs** |
| **Dispatcher** | Manages shipments, schedules trips, assigns shipments to trips, dispatches, updates trip status, own branch. | Matches across `ShipmentsPage`, `TripsPage`, `TripShipmentsDialog`, `DispatchPage`, `TripStatusService`. Restricted to own `OriginBranchId` when assigned a branch; Head Office (`BranchId = null`) Dispatcher sees all branches. | **matches** |
| **Maintenance Officer** | Schedules maintenance and records completed services, own branch. | Schedules/starts/completes/cancels maintenance in `MaintenancePage` (own branch when assigned, all branches if Head Office). **However**, `ReportsPage` exposes all 11 non-fuel reports (including `UserAccounts`, `DriverList`, `TripsSummary`, `AssignmentHistory`) to Maintenance Officers. | **code differs** |
| **Fuel/Finance Clerk** | Records fuel usage, monitors fuel consumption, produces fuel reports. | UI matches (`FuelMonitorPage` + 5 fuel reports in `ReportsPage`, `MonthlyFuelCostPerBranch` restricted to `IsHeadOffice`). **However**, `ReportsService.GetReportAsync` does not prevent `FuelFinanceClerk` from requesting non-fuel reports (such as `UserAccounts`) directly at the service layer. | **code differs** |
| **Role dashboards & Drivers** | Every role has its own dashboard. Drivers are records and have no login. | `Driver` has no `Role` or login. Five dashboard queries exist (`DashboardService` + 3 role services), **but** WPF reuses two pages (`DashboardPage` for Admin/FleetManager; `RoleDashboardPage` for Dispatcher/Maintenance/Fuel) and omits multiple service-computed KPIs, lists (`TripsNeedingDispatch`, `LateTrips`, `CurrentlyInWorkshop`, `RecentEntries`), and charts (`MonthlyCosts`). | **code differs** |
| **R8: Abnormal fuel** | Abnormal fuel with default 20% tolerance. | `FuelSettings.AbnormalTolerance = 0.20m` (hardcoded `const`, not configurable). Flags only low efficiency `< ExpectedKmPerLiter * 0.80` (`FuelEfficiencyCalculator.IsAbnormal`), not high deviations `> 1.20`. | **matches** *(with compile-time const & one-sided caveat)* |
| **R10: Completed maintenance** | Completed maintenance needs a completed date and odometer. | Enforced in `RecordServiceDialog` and `MaintenanceWorkService.RecordServiceAsync` (and unused `MaintenanceService.RecordServiceAsync`). `MaintenanceWorkService` permits back-dated odometers `< CurrentOdometer` with confirmation. | **matches** |
| **R12: Head office scope** | No branch = head office sees all. | `LoggedInUser.IsHeadOffice => BranchId is null` (`Session.cs:L13`); bypasses `.ForCurrentBranch()` and prepends `"All branches"` in `BranchFilterService`. | **matches** |
| **R13: Trip origin branch** | Trip origin branch equals vehicle and driver branch. | Enforced in `TripService.ValidateResourcesAsync:L263-266` (`vehicle.BranchId == request.OriginBranchId && driver.BranchId == request.OriginBranchId`). | **matches** |
| **R14: Deactivate vs delete** | Deactivate instead of delete. | Users, Branches, Shipments, Trips, Maintenance, Assignments only deactivate/cancel/end. **However**, `VehiclesPage` and `DriversPage` include a **Delete** button that calls `Remove()` (triggering `IsDeleted = true` soft-delete) when no child records exist. | **code differs** |

---

### Top 10 Risks (Most Serious First)

1. **`UserAccounts` and non-maintenance reports exposed to wrong roles in UI and service (`ReportsPage.xaml.cs:L110-126`, `ReportsService.cs:L40-81, L689-697`)**:
   `FleetManager` and `MaintenanceOfficer` can generate and export PDFs of `UserAccounts`, `TripsSummary`, `DriverList`, and assignments directly from `ReportsPage`. `ReportsService.GetReportAsync` only checks `Module.Reports`, allowing `FuelFinanceClerk` to call those same reports via code as well.
2. **Forced password change (`Session.MustChangePassword`) is dead code (`Session.cs:L24, L41`)**:
   Logging in with `"Admin@123"` sets `Session.MustChangePassword = true`, yet no UI or service enforces or prompts a password change, and non-administrators have no self-service password change dialog.
3. **Login lockout is UI-memory-only (`LoginWindow.xaml.cs:L14-15, L152-185`, `AuthService.cs`)**:
   The 5-attempt / 30-second lockout lives solely in `LoginWindow` instance fields; closing/reopening the window or calling `AuthService.LoginAsync` directly bypasses it.
4. **Role/permission split-brain on Maintenance between UI and service (`Permissions.cs:L29`, `MaintenanceService.cs:L572-580`, `MaintenancePage.xaml.cs:L62-67`)**:
   `Permissions` and `MaintenanceService.EnsureScheduleAccess()` allow `FleetManager` to call `ScheduleAsync`, `EditAsync`, `UpdateInProgressNotesAsync`, and `CancelAsync`, contradicting the view-only `MaintenancePage` UI and documented role boundaries.
5. **Two divergent maintenance workflow implementations (`MaintenanceService` vs `MaintenanceWorkService`)**:
   `MaintenancePage` uses `MaintenanceWorkService` for `StartWorkAsync`/`RecordServiceAsync`, leaving older `MaintenanceService.StartWorkAsync`/`RecordServiceAsync` methods with conflicting trip checks, future-date validation, and back-dated odometer rules.
6. **Hard-feeling `Delete` button on Vehicles & Drivers permanently hides records (`VehicleService.DeleteAsync`, `DriverService.DeleteAsync`, `FleetLinkDbContext.cs:L93-98`)**:
   Records without child rows are soft-deleted (`IsDeleted = true`), hidden by EF global query filters with no UI to restore them, while their `PlateNo` / `LicenseNo` stays blocked via `.IgnoreQueryFilters()` uniqueness checks.
7. **Missing `.ForCurrentBranch()` on `DashboardService` & several `ReportsService` queries (`DashboardService.cs:L63-70`, `ReportsService.cs:L374-644`)**:
   Core queries in `DashboardService` (`Vehicles`, `Drivers`, `Trips`, `VehicleAssignments`) and 7 reports in `ReportsService` (`VehicleList`, `DriverList`, `TripsSummary`, `CurrentAssignments`, `AssignmentHistory`, `ExpiringDocuments`, `UserAccounts`) omit `.ForCurrentBranch()`, relying solely on `branchId` checks at the method entry point.
8. **Admin UI scope leaks (`AdminListPage.xaml.cs`, `AdminEditorDialog.cs:L62, L68`)**:
   Branch-scoped Administrators still see branch mutation buttons on `AdminListPage` (which throw in `BranchService`) and still see `"Head Office (all branches)"` in `AdminEditorDialog`; Head Office Admins can also assign non-Admin roles (`Dispatcher`, `MaintenanceOfficer`, `FuelFinanceClerk`, `FleetManager`) to Head Office (`BranchId = null`), granting them cross-branch access.
9. **Trip scheduling & editing integrity gaps (`TripService.cs:L167-204, L248-296`, `TripEditorDialog.cs:L65`)**:
   `TripService` allows scheduling `OnLeave` drivers and `OnTrip`/`InMaintenance` vehicles, allows `UpdateAsync` to change a `Scheduled` trip's vehicle or origin branch even if shipments are already attached (without re-checking C5/C6/branch), and `TripEditorDialog` resets `DistanceKm` to `0` (`null` on save) when editing a trip.
10. **Fuel same-timestamp bypass, one-sided abnormal check, and unvalidated `ReferenceNo` (`FuelMonitorService.cs:L182-191`, `FuelEfficiencyCalculator.cs:L42-43`, `ShipmentService.cs:L226-273`)**:
    `FuelMonitorService` uses strict `<` and `>` comparisons on `FuelDate`, letting equal-timestamp logs skip odometer monotonicity checks; `IsAbnormal` flags only low km/L (`< 80%`), ignoring abnormally high km/L spikes; and `ShipmentService.ValidateRequest` accepts any `ReferenceNo` string without validating `ReferenceNumberGenerator.IsValidFormat`.
