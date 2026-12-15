using BepInEx.Configuration;

using BondedCompanion.Care;

using Xunit;

namespace BondedCompanion.Tests;

public class CareTests
{
    public CareTests()
    {
        ConfigFile config = TestEnvironment.NewConfig();
        Feeding.BindConfig(config);
        Petting.BindConfig(config);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 600, 1.1)]
    [InlineData(3, 1800, 1.3)]
    public void BetterFoodLastsLongerAndGivesMoreHealth(int tier, float seconds, double health)
    {
        Assert.Equal(seconds, Feeding.WellFedSeconds(tier));
        Assert.Equal(health, Feeding.HealthFactor(tier), tolerance: 0.001);
    }

    [Theory]
    [InlineData(0, 300)]
    [InlineData(1, 300)]
    [InlineData(2, 420)]
    [InlineData(10, 1380)]
    public void PettingComfortsForLongerAsTheBondGrows(int level, float seconds)
    {
        Assert.Equal(seconds, Petting.ComfortSeconds(level));
    }
}
