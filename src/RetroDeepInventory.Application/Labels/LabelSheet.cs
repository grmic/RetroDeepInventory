namespace RetroDeepInventory.Application.Labels;

public enum LabelFormat
{
    Word,
    OpenDocument,
}

/// <summary>Étiquette à imprimer.</summary>
/// <param name="Name">Nom de l'objet.</param>
/// <param name="Detail">Fabricant et année.</param>
/// <param name="Address">Fiche dans le navigateur, écrite dans le code QR.</param>
public sealed record Label(string Name, string? Detail, Uri Address);

/// <summary>Planche A4 d'étiquettes autocollantes. Les dimensions sont en millimètres.</summary>
/// <param name="Key">Référence Avery, connue aussi des autres marques.</param>
/// <param name="Width">Largeur d'une étiquette.</param>
/// <param name="Height">Hauteur d'une étiquette. Les lignes se touchent.</param>
/// <param name="Columns">Étiquettes par ligne.</param>
/// <param name="Rows">Lignes par page.</param>
/// <param name="Gap">Espace entre deux colonnes.</param>
public sealed record LabelSheet(string Key, double Width, double Height, int Columns, int Rows, double Gap)
{
    public const double PageWidth = 210;
    public const double PageHeight = 297;

    public static IReadOnlyList<LabelSheet> All { get; } =
    [
        new("L7159", 63.5, 33.9, 3, 8, 2.5),
        new("L7160", 63.5, 38.1, 3, 7, 2.5),
        new("3474", 70, 37, 3, 8, 0),
        new("L7163", 99.1, 38.1, 2, 7, 2.5),
        new("L7173", 99.1, 57, 2, 5, 2.5),
    ];

    public int PerPage => Columns * Rows;

    /// <summary>Largeur de la grille. Elle est centrée dans la page.</summary>
    public double GridWidth => (Columns * Width) + ((Columns - 1) * Gap);

    public double SideMargin => (PageWidth - GridWidth) / 2;

    public double TopMargin => (PageHeight - (Rows * Height)) / 2;
}
