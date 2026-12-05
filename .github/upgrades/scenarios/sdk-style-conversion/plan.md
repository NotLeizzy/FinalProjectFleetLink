# W2 Shared Core Extraction Plan

## Scope
Extract UI-neutral application layers into `FleetLink.Core`, preserve WinForms behavior, add the WPF host/theme foundation, and implement the WPF login shell using the shared authentication service.

## Tasks

### 01-core-project: Create FleetLink.Core and move UI-neutral code

Create the SDK-style `FleetLink.Core` project targeting `net10.0`, add only package references already used by the app that are required by the moved code, and move the UI-neutral Data, Models, Services, enums, and Helpers into it without changing namespaces. Keep WinForms/System.Drawing helpers in the application.

**Done when**: FleetLink.Core compiles as a UI-free `net10.0` library, no moved source is compiled by the WinForms project, namespaces remain unchanged, and no new package IDs are introduced.

---

### 02-configuration-and-adapters: Preserve configuration and UI helper behavior

Make database settings usable by a future WPF host through the existing environment override plus an appsettings-compatible file lookup, while retaining the current WinForms fallback. Split mixed helpers so rule/state logic is available from Core and color/UI adapters remain in the WinForms project with the same public namespace and behavior.

**Done when**: current WinForms startup/seeding and tests continue to resolve the database connection, future hosts can provide an appsettings.json connection string without WinForms references, and color-returning helpers remain app-side.

---

### 03-solution-validation: Wire projects and validate behavior

Add FleetLink.Core to the solution, reference it from the WinForms app and any necessary test projects, remove obsolete package/source ownership from the app only where safe, build the complete solution with zero errors and no warnings, and run the existing configured login/integration test path without exposing credentials.

**Done when**: solution build is successful with 0 errors and 0 warnings, relevant tests pass, login validation succeeds or its environment limitation is documented, forms remain behaviorally unchanged, and progress evidence lists every changed file.

---

### 04-wpf-project-and-themes: Add FleetLink.Wpf and shared visual resources

Create a new `FleetLink.Wpf` project targeting `net10.0-windows`, referencing `FleetLink.Core` and no new NuGet packages. Add `Themes/Colors.xaml`, `Themes/Styles.xaml`, and `Themes/Icons.xaml`, merge them from `App.xaml`, and implement the requested controls, cards, status chips, typography, colors, gradients, shadows, grids, and slim scrollbars. Validate all style resources through a temporary preview window, remove that window afterward, and configure WPF as the second startup project without removing WinForms.

**Done when**: WPF project and theme dictionaries build with 0 errors, all requested resource keys and styles are present, Icons.xaml glyphs are exercised by the temporary preview before deletion, no new PackageReference exists, WPF references Core, and solution startup configuration includes both WPF and WinForms.

---

### 05-wpf-login-window: Add WPF login experience using shared authentication

Create `FleetLink.Wpf/LoginWindow` based on the WinForms `NewLoginForm` behavior and the supplied login reference image. Use a navy gradient/logo information panel and a styled sign-in panel with email, password show/hide, remember-email storage, forgot-password dialog, async sign-in state, inline errors, Enter submission, lockout countdown, accessibility names, and correct tab order. Call the existing `FleetLink.Core.Services.AuthService` and use the existing `Session`; do not duplicate authentication or session business rules. On success open a placeholder `MainWindow`.

The requested `Design/LOGIN_SPEC.md` is absent from the workspace; `Forms/NewLoginForm.cs` and `Design/login-reference.png` are the available behavioral/design references. Do not expose or modify credentials in `testsettings.local.json`.

**Done when**: WPF LoginWindow builds with 0 errors, uses the shared AuthService/Session, contains the requested visual and interaction elements, stores only the remembered email under `%AppData%\\FleetLink\\login.json`, opens the placeholder MainWindow after success, and validation is documented without printing credentials.

---

### 06-wpf-main-window-shell: Add WPF navigation shell and role-aware menu

Create the WPF `MainWindow` shell with a navy gradient sidebar, logo tile, role-filtered menu, selected/hover states, user card, sign out, white header, breadcrumb, branch chip, refresh affordance, avatar, and content host. Implement a small `NavigationService` with `Navigate(page)` and `SetAction(text)`, showing an `In progress` card for pages not yet migrated. Derive menu visibility and access levels from the existing `Permissions` matrix used by WinForms `MainForm`; do not add items or invent checks. Fleet Manager Maintenance must remain view/schedule-only as represented by the shared permission level.

**Done when**: WPF MainWindow builds with 0 errors, all five roles produce the same module visibility as WinForms/Permissions, the shell supports navigation and sign-out to LoginWindow, branch/header/user details use the shared Session, and validation documents each role without modifying Core permission behavior.

---

### 07-wpf-reusable-controls: Add reusable WPF controls and async error handling

Create reusable controls in `FleetLink.Wpf/Controls` for page headers, statistics, search, empty states, status chips, modal dialogs, busy overlays, and friendly asynchronous service-call handling. Status presentation must use the existing Core status enums and preserve their stored integer values. Dialog helpers must expose MessageBox-compatible results, and error handling must reuse `FleetLink.Core.Helpers.ExceptionHelper`.

**Done when**: all requested controls and helpers build in the WPF project with 0 errors and 0 warnings, status conversion uses existing enum names without changing stored values, dialogs support primary/cancel actions and Esc close behavior, busy overlays and async service-call handling are reusable, and validation is documented.

---

### 08-wpf-role-dashboards: Port role-aware dashboards to WPF pages

Port the existing WinForms dashboard behavior to WPF pages for every role, preserving the same dashboard service calls, KPI numbers, role-specific tile visibility, branch filtering, list columns, refresh behavior, and vehicle-status data. Render the vehicle-status chart with WPF shapes, starting its axis at zero and showing status-specific colors or a `No data yet` state when all values are zero.

**Done when**: all role dashboards use the existing dashboard and branch-filter services, show only the KPIs available to that role in WinForms, display both lists with matching column names, support branch filtering and refresh, render the status chart without clipped labels and with a zero-based axis, build with 0 errors, and validation covers all five roles.

---

### 09-wpf-administrator-users-branches: Port Administrator Users and Branches screens

Port the Administrator Users and Roles and Branches list screens to WPF using the existing service contracts and WinForms field, validation, and action behavior. Use the reusable WPF list and dialog patterns, wire list/add/edit breadcrumb actions, and preserve service-side validation without changing Core services.

**Done when**: Users and Branches list pages, search/filter actions, add/edit dialogs, validation/error handling, and Administrator navigation compile and work against the existing services; the WPF project builds with 0 errors; relevant Administrator service tests pass; and Vehicles, Drivers, and Reports are explicitly left for later W8 messages.

---

### 10-wpf-fleet-manager-vehicles-drivers: Port Fleet Manager Vehicles and Drivers screens

Port the Fleet Manager Vehicles and Drivers list pages to WPF using the existing `VehicleService` and `DriverService` contracts and the WinForms field names, filters, status values, and grid columns. These are read-only for Fleet Manager, so no add/edit/delete actions are exposed. The branch scope must initialize from `Session.CurrentUser.BranchId` and remain within the service-enforced branch scope.

**Done when**: Vehicles and Drivers pages use the reusable list pattern, search/status/inactive filters and details navigation are available, branch scope defaults to the Fleet Manager’s own branch, no mutation actions are shown, existing services remain unchanged, WPF builds with 0 errors, and validation is documented. Assignments, Maintenance monitoring, Fuel Monitor, and Reports remain for later W9 messages.
