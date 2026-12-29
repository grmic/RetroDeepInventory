using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Overview;

/// <summary>Objet qui demande une action : prêt, panne ou entretien.</summary>
/// <param name="ItemId">Fiche à ouvrir.</param>
/// <param name="Kind">Type de fiche.</param>
/// <param name="Name">Nom de l'objet.</param>
/// <param name="Working">Fonctionnement.</param>
/// <param name="Detail">Emprunteur, problème ou travail à faire.</param>
/// <param name="Date">Retour prévu, date de la panne ou date de l'entretien.</param>
/// <param name="IsLate">La date est passée.</param>
public sealed record OverviewEntry(Guid ItemId, HardwareKind Kind, string Name, WorkingState Working, string? Detail, DateOnly? Date, bool IsLate);

/// <summary>Somme dans une monnaie. Deux monnaies ne sont jamais additionnées : l'application ne connaît pas le cours.</summary>
public sealed record MoneyTotal(string Currency, decimal Low, decimal High);

/// <summary>Résumé de la collection. Un objet vendu n'en fait plus partie.</summary>
public sealed record CollectionOverview
{
    public required IReadOnlyDictionary<HardwareKind, int> Counts { get; init; }

    public required int SoldCount { get; init; }

    /// <summary>Dernière estimation de chaque objet.</summary>
    public required IReadOnlyList<MoneyTotal> Estimated { get; init; }

    public required int EstimatedCount { get; init; }

    public required IReadOnlyList<MoneyTotal> Paid { get; init; }

    public required int PaidCount { get; init; }

    /// <summary>Prêts en cours, les retards d'abord.</summary>
    public required IReadOnlyList<OverviewEntry> Loans { get; init; }

    /// <summary>Pannes non résolues, et objets qui marchent mal ou pas du tout.</summary>
    public required IReadOnlyList<OverviewEntry> Faults { get; init; }

    /// <summary>Entretiens à faire, puis ceux des 30 prochains jours.</summary>
    public required IReadOnlyList<OverviewEntry> Upkeeps { get; init; }

    public int Total => Counts.Values.Sum();
}

public interface IOverviewReader
{
    /// <param name="seesPersonalData">Sans accord, le résumé n'a ni prix, ni prêts, ni texte de panne ou d'entretien.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<CollectionOverview> ReadAsync(bool seesPersonalData, CancellationToken cancellationToken = default);
}
