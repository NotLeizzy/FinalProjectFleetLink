namespace FinalProjectFleetLink.Services;

public static class FuelEfficiencyCalculator
{
    public static decimal? ComputeKmPerLiter(int? previousOdometer, int odometer, decimal liters)
    {
        if (liters <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(liters), "Liters must be greater than zero.");
        }

        if (!previousOdometer.HasValue)
        {
            return null;
        }

        if (odometer <= previousOdometer.Value)
        {
            throw new ArgumentException("The odometer must be greater than the previous fuel log odometer.", nameof(odometer));
        }

        return decimal.Round((odometer - previousOdometer.Value) / liters, 2, MidpointRounding.AwayFromZero);
    }

    public static bool IsAbnormal(decimal? kmPerLiter, decimal expectedKmPerLiter, decimal tolerance)
    {
        if (!kmPerLiter.HasValue)
        {
            return false;
        }

        if (expectedKmPerLiter < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedKmPerLiter), "Expected km per liter cannot be negative.");
        }

        if (tolerance is < 0 or >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance must be at least zero and less than one.");
        }

        var limit = expectedKmPerLiter * (1m - tolerance);
        return kmPerLiter.Value < limit;
    }
}
