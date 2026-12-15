using BepInEx.Configuration;

using BondedCompanion.Care;

using Xunit;

namespace BondedCompanion.Tests;

public class DietTests
{
    private readonly ConfigFile _config = TestEnvironment.NewConfig();

    public DietTests()
    {
        Diet.BindConfig(_config);
    }

    private void SetDiet(string species, string text)
    {
        _config["Diet", species].BoxedValue = text;
    }

    [Theory]
    [InlineData("Wolf", "RawMeat", 1)]
    [InlineData("Wolf", "CookedMeat", 2)]
    [InlineData("Wolf", "Sausages", 3)]
    [InlineData("Boar", "Sausages", 0)]
    [InlineData("Deer", "Carrot", 0)]
    public void DefaultDietsGiveEachFoodItsTier(string species, string food, int tier)
    {
        Assert.Equal(tier, Diet.Tier(species, food));
    }

    [Fact]
    public void NamesIgnoreCase()
    {
        Assert.Equal(3, Diet.Tier("wOLF", "sausages"));
    }

    [Fact]
    public void MissingNamesAreNotFood()
    {
        Assert.Equal(0, Diet.Tier(null, "Carrot"));
        Assert.Equal(0, Diet.Tier("Boar", null));
        Assert.Equal(0, Diet.Tier("Boar", ""));
    }

    [Fact]
    public void HandWrittenListsAreReadLeniently()
    {
        SetDiet("Boar", " Carrot : 3 ,, Turnip, Onion:9, Acorn:0, Mushroom:lots,");

        Assert.Equal(3, Diet.Tier("Boar", "Carrot"));
        Assert.Equal(1, Diet.Tier("Boar", "Turnip"));
        Assert.Equal(3, Diet.Tier("Boar", "Onion"));
        Assert.Equal(1, Diet.Tier("Boar", "Acorn"));
        Assert.Equal(1, Diet.Tier("Boar", "Mushroom"));
        Assert.Equal(0, Diet.Tier("Boar", ""));
    }

    [Fact]
    public void AChangedSettingAppliesStraightAway()
    {
        Assert.Equal(2, Diet.Tier("Boar", "Carrot"));

        SetDiet("Boar", "Turnip:1");

        Assert.Equal(0, Diet.Tier("Boar", "Carrot"));
        Assert.Equal(1, Diet.Tier("Boar", "Turnip"));
    }
}
