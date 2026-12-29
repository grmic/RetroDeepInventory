using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using RetroDeepInventory.Application;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain;
using RetroDeepInventory.EmbeddedAi;
using RetroDeepInventory.Files;
using RetroDeepInventory.Online;
using RetroDeepInventory.Pdf;
using RetroDeepInventory.UI;
using RetroDeepInventory.Web;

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
        Assert.Empty(Modules(typeof(PdfModule).Assembly).Except([Prefix + "Application", Prefix + "Domain"]));
        Assembly[] offline = [typeof(EmbeddedAiModule).Assembly, typeof(PdfModule).Assembly, typeof(Family).Assembly, typeof(ApplicationModule).Assembly, typeof(SqliteDataModule).Assembly, typeof(FilesModule).Assembly, typeof(UiModule).Assembly];
        Assert.DoesNotContain(offline.SelectMany(References), name => name.StartsWith("System.Net", StringComparison.Ordinal));
    }

    [Fact]
    public void Screens_never_reach_the_database_or_the_desktop()
    {
        var ui = typeof(UiModule).Assembly;
        Assert.Empty(Modules(ui).Except([Prefix + "Presentation", Prefix + "Application", Prefix + "Domain"]));
        Assert.DoesNotContain(References(ui), name =>
            name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
            || name.Contains("EntityFramework", StringComparison.Ordinal)
            || name == "Avalonia.Desktop");
    }

    [Fact]
    public void The_web_server_never_reaches_the_database_or_the_screens() => Assert.Empty(
        Modules(typeof(WebModule).Assembly).Except([Prefix + "Presentation", Prefix + "Application", Prefix + "Domain"]));

    [Fact]
    public void Every_shipped_library_has_its_license_in_the_notices()
    {
        var root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));
        var notices = File.ReadAllText(Path.Combine(root, "THIRD-PARTY-NOTICES.txt"));
        using var locked = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "RetroDeepInventory.Desktop", "packages.lock.json")));
        var libraries = locked.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .Where(library => library.Value.GetProperty("type").GetString() != "Project")
            .Select(library => library.Name).Distinct().ToList();

        Assert.NotEmpty(libraries);
        Assert.All(libraries, name => Assert.Matches($@"[ ,]{Regex.Escape(name)}(,|\r?\n)", notices));
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static IEnumerable<string> Modules(Assembly assembly) =>
        References(assembly).Where(name => name.StartsWith(Prefix, StringComparison.Ordinal));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!);
}
