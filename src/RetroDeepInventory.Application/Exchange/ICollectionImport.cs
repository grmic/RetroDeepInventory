using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange;

public enum ImportProblem
{
    /// <summary>Ce n'est pas un export de l'application, ou il est abîmé.</summary>
    NotAnExport,

    PasswordRequired,

    WrongPassword,

    /// <summary>Le fichier dépasse les limites acceptées.</summary>
    TooLarge,

    /// <summary>La base vient d'une version plus récente de l'application.</summary>
    NewerVersion,

    /// <summary>La base contient un élément inattendu ou des valeurs invalides.</summary>
    UnsafeContent,
}

/// <summary>Le fichier est refusé avant de toucher à la collection.</summary>
public sealed class ImportRejectedException(ImportProblem problem, string? detail = null, Exception? inner = null)
    : Exception($"Import refusé ({problem}). {detail}", inner)
{
    public ImportProblem Problem { get; } = problem;
}

/// <summary>Base vérifiée, prête à remplacer la collection. À libérer pour effacer la copie temporaire.</summary>
public sealed class VerifiedImport : IDisposable
{
    private readonly string _folder;

    internal VerifiedImport(string folder, string databasePath, IReadOnlyList<HardwareItem> items)
    {
        _folder = folder;
        DatabasePath = databasePath;
        Items = items;
    }

    public int Machines => Items.Count(item => item.Model!.Kind == HardwareKind.Machine);

    public int Peripherals => Items.Count(item => item.Model!.Kind == HardwareKind.Peripheral);

    public int Software => Items.Count(item => item.Model!.Kind == HardwareKind.Software);

    public int Works => Items.Count(item => item.Model!.Kind == HardwareKind.Work);

    internal string DatabasePath { get; }

    internal string FilesFolder => Path.Combine(_folder, "fichiers");

    internal IReadOnlyList<HardwareItem> Items { get; }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}

public interface ICollectionImport
{
    /// <summary>Vérifie le fichier dans un dossier temporaire. La collection n'est pas touchée.</summary>
    /// <exception cref="ImportRejectedException">Le fichier est refusé.</exception>
    Task<VerifiedImport> VerifyAsync(Stream source, string? password, CancellationToken cancellationToken = default);

    /// <summary>Sauvegarde la collection actuelle, puis la remplace.</summary>
    /// <returns>Nombre de photos et documents absents du fichier importé ou refusés.</returns>
    Task<int> ReplaceCollectionAsync(VerifiedImport import, CancellationToken cancellationToken = default);
}

/// <summary>Import dans la base. Implémenté par le module de données.</summary>
public interface IDatabaseImport
{
    /// <summary>Contrôle une base inconnue et recopie ses données dans une base neuve créée par l'application.</summary>
    /// <exception cref="ImportRejectedException">La base est refusée.</exception>
    Task<IReadOnlyList<HardwareItem>> RebuildAsync(string untrustedPath, string cleanPath, CancellationToken cancellationToken);

    /// <summary>Copie la base actuelle vers un nouveau fichier.</summary>
    Task CopyToAsync(string path, CancellationToken cancellationToken);

    /// <summary>Copie la base actuelle dans le dossier des sauvegardes.</summary>
    Task BackUpAsync(CancellationToken cancellationToken);

    /// <summary>Sauvegarde la base actuelle, puis remplace son contenu.</summary>
    Task ReplaceAsync(string cleanPath, CancellationToken cancellationToken);
}
