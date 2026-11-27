namespace FinalProjectFleetLink.Helpers;

public static class FuelSettings
{
    public const decimal AbnormalTolerance = 0.20m;
    public const int MaxEditAgeDays = 7;
    public const decimal PricePerLiterWarnLow = 20m;
    public const decimal PricePerLiterWarnHigh = 150m;
    public const int LargeOdometerJumpWarnKm = 2000;
}
