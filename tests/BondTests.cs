using BepInEx.Configuration;

using BondedCompanion.Care;

using Xunit;

namespace BondedCompanion.Tests;

public class BondTests
{
    private readonly ConfigFile _config = TestEnvironment.NewConfig();

    public BondTests()
    {
        Bond.BindConfig(_config);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 25)]
    [InlineData(2, 100)]
    [InlineData(3, 282.8)]
    [InlineData(4, 519.6)]
    [InlineData(5, 800)]
    public void ExperienceForALevelFollowsTheCurve(int level, double xp)
    {
        Assert.Equal(xp, Bond.XpForLevel(level), tolerance: 0.1);
    }

    [Fact]
    public void EachLevelStartsExactlyAtItsExperience()
    {
        for (int level = 1; level <= 10; level++)
        {
            float xp = Bond.XpForLevel(level);

            Assert.Equal(level, Bond.Level(xp));
            Assert.Equal(level - 1, Bond.Level(xp - 0.01f));
        }
    }

    [Fact]
    public void LevelStopsAtTheHighestLevel()
    {
        Assert.Equal(10, Bond.Level(1_000_000f));
        Assert.True(Bond.IsMaxLevel(10));
        Assert.False(Bond.IsMaxLevel(9));

        _config["Bond", "Max Level"].BoxedValue = 3;

        Assert.Equal(3, Bond.Level(1_000_000f));
        Assert.True(Bond.IsMaxLevel(3));
    }

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(2, 1.1, 1.03, 1.05)]
    [InlineData(10, 1.9, 1.27, 1.45)]
    public void BonusesStartAboveLevelOne(int level, double health, double damage, double buffs)
    {
        Assert.Equal(health, Bond.HealthFactor(level), tolerance: 0.001);
        Assert.Equal(damage, Bond.DamageFactor(level), tolerance: 0.001);
        Assert.Equal(buffs, Bond.BuffScale(level), tolerance: 0.001);
    }
}
