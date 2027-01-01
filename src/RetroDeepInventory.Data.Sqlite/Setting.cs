namespace RetroDeepInventory.Data.Sqlite;

internal sealed class Setting
{
    public const string StarterListsAdded = "starter-lists-added";

    public const string StarterConditionsAdded = "starter-conditions-added";

    public const string StarterPeripheralTypesAdded = "starter-peripheral-types-added";

    public const string StarterSoftwareListsAdded = "starter-software-lists-added";

    public const string StarterPlatformsAndMediaAdded = "starter-platforms-and-media-added";

    public const string StarterManufacturersAdded = "starter-manufacturers-added";

    public const string StarterWorkTypesAdded = "starter-work-types-added";

    public const string StarterOperatingSystemsAdded = "starter-operating-systems-added";

    public required string Key { get; init; }

    public required string Value { get; set; }
}
