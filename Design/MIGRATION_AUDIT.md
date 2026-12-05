# FleetLink Migration Audit (W1)

Read-only audit of the current solution. The only file created for W1 is this report.

## 1. Solution layout

| Project | Target framework | Purpose |
|---|---|---|
| `FinalProjectFleetLink.csproj` | `net10.0-windows` | WinForms application; EF Core SQL Server, BCrypt, ScottPlot WinForms |
| `FleetLink.Tests/FleetLink.Tests.csproj` | `net10.0-windows` | xUnit integration/service tests; references the application project |
| `FuelEfficiencyTests/FuelEfficiencyTests.csproj` | `net10.0-windows` | xUnit fuel-calculation tests; references the application project |

| Folder | Contents |
|---|---|
| `Data` | EF Core entities and `FleetLinkDbContext` |
| `Models` | Requests/results, enums, permissions/module models |
| `Services` | Authentication, lookup, CRUD, workflow, dashboard, report, dispatch, and fuel business services |
| `Helpers` | Session, database factory/seeder, branch scope, error handling, calculation/rule helpers, and UI helpers |
| `Forms` | WinForms dialogs and application shell (`MainForm`, login, CRUD/workflow dialogs) |
| `Controls` | WinForms `UserControl` module screens and dashboards |
| `UI` | UI infrastructure, styling, icons, and display helpers |
| `Design` | Design documents and logo asset |
| `FleetLink.Tests` | Database fixture plus application integration tests |
| `FuelEfficiencyTests` | Isolated fuel calculator tests |
| `Resources` | Application resources |

The main project has `<UseWindowsForms>true</UseWindowsForms>` and is an executable. All three projects currently target `net10.0-windows`; there is no UI-free class-library project yet.

## 2. UI dependencies in Data, Models, Services, Helpers

| Area/class | UI dependency | UI-free library status |
|---|---|---|
| `Data/*` | No direct `System.Windows.Forms`/`System.Drawing` or UI types found | Can move, subject to EF/provider references |
| `Models/*` | No direct `System.Windows.Forms`/`System.Drawing` or UI types found | Can move |
| `Services/*` | No direct `System.Windows.Forms`/`System.Drawing`, `MessageBox`, `Control`, `Color`, `Image`, or `Form` references found | Can move, subject to data/EF and shared infrastructure references |
| `Helpers/ExpiryHelper.cs` | Returns `System.Drawing.Color` from `GetRowColor` | Cannot move unchanged; split date-state logic from UI color mapping |
| `Helpers/MaintenanceDueHelper.cs` | Returns `System.Drawing.Color` from `GetRowColor` | Cannot move unchanged; split due-state logic from UI color mapping |
| `Helpers/ReadOnlyUserControl.cs` | Derives from `UserControl`; uses `Control` and designer attributes | UI-only; cannot move |
| `Helpers/UiStyles.cs` | Exposes `System.Drawing.Color` and `System.Drawing.Font` | UI-only; cannot move |
| Other `Helpers/*` | No direct WinForms/Drawing dependency found in the audited source | Candidate for review/move |

No `MessageBox` reference was found in `Data`, `Models`, `Services`, or `Helpers`. `MessageBox` is used by application UI/startup code such as `Program.cs`, not by the listed business-layer folders.

## 3. Session, connection string, and seeding

| Concern | Location | Loading flow |
|---|---|---|
| Session state | `Helpers/Session.cs` | `Session.Login(UserAccount, password)` creates the in-memory `LoggedInUser`; `CurrentUser`, `IsLoggedIn`, `IsHeadOffice`, and password-change state are static process state. `AuthService.LoginAsync` authenticates and calls the login flow; forms call `Session.Logout()` on logout/close. |
| Runtime connection string | `DBConnections.cs` | `DbConnections.ConnectionString` first reads `FLEETLINK_TEST_CONNECTION`; if absent, it uses the hard-coded local `FleetLinkDB` SQL Server connection string. `Helpers/DbContextFactory.cs` creates EF contexts with `UseSqlServer`. |
| Application startup seeding | `Helpers/DatabaseSeeder.cs`, called by `Program.cs` | `Program.Main` calls `await DatabaseSeeder.SeedAsync()` before opening `Forms.NewLoginForm`. The seeder creates a context using `DbConnections`, adds the `HO` branch if none exists, adds the default administrator if no users exist, hashes the default password, and saves. |
| Test connection/settings | `testsettings.local.json`, `FleetLink.Tests/TestConfig.cs` | Test settings are loaded by walking upward from the test output directory. `TestConfig` validates that the server is local and catalog is `FleetLinkDB_Test`, sets `FLEETLINK_TEST_CONNECTION`, and exposes configured role accounts. |
| Test reset/seeding | `FleetLink.Tests/TestDatabaseFixture.cs` | Each database test collection reset validates settings, clears the session, deletes dependent test data, preserves configured real accounts, creates the test branch/users/entities, and seeds deterministic fixtures. `SessionHelper` logs in through `AuthService` using the configured account without exposing credentials. |

## 4. WinForms Forms/UserControls by role and service calls

Role assignment follows `MainForm` permission navigation and `Permissions`; shared screens are listed under every role that can access them. Authentication dialogs are shared by all roles.

### All roles / authentication

| Form/control | Service methods called |
|---|---|
| `NewLoginForm`, `LoginForm` | `AuthService.LoginAsync` |
| `PasswordResetForm` | `UserService.ResetPasswordAsync` |
| `MainForm` | `DbContextFactory` branch lookup; constructs module controls; `Session.Logout` (not a service call) |

### Administrator

| Form/control | Service methods called |
|---|---|
| `UsersControl` | `BranchFilterService.GetOptionsAsync`; `UserService.GetUsersAsync`, `SetActiveAsync`; opens `UserForm`, `PasswordResetForm` |
| `UserForm` | `BranchService.GetActiveBranchesAsync`; `UserService.CreateAsync`, `UpdateAsync` |
| `BranchesControl` | `BranchService.GetBranchesAsync`, `ActivateAsync`, `DeactivateAsync` |
| `BranchForm` | `BranchService.CreateAsync`, `UpdateAsync` |
| `VehiclesControl` | `VehicleService.GetActiveBranchesAsync`, `GetVehiclesAsync`, `ActivateAsync`, `DeactivateAsync`, `DeleteAsync`; opens `VehicleForm` |
| `VehicleForm` | `VehicleService.GetActiveBranchesAsync`, `CreateAsync`, `UpdateAsync` |
| `DriversControl` | `DriverService.GetActiveBranchesAsync`, `GetDriversAsync`, `ActivateAsync`, `DeactivateAsync`, `DeleteAsync`; opens `DriverForm` |
| `DriverForm` | `DriverService.GetActiveBranchesAsync`, `CreateAsync`, `UpdateAsync` |
| `DashboardControl` | `BranchFilterService.GetOptionsAsync`; `DashboardService.GetSnapshotAsync` |
| `ReportsControl` | `BranchFilterService.GetOptionsAsync`; `ReportsService.GetVehicleOptionsAsync`, `GetReportAsync` |

### Fleet Manager

| Form/control | Service methods called |
|---|---|
| `VehiclesControl`, `VehicleForm` | Same `VehicleService` methods listed above, subject to manager permissions |
| `DriversControl`, `DriverForm` | Same `DriverService` methods listed above, subject to manager permissions |
| `AssignmentsControl` | `BranchFilterService.GetOptionsAsync`; `AssignmentService.GetCurrentAssignmentsAsync`, `GetHistoryAsync`, `EndAssignmentAsync`; opens `AssignmentForm` |
| `AssignmentForm` | `AssignmentService.GetVehicleOptionsAsync`, `GetDriverOptionsAsync`, `AssignAsync`, `ReassignAsync` |
| `ShipmentsControl` | `BranchFilterService.GetOptionsAsync`; `ShipmentService.GetShipmentsAsync`, `GetByIdAsync`, `CancelAsync`; opens `ShipmentForm` |
| `ShipmentForm` | `BranchFilterService.GetOptionsAsync`; `ShipmentService.GetSuggestedReferenceAsync`, `CreateAsync`, `UpdateAsync` |
| `TripsControl` | `LookupService.GetActiveBranchesAsync`, `GetAvailableVehiclesAsync`; `TripService.GetTripsAsync`, `GetByIdAsync`, `CancelAsync`; `TripStatusService.GetDetailsAsync`; opens `TripForm` |
| `TripForm` | `LookupService.GetActiveBranchesAsync`, `GetAvailableVehiclesAsync`, `GetActiveDriversAsync`, `GetCurrentDriverForVehicleAsync`; `TripService.CreateAsync`, `UpdateAsync` |
| `TripShipmentsForm` | `TripShipmentService.GetViewAsync`, `AddAsync`, `RemoveAsync` |
| `DashboardControl`, `ReportsControl` | `DashboardService.GetSnapshotAsync`; `ReportsService.GetVehicleOptionsAsync`, `GetReportAsync` plus branch filters |

### Dispatcher

| Form/control | Service methods called |
|---|---|
| `TripsControl` | `LookupService.GetActiveBranchesAsync`, `GetAvailableVehiclesAsync`; `TripService.GetTripsAsync`, `GetByIdAsync`, `CancelAsync`; `TripStatusService.GetDetailsAsync`; opens `TripForm` where permitted |
| `TripForm` | `LookupService` lookup methods; `TripService.CreateAsync`, `UpdateAsync` where permitted |
| `TripShipmentsForm` | `TripShipmentService.GetViewAsync`, `AddAsync`, `RemoveAsync` |
| `DispatcherDashboardControl` | `BranchFilterService.GetOptionsAsync`; `DispatcherDashboardService.GetSnapshotAsync` |
| Dispatch workflow dialogs/controls | `DispatchService` dispatch/check methods where dispatch UI is opened by the module routing |
| `DashboardControl` / shared reports where permitted | `DashboardService.GetSnapshotAsync`; `ReportsService.GetVehicleOptionsAsync`, `GetReportAsync` |

### Maintenance Officer

| Form/control | Service methods called |
|---|---|
| `MaintenanceControl` | `BranchFilterService.GetOptionsAsync`; `MaintenanceService.GetMaintenanceAsync`, `CancelAsync`; `MaintenanceWorkService.StartWorkAsync`, `RecordServiceAsync`; opens `MaintenanceForm`, `RecordServiceForm` |
| `MaintenanceForm` | `MaintenanceService.GetVehicleOptionsAsync`, `ScheduleAsync`, `EditAsync` |
| `RecordServiceForm` | Produces `ServiceRecordRequest`; submitted to `MaintenanceWorkService.RecordServiceAsync` by `MaintenanceControl` |
| `MaintenanceDashboardControl` | `BranchFilterService.GetOptionsAsync`; `MaintenanceDashboardService.GetSnapshotAsync` |
| `DashboardControl` / shared reports where permitted | `DashboardService.GetSnapshotAsync`; `ReportsService.GetVehicleOptionsAsync`, `GetReportAsync` |

### Fuel/Finance Clerk

| Form/control | Service methods called |
|---|---|
| `FuelMonitorControl` | `BranchFilterService.GetOptionsAsync`; `FuelMonitorService.GetVehicleOptionsAsync`, `GetTripFilterOptionsAsync`, `GetAsync`, `GetForEditAsync`; opens `FuelLogForm` |
| `FuelLogForm` | `FuelMonitorService.GetFuelLogVehicleOptionsAsync`, `GetFuelLogTripOptionsAsync`, `GetPreviousFuelLogAsync`, `AddAsync`, `UpdateAsync` |
| `VehicleFuelHistoryForm` | `FuelMonitorService.GetVehicleHistoryAsync` |
| `FuelDashboardControl` | `BranchFilterService.GetOptionsAsync`; `FuelDashboardService.GetSnapshotAsync` |
| `DashboardControl` / shared reports where permitted | `DashboardService.GetSnapshotAsync`; `ReportsService.GetVehicleOptionsAsync`, `GetReportAsync` |

### Shared or permission-dependent module controls

`BranchesControl`, `UsersControl`, `VehiclesControl`, `DriversControl`, `AssignmentsControl`, `ShipmentsControl`, `TripsControl`, `MaintenanceControl`, `FuelMonitorControl`, `ReportsControl`, and their child forms are instantiated by `MainForm.CreateModuleControl` only after `Permissions.CanAccess(role, module)`. Therefore their actual role availability is permission-dependent; the tables above identify the service calls regardless of button visibility. `PlaceholderControl` has no business-service calls. `DashboardControl`, `DispatcherDashboardControl`, `MaintenanceDashboardControl`, and `FuelDashboardControl` are selected by role as shown in `MainForm`.

## 5. Shared class-library plan (8 lines)

1. Create a UI-free `FleetLink.Core` class library targeting `net10.0`.
2. Move UI-neutral `Models` contracts/enums and pure calculation/rule helpers first.
3. Move EF `Data` entities/context only into a separate data project if provider coupling is acceptable.
4. Move UI-neutral `Services` and authorization/branch-scope infrastructure behind interfaces.
5. Split `ExpiryHelper` and `MaintenanceDueHelper` into state/rule logic plus UI color adapters.
6. Keep `ReadOnlyUserControl`, `UiStyles`, forms, controls, and `System.Drawing` adapters in the WinForms project.
7. Inject configuration, session/user context, and database factories instead of reading UI/process globals directly.
8. Reference the shared libraries from WinForms, tests, and future non-UI hosts.
