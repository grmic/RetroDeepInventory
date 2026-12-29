using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Une cartouche MSX peut contenir une puce sonore SCC et être une MegaROM. Les autres supports, non.</summary>
public static class MsxCartridge
{
    /// <returns>Vrai pour un logiciel sur cartouche, pour la plate-forme MSX ou compatible avec une famille ou une machine MSX, MSX2, etc.</returns>
    public static bool Is(HardwareDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.Kind == HardwareKind.Software
            && (StartsWith(draft.Medium, "CARTOUCHE") || StartsWith(draft.Medium, "CARTRIDGE"))
            && (StartsWith(draft.Platform, "MSX")
                || draft.Compatibilities.Any(row => StartsWith(row.Family, "MSX") || StartsWith(row.Machine, "MSX")));
    }

    private static bool StartsWith(string? text, string start) =>
        text is not null && ReferenceEntry.Normalize(text).StartsWith(start, StringComparison.Ordinal);
}
