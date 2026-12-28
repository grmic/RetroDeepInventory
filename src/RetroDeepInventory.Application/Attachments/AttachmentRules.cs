using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Attachments;

/// <summary>Types de fichiers acceptés. Aucun type exécutable n'y figure.</summary>
public static class AttachmentRules
{
    public static IReadOnlyList<string> PhotoExtensions { get; } = [".jpg", ".jpeg", ".png", ".webp"];

    public static IReadOnlyList<string> DocumentExtensions { get; } =
        [".pdf", ".txt", ".md", ".csv", ".rtf", ".odt", ".ods", ".docx", ".xlsx", ".jpg", ".jpeg", ".png", ".webp"];

    public static IReadOnlyList<string> ExtensionsFor(AttachmentKind kind) =>
        kind == AttachmentKind.Photo ? PhotoExtensions : DocumentExtensions;

    public static long MaxSizeFor(AttachmentKind kind) =>
        (kind == AttachmentKind.Photo ? 50L : 500L) * 1024 * 1024;
}
