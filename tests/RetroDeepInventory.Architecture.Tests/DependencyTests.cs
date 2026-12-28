using System.Reflection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain;
using RetroDeepInventory.EmbeddedAi;
using RetroDeepInventory.Files;
using RetroDeepInventory.Online;
using RetroDeepInventory.UI;

namespace RetroDeepInventory.Architecture.Tests;

/// <summary>Protège les frontières entre modules, nécessaires à la future version Web.</summary>
public class DependencyTests
{
    private const string Prefix = "RetroDeepInventory.";

    [Fact]
    public void Domain_depends_on_no_module_or_library()
    {
        Assert.All(References(typeof(Family).Assembly), name => Assert.StartsWith("System.", name, StringComparison.Ordinal));
    }

    [Fact]
    public void Application_depends_only_on_the_domain()
    {
        Assert.Equal([Prefix + "Domain"], Modules(typeof(ApplicationModule).Assembly));
    }

    [Fact]
    public void Data_depends_only_on_the_core()
    {
        Assert.Empty(Modules(typeof(SqliteDataModule).Assembly).Except([Prefix + "Application", Prefix + "Domain"]));
    }

    [Fact]
    public void Files_depend_only_on_the_core()
    {
        Assert.Empty(Modules(typeof(FilesModule).Assembly).Except([Prefix + "Application", Prefix + "Domain"]));
    }

    [Fact]
    public void Only_the_online_module_uses_the_network()
    {
        Assert.Empty(Modules(typeof(OnlineModule).Assembly).Except([Prefix + "Application", Prefix + "Domain"]));
        Assert.Empty(Modules(typeof(EmbeddedAiModule).Assembly).Except([Prefix + "Application", Prefix + "Domain"]));
        Assembly[] offline = [typeof(EmbeddedAiModule).Assembly, typeof(Family).Assembly, typeof(ApplicationModule).Assembly, typeof(SqliteDataModule).Assembly, typeof(FilesModule).Assembly, typeof(UiModule).Assembly];
        Assert.DoesNotContain(offline.SelectMany(References), name => name.StartsWith("System.Net", StringComparison.Ordinal));
    }

    [Fact]
    public void Screens_never_reach_the_database_or_the_desktop()
    {
        var ui = typeof(UiModule).Assembly;
        Assert.Empty(Modules(ui).Except([Prefix + "Application", Prefix + "Domain"]));
        Assert.DoesNotContain(References(ui), name =>
            name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
            || name.Contains("EntityFramework", StringComparison.Ordinal)
            || name == "Avalonia.Desktop");
    }

    private static IEnumerable<string> Modules(Assembly assembly) =>
        References(assembly).Where(name => name.StartsWith(Prefix, StringComparison.Ordinal));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!);
}
