namespace RetroDeepInventory.Domain.Hardware;

/// <summary>
/// Ce avec quoi un périphérique ou un logiciel fonctionne : une famille entière, un modèle de machine précis ou, pour un logiciel, un système d'exploitation.
/// Le modèle est gardé par son nom, car il peut être absent de la collection.
/// </summary>
public sealed class Compatibility
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>Modèle du périphérique ou du logiciel.</summary>
    public Guid ModelId { get; set; }

    public int Order { get; set; }

    public Guid? FamilyId { get; init; }

    public Family? Family { get; init; }

    /// <summary>Modèle de machine. Vide si toute la famille convient.</summary>
    public string? MachineName { get; init; }

    public string? NormalizedMachineName { get; init; }

    /// <summary>Système nécessaire, pour un logiciel seulement.</summary>
    public Guid? OperatingSystemId { get; init; }

    public OperatingSystemName? OperatingSystem { get; init; }

    [PersonalData(PersonalData.FreeTexts)]
    public string? Note { get; init; }

    public bool Covers(HardwareModel machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        if (machine.Kind != HardwareKind.Machine)
        {
            return false;
        }

        return NormalizedMachineName is null
            ? FamilyId is not null && FamilyId == machine.FamilyId
            : NormalizedMachineName == ReferenceEntry.Normalize(machine.Name)
                && (FamilyId is null || machine.FamilyId is null || FamilyId == machine.FamilyId);
    }
}
