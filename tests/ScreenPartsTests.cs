using System.Globalization;

using BondedCompanion.UI;

using Xunit;

namespace BondedCompanion.Tests;

public class ScreenPartsTests
{
    [Theory]
    [InlineData(15, "+15")]
    [InlineData(0, "+0")]
    [InlineData(-15, "-15")]
    public void SignedAlwaysShowsTheSign(int value, string text)
    {
        Assert.Equal(text, ScreenParts.Signed(value));
    }

    [Theory]
    [InlineData(2.5f, "2.5")]
    [InlineData(3f, "3")]
    [InlineData(2.96f, "3")]
    [InlineData(0.04f, "0")]
    public void OneDecimalDropsAZero(float value, string text)
    {
        Assert.Equal(text, ScreenParts.OneDecimal(value));
    }

    [Theory]
    [InlineData(0f, "0 s")]
    [InlineData(39.2f, "40 s")]
    [InlineData(58.6f, "59 s")]
    [InlineData(59.5f, "1 min")]
    [InlineData(1799f, "30 min")]
    [InlineData(1801f, "30 min")]
    public void DurationIsInSecondsUnderAMinute(float seconds, string text)
    {
        Assert.Equal(text, ScreenParts.Duration(seconds));
    }

    [Fact]
    public void NumbersLookTheSameInEveryLanguage()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal("2.5", ScreenParts.OneDecimal(2.5f));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
