namespace RetroDeepInventory.Application.Storage;

/// <summary>Emplacement d'une collection : chaque partie peut être dans un autre dossier.</summary>
/// <param name="Database">Fichier de la base.</param>
/// <param name="Files">Dossier des photos et des documents.</param>
/// <param name="Backups">Dossier des sauvegardes automatiques.</param>
public sealed record CollectionPaths(string Database, string Files, string Backups);

/// <summary>Retient où se trouvent les collections, dans un fichier propre à l'ordinateur et jamais exporté.</summary>
public interface ICollectionLocation
{
    CollectionPaths Current { get; }

    /// <summary>La collection actuelle a déjà été ouverte : si sa base manque, il ne faut pas en créer une vide.</summary>
    bool WasUsed { get; }

    /// <summary>Emplacements déjà choisis pour cette base, sinon ceux par défaut, à côté d'elle.</summary>
    CollectionPaths PathsOf(string database);

    /// <summary>Change la collection utilisée, sans l'enregistrer.</summary>
    void Use(CollectionPaths paths);

    /// <summary>Enregistre la collection actuelle pour les prochains lancements.</summary>
    void Remember();
}
