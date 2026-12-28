namespace RetroDeepInventory.Data.Sqlite;

internal sealed class Setting
{
    public const string StarterListsAdded = "starter-lists-added";

    public required string Key { get; init; }

    public required string Value { get; set; }
}
