using RetroDeepInventory.Application.Updates;

namespace RetroDeepInventory.Core.Tests;

public class AppVersionTests
{
    [Theory]
    [InlineData("v1.10.0", "1.9.0", true)]
    [InlineData("1.0.0", "1.0.0-essai", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.0.0-essai", "1.0.0", false)]
    [InlineData("0.9.9", "1.0.0-essai", false)]
    [InlineData("1.0.0+abc", "1.0.0", false)]
    public void Versions_are_compared_by_number(string candidate, string current, bool newer)
    {
        Assert.True(AppVersion.TryParse(candidate, out var left));
        Assert.True(AppVersion.TryParse(current, out var right));
        Assert.Equal(newer, left.IsNewerThan(right));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("derniere")]
    [InlineData("1.2")]
    public void Unreadable_versions_are_refused(string? text) => Assert.False(AppVersion.TryParse(text, out _));

    [Fact]
    public void The_running_version_is_known() => Assert.NotEqual(new Version(0, 0, 0), AppVersion.Current.Number);
}
