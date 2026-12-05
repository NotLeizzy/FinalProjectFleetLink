using System.Drawing;
using FinalProjectFleetLink.Data;

namespace FinalProjectFleetLink.Helpers;

public static class MaintenanceDueHelper
{
    public static bool IsBlocking(Maintenance maintenance, Vehicle vehicle, DateTime checkDate) =>
        MaintenanceDueRules.IsBlocking(maintenance, vehicle, checkDate);

    public static MaintenanceDueState GetDueState(Maintenance maintenance, Vehicle vehicle) =>
        MaintenanceDueRules.GetDueState(maintenance, vehicle);

    public static Color GetRowColor(MaintenanceDueState state) => state switch
    {
        MaintenanceDueState.Overdue => Color.MistyRose,
        MaintenanceDueState.DueSoon => Color.Moccasin,
        _ => Color.White
    };
}
