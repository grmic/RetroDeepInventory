namespace RetroDeepInventory.Domain;

/// <summary>Support d'un logiciel : cassette, disquette, cartouche, ROM.</summary>
public sealed class SoftwareMedium(string name) : ReferenceEntry(name);
