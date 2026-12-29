namespace RetroDeepInventory.Domain;

/// <summary>Plate-forme pour laquelle un logiciel est fait : MSX, Amiga, Commodore 64. Une famille comme Commodore en réunit plusieurs.</summary>
public sealed class Platform(string name) : ReferenceEntry(name);
