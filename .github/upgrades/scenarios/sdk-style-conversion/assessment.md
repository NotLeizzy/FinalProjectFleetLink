# Assessment: W2 Shared Core Extraction

## Projects in Scope
| Project | Path | Current target | Role | Finding |
|---|---|---|---|---|
| FinalProjectFleetLink | `FinalProjectFleetLink.csproj` | `net10.0-windows` | WinForms executable | Contains all source folders through SDK default globbing; currently owns EF, SQL client, BCrypt, and ScottPlot references |
| FleetLink.Core | new `FleetLink.Core/FleetLink.Core.csproj` | `net10.0` | UI-free class library | Does not exist; will receive Data, Models, Services, enums, and UI-neutral Helpers |
| FleetLink.Tests | `FleetLink.Tests/FleetLink.Tests.csproj` | `net10.0-windows` | xUnit integration tests | References the application; should consume Core transitively without changing test settings |
| FuelEfficiencyTests | `FuelEfficiencyTests/FuelEfficiencyTests.csproj` | `net10.0-windows` | xUnit fuel tests | References the application; should continue resolving the calculator through the app/Core reference |

## Baseline
- Solution: `FinalProjectFleetLink.slnx`
- Baseline build: succeeds with 0 errors and 10 existing NU1701 warnings from OpenTK assets transitively restored through ScottPlot in the two test projects.
- Existing untracked file: `Design/MIGRATION_AUDIT.md`; it is pre-existing and will remain untouched.

## Extraction Findings
- `Data/*`, `Models/*`, and `Services/*` have no direct WinForms/System.Drawing references and are candidates for the UI-free library.
- Most `Helpers/*` are UI-neutral, including `DbContextFactory`, `DatabaseSeeder`, `BranchScope`, `PasswordHasher`, `Permissions`, `ServiceErrors`, `Session`, `TimeWindowHelper`, `FuelEfficiencyCalculator`, and related rule/config helpers.
- `Helpers/ReadOnlyUserControl.cs` and `Helpers/UiStyles.cs` are UI-only and must remain in the WinForms project.
- `Helpers/ExpiryHelper.cs` and `Helpers/MaintenanceDueHelper.cs` mix UI-free state/rule logic with `System.Drawing.Color` adapters. Their state/rule methods and enums can move; color adapter methods must remain app-side to keep the Core project UI-free.
- `DBConnections.cs` uses `Microsoft.Data.SqlClient` and currently supports `FLEETLINK_TEST_CONNECTION`, otherwise a local hard-coded SQL Server connection. It should move to Core and gain an optional appsettings.json connection-string lookup while preserving the environment override and local fallback.
- Existing namespaces are `FinalProjectFleetLink.*`; moving files physically does not require namespace changes.

## Package Constraints
- FleetLink.Core may reference only package IDs already used by the app and needed by moved code: `BCrypt.Net-Next`, `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Design` (private assets), `Microsoft.EntityFrameworkCore.SqlServer`, and `Microsoft.Data.SqlClient`.
- No new third-party packages will be introduced.
- The WinForms-only `ScottPlot.WinForms` reference remains in the app.

## Risks and Decisions
- SDK default compile globs require physically moving extracted source or explicitly removing it from the app; physical moves are preferred to avoid duplicate types.
- UI color adapters need to preserve the existing `FinalProjectFleetLink.Helpers` namespace and method names while delegating state computation to Core.
- Full warning-free validation may be limited by pre-existing NU1701 warnings from OpenTK 3.1.0; these will be investigated and not silently suppressed.
- Login validation will use the existing configured test account path via the test project; credentials will not be printed or changed.
