using Benday.CommandsFramework.Tui.Model;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests how a table's columns are fitted to a window, and how text is fitted to a column.
/// </summary>
public class TuiColumnFittingFixture
{
    [Fact]
    public void ATableThatFits_IsLeftAlone()
    {
        // 5 + 10 + 6, and two spaces between
        Assert.Equal(new[] { 5, 10, 6 }, TuiLayout.FitColumns(new[] { 5, 10, 6 }, 23));
    }

    [Fact]
    public void TheWidestColumn_TakesTheSqueeze()
    {
        Assert.Equal(new[] { 5, 40, 6 }, TuiLayout.FitColumns(new[] { 5, 80, 6 }, 53));
    }

    [Fact]
    public void TwoWideColumns_AreBothSqueezed()
    {
        var widths = TuiLayout.FitColumns(new[] { 50, 50 }, 41);

        Assert.Equal(40, widths.Sum());
        Assert.All(widths, x => Assert.True(x >= TuiLayout.MinimumColumnWidth));
    }

    [Fact]
    public void TheKeptColumn_IsNeverSqueezed()
    {
        // arrange -- a GUID is the widest thing here and is useless cut short
        var widths = TuiLayout.FitColumns(new[] { 36, 30, 10 }, 60, keepIndex: 0);

        Assert.Equal(36, widths[0]);
        Assert.Equal(60, widths.Sum() + 2);
    }

    [Fact]
    public void WhenSqueezingIsNotEnough_TrailingColumnsAreLeftOut()
    {
        // arrange -- five columns cannot all have eight characters in thirty
        var widths = TuiLayout.FitColumns(new[] { 20, 20, 20, 20, 20 }, 30);

        // assert -- three fit, and they get the room the other two would have had
        Assert.Equal(0, widths[3]);
        Assert.Equal(0, widths[4]);
        Assert.Equal(28, widths.Take(3).Sum());
        Assert.All(widths.Take(3), x => Assert.True(x >= TuiLayout.MinimumColumnWidth));
    }

    [Fact]
    public void AWindowNarrowerThanAnyColumn_StillShowsTheFirst()
    {
        Assert.Equal(new[] { 5, 0 }, TuiLayout.FitColumns(new[] { 20, 20 }, 5));
    }

    [Fact]
    public void NoColumns_IsNoWidths()
    {
        Assert.Empty(TuiLayout.FitColumns(Array.Empty<int>(), 80));
    }

    [Theory]
    [InlineData("abc", 6, false, "abc   ")]
    [InlineData("abc", 6, true, "   abc")]
    [InlineData("abcdefgh", 6, false, "abcde…")]
    [InlineData("abcdef", 6, false, "abcdef")]
    [InlineData("a\r\nb\tc", 6, false, "a b c ")]
    [InlineData("abc", 1, false, "…")]
    [InlineData("abc", 0, false, "")]
    [InlineData(null, 3, false, "   ")]
    public void FitCell_IsExactlyTheWidthOfTheColumn(
        string? text, int width, bool alignRight, string expected)
    {
        Assert.Equal(expected, TuiLayout.FitCell(text, width, alignRight));
    }

    [Theory]
    [InlineData("https://example.com/7", true)]
    [InlineData("http://example.com", true)]
    [InlineData("  https://example.com  ", true)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("/Applications/Calculator.app", false)]
    [InlineData("calc.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void OnlyAWebAddressIsEverOpened(string? address, bool expected)
    {
        // what is in a cell came from wherever the command read it, and "opening" arbitrary
        // text would run a program if the text named one
        Assert.Equal(expected, BrowserLauncher.CanOpen(address));
    }
}
