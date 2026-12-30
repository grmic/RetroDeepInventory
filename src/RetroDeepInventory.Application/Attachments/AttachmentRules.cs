using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Attachments;

/// <summary>Types de fichiers acceptés. Aucun type exécutable n'y figure.</summary>
public static class AttachmentRules
{
    public static IReadOnlyList<string> PhotoExtensions { get; } = [".jpg", ".jpeg", ".png", ".webp"];

    public static IReadOnlyList<string> DocumentExtensions { get; } =
        [".pdf", ".epub", ".txt", ".md", ".csv", ".rtf", ".odt", ".ods", ".docx", ".xlsx", ".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>Photos d'iPhone. Elles deviennent des JPEG à l'ajout, et ne sont jamais gardées telles quelles.</summary>
    public static IReadOnlyList<string> HeicExtensions { get; } = [".heic", ".heif"];

    public static bool IsHeic(string fileName) => HeicExtensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase);

    /// <summary>Types que l'utilisateur peut choisir, y compris ceux qui seront convertis.</summary>
    public static IReadOnlyList<string> ChoicesFor(AttachmentKind kind) => [.. ExtensionsFor(kind), .. HeicExtensions];

    /// <summary>Types gardés dans la collection.</summary>
    public static IReadOnlyList<string> ExtensionsFor(AttachmentKind kind) =>
        kind == AttachmentKind.Photo ? PhotoExtensions : DocumentExtensions;

    /// <summary>Reconnaît un nom créé par l'application : 32 chiffres hexadécimaux et une extension acceptée.</summary>
    public static bool IsStoredName(string? name) =>
        name is { Length: > 32 } && name[..32].All(char.IsAsciiHexDigitLower) && DocumentExtensions.Contains(name[32..]);

    public static long MaxSizeFor(AttachmentKind kind) =>
        (kind == AttachmentKind.Photo ? 50L : 500L) * 1024 * 1024;
}
