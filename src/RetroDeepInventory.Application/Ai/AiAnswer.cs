using System.Text.Json;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Ai;

/// <summary>Lecture prudente des réponses d'une IA.</summary>
public static class AiAnswer
{
    public static T Read<T>(string text, Func<JsonElement, T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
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
