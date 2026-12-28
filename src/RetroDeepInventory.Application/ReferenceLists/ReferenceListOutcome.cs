namespace RetroDeepInventory.Application.ReferenceLists;

/// <summary>Résultat d'une modification. L'interface le traduit en message.</summary>
public enum ReferenceListOutcome
{
    Success,
    InvalidName,
    DuplicateName,
    NotFound,
    InUse,
}
