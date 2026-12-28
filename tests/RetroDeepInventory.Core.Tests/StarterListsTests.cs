using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Core.Tests;

public class StarterListsTests
{
    [Fact]
    public void Names_are_valid_and_unique()
    {
        foreach (var list in new[] { StarterLists.Families, StarterLists.Categories, StarterLists.PeripheralTypes, StarterLists.Conditions })
        {
            Assert.All(list, name => Assert.True(ReferenceEntry.IsValidName(name)));
            Assert.Equal(list.Count, list.Select(ReferenceEntry.Normalize).Distinct().Count());
        }
    }
}
