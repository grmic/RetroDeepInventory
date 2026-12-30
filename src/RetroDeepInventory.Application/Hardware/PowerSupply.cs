namespace RetroDeepInventory.Application.Hardware;

/// <summary>Chargeur ou alimentation d'un appareil.</summary>
public static class PowerSupply
{
    /// <returns>Faux si la fiche n'en dit rien : une case vide ne veut alors pas dire qu'il manque.</returns>
    public static bool IsDescribed(HardwareDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.HasSupply || new[] { draft.SupplyVoltage, draft.SupplyConnector, draft.SupplyReference }.Any(text => !string.IsNullOrWhiteSpace(text));
    }
}
