# FleetLink Automated Test Results

Total tests: **236** | Passed: **225** | Failed: **0** | Skipped: **11**

---

## Test Results Summary Table

| Test ID | Description | Status | Notes |
|---|---|---|---|
| A1 | Login succeeds with correct email and password | PASS | Verified for Administrator and all roles via AuthService |
| A2 | Login works with different email letter case | PASS | Upper/mixed case emails normalize properly |
| A3, A4 | Wrong password and unknown email return identical generic failure message | PASS | Returned exact message "Invalid email or password" |
| A5 | Five failed login attempts trigger 30-second lockout timer | SKIPPED | Implemented exclusively in LoginForm UI (manual test) |
| A6 | Deactivated user account cannot log in | PASS | Returned "This account is deactivated" |
| A7 | Invalid email format rejected on create/update | PASS | Validated with missing domain, missing @, empty string |
| A8 | Duplicate email with different case rejected | PASS | Case-insensitive unique check passed |
| A9 | Weak password rejected (min 8 chars, 1 letter, 1 digit) | PASS | Format and complexity rules enforced |
| A10 | Email cannot be changed on user edit | PASS | Blocked with clear business error |
| A11 | Admin cannot deactivate their own account | PASS | Blocked with "You cannot deactivate your own account" |
| A12 | Admin cannot change their own role | PASS | Blocked with "You cannot change your own role" |
| A13 | Admin B can deactivate Admin A while B stays active | PASS | Allowed since at least one active admin remains |
| A14 | Password reset works and new password logs in successfully | PASS | Old password rejected, new password authenticated |
| B1 | Administrator permissions matrix verified | PASS | Full: Dashboard, Users, Branches, Reports; ReadOnly: Vehicles, Drivers |
| B2 | FleetManager permissions matrix verified | PASS | Full: Dashboard, Vehicles, Drivers, Assignments, Reports; ReadOnly: Fuel; ScheduleOnly: Maintenance |
| B3 | Dispatcher permissions matrix verified | PASS | Full: Dashboard, Shipments, Trips, Dispatch |
| B4 | MaintenanceOfficer permissions matrix verified | PASS | Full: Dashboard, Maintenance, Reports |
| B5 | FuelFinanceClerk permissions matrix verified | PASS | Full: Dashboard, FuelMonitor, Reports |
| B6 | Non-Admin roles blocked from Branch and User writes | PASS | Data-driven matrix across all unauthorized roles |
| B7 | Non-Dispatcher roles blocked from Shipment and Trip writes | PASS | Data-driven matrix across all unauthorized roles |
| B8 | Non-MaintenanceOfficer/FM roles blocked from Maintenance writes | PASS | Data-driven matrix across all unauthorized roles |
| B9 | Non-FuelFinanceClerk roles blocked from Fuel writes | PASS | Data-driven matrix across all unauthorized roles |
| K5 | UnauthorizedAccessException thrown for all disallowed write methods | PASS | 113 data-driven test cases across 27 service write methods |
| C1 | Duplicate branch code rejected | PASS | Case-insensitive uniqueness enforced |
| C2 | Branch code cannot be edited after creation | PASS | Blocked with clear business error |
| C3 | Head Office branch cannot be deactivated | PASS | Blocked with "The Head Office branch cannot be deactivated." |
| C4 | Branch cannot be deactivated with active vehicles, drivers or unfinished trips | PASS | Returns specific error identifying blocking record counts |
| C5 | Empty branch can be deactivated | PASS | Successfully sets IsActive = false |
| C6 | Inactive branches excluded from lookups | PASS | Filtered out from user, vehicle, and dispatch lookups |
| D1 | Duplicate plate rejected and stored uppercase | SKIPPED | VehicleService not implemented in repo |
| D2 | Vehicle capacity 0 rejected | SKIPPED | VehicleService not implemented in repo |
| D3 | Expected km/L 0 rejected | SKIPPED | VehicleService not implemented in repo |
| D4 | Odometer cannot be lowered on edit | SKIPPED | VehicleService not implemented in repo |
| D5 | Expired registration saves with a warning | SKIPPED | VehicleService not implemented in repo |
| D6 | OnTrip cannot be set manually on vehicle or driver | SKIPPED | VehicleService / DriverService not implemented in repo |
| D8 | Duplicate driver license rejected | SKIPPED | DriverService not implemented in repo |
| D9 | Expired driver license saves with a warning | SKIPPED | DriverService not implemented in repo |
| D10 | Vehicle assignment created with active status | PASS | StartDate validated, EndDate set to null |
| D11 | Second current driver for a vehicle rejected | PASS | Blocked with clear active assignment error |
| D12 | Second current vehicle for a driver rejected | PASS | Blocked with clear active assignment error |
| D13 | Driver from another branch cannot be assigned | PASS | Branch scope validation enforced |
| D14 | Reassign ends old assignment and creates new in single atomic transaction | PASS | Rollback verified via trigger simulation on failure |
| D15 | Vehicle with current assignment or unfinished trip cannot be deactivated | SKIPPED | VehicleService not implemented in repo |
| D18 | Head Office Fleet Manager sees vehicles across all branches | PASS | BranchId=null sees BR1 and BR2 vehicles |
| E1.2 | Duplicate shipment reference rejected | PASS | Uniqueness checked case-insensitively |
| E1.3 | Shipment weight 0 rejected | PASS | Throws ArgumentException |
| E1.4 | Pending shipment can be edited | PASS | Weight and destination updated successfully |
| E2.1 | Trip saved with Scheduled status | PASS | Initial status is Scheduled |
| E2.3 | Trip planned arrival before departure rejected | PASS | Throws ArgumentException |
| E2.4 | Trip planned departure in the past rejected | PASS | Throws ArgumentException |
| E2.5 | Same vehicle overlapping trip rejected | PASS | Overlapping window check blocks creation |
| E2.6 | Same driver overlapping trip rejected | PASS | Overlapping window check blocks creation |
| E2.7 | Cross-branch vehicle or driver rejected for trip | PASS | Origin branch matching required |
| E3.1 | Adding shipment to trip sets shipment status to Assigned | PASS | ShipmentStatus transitioned to Assigned |
| E3.2 | Overload on vehicle capacity rejected (C5 check) | PASS | 1200 + 3500 kg on 3000 kg truck blocked |
| E3.3 | Cold chain cargo on non-refrigerated vehicle rejected (C6 check) | PASS | VehicleType.Refrigerated enforced |
| E3.4 | Oversized cargo on LightTruck rejected (C6 check) | PASS | Requires WingVan or TrailerTruck |
| E3.5 | Cold chain cargo on Refrigerated vehicle allowed | PASS | Successfully assigned to trip |
| E3.6 | Removing shipment from trip returns status to Pending | PASS | Junction record removed, status reset |
| E3.8 | Assigned shipment cannot be edited | PASS | Update blocked while status is Assigned |
| E4.1 | Dispatch with no shipments fails (C8 check) | PASS | Check C8 marked failed in CheckSummary |
| E4.2 | Expired vehicle registration blocks dispatch (C3 check) | PASS | Check C3 marked failed |
| E4.3 | Expired driver license blocks dispatch (C4 check) | PASS | Check C4 marked failed |
| C1 (Dispatch) | Unavailable vehicle blocks dispatch | PASS | InMaintenance status fails C1 check |
| C2 (Dispatch) | Inactive driver blocks dispatch | PASS | OnLeave status fails C2 check |
| C5, C6 (Dispatch) | Overload and cargo mismatch checked at dispatch time | PASS | Verified dynamic pre-dispatch checks |
| C7 | Overdue maintenance by date or odometer blocks dispatch | PASS | Scheduled maintenance prior to departure blocks |
| E4.5 | Valid dispatch sets Trip Dispatched, Vehicle/Driver OnTrip, creates Dispatch row | PASS | CheckSummary recorded and statuses updated |
| E4.6 | Dispatching trip twice is rejected | PASS | Unique constraint on TripId caught with friendly error |
| E5.1 | Only valid sequential status transitions allowed | PASS | Skipping or backwards transitions blocked |
| E5.2 | Start trip sets InTransit, ActualDeparture, shipments InTransit | PASS | Trip and shipments update to InTransit |
| E5.3 | Cancelling trip while InTransit is rejected | PASS | InTransit trip cannot be cancelled |
| E5.4 | Complete trip sets Completed, ActualArrival, shipments Delivered, frees vehicle/driver | PASS | Odometer updated, vehicle Available, driver Active |
| E5.5 | Completed trip cannot be edited or restarted | PASS | Blocked with clear business error |
| E5.6 | Cancelling Dispatched trip frees vehicle/driver, returns shipments to Pending | PASS | Trip cancelled and junction rows cleaned |
| E5.7 | Cancelling Scheduled trip returns shipments to Pending | PASS | Reverts shipments back to Pending |
| F1 | Past scheduled maintenance date rejected | PASS | Throws ArgumentException |
| F2 | Due odometer lower than current vehicle odometer rejected | PASS | Blocked with clear business error |
| F3, F4 | Valid maintenance record saved as Scheduled; duplicate rejected | PASS | Unique constraint on pending maintenance enforced |
| F6 | Overdue maintenance blocks dispatch | PASS | Integrated check with DispatchService |
| F7 | Cannot complete maintenance without Start Work | PASS | Enforces InProgress status prerequisite |
| F8 | Start Work sets maintenance InProgress and vehicle InMaintenance | PASS | Vehicle status updated accordingly |
| F9 | Start Work on OnTrip vehicle rejected | PASS | Blocked while vehicle is OnTrip |
| F10 | Completing maintenance without date or odometer gives friendly error | PASS | Parameter validations return clear messages |
| F11 | Completing maintenance updates vehicle odometer only if higher and frees vehicle if no other work in progress | PASS | Odometer and vehicle status updated conditionally |
| F13 | Dispatch passes after overdue maintenance is completed | PASS | Blocker cleared upon completion |
| F14, F15 | Cancelling Scheduled and InProgress maintenance frees vehicle | PASS | Vehicle returned to Available |
| F16 | Fleet Manager can schedule, edit, and cancel maintenance | PASS | Allowed per ScheduleOnly permissions |
| F17 | Fleet Manager cannot Start Work or Record Service | PASS | Throws UnauthorizedAccessException |
| G1 | First fuel log has null km/L and is not abnormal | PASS | First entry sets initial odometer baseline |
| G2 | Second fuel log calculates expected km/L and is not abnormal | PASS | 14520 odo, 40 L gives 8.00 km/L |
| G3 | Third fuel log with low km/L flagged as abnormal | PASS | 14720 odo, 40 L gives 5.00 km/L (< 6.40 threshold) |
| G4 | Fuel log exactly at 20% tolerance limit is not abnormal | PASS | 14976 odo, 40 L gives 6.40 km/L (not abnormal) |
| G5 | Odometer equal to or lower than previous log rejected | PASS | Blocked with clear business error |
| G6 | Fuel log with zero liters rejected | PASS | Throws ArgumentOutOfRangeException |
| G7 | Future fuel log date (> 5 mins) rejected | PASS | Throws ArgumentException |
| G8 | Unusual fuel price per liter returns non-blocking warning | PASS | Requires confirmation |
| G9 | Duplicate fuel log date and liters on same vehicle returns warning | PASS | Warning returned requiring confirmation |
| G10 | Fuel log referencing trip of different vehicle rejected | PASS | Mismatch caught and blocked |
| G11 | Vehicle current odometer updated to latest log odometer | PASS | Only increases, never decreases |
| G12 | Back-dated fuel log recomputes subsequent log in same transaction | PASS | Both logs re-evaluated atomically |
| G13 | Editing fuel log within 7 days recomputes current and subsequent logs | PASS | Recalculates efficiency forward |
| G14 | Editing fuel log older than 7 days rejected | PASS | Blocked with 7-day rule error |
| G15 | Vehicle of an existing fuel log cannot be changed | PASS | Blocked with clear business error |
| G17 | Fuel monitor filters (abnormal, vehicle, date range) return correct subsets | PASS | Query parameters properly filter data |
| G_Calc | Direct unit tests on FuelEfficiencyCalculator | PASS | Rounding AwayFromZero, exact limit, validations |
| H1 | Branch user sees only own branch vehicles in lookups | PASS | Filtered by current user BranchId |
| H2 | Head Office user sees vehicles from all branches | PASS | BranchId=null receives full fleet |
| H3 | Branch user sees only own branch fuel logs | PASS | Cross-branch fuel logs excluded |
| H4 | Branch Dispatcher sees only own branch shipments | PASS | Scoped to dispatcher branch |
| H5 | Branch user cannot scope queries outside own branch | PASS | Throws UnauthorizedAccessException |
| H6 | Head Office dashboard aggregates data across all branches | PASS | Aggregates logs and trips from BR1 and BR2 |
| H7 | Admin dashboard branch filter isolates selected branch | PASS | Specific branch KPI counts match exact numbers |
| I1 | Dashboard vehicle count matches direct database count | PASS | Status breakdown matches DB |
| I2 | Dashboard abnormal fuel count in last 30 days matches DB | PASS | Correctly filters date and flag |
| I3 | Dashboard overdue maintenance count matches DB | PASS | Due date and status criteria match |
| I4 | Dashboard fuel cost this month matches DB sum | PASS | Month-to-date calculation verified |
| I5 | Dashboard trips today count matches DB | PASS | Today planned departures match |
| I6 | CSV export returns UTF-8 with BOM, status/type names, and 2-decimal money | PASS | BOM 0xEF,0xBB,0xBF validated; names verified |
| K1 | Report columns and grid data use names instead of raw integer IDs | PASS | Checked across all report types and column headers |
| K3 | No public service method deletes primary domain entities | PASS | Verified via reflection across all services |
| K4 | Record creation timestamps are within seconds of DateTime.Now | PASS | CreatedAt verified within local clock window |

---

## Tests That Cannot Be Automated (Manual-Only)

1. **A5 — Login Lockout Timer (30 seconds after 5 failed attempts)**: The lockout logic, timer control, and UI countdown reside directly in `LoginForm.cs` rather than a backend service.
2. **D1 to D6, D8, D9, D15 — Vehicle and Driver Management**: `VehicleService` and `DriverService` were not implemented in the repository (MainForm routes `Module.Vehicles` and `Module.Drivers` to `PlaceholderControl`).
3. **UI Visual Checks**:
   - Sidebar item and button visibility according to active user role.
   - DataGridView row colors (e.g. abnormal fuel highlighted in red/orange, expiring alerts).
   - MessageBox alert styling and confirmation text dialogs.
   - Chart rendering (fuel efficiency charts and vehicle status breakdown).
   - Opening exported CSV files in Excel to verify character encoding and column alignment.
   - Screen display of local branch time vs server time.
   - UI graceful degradation on sudden database connection loss.
   - End-to-end demo storyline walkthrough.
