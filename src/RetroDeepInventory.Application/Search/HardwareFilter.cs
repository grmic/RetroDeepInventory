using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search;

/// <summary>Ce que cherche l'utilisateur. Un critère vide ne filtre rien, et les autres s'ajoutent.</summary>
public sealed record HardwareFilter
{
    public static HardwareFilter Empty { get; } = new();

    /// <summary>Mots à trouver tous, sans tenir compte des majuscules ni des accents.</summary>
    public string? Words { get; init; }

    /// <summary>Famille de l'appareil, plate-forme d'un logiciel, ou famille compatible de l'un ou de l'autre.</summary>
    public string? Family { get; init; }

    /// <summary>Catégorie de machine, type de périphérique, de logiciel ou d'ouvrage.</summary>
    public string? Category { get; init; }

    /// <summary>Genre d'un logiciel.</summary>
    public string? Genre { get; init; }

    public string? Manufacturer { get; init; }

    public int? YearFrom { get; init; }

    public int? YearTo { get; init; }

    public WorkingState? Working { get; init; }

    public string? Condition { get; init; }

    public bool? HasOriginalBox { get; init; }

    public string? Medium { get; init; }

    public string? Location { get; init; }

    public bool? IsLent { get; init; }

    public bool? IsSold { get; init; }

    /// <summary>Entretien à faire ce jour-là, ou en retard. Un objet vendu n'en demande plus.</summary>
    public DateOnly? UpkeepDueOn { get; init; }

    /// <summary>Requête écrite par la personne. <see cref="Matches"/> ne la lit pas : elle demande aussi la liste des états.</summary>
    public CollectionQuery? Query { get; init; }

    /// <summary>Chercher une vente montre les objets vendus, cachés sinon.</summary>
    public bool IncludesSold => IsSold == true || Query is { IsAboutSale: true };

    public bool Matches(HardwareItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var model = item.Model!;
        return (Family is null || Same(Family, model.Family?.Name) || Same(Family, model.Platform?.Name) || model.Compatibilities.Exists(row => Same(Family, row.Family?.Name)))
            && (Category is null || Same(Category, model.Category?.Name ?? model.PeripheralType?.Name ?? model.SoftwareType?.Name ?? model.WorkType?.Name))
            && (Genre is null || Same(Genre, model.SoftwareGenre?.Name))
            && (Manufacturer is null || Same(Manufacturer, model.Manufacturer?.Name))
            && (YearFrom is null || model.Year >= YearFrom)
            && (YearTo is null || model.Year <= YearTo)
            && (Working is null || item.Working == Working)
            && (Condition is null || Same(Condition, item.Condition?.Name))
            && (HasOriginalBox is null || item.HasOriginalBox == HasOriginalBox)
            && (Medium is null || Same(Medium, item.Medium?.Name))
            && (Location is null || Same(Location, item.Location?.Name))
            && (IsLent is null || item.Loans.Exists(loan => loan.ReturnedOn is null) == IsLent)
            && (UpkeepDueOn is not { } day || (item.Sale is null && item.Upkeeps.Exists(row => row.IsDue(day))))
            && (IsSold is null || item.Sale is not null == IsSold);
    }

    private static bool Same(string wanted, string? value) => SearchText.Fold(wanted.Trim()) == SearchText.Fold(value?.Trim());
}
