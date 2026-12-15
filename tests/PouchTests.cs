using BepInEx.Configuration;

using BondedCompanion.Roles;

using Xunit;

namespace BondedCompanion.Tests;

public class PouchTests
{
    private readonly ConfigFile _config = TestEnvironment.NewConfig();

    public PouchTests()
    {
        Pouch.BindConfig(_config);
    }

    [Theory]
    [InlineData("Wolf", 1, 1)]
    [InlineData("Wolf", 3, 1)]
    [InlineData("Wolf", 4, 2)]
    [InlineData("Wolf", 7, 3)]
    [InlineData("Wolf", 10, 4)]
    [InlineData("lox", 0, 3)]
    [InlineData("Lox", 10, 6)]
    [InlineData("Deer", 1, 1)]
    public void RowsComeFromTheSpeciesAndGrowWithTheBond(string species, int level, int rows)
    {
        Assert.Equal(rows, Pouch.Rows(species, level));
    }

    [Fact]
    public void NoLevelsPerRowMeansNoExtraRows()
    {
        _config["Pouch", "Levels Per Extra Row"].BoxedValue = 0;

        Assert.Equal(3, Pouch.Rows("Lox", 10));
    }

    [Fact]
    public void RowsStayWithinThePouch()
    {
        _config["Pouch", "Rows By Species"].BoxedValue = "Wolf:99, Boar:-2, Lox:many, Moose";

        Assert.Equal(12, Pouch.Rows("Wolf", 10));
        Assert.Equal(1, Pouch.Rows("Boar", 1));
        Assert.Equal(1, Pouch.Rows("Lox", 1));
        Assert.Equal(1, Pouch.Rows("Moose", 1));
    }
}
