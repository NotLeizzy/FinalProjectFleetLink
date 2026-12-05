# 08-wpf-role-dashboards: Port role-aware dashboards to WPF pages

## Research Findings
- WinForms `Forms/MainForm.CreateModuleControl` selects `DashboardControl` for Administrator/Fleet Manager, `DispatcherDashboardControl` for Dispatcher, `MaintenanceDashboardControl` for Maintenance Officer, and `FuelDashboardControl` for Fuel/Finance Clerk.
- Existing Core services are authoritative and must be called unchanged: `DashboardService`, `DispatcherDashboardService`, `MaintenanceDashboardService`, `FuelDashboardService`, and `BranchFilterService.GetOptionsAsync(Module.Dashboard)`.
- Base dashboard uses `DashboardKpis`, expiring items, abnormal fuel items, and vehicle status counts. Dispatcher uses six KPI values and shipment/trip list data. Maintenance uses six KPI values, vehicles-to-service and workshop lists, plus monthly costs. Fuel uses six KPI values, recent entries and abnormal entries, plus monthly costs.
- WPF must use `Session.CurrentUser.Role` only to select the already-existing service contract; it must not duplicate business calculations or invent KPI visibility. Each role page will be created as a WPF `UserControl` and navigation will route Dashboard to the matching page.
- WPF charting will use `Canvas`/`Rectangle`/`TextBlock` shapes only, with a zero baseline and explicit status colors. Empty/all-zero status data displays `No data yet`.
- WPF build requires Visual Studio MSBuild because the project contains XAML. Existing WPF controls from W6 provide `PageHeader`, `StatCard`, `SearchBox`, `BusyOverlay`, and `ServiceCallHelper`.
