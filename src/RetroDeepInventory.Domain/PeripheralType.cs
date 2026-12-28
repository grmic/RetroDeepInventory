namespace RetroDeepInventory.Domain;

/// <summary>Type de périphérique : moniteur, lecteur, imprimante.</summary>
public sealed class PeripheralType(string name) : ReferenceEntry(name);
