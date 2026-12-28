using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Fonctions appelées par le SQL des mises à jour de structure. À ajouter avant chaque mise à jour.</summary>
internal static class UpgradeFunctions
{
    public static void AddTo(InventoryDbContext context)
    {
        var connection = (SqliteConnection)context.Database.GetDbConnection();

        // SQLite ne sait pas mettre une lettre accentuée en majuscule.
        connection.CreateFunction<string, string>("rdi_normalize", ReferenceEntry.Normalize, isDeterministic: true);
        connection.CreateFunction("rdi_new_id", () => Guid.CreateVersion7().ToString().ToUpperInvariant());
    }
}
