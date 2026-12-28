using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Attachments;

/// <summary>Fichier choisi par l'utilisateur, pas encore copié.</summary>
public sealed record AttachmentSource(string FileName, Func<Task<Stream>> OpenAsync);

public sealed record StoredFile(string StoredName, long Size);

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

    /// <returns>Chemin local, ou <see langword="null"/> si le fichier a disparu.</returns>
    string? FindPath(string storedName);

    void Delete(string storedName);
}
