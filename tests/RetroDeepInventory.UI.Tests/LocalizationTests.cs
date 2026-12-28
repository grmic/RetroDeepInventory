using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RetroDeepInventory.UI.Tests;

public partial class LocalizationTests
{
    private static readonly string UiFolder = Path.GetFullPath(
        Path.Combine(SourceFolder(), "..", "..", "src", "RetroDeepInventory.UI"));

    [Fact]
    public void Every_language_translates_every_text()
    {
        var folder = Path.Combine(UiFolder, "Localization");
        var french = Keys(Path.Combine(folder, "Strings.resx"));
        Assert.NotEmpty(french);

        foreach (var file in Directory.GetFiles(folder, "Strings.*.resx"))
        {
            Assert.Equal(french, Keys(file));
        }
    }

    [Fact]
    public void Used_and_defined_texts_match()
    {
        var used = Directory.EnumerateFiles(UiFolder, "*.*", SearchOption.AllDirectories)
            .Where(IsSource)
            .SelectMany(file => UsedKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        Assert.Equal(Keys(Path.Combine(UiFolder, "Localization", "Strings.resx")), used.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Screens_contain_no_hard_coded_text()
    {
        var found = Directory.EnumerateFiles(UiFolder, "*.axaml", SearchOption.AllDirectories)
            .Where(IsSource)
            .SelectMany(file => HardCodedText().Matches(File.ReadAllText(file))
                .Select(match => $"{Path.GetFileName(file)} : {match.Value}"));

        Assert.Empty(found);
    }

    private static bool IsSource(string file) =>
        file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".axaml", StringComparison.Ordinal)
            ? !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")
            : false;

    private static string[] Keys(string file) =>
        [.. XDocument.Load(file).Root!.Elements("data")
            .Where(data => !string.IsNullOrWhiteSpace(data.Element("value")?.Value))
            .Select(data => data.Attribute("name")!.Value)
            .Order(StringComparer.Ordinal)];

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    // Une clé a la forme Groupe_Nom, entre guillemets dans le code ou après l:Tr dans un écran.
    [GeneratedRegex("""(?:l:Tr |")((?:App|Common|Families|Categories|List|Error)_[A-Za-z]+)""")]
    private static partial Regex UsedKey();

    [GeneratedRegex("""\s(?:Text|Content|Title|Header|PlaceholderText|ToolTip\.Tip)="(?!\{)[^"]+"|>\s*[^<>\s][^<>]*</""")]
    private static partial Regex HardCodedText();
}
