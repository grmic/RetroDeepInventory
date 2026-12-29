using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using RetroDeepInventory.Application.Chat;

namespace RetroDeepInventory.EmbeddedAi;

/// <summary>Règles (GBNF) qui obligent le modèle à écrire un objet JSON avec ces champs, et leurs seules valeurs permises.</summary>
internal static class JsonGrammar
{
    public const string Root = "root";
    private const int MaxTextLength = 400;
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string For(IReadOnlyList<AiField> fields)
    {
        var grammar = new StringBuilder(Root).Append(" ::= \"{\" gap");
        for (var index = 0; index < fields.Count; index++)
        {
            grammar.Append(CultureInfo.InvariantCulture, $" {(index > 0 ? "\",\" gap " : string.Empty)}{Literal(Json(fields[index].Name) + ":")} gap ")
                .Append(fields[index].Choices is null ? "text" : string.Create(CultureInfo.InvariantCulture, $"f{index}"));
        }

        grammar.Append(" gap \"}\"\ngap ::= [ \\n]{0,4}\n");
        for (var index = 0; index < fields.Count; index++)
        {
            if (fields[index].Choices is { } choices)
            {
                grammar.Append(CultureInfo.InvariantCulture, $"f{index} ::= {string.Join(" | ", choices.Select(choice => Literal(Json(choice))))}\n");
            }
        }

        return grammar
            .Append(CultureInfo.InvariantCulture, $$"""text ::= "\"" ([^"\\\x00-\x1F] | "\\" ["\\/bfnrt]){0,{{MaxTextLength}}} "\"" """)
            .Append('\n')
            .ToString();
    }

    private static string Json(string text) => JsonSerializer.Serialize(text, Readable);

    // Le JSON a déjà remplacé les retours à la ligne et les caractères de contrôle.
    // Windows transmet le texte à llama.cpp dans son ancien codage : une lettre accentuée y rendait les règles illisibles
    // et fermait l'application. Chaque lettre hors ASCII est donc écrite par son numéro.
    private static string Literal(string text)
    {
        var literal = new StringBuilder("\"");
        foreach (var rune in text.EnumerateRunes())
        {
            _ = rune.Value switch
            {
                '\\' or '"' => literal.Append('\\').Append((char)rune.Value),
                < 0x80 => literal.Append((char)rune.Value),
                _ => literal.Append(CultureInfo.InvariantCulture, $"\\U{rune.Value:X8}"),
            };
        }

        return literal.Append('"').ToString();
    }
}
