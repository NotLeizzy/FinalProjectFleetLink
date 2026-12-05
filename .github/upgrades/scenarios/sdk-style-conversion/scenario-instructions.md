# SDK-style Project Conversion

## Strategy
Extract UI-neutral application layers into a new SDK-style `FleetLink.Core` library while retaining UI-coupled helpers in the WinForms executable.

## Preferences
- **Flow Mode**: Automatic
- **Commit Strategy**: Manual
- **Target Framework**: FleetLink.Core targets `net10.0`; the WinForms app remains `net10.0-windows`
- **Preserve namespaces**: Keep existing namespaces unchanged
- **Validation**: Build the full solution warning-free and run the existing configured login/integration tests without exposing credentials

## Decisions
- Work on the current `master` branch; do not modify or commit the pre-existing untracked `Design/MIGRATION_AUDIT.md`.
- Use the existing environment-variable connection override and add an appsettings-compatible fallback for future non-WinForms hosts without changing current local behavior.
- Keep `ExpiryHelper` and `MaintenanceDueHelper` UI color adapters in the WinForms project; move their state/rule logic and enums to `FleetLink.Core` while preserving public helper namespaces and behavior through app-side adapters.
- W3 adds `FleetLink.Wpf` targeting `net10.0-windows`, referencing `FleetLink.Core`, with no new NuGet packages; WPF is configured as a second startup project while WinForms remains a startup project.
- W3 theme dictionaries are `Themes/Colors.xaml`, `Themes/Styles.xaml`, and `Themes/Icons.xaml`, merged from `App.xaml`; a temporary style-preview window is validation-only and must be deleted.

## Custom Instructions
- Do not edit forms unless required to compile after extraction.
- Do not print or modify configured test credentials or secrets.
