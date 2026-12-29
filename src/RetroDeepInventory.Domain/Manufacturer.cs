namespace RetroDeepInventory.Domain;

/// <summary>Fabricant d'un appareil ou éditeur d'un logiciel. Une seule liste : Commodore ou Sony ont fait les deux.</summary>
public sealed class Manufacturer(string name) : ReferenceEntry(name);
