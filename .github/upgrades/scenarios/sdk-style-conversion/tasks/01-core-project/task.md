# 01-core-project: Create FleetLink.Core and move UI-neutral code

Create the SDK-style `FleetLink.Core` project targeting `net10.0`, add only package references already used by the app that are required by the moved code, and move the UI-neutral Data, Models, Services, enums, and Helpers into it without changing namespaces. Keep WinForms/System.Drawing helpers in the application.

## Research findings

- Affected projects: `FinalProjectFleetLink.csproj` (`net10.0-windows` WinForms app), new `FleetLink.Core/FleetLink.Core.csproj` (`net10.0`), and the two existing test projects that consume the app transitively.
- The app is already SDK-style and currently owns `BCrypt.Net-Next` 4.0.3, `Microsoft.Data.SqlClient` 7.1.2, `Microsoft.EntityFrameworkCore` 10.0.0, `Microsoft.EntityFrameworkCore.Design` 10.0.0 (private assets), `Microsoft.EntityFrameworkCore.SqlServer` 10.0.0, and `ScottPlot.WinForms` 5.0.55. Core needs the first five only; ScottPlot remains app-only.
- Candidate source confirmed in `Data/` (8 files), `Models/` (2 files), `Services/` (21 files), root `DBConnections.cs`, and UI-neutral `Helpers/` files. Namespaces must remain `FinalProjectFleetLink.Data`, `FinalProjectFleetLink.Models`, `FinalProjectFleetLink.Services`, `FinalProjectFleetLink.Helpers`, and `FinalProjectFleetLink`.
- UI exclusions confirmed: `Helpers/ReadOnlyUserControl.cs` (`UserControl`/`Control`), `Helpers/UiStyles.cs` (`Color`/`Font`), and color adapter methods in `ExpiryHelper` and `MaintenanceDueHelper`. Their UI-free state/rule logic must be separated in the next task.
- The app uses SDK default compile globs, so physically moving neutral files out of the app prevents duplicate types; the WinForms project will retain only UI code and UI helpers.
- `DBConnections` is used by `Form1`, `DatabaseSeeder`, and `DbContextFactory`; it must remain namespace-compatible after moving.

## Execution notes

Create the Core project and move only the confirmed UI-neutral source first. Preserve existing source text and namespaces, then add the project to the solution and a project reference from the WinForms app. Configuration and mixed-helper refactoring are tracked in task 02.

**Done when**: FleetLink.Core compiles as a UI-free `net10.0` library, no moved source is compiled by the WinForms project, namespaces remain unchanged, and no new package IDs are introduced.
