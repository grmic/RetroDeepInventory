using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Attachments;

/// <summary>Fichier choisi par l'utilisateur, pas encore copié.</summary>
public sealed record AttachmentSource(string FileName, Func<Task<Stream>> OpenAsync);

/// <param name="StoredName">Nom interne.</param>
/// <param name="Size">Taille en octets.</param>
/// <param name="FileName">Nom montré : celui de l'utilisateur, avec l'extension du fichier gardé.</param>
public sealed record StoredFile(string StoredName, long Size, string FileName);

public enum AttachmentProblem
{
    UnsupportedType,
    ContentMismatch,
    Empty,
    TooLarge,
}

/// <summary>Le fichier choisi est refusé avant d'entrer dans la collection.</summary>
public sealed class AttachmentRejectedException(string fileName, AttachmentProblem problem)
    : Exception($"Fichier refusé ({problem}).")
{
    public string FileName { get; } = fileName;

    public AttachmentProblem Problem { get; } = problem;
}

/// <summary>Contenu des photos et des documents. Implémenté par le module Fichiers.</summary>
public interface IAttachmentStore
{
    /// <exception cref="AttachmentRejectedException">Type, contenu ou taille refusés.</exception>
    Task<StoredFile> StoreAsync(AttachmentSource source, AttachmentKind kind, CancellationToken cancellationToken);

    /// <summary>Ouvre un fichier choisi tel qu'il sera gardé : une photo HEIC est déjà un JPEG.</summary>
    /// <exception cref="AttachmentRejectedException">Photo HEIC illisible ou trop grande.</exception>
    Task<Stream> OpenAsync(AttachmentSource source, CancellationToken cancellationToken);

    /// <summary>Remet un fichier importé sous son nom interne, après les mêmes contrôles qu'à la saisie.</summary>
    /// <returns><see langword="false"/> si le fichier est refusé.</returns>
    Task<bool> TryRestoreAsync(
        string storedName, AttachmentKind kind, Func<Stream> open, CancellationToken cancellationToken);

    /// <returns>Chemin local, ou <see langword="null"/> si le fichier a disparu.</returns>
    string? FindPath(string storedName);

    void Delete(string storedName);

    /// <summary>Copie ces fichiers dans un autre dossier, sans remplacer ceux qui y sont déjà.</summary>
    /// <returns>Nombre de fichiers introuvables dans les deux dossiers.</returns>
    Task<int> CopyToAsync(string folder, IEnumerable<string> storedNames, CancellationToken cancellationToken);
}
