using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.Services;
using Xunit;

namespace FleetLink.Tests;

[Collection("FleetLinkDatabase")]
public sealed class PermissionTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAndSeedAsync();

    public Task DisposeAsync()
    {
        SessionHelper.Clear();
        return Task.CompletedTask;
    }

    // ── B1–B5: Permissions matrix ────────────────────────────────────────────

    [Fact]
    [Trait("TestId", "B1")]
    public void B1_Administrator_Permissions()
    {
        var r = Role.Administrator;
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dashboard));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Users));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Branches));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Reports));
        Assert.Equal(AccessLevel.ReadOnly, Permissions.GetAccessLevel(r, Module.Vehicles));
        Assert.Equal(AccessLevel.ReadOnly, Permissions.GetAccessLevel(r, Module.Drivers));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Shipments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Trips));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Dispatch));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Maintenance));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.FuelMonitor));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Assignments));
    }

    [Fact]
    [Trait("TestId", "B2")]
    public void B2_FleetManager_Permissions()
    {
        var r = Role.FleetManager;
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dashboard));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Vehicles));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Drivers));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Assignments));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Reports));
        Assert.Equal(AccessLevel.ReadOnly, Permissions.GetAccessLevel(r, Module.FuelMonitor));
        Assert.Equal(AccessLevel.ScheduleOnly, Permissions.GetAccessLevel(r, Module.Maintenance));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Users));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Branches));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Shipments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Trips));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Dispatch));
    }

    [Fact]
    [Trait("TestId", "B3")]
    public void B3_Dispatcher_Permissions()
    {
        var r = Role.Dispatcher;
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dashboard));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Shipments));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Trips));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dispatch));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Users));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Branches));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Vehicles));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Drivers));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Assignments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Maintenance));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.FuelMonitor));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Reports));
    }

    [Fact]
    [Trait("TestId", "B4")]
    public void B4_MaintenanceOfficer_Permissions()
    {
        var r = Role.MaintenanceOfficer;
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dashboard));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Maintenance));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Reports));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Users));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Branches));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Vehicles));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Drivers));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Assignments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Shipments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Trips));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Dispatch));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.FuelMonitor));
    }

    [Fact]
    [Trait("TestId", "B5")]
    public void B5_FuelFinanceClerk_Permissions()
    {
        var r = Role.FuelFinanceClerk;
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Dashboard));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.FuelMonitor));
        Assert.Equal(AccessLevel.Full, Permissions.GetAccessLevel(r, Module.Reports));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Users));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Branches));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Vehicles));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Drivers));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Assignments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Shipments));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Trips));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Dispatch));
        Assert.Equal(AccessLevel.None, Permissions.GetAccessLevel(r, Module.Maintenance));
    }

    // ── B6–B9, K5: Data-driven role-guard matrix for all write methods ───────

    private static readonly (string MethodName, Role[] AllowedRoles, Func<TestDatabaseFixture, Task> Invoke)[] WriteMethodTable =
    [
        ("BranchService.CreateAsync", [Role.Administrator],
            _ => new BranchService().CreateAsync(new BranchRequest("ZZ1", "Test Branch", null))),
        ("BranchService.UpdateAsync", [Role.Administrator],
            f => new BranchService().UpdateAsync(f.Br2Id, new BranchRequest("BR2", "Updated", null))),
        ("BranchService.DeactivateAsync", [Role.Administrator],
            f => new BranchService().DeactivateAsync(f.Br2Id, false)),
        ("BranchService.ActivateAsync", [Role.Administrator],
            f => new BranchService().ActivateAsync(f.Br2Id)),

        ("UserService.CreateAsync", [Role.Administrator],
            f => new UserService().CreateAsync(new UserRequest("guard@test.com", "Guard", Role.Dispatcher, f.Br1Id, "Pass1234", "Pass1234"))),
        ("UserService.UpdateAsync", [Role.Administrator],
            _ => new UserService().UpdateAsync(1, new UserRequest("x@test.com", "X", Role.Dispatcher, null, null, null))),
        ("UserService.SetActiveAsync", [Role.Administrator],
            _ => new UserService().SetActiveAsync(1, false)),
        ("UserService.ResetPasswordAsync", [Role.Administrator],
            _ => new UserService().ResetPasswordAsync(1, "Pass1234", "Pass1234")),

        ("AssignmentService.AssignAsync", [Role.FleetManager],
            f => new AssignmentService().AssignAsync(new AssignmentRequest(f.Dav1001Id, f.DriverOneId, DateOnly.FromDateTime(DateTime.Now)), false)),
        ("AssignmentService.ReassignAsync", [Role.FleetManager],
            f => new AssignmentService().ReassignAsync(new AssignmentRequest(f.Dav1001Id, f.DriverOneId, DateOnly.FromDateTime(DateTime.Now)), false)),
        ("AssignmentService.EndAssignmentAsync", [Role.FleetManager],
            _ => new AssignmentService().EndAssignmentAsync(1, DateOnly.FromDateTime(DateTime.Now))),

        ("ShipmentService.CreateAsync", [Role.Dispatcher],
            f => new ShipmentService().CreateAsync(new ShipmentRequest(f.Br1Id, "ZZZ", "Desc", 100m, CargoType.General, "A", "B"))),
        ("ShipmentService.UpdateAsync", [Role.Dispatcher],
            f => new ShipmentService().UpdateAsync(f.S1Id, new ShipmentRequest(f.Br1Id, "S1", "Desc", 100m, CargoType.General, "A", "B"))),
        ("ShipmentService.CancelAsync", [Role.Dispatcher],
            f => new ShipmentService().CancelAsync(f.S1Id)),

        ("TripService.CreateAsync", [Role.Dispatcher],
            f => new TripService().CreateAsync(new TripRequest(f.Br1Id, f.Dav1001Id, f.DriverOneId, "A", "B", null, DateTime.Now.AddHours(2), DateTime.Now.AddHours(5), 50m))),
        ("TripService.UpdateAsync", [Role.Dispatcher],
            f => new TripService().UpdateAsync(1, new TripRequest(f.Br1Id, f.Dav1001Id, f.DriverOneId, "A", "B", null, DateTime.Now.AddHours(2), DateTime.Now.AddHours(5), 50m))),
        ("TripService.CancelAsync", [Role.Dispatcher],
            _ => new TripService().CancelAsync(1)),

        ("TripShipmentService.AddAsync", [Role.Dispatcher],
            f => new TripShipmentService().AddAsync(1, f.S1Id)),
        ("TripShipmentService.RemoveAsync", [Role.Dispatcher],
            f => new TripShipmentService().RemoveAsync(1, f.S1Id)),

        ("DispatchService.DispatchAsync", [Role.Dispatcher],
            _ => new DispatchService().DispatchAsync(1)),

        ("TripStatusService.StartAsync", [Role.Dispatcher],
            _ => new TripStatusService().StartAsync(1)),
        ("TripStatusService.CompleteAsync", [Role.Dispatcher],
            _ => new TripStatusService().CompleteAsync(1, 50m)),

        ("MaintenanceService.ScheduleAsync", [Role.MaintenanceOfficer, Role.FleetManager],
            f => new MaintenanceService().ScheduleAsync(new MaintenanceRequest(f.Dav1001Id, MaintenanceType.Preventive, DateOnly.FromDateTime(DateTime.Now).AddDays(1), null, null))),
        ("MaintenanceService.EditAsync", [Role.MaintenanceOfficer, Role.FleetManager],
            f => new MaintenanceService().EditAsync(1, new MaintenanceRequest(f.Dav1001Id, MaintenanceType.Preventive, DateOnly.FromDateTime(DateTime.Now).AddDays(1), null, null))),
        ("MaintenanceService.CancelAsync", [Role.MaintenanceOfficer, Role.FleetManager],
            _ => new MaintenanceService().CancelAsync(1, "Reason")),

        ("MaintenanceWorkService.StartWorkAsync", [Role.MaintenanceOfficer],
            _ => new MaintenanceWorkService().StartWorkAsync(1)),
        ("MaintenanceWorkService.RecordServiceAsync", [Role.MaintenanceOfficer],
            _ => new MaintenanceWorkService().RecordServiceAsync(1, new ServiceRecordRequest(DateOnly.FromDateTime(DateTime.Now), 10000, null, null))),

        ("FuelMonitorService.AddAsync", [Role.FuelFinanceClerk],
            f => new FuelMonitorService().AddAsync(new FuelLogRequest(f.Dav1001Id, null, DateTime.Now, 40m, 2000m, 14200))),
        ("FuelMonitorService.UpdateAsync", [Role.FuelFinanceClerk],
            f => new FuelMonitorService().UpdateAsync(1, new FuelLogRequest(f.Dav1001Id, null, DateTime.Now, 40m, 2000m, 14200)))
    ];

    public static IEnumerable<object[]> DisallowedWriteCases()
    {
        var allRoles = Enum.GetValues<Role>();
        foreach (var entry in WriteMethodTable)
        {
            foreach (var role in allRoles)
            {
                if (!entry.AllowedRoles.Contains(role))
                {
                    yield return [entry.MethodName, role];
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(DisallowedWriteCases))]
    [Trait("TestId", "B6")]
    [Trait("TestId", "B7")]
    [Trait("TestId", "B8")]
    [Trait("TestId", "B9")]
    [Trait("TestId", "K5")]
    public async Task WriteMethod_DisallowedRole_ThrowsUnauthorizedAccess(string methodName, Role role)
    {
        await SessionHelper.LoginAsAsync(role);
        var entry = WriteMethodTable.Single(x => x.MethodName == methodName);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => entry.Invoke(fixture));
    }
}
