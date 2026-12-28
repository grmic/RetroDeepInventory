namespace RetroDeepInventory.Data.Sqlite;

internal sealed class Setting
{
    public const string StarterListsAdded = "starter-lists-added";

    public const string StarterConditionsAdded = "starter-conditions-added";

    public required string Key { get; init; }

    public required string Value { get; set; }
}
