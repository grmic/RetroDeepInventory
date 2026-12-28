namespace RetroDeepInventory.Domain;

/// <summary>État d'un objet ou de sa boîte, par exemple « Bon ». La liste va du meilleur au moins bon.</summary>
public sealed class Condition(string name) : ReferenceEntry(name)
{
    public int Rank { get; set; } = int.MaxValue;
}
