namespace RetroDeepInventory.Domain;

/// <summary>Genre d'un logiciel, plus précis que son type : shoot'em up, traitement de textes.</summary>
public sealed class SoftwareGenre(string name) : ReferenceEntry(name);
