using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange.Tables;

public enum TableFormat
{
    Excel,
    OpenDocument,
    Csv,
    Html,
    Text,

    /// <summary>Pour une fiche seulement.</summary>
    Pdf,
}

/// <summary>Textes écrits dans le fichier. Ils viennent de l'interface, donc de sa langue.</summary>
public sealed record TableTexts
{
    public required string Title { get; init; }

    /// <summary>Code de langue du fichier HTML, par exemple « fr ».</summary>
    public required string Language { get; init; }

    public required IReadOnlyDictionary<TableColumn, string> Columns { get; init; }

    public required IReadOnlyDictionary<WorkingState, string> Working { get; init; }

    public required IReadOnlyDictionary<WorkFormat, string> WorkFormats { get; init; }

    public required IReadOnlyDictionary<Rarity, string> Rarity { get; init; }

    public required string Yes { get; init; }

    public required string No { get; init; }

    /// <summary>Titre de la colonne de la photo principale.</summary>
    public required string Photo { get; init; }

    /// <summary>Mention ajoutée au nom d'un accessoire qui manque.</summary>
    public required string Absent { get; init; }
}

public sealed record TableRequest(
    HardwareKind Kind, TableFormat Format, IReadOnlyList<TableColumn> Columns, bool IncludesSold, TableTexts Texts)
{
    /// <summary>Ajoute la photo principale. Un CSV ou un texte n'en contient jamais.</summary>
    public bool WithPhotos { get; init; }

    /// <summary>Ajoute aussi les fiches marquées personnelles.</summary>
    public bool IncludesPersonal { get; init; }
}

/// <summary>Erreur dans une ligne du fichier : une valeur illisible, ou une règle de saisie non respectée.</summary>
public sealed record TableIssue(int Line, TableColumn? Column, string? Value, DraftProblem? Problem);

/// <summary>Résultat de la lecture d'un CSV. Rien n'est encore enregistré.</summary>
/// <param name="Rows">Fiches à créer.</param>
/// <param name="Issues">Erreurs. Le fichier entier est refusé s'il y en a une.</param>
/// <param name="IgnoredColumns">Titres de colonnes inconnus.</param>
public sealed record TableContent(
    IReadOnlyList<HardwareDraft> Rows, IReadOnlyList<TableIssue> Issues, IReadOnlyList<string> IgnoredColumns);

public enum TableFileProblem
{
    TooLarge,
    TooManyRows,
    NoRows,
    NoNameColumn,
    RepeatedColumn,
    BrokenQuotes,
}

public sealed class TableRejectedException(TableFileProblem problem) : Exception($"Tableau refusé : {problem}")
{
    public TableFileProblem Problem => problem;
}

/// <summary>Fiche affichée dans une liste, avec la valeur de chaque colonne : texte, nombre, date ou rien.</summary>
/// <param name="Id">Fiche.</param>
/// <param name="Cells">Valeurs.</param>
/// <param name="MainPhoto">Fichier de la photo principale, ou rien.</param>
/// <param name="MainPhotoId">Identifiant de cette photo, ou rien.</param>
/// <param name="IsPersonal">Fiche marquée personnelle.</param>
public sealed record TableRow(Guid Id, IReadOnlyDictionary<TableColumn, object?> Cells, string? MainPhoto = null, Guid? MainPhotoId = null, bool IsPersonal = false);

public interface ITableExchange
{
    /// <summary>Lignes de la vue Liste, triées par nom.</summary>
    Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, TableTexts texts, CancellationToken cancellationToken = default);

    /// <summary>Lit la photo principale d'une ligne, réduite et dans le bon sens.</summary>
    /// <returns>JPEG, ou <see langword="null"/> si la photo manque ou est illisible.</returns>
    Task<byte[]?> ReadPhotoAsync(TableRow row, int maxSide, CancellationToken cancellationToken = default);

    /// <summary>Écrit une seule fiche. HTML, PDF et texte contiennent aussi ses listes ; HTML et PDF contiennent ses photos, Excel et LibreOffice la photo principale.</summary>
    /// <exception cref="InvalidOperationException">La fiche n'existe plus, ou une fiche personnelle est demandée sans données personnelles.</exception>
    Task WriteRecordAsync(Stream destination, RecordRequest request, CancellationToken cancellationToken = default);

    /// <summary>Écrit les lignes déjà choisies, dans leur ordre, avec leur photo principale si elle est demandée.</summary>
    Task WriteRowsAsync(
        Stream destination, IReadOnlyList<TableRow> rows, IReadOnlyList<TableColumn> columns, TableFormat format, TableTexts texts, bool withPhotos,
        CancellationToken cancellationToken = default);

    /// <returns>Nombre de fiches personnelles laissées de côté.</returns>
    Task<int> WriteAsync(Stream destination, TableRequest request, CancellationToken cancellationToken = default);

    /// <summary>Écrit plusieurs tableaux dans un seul fichier : une feuille par tableau dans Excel et LibreOffice, à la suite dans une page HTML.</summary>
    /// <param name="destination">Fichier.</param>
    /// <param name="title">Titre de la page HTML.</param>
    /// <param name="requests">Tableaux, dans leur ordre. Ils ont tous le même format.</param>
    /// <param name="cancellationToken">Annulation.</param>
    /// <returns>Nombre de fiches personnelles laissées de côté.</returns>
    /// <exception cref="ArgumentException">Aucun tableau, des formats différents, ou un format qui contient un seul tableau.</exception>
    Task<int> WriteAllAsync(Stream destination, string title, IReadOnlyList<TableRequest> requests, CancellationToken cancellationToken = default);

    /// <summary>Écrit un CSV vide, avec les colonnes que l'import comprend.</summary>
    Task WriteTemplateAsync(
        Stream destination, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken = default);

    /// <exception cref="TableRejectedException">Le fichier n'est pas un tableau utilisable.</exception>
    Task<TableContent> ReadAsync(
        Stream source, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken = default);

    /// <summary>Sauvegarde la base, puis crée une fiche par ligne : toutes, ou aucune en cas d'échec.</summary>
    Task ImportAsync(TableContent content, CancellationToken cancellationToken = default);
}
