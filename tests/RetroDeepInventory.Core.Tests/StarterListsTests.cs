using System.Globalization;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Core.Tests;

public class StarterListsTests
{
    [Fact]
    public void Names_are_valid_and_unique()
    {
        foreach (var list in AppLanguage.All.SelectMany(language => AppLanguage.In(language, Lists)))
        {
            Assert.All(list, name => Assert.True(ReferenceEntry.IsValidName(name)));
            Assert.Equal(list.Count, list.Select(ReferenceEntry.Normalize).Distinct().Count());
        }
    }

    [Fact]
    public void Every_language_proposes_the_same_lists()
    {
        var french = AppLanguage.In(AppLanguage.French, Lists);
        var english = AppLanguage.In(AppLanguage.English, Lists);
        Assert.Equal(french.Select(list => list.Count), english.Select(list => list.Count));
        Assert.Contains("Souris", french[2]);
        Assert.Contains("Mouse", english[2]);
    }

    [Theory]
    [InlineData("fr", "en-GB", "fr")]
    [InlineData("en", "fr-CH", "en")]
    [InlineData(null, "fr-CH", "fr")]
    [InlineData(null, "en-US", "en")]
    [InlineData(null, "de-CH", "fr")]
    [InlineData("xx", "fr-CH", "fr")]
    public void The_chosen_language_wins_over_the_system(string? chosen, string system, string expected) =>
        Assert.Equal(expected, AppLanguage.Resolve(chosen, CultureInfo.GetCultureInfo(system)));

    private static IReadOnlyList<string>[] Lists() =>
        [StarterLists.Families, StarterLists.Categories, StarterLists.PeripheralTypes, StarterLists.SoftwareTypes, StarterLists.SoftwareGenres, StarterLists.Platforms, StarterLists.Media, StarterLists.Manufacturers, StarterLists.OperatingSystems, StarterLists.Conditions];
}
