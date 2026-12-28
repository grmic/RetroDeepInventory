namespace RetroDeepInventory.Domain;

/// <summary>Famille de machines, par exemple Commodore ou MSX.</summary>
public sealed class Family(string name) : ReferenceEntry(name);
