namespace RetroDeepInventory.Domain;

/// <summary>Catégorie d'objet, par exemple micro-ordinateur ou console.</summary>
public sealed class Category(string name) : ReferenceEntry(name);
