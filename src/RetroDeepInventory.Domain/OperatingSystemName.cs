namespace RetroDeepInventory.Domain;

/// <summary>Système d'exploitation installé sur une machine ou demandé par un logiciel : « MS-DOS 6.22 », « MSX-DOS ».</summary>
public sealed class OperatingSystemName(string name) : ReferenceEntry(name);
