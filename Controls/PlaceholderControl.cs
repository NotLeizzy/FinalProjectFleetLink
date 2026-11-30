using FinalProjectFleetLink.Models;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink.Controls;

public sealed class PlaceholderControl : UserControl
{
    public PlaceholderControl(Module module)
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.PageBackground;
        DoubleBuffered = true;

        var card = new RoundedCard
        {
            Dock = DockStyle.Top,
            Height = 140,
            CardColor = Color.White,
            BorderColor = AppTheme.BorderDefault,
            BorderWidth = 1f,
            BorderRadius = AppTheme.RadiusLarge,
            Padding = new Padding(AppTheme.Spacing2XL)
        };

        var titleLabel = new Label
        {
            Text = GetModuleName(module),
            Dock = DockStyle.Top,
            Height = 36,
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent
        };
        var messageLabel = new Label
        {
            Text = "Coming soon",
            Dock = DockStyle.Top,
            Height = 28,
            Font = AppTheme.BodyFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent
        };
        card.Controls.Add(messageLabel);
        card.Controls.Add(titleLabel);
        Controls.Add(card);
    }

    private static string GetModuleName(Module module) => module switch
    {
        Module.Users => "Users",
        Module.Branches => "Branches",
        Module.Vehicles => "Vehicles",
        Module.Drivers => "Drivers",
        Module.Assignments => "Assignments",
        Module.Shipments => "Shipments",
        Module.Trips => "Trips",
        Module.Dispatch => "Dispatch",
        Module.Maintenance => "Maintenance",
        Module.FuelMonitor => "Fuel Monitor",
        Module.Reports => "Reports",
        _ => "Dashboard"
    };
}
