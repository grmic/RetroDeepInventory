using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace RetroDeepInventory.Application.Updates;

/// <summary>Version comme « 0.3.0 » ou « 0.3.0-essai ». Une version d'essai précède la version finale du même numéro.</summary>
public sealed record AppVersion(Version Number, string? Label)
{
    public static AppVersion Current { get; } = ReadCurrent();

    public static bool TryParse(string? text, [NotNullWhen(true)] out AppVersion? version)
    {
        // Le suffixe après « + » identifie la compilation, pas la version.
        var parts = (text ?? string.Empty).Trim().TrimStart('v').Split('+')[0].Split('-', 2);
        version = Version.TryParse(parts[0], out var number) && number.Build >= 0
            ? new AppVersion(new Version(number.Major, number.Minor, number.Build), parts.Length == 2 ? parts[1] : null)
            : null;
        return version is not null;
    }

    public bool IsNewerThan(AppVersion other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var order = Number.CompareTo(other.Number);
        return order > 0 || (order == 0 && Label is null && other.Label is not null);
    }

    public override string ToString() => Label is null ? Number.ToString() : $"{Number}-{Label}";

    private static AppVersion ReadCurrent() =>
        TryParse(
            typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            out var version)
            ? version
            : new AppVersion(new Version(0, 0, 0), "inconnue");
}
