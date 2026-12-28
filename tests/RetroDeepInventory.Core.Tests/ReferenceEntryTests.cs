using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Core.Tests;

public class ReferenceEntryTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Atari\nST")]
    public void Rejects_invalid_names(string? name)
    {
        Assert.False(ReferenceEntry.IsValidName(name));
        Assert.Throws<ArgumentException>(() => new Family(name!));
    }

    [Fact]
    public void Accepts_the_maximum_length_and_rejects_one_more()
    {
        Assert.True(ReferenceEntry.IsValidName(new string('a', ReferenceEntry.MaxNameLength)));
        Assert.False(ReferenceEntry.IsValidName(new string('a', ReferenceEntry.MaxNameLength + 1)));
    }

    [Fact]
    public void Trims_the_name()
    {
        Assert.Equal("Commodore", new Family("  Commodore ").Name);
    }

    [Theory]
    [InlineData("Périphérique", " PÉRIPHÉRIQUE ")]
    [InlineData("\u00c9cran", "E\u0301cran")]
    public void Compares_accented_names_without_case(string first, string second)
    {
        Assert.Equal(new Category(first).NormalizedName, new Category(second).NormalizedName);
    }
}
