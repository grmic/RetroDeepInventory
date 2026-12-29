namespace RetroDeepInventory.Domain;

/// <summary>Type de logiciel : jeu, langage, utilitaire.</summary>
public sealed class SoftwareType(string name) : ReferenceEntry(name);
