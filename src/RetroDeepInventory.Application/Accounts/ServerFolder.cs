namespace RetroDeepInventory.Application.Accounts;

/// <summary>Dossier privé du serveur web : comptes et certificat. Il reste le même quand la collection change.</summary>
public sealed record ServerFolder(string Path)
{
    public string Accounts => System.IO.Path.Combine(Path, "utilisateurs.db");
}
