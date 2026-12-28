namespace RetroDeepInventory.UI;

/// <summary>Valeur d'une liste déroulante, affichée par son texte.</summary>
public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
