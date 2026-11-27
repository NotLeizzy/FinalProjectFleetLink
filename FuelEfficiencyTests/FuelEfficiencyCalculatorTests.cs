using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.Services;
using Xunit;

namespace FuelEfficiencyTests;

public sealed class FuelEfficiencyCalculatorTests
{
    [Fact]
    public void FirstLog_ReturnsNullAndIsNotAbnormal()
    {
        var result = FuelEfficiencyCalculator.ComputeKmPerLiter(null, 1000, 40m);

        Assert.Null(result);
        Assert.False(FuelEfficiencyCalculator.IsAbnormal(result, 10m, FuelSettings.AbnormalTolerance));
    }

    [Fact]
    public void ExactlyAtAbnormalLimit_IsNotAbnormal()
    {
        var limit = 10m * (1m - FuelSettings.AbnormalTolerance);

        Assert.False(FuelEfficiencyCalculator.IsAbnormal(limit, 10m, FuelSettings.AbnormalTolerance));
    }

    [Fact]
    public void JustBelowAbnormalLimit_IsAbnormal()
    {
        var limit = 10m * (1m - FuelSettings.AbnormalTolerance);

        Assert.True(FuelEfficiencyCalculator.IsAbnormal(limit - 0.01m, 10m, FuelSettings.AbnormalTolerance));
    }

    [Fact]
    public void OdometerNotIncreasing_Throws()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1000, 40m));

        Assert.Contains("greater than the previous", exception.Message);
    }

    [Fact]
    public void ZeroLiters_Throws()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1100, 0m));

        Assert.Equal("liters", exception.ParamName);
    }

    [Fact]
    public void KmPerLiter_IsRoundedToTwoDecimals()
    {
        var result = FuelEfficiencyCalculator.ComputeKmPerLiter(1000, 1100, 3m);

        Assert.Equal(33.33m, result);
    }
}
