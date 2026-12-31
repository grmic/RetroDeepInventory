using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Exchange;

public enum PersonalDataTreatment
{
    Keep,

    /// <summary>Remplace chaque personne par un nom neutre, toujours le même pour la même personne.</summary>
    Anonymize,

    Exclude,
}

/// <param name="Treatments">Choix par groupe. Un groupe absent est exclu.</param>
/// <param name="PersonLabel">Nom neutre d'une personne, par exemple « Personne {0} ».</param>
public sealed record ExportOptions(IReadOnlyDictionary<PersonalData, PersonalDataTreatment> Treatments, string PersonLabel)
{
    /// <summary>Joint les photos et documents. Sinon, la base les cite sans les contenir.</summary>
    public bool IncludesFiles { get; init; } = true;

    /// <summary>Sauvegarde automatique, et non un fichier demandé par l'utilisateur.</summary>
    public bool IsBackup { get; init; }

    /// <summary>Un prix ou une photo ne peut pas être remplacé par un équivalent neutre.</summary>
    public static bool CanAnonymize(PersonalData group) => group == PersonalData.People;

    public PersonalDataTreatment For(PersonalData group) =>
        Treatments.GetValueOrDefault(group, PersonalDataTreatment.Exclude) switch
        {
            PersonalDataTreatment.Keep => PersonalDataTreatment.Keep,
            PersonalDataTreatment.Anonymize when CanAnonymize(group) => PersonalDataTreatment.Anonymize,
            _ => PersonalDataTreatment.Exclude,
        };
}

/// <param name="MissingFiles">Photos et documents introuvables dans le dossier de données.</param>
/// <param name="ExcludedRecords">Fiches personnelles laissées de côté.</param>
public sealed record ExportResult(int MissingFiles, int ExcludedRecords = 0);

/// <param name="StoredNames">Noms des fichiers encore cités par la copie.</param>
/// <param name="ExcludedRecords">Fiches personnelles retirées de la copie.</param>
public sealed record SnapshotContent(IReadOnlyList<string> StoredNames, int ExcludedRecords);

/// <summary>Exporte la collection dans une archive : la base et ses fichiers.</summary>
public interface ICollectionExport
{
    /// <param name="destination">Fichier à remplir.</param>
    /// <param name="options">Données personnelles à garder ou non.</param>
    /// <param name="password">Mot de passe, ou <see langword="null"/> pour un fichier non chiffré.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<ExportResult> WriteAsync(
        Stream destination, ExportOptions options, string? password, CancellationToken cancellationToken = default);
}

/// <summary>Copie filtrée de la base. Implémentée par le module de données.</summary>
public interface IDatabaseSnapshot
{
    Task<SnapshotContent> WriteAsync(string path, ExportOptions options, CancellationToken cancellationToken);
}
