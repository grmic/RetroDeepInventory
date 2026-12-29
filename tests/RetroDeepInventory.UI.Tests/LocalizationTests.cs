using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RetroDeepInventory.UI.Tests;

public partial class LocalizationTests
{
    /// <summary>Client lourd, serveur web et textes communs.</summary>
    private static readonly string[] Folders =
        [.. new[] { "UI", "Web", "Presentation" }
            .Select(name => Path.GetFullPath(Path.Combine(SourceFolder(), "..", "..", "src", $"RetroDeepInventory.{name}")))
            .Where(Directory.Exists)];

    private static readonly string TextFolder = Path.Combine(Folders[^1], "Localization");

    [Fact]
    public void Every_language_translates_every_text()
    {
        var french = Keys(Path.Combine(TextFolder, "Strings.resx"));
        Assert.NotEmpty(french);

        foreach (var file in Directory.GetFiles(TextFolder, "Strings.*.resx"))
        {
            Assert.Equal(french, Keys(file));
            var (source, translation) = (Values(Path.Combine(TextFolder, "Strings.resx")), Values(file));
            Assert.All(french, key => Assert.Equal(Marks(source[key]), Marks(translation[key])));
        }
    }

    [Fact]
    public void Used_and_defined_texts_match()
    {
        var used = Files("*.*")
            .Where(IsSource)
            .SelectMany(file => UsedKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        Assert.Equal(Keys(Path.Combine(TextFolder, "Strings.resx")), used.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Screens_contain_no_hard_coded_text()
    {
        var found = Files("*.axaml").Concat(Files("*.razor"))
            .Where(IsSource)
            .SelectMany(file => HardCodedText().Matches(File.ReadAllText(file))
                .Select(match => $"{Path.GetFileName(file)} : {match.Value}"));

        Assert.Empty(found);
    }

    private static IEnumerable<string> Files(string pattern) =>
        Folders.SelectMany(folder => Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories));

    private static bool IsSource(string file) =>
        Path.GetExtension(file) is ".cs" or ".axaml" or ".razor"
            ? !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")
            : false;

    private static string[] Keys(string file) =>
        [.. XDocument.Load(file).Root!.Elements("data")
            .Where(data => !string.IsNullOrWhiteSpace(data.Element("value")?.Value))
            .Select(data => data.Attribute("name")!.Value)
            .Order(StringComparer.Ordinal)];

    private static Dictionary<string, string> Values(string file) => XDocument.Load(file).Root!.Elements("data")
        .ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")!.Value);

    /// <summary>Emplacements des valeurs, comme {0}, et nombre de textes d'une liste.</summary>
    private static string Marks(string text) =>
        $"{string.Join(' ', Mark().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal))} {(text.Contains(" | ", StringComparison.Ordinal) ? 0 : text.Count(letter => letter == '|'))}";

    [GeneratedRegex(@"\{\d[^}]*\}")]
    private static partial Regex Mark();

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    // Une clé a la forme Groupe_Nom, entre guillemets dans le code ou après l:Tr dans un écran.
    [GeneratedRegex("""(?:l:Tr |")([A-Z][a-z][A-Za-z]*_[A-Z][A-Za-z]+)(?=["}])""")]
    private static partial Regex UsedKey();

    [GeneratedRegex("""\s(?:Text|Content|Title|Header|PlaceholderText|ToolTip\.Tip)="(?!\{)[^"]+"|>\s*[^<>\s@{}][^<>]*</""")]
    private static partial Regex HardCodedText();
}
