using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes des listes modifiables.</summary>
public static class ListLabels
{
    /// <param name="list">Nom du type d'entrée, par exemple « Family ».</param>
    public static string? TitleOf(string? list) => list switch
    {
        nameof(Manufacturer) => Texts.Get("Manufacturers_Title"),
        nameof(Family) => Texts.Get("Families_Title"),
        nameof(Category) => Texts.Get("Categories_Title"),
        nameof(PeripheralType) => Texts.Get("PeripheralTypes_Title"),
        nameof(SoftwareType) => Texts.Get("SoftwareTypes_Title"),
        nameof(SoftwareGenre) => Texts.Get("SoftwareGenres_Title"),
        nameof(Platform) => Texts.Get("Platforms_Title"),
        nameof(WorkType) => Texts.Get("WorkTypes_Title"),
        nameof(SoftwareMedium) => Texts.Get("SoftwareMedia_Title"),
        nameof(OperatingSystemName) => Texts.Get("OperatingSystems_Title"),
        nameof(Condition) => Texts.Get("Conditions_Title"),
        nameof(Location) => Texts.Get("Locations_Title"),
        nameof(SavedQuery) => Texts.Get("Query_Saved"),
        _ => list,
    };

    /// <summary>Raison d'un refus.</summary>
    public static string Describe(ReferenceListOutcome outcome, string name) => outcome switch
    {
        ReferenceListOutcome.InvalidName => Texts.Format("List_InvalidName", ReferenceEntry.MaxNameLength),
        ReferenceListOutcome.DuplicateName => Texts.Format("List_DuplicateName", name),
        ReferenceListOutcome.NotFound => Texts.Get("List_NotFound"),
        ReferenceListOutcome.InUse => Texts.Format("List_InUse", name),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };
}
