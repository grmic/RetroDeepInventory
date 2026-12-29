namespace RetroDeepInventory.Application.Exchange.Tables;

/// <summary>Photo de la fiche, avec son chemin local.</summary>
public sealed record RecordPhoto(string Path, string? Caption);

public sealed record RecordField(string Label, string Value);

/// <summary>Liste d'une fiche, par exemple ses pannes. Chaque ligne contient seulement ses valeurs présentes.</summary>
public sealed record RecordList(string Title, IReadOnlyList<IReadOnlyList<RecordField>> Rows);

/// <summary>Fiche prête à dessiner, dans la langue de l'interface.</summary>
public sealed record RecordDocument(
    string Title, IReadOnlyList<RecordField> Fields, IReadOnlyList<RecordList> Lists, string PhotosTitle, IReadOnlyList<RecordPhoto> Photos);

public interface IRecordPdf
{
    /// <summary>Dessine la fiche en pages A4. Une photo illisible est laissée de côté.</summary>
    byte[] Write(RecordDocument document);
}
