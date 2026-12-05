# 06-wpf-main-window-shell: Add WPF navigation shell and role-aware menu

Create the WPF `MainWindow` shell with a navy gradient sidebar, logo tile, role-filtered menu, selected/hover states, user card, sign out, white header, breadcrumb, branch chip, refresh affordance, avatar, and content host. Implement a small `NavigationService` with `Navigate(page)` and `SetAction(text)`, showing an `In progress` card for pages not yet migrated. Derive menu visibility and access levels from the existing `Permissions` matrix used by WinForms `MainForm`; do not add items or invent checks. Fleet Manager Maintenance must remain view/schedule-only as represented by the shared permission level.

## Research findings

- `Forms/MainForm.BuildSidebar` iterates `Enum.GetValues<Module>()` in enum order and includes only modules where `Permissions.CanAccess(role, module)` is true. WPF must use the same enumeration and predicate, not a copied role-specific list.
- The shared permission matrix is in `FleetLink.Core/Helpers/Permissions.cs`: Administrator gets Dashboard, Users, Branches, Reports (Full) plus Vehicles/Drivers (ReadOnly); Fleet Manager gets Dashboard, Vehicles, Drivers, Assignments, Reports (Full), Maintenance (ScheduleOnly), FuelMonitor (ReadOnly); Dispatcher gets Dashboard, Shipments, Trips, Dispatch (Full); Maintenance Officer gets Dashboard, Maintenance, Reports (Full); Fuel/Finance Clerk gets Dashboard, Reports, FuelMonitor (Full).
- `Module`, `Role`, and `AccessLevel` are in `FleetLink.Core/Models/Enums.cs`; `Session.CurrentUser` provides FullName, Role, BranchId, and `IsHeadOffice`.
- `MainForm.CreateModuleControl` confirms the module destinations, but WPF pages are not yet migrated; every WPF destination therefore uses an `In progress` placeholder while preserving module names and access levels.
- The existing WPF `MainWindow` is only a placeholder from W4 and can be replaced. `LoginWindow` opens it after shared `AuthService` success; sign out must call `Session.Logout()`, close the shell, and show a new LoginWindow.
- WPF uses the package-free theme dictionaries already merged in `App.xaml`, including `SidebarBrush`, `NavyBrush`, `CardBrush`, `AccentOrangeBrush`, `BorderBrush`, `MutedBrush`, `PrimaryButtonStyle`, `IconButtonStyle`, `CardStyle`, and `FluentIconsFont`.
- No Core services or permission behavior should be changed. Branch chip data can be loaded from `UserAccount.Branch` using the existing Core `DbContextFactory` and `Branch` model; Head Office is displayed only when `Session.CurrentUser.BranchId` is null.

## Exact role menu validation matrix

| Role | Visible modules in enum order |
|---|---|
| Administrator | Dashboard, Users, Branches, Vehicles, Drivers, Reports |
| Fleet Manager | Dashboard, Vehicles, Drivers, Assignments, Maintenance, Fuel Monitor, Reports |
| Dispatcher | Dashboard, Shipments, Trips, Dispatch |
| Maintenance Officer | Dashboard, Maintenance, Reports |
| Fuel/Finance Clerk | Dashboard, Fuel Monitor, Reports |

**Done when**: WPF MainWindow builds with 0 errors, all five roles produce the same module visibility as WinForms/Permissions, the shell supports navigation and sign-out to LoginWindow, branch/header/user details use the shared Session, and validation documents each role without modifying Core permission behavior.
