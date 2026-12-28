using System.Text.Json;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Lecture prudente des réponses d'un serveur d'IA.</summary>
internal static class AiAnswer
{
    public static Uri At(Uri address, string path) => new($"{address.AbsoluteUri.TrimEnd('/')}/{path}");

    /// <returns>Texte du premier message de la réponse.</returns>
    public static string Content(string body) => Read(
        body, root => root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty);

    public static T Read<T>(string text, Func<JsonElement, T> read)
    {
        try
        {
            using var answer = JsonDocument.Parse(text);
            return read(answer.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException
            or IndexOutOfRangeException or ArgumentNullException)
        {
            throw new LookupException(LookupProblem.UnexpectedAnswer, exception);
        }
    }
}
