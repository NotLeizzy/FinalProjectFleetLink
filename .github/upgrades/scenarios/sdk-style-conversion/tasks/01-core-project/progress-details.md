# Progress: 01-core-project

## Changes
- Created `FleetLink.Core/FleetLink.Core.csproj` targeting `net10.0` without Windows Forms.
- Added only existing application package IDs needed by the extracted code: BCrypt.Net-Next 4.0.3, Microsoft.EntityFrameworkCore 10.0.0, Microsoft.EntityFrameworkCore.SqlServer 10.0.0, and Microsoft.Data.SqlClient 7.1.2. The EF Design tooling package remains app-owned.
- Moved `Data`, `Models`, `Services`, `DBConnections.cs`, and UI-neutral helper source into `FleetLink.Core` without namespace changes.
- Kept `Helpers/EnumDisplay.cs`, `Helpers/ReadOnlyUserControl.cs`, `Helpers/UiStyles.cs`, and drawing-based adapters in the WinForms project.
- Added Core `ExpiryState`, `MaintenanceDueState`, and `MaintenanceDueRules`; Core services now use the UI-free maintenance rules, while the app adapter preserves the existing color API.
- Added FleetLink.Core to `FinalProjectFleetLink.slnx` and referenced it from the WinForms project.

## Validation
- `dotnet build FleetLink.Core/FleetLink.Core.csproj`: passed with 0 errors and 0 warnings.
- The first Core build exposed the expected UI-coupled `EnumDisplay` and mixed-helper references; those were corrected before completion.

## Limitations
- Full solution and login/test validation are deferred to tasks 02 and 03.
