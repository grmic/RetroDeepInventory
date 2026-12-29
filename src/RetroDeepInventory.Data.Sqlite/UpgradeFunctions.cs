using System.Globalization;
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
        connection.CreateFunction<string, string?>("rdi_day_of_id", DayOfId, isDeterministic: true);
    }

    /// <summary>Un identifiant de version 7 commence par l'instant de sa création : c'est la date de saisie des fiches plus anciennes que ce champ.</summary>
    private static string? DayOfId(string id)
    {
        if (!Guid.TryParse(id, out var known) || known.Version != 7)
        {
            return null;
        }

        var milliseconds = long.Parse(known.ToString("N").AsSpan(0, 12), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
