# 04-wpf-project-and-themes: Add FleetLink.Wpf and shared visual resources

Create a new `FleetLink.Wpf` project targeting `net10.0-windows`, referencing `FleetLink.Core` and no new NuGet packages. Add `Themes/Colors.xaml`, `Themes/Styles.xaml`, and `Themes/Icons.xaml`, merge them from `App.xaml`, and implement the requested controls, cards, status chips, typography, colors, gradients, shadows, grids, and slim scrollbars. Validate all style resources through a temporary preview window, remove that window afterward, and configure WPF as the second startup project without removing WinForms.

## Research findings

- The solution is `FinalProjectFleetLink.slnx` and currently contains `FinalProjectFleetLink.csproj`, `FleetLink.Core/FleetLink.Core.csproj`, `FleetLink.Tests/FleetLink.Tests.csproj`, and `FuelEfficiencyTests/FuelEfficiencyTests.csproj`.
- The WinForms app targets `net10.0-windows`; Core targets `net10.0`; WPF should target `net10.0-windows` to match the app's Windows-capable framework.
- `FleetLink.Core` exposes the UI-neutral application layers and has no package dependency that WPF needs to duplicate. WPF must use a `ProjectReference` only and add no `PackageReference`.
- The repository contains bundled `Resources/PlusJakartaSans-VariableFont_wght.ttf` and italic font files, but no existing WPF resource dictionary. The requested default font is Segoe UI; the bundled font can remain available for future parity without introducing package or font-loading complexity.
- The current `.slnx` has no project startup metadata. After adding the WPF project, use the IDE startup-project capability to select both WPF and WinForms; retain both projects.
- WPF/XAML requires `Microsoft.NET.Sdk.WindowsDesktop`, `UseWPF=true`, and a `net10.0-windows` target. Because this introduces XAML, validation should use Visual Studio MSBuild if `dotnet build` lacks WPF markup compiler support.

## Implementation constraints

- Theme resources must be self-contained and use stable `x:Key` names for colors, brushes, typography, controls, card, status chip, and icons.
- `Icons.xaml` will expose Segoe Fluent Icons glyph strings as resources; the temporary preview window must render every glyph resource before it is deleted.
- Do not modify existing WinForms forms or business logic. Do not expose credentials or alter test settings.

**Done when**: WPF project and theme dictionaries build with 0 errors, all requested resource keys and styles are present, Icons.xaml glyphs are exercised by the temporary preview before deletion, no new PackageReference exists, WPF references Core, and solution startup configuration includes both WPF and WinForms.
