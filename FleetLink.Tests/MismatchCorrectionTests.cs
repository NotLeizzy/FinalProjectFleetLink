using System.Reflection;
using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Xunit;

namespace FleetLink.Tests;

public sealed class MismatchCorrectionTests
{
    [Fact]
    public void ReportPermissions_MatchDocumentedRoleResponsibilities()
    {
        // Administrator: TripsSummary, MaintenanceHistory, CurrentAssignments only
        Assert.True(ReportsService.IsReportAllowed(Role.Administrator, ReportType.TripsSummary, isHeadOffice: true));
        Assert.True(ReportsService.IsReportAllowed(Role.Administrator, ReportType.MaintenanceHistory, isHeadOffice: false));
        Assert.True(ReportsService.IsReportAllowed(Role.Administrator, ReportType.CurrentAssignments, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.VehicleList, isHeadOffice: false));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.DriverList, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.MaintenanceCostPerVehicle, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.OverdueUpcomingMaintenance, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.VehiclesWithoutRecentMaintenance, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.UserAccounts, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.AssignmentHistory, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.ExpiringDocuments, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.FuelUsage, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.Administrator, ReportType.MonthlyFuelCostPerBranch, isHeadOffice: true));

        // Fleet Manager: fleet/ops/maintenance/fuel reports, never UserAccounts; monthly branch fuel only for Head Office
        Assert.False(ReportsService.IsReportAllowed(Role.FleetManager, ReportType.UserAccounts, isHeadOffice: true));
        Assert.True(ReportsService.IsReportAllowed(Role.FleetManager, ReportType.VehicleList, isHeadOffice: false));
        Assert.True(ReportsService.IsReportAllowed(Role.FleetManager, ReportType.FuelUsage, isHeadOffice: false));
        Assert.False(ReportsService.IsReportAllowed(Role.FleetManager, ReportType.MonthlyFuelCostPerBranch, isHeadOffice: false));
        Assert.True(ReportsService.IsReportAllowed(Role.FleetManager, ReportType.MonthlyFuelCostPerBranch, isHeadOffice: true));

        // Maintenance Officer & Dispatcher: no reports
        foreach (var reportType in Enum.GetValues<ReportType>())
        {
            Assert.False(ReportsService.IsReportAllowed(Role.MaintenanceOfficer, reportType, isHeadOffice: true));
            Assert.False(ReportsService.IsReportAllowed(Role.Dispatcher, reportType, isHeadOffice: true));
        }

        // Fuel/Finance Clerk: fuel reports only; monthly branch fuel only for Head Office
        Assert.True(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.FuelUsage, isHeadOffice: false));
        Assert.False(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.MonthlyFuelCostPerBranch, isHeadOffice: false));
        Assert.True(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.MonthlyFuelCostPerBranch, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.UserAccounts, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.VehicleList, isHeadOffice: true));
        Assert.False(ReportsService.IsReportAllowed(Role.FuelFinanceClerk, ReportType.MaintenanceHistory, isHeadOffice: true));
    }

    [Fact]
    public void FleetManager_MaintenanceAccess_IsReadOnly()
    {
        Assert.Equal(AccessLevel.ReadOnly, Permissions.GetAccessLevel(Role.FleetManager, FinalProjectFleetLink.Models.Module.Maintenance));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(Role.MaintenanceOfficer, FinalProjectFleetLink.Models.Module.Maintenance));
    }

    [Fact]
    public void VehicleAndDriverServices_DoNotExposeDeleteMethods()
    {
        var vehicleDeleteMethods = typeof(VehicleService)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Where(m => m.Name.StartsWith("Delete", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var driverDeleteMethods = typeof(DriverService)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Where(m => m.Name.StartsWith("Delete", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Empty(vehicleDeleteMethods);
        Assert.Empty(driverDeleteMethods);
    }

    [Fact]
    public void AbnormalFuelDetection_UsesTwentyPercentDefaultTolerance()
    {
        Assert.Equal(0.20m, FuelSettings.AbnormalTolerance);
        Assert.False(FuelEfficiencyCalculator.IsAbnormal(8.00m, 10.00m, FuelSettings.AbnormalTolerance));
        Assert.True(FuelEfficiencyCalculator.IsAbnormal(7.99m, 10.00m, FuelSettings.AbnormalTolerance));
    }
}
