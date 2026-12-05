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

## Validation

Build the full solution and run the configured tests without exposing credentials. Existing legacy warnings must be investigated and documented; no warnings may be suppressed without approval.
