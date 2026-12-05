# 10-wpf-fleet-manager-vehicles-drivers: Port Fleet Manager Vehicles and Drivers screens

Port the Fleet Manager Vehicles and Drivers list pages to WPF using the existing `VehicleService` and `DriverService` contracts and the WinForms field names, filters, status values, and grid columns. These are read-only for Fleet Manager, so no add/edit/delete actions are exposed. The branch scope must initialize from `Session.CurrentUser.BranchId` and remain within the service-enforced branch scope.

**Done when**: Vehicles and Drivers pages use the reusable list pattern, search/status/inactive filters and details navigation are available, branch scope defaults to the Fleet Manager’s own branch, no mutation actions are shown, existing services remain unchanged, WPF builds with 0 errors, and validation is documented. Assignments, Maintenance monitoring, Fuel Monitor, and Reports remain for later W9 messages.
