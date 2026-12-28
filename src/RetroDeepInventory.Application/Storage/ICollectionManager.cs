namespace RetroDeepInventory.Application.Storage;

public enum CollectionFileProblem
{
    /// <summary>La base a été déplacée ou supprimée, ou son disque est débranché.</summary>
    Missing,

    /// <summary>Un fichier existe déjà à cet endroit. Il n'est jamais remplacé.</summary>
    AlreadyExists,
}

public sealed class CollectionFileException(CollectionFileProblem problem, string path) : Exception($"{problem} : {path}")
{
    public CollectionFileProblem Problem => problem;

    public string FilePath => path;
}

/// <summary>Crée, ouvre et déplace les collections. En cas d'échec, la collection actuelle reste ouverte.</summary>
public interface ICollectionManager
{
    CollectionPaths Paths { get; }

    /// <summary>Ouvre la dernière collection utilisée, ou en crée une au premier lancement.</summary>
    /// <exception cref="CollectionFileException">La base est introuvable.</exception>
    Task StartAsync(CancellationToken cancellationToken = default);

    Task CreateAsync(string database, CancellationToken cancellationToken = default);

    /// <summary>Vérifie une base existante, puis l'ouvre.</summary>
    /// <returns>Nombre de photos et de documents introuvables.</returns>
    /// <exception cref="Exchange.ImportRejectedException">Le fichier n'est pas une base sûre.</exception>
    Task<int> OpenAsync(string database, CancellationToken cancellationToken = default);

    /// <summary>Copie la base et utilise la copie. L'original reste en place.</summary>
    Task MoveDatabaseAsync(string database, CancellationToken cancellationToken = default);

    /// <summary>Copie les photos et documents dans un autre dossier et l'utilise. Les originaux restent en place.</summary>
    /// <returns>Nombre de fichiers introuvables dans les deux dossiers.</returns>
    Task<int> MoveFilesAsync(string folder, CancellationToken cancellationToken = default);

    /// <summary>Les prochaines sauvegardes iront dans ce dossier.</summary>
    void MoveBackups(string folder);
}
