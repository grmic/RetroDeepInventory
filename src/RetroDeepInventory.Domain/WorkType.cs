namespace RetroDeepInventory.Domain;

/// <summary>Type d'ouvrage : livre, fiche technique, poster.</summary>
public sealed class WorkType(string name) : ReferenceEntry(name);
