namespace RetroDeepInventory.Files;

/// <summary>Vérifie que le début du contenu correspond à l'extension annoncée.</summary>
internal static class FileSignature
{
    public const int Length = 512;

    public static bool Matches(string extension, ReadOnlySpan<byte> start) => extension switch
    {
        ".jpg" or ".jpeg" => start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
        ".png" => start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ".webp" => start.Length >= 12 && start.StartsWith("RIFF"u8) && start[8..12].SequenceEqual("WEBP"u8),
        // Un fichier HEIF commence par un bloc « ftyp », puis sa marque.
        ".heic" or ".heif" => start.Length >= 12 && start[4..8].SequenceEqual("ftyp"u8) && IsHeifBrand(start[8..12]),
        ".pdf" => start.IndexOf("%PDF-"u8) >= 0,
        ".rtf" => start.StartsWith("{\\rtf"u8),
        // Un EPUB est un fichier ZIP dont la première entrée, « mimetype », annonce le type.
        ".epub" => start.StartsWith("PK\u0003\u0004"u8) && start.IndexOf("mimetypeapplication/epub+zip"u8) >= 0,
        ".odt" or ".ods" or ".docx" or ".xlsx" => start.StartsWith("PK\u0003\u0004"u8),
        ".txt" or ".md" or ".csv" => IsText(start),
        _ => false,
    };

    private static bool IsHeifBrand(ReadOnlySpan<byte> brand) =>
        brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) || brand.SequenceEqual("mif1"u8) || brand.SequenceEqual("heim"u8)
        || brand.SequenceEqual("heis"u8) || brand.SequenceEqual("hevc"u8) || brand.SequenceEqual("msf1"u8);

    // Un texte UTF-16 contient des octets nuls, mais commence par sa marque d'ordre.
    private static bool IsText(ReadOnlySpan<byte> start) =>
        start.IndexOf((byte)0) < 0
        || start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE])
        || start.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]);
}
