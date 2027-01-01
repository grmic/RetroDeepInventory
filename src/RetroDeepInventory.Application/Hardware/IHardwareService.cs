using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Ligne de la liste. Les textes vides sont absents. LentTo nomme l'emprunteur tant que l'objet est sorti, et DueUpkeep l'entretien à faire aujourd'hui.</summary>
public sealed record HardwareSummary(
    Guid Id, string Name, string? Manufacturer, string? Family, string? Category, string? Condition, WorkingState Working,
    string? LentTo = null, bool IsSold = false, string? Medium = null, string? WorksWith = null, string? DueUpkeep = null,
    string? Genre = null, Guid? PhotoId = null, string? Edition = null, bool IsPersonal = false);

/// <summary>Modèle connu : le choisir remplit la fiche technique.</summary>
public sealed record KnownModel(string Name, string? Manufacturer, HardwareDraft Template)
{
    /// <summary>
    /// Modèle désigné par la saisie. Sans fabricant, un nom porté par un seul modèle suffit.
    /// Un logiciel doit aussi avoir la même plate-forme : Pac-Man sur MSX ne remplit pas la fiche de Pac-Man sur Commodore 64.
    /// </summary>
    public static KnownModel? Find(IReadOnlyList<KnownModel> models, HardwareDraft draft)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(draft);
        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(draft.Manufacturer))
        {
            return models.FirstOrDefault(model => model.Template.ModelKey == draft.ModelKey);
        }

        var matches = models.Where(model => (model.Template with { Manufacturer = null }).ModelKey == draft.ModelKey).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }
}

public enum NewEntryList
{
    Manufacturer,
    Family,
    Category,
    PeripheralType,
    SoftwareType,
    SoftwareGenre,
    Platform,
    Medium,
    WorkType,
    OperatingSystem,
}

/// <summary>Nom absent d'une liste, à confirmer avant de le créer.</summary>
public sealed record NewEntry(NewEntryList List, string Name);

public sealed record SaveResult
{
    /// <summary>Identifiant de la fiche si elle est enregistrée.</summary>
    public Guid? Id { get; init; }

    public IReadOnlySet<DraftProblem> Problems { get; init; } = new HashSet<DraftProblem>();

    public IReadOnlyList<NewEntry> ToConfirm { get; init; } = [];

    public AttachmentRejectedException? RejectedFile { get; init; }

    /// <summary>La fiche a été supprimée entre-temps.</summary>
    public bool IsMissing { get; init; }

    /// <summary>La fiche a été modifiée ailleurs depuis sa lecture. Rien n'est enregistré.</summary>
    public bool IsOutdated { get; init; }
}

public interface IHardwareService
{
    /// <param name="kind">Machines, périphériques, logiciels ou ouvrages.</param>
    /// <param name="text">Mots à trouver tous, sans tenir compte des majuscules ni des accents.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<IReadOnlyList<HardwareSummary>> SearchAsync(
        HardwareKind kind, string? text, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HardwareSummary>> FindAsync(
        HardwareKind kind, HardwareFilter filter, CancellationToken cancellationToken = default);

    /// <summary>Valeurs d'un champ présentes dans la collection, pour les proposer pendant l'écriture d'une requête.</summary>
    Task<IReadOnlyList<string>> ListValuesAsync(HardwareKind kind, QueryField field, CancellationToken cancellationToken = default);

    Task<HardwareDraft?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <param name="draft">Fiche saisie.</param>
    /// <param name="createMissingEntries">L'utilisateur accepte de créer les familles et catégories inconnues.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<SaveResult> SaveAsync(
        HardwareDraft draft, bool createMissingEntries, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<HardwareSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KnownModel>> GetKnownModelsAsync(HardwareKind kind, CancellationToken cancellationToken = default);

    /// <summary>Périphériques et logiciels de la collection qui fonctionnent avec cette machine, ou ouvrages qui en parlent.</summary>
    Task<IReadOnlyList<HardwareSummary>> FindCompatibleAsync(
        Guid machineId, HardwareKind kind, CancellationToken cancellationToken = default);

    /// <summary>Ouvre un fichier choisi mais pas encore enregistré, pour le montrer.</summary>
    Task<Stream> OpenNewFileAsync(AttachmentSource file, CancellationToken cancellationToken = default);

    /// <returns>Chemin local, ou <see langword="null"/> si le fichier a disparu.</returns>
    Task<string?> FindAttachmentPathAsync(Guid itemId, Guid attachmentId, CancellationToken cancellationToken = default);
}
