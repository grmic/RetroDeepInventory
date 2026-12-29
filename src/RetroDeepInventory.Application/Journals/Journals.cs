namespace RetroDeepInventory.Application.Journals;

public enum JournalKind
{
    /// <summary>Qui a fait quoi, et quand.</summary>
    Audit,

    /// <summary>Chaque demande reçue par le serveur web.</summary>
    Access,

    /// <summary>Messages techniques du logiciel.</summary>
    Technical,
}

/// <summary>Détail des messages techniques. Chaque niveau contient les précédents.</summary>
public enum LogDetail
{
    Errors,
    Warnings,
    Information,
    Debug,
}

/// <summary>Fichiers des journaux, dans le dossier de l'application. Ils ne sont ni dans la collection, ni dans ses exports.</summary>
public interface IJournalFiles
{
    string Folder { get; }

    /// <summary>La dernière écriture a échoué, par exemple parce que le disque est plein.</summary>
    bool HasFailed { get; }

    /// <summary>Ajoute une ligne. Un échec n'arrête jamais l'opération en cours.</summary>
    void Append(JournalKind kind, string line);

    /// <returns>Dernières lignes, la plus récente en premier.</returns>
    IReadOnlyList<string> ReadLast(JournalKind kind, int count, Func<string, bool>? filter = null);
}
