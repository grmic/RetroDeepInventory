namespace RetroDeepInventory.Domain;

/// <summary>Lieu de rangement : pièce, étagère, carton.</summary>
[PersonalData(PersonalData.ContactsAndPlaces)]
public sealed class Location(string name) : ReferenceEntry(name);
