using Microsoft.Data.Sqlite;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Codes étendus de SQLite, voir https://www.sqlite.org/rescode.html.</summary>
internal static class SqliteErrors
{
    private const int ConstraintForeignKey = 787;
    private const int ConstraintTrigger = 1811;
    private const int ConstraintUnique = 2067;

    public static bool IsDuplicate(Exception? exception) =>
        exception is SqliteException { SqliteExtendedErrorCode: ConstraintUnique };

    /// <summary>Une clé étrangère « RESTRICT » est signalée comme un déclencheur.</summary>
    public static bool IsStillReferenced(Exception? exception) =>
        exception is SqliteException { SqliteExtendedErrorCode: ConstraintForeignKey or ConstraintTrigger };
}
