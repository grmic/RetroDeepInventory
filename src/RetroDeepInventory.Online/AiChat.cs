using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Dialogue avec LM Studio, Ollama ou un serveur du même type. La réponse arrive mot à mot.</summary>
internal sealed class AiChat(HttpClient client) : IAiChat
{
    private const string SummaryName = "resume";
    private const string ChoiceName = "choix";
    private const string LinePrefix = "data:";
    private static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(5);

    public async Task<string?> ChooseAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<string> choices, CancellationToken cancellationToken)
    {
        // Résumer avant de choisir aide beaucoup les petits modèles.
        var found = await AskAsync(server, turns, [(SummaryName, null), (ChoiceName, choices)], cancellationToken);
        return found.TryGetValue(ChoiceName, out var chosen)
            ? choices.FirstOrDefault(choice => string.Equals(choice, chosen, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    public Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, CancellationToken cancellationToken) => AskAsync(
            server, turns, [.. fields.Select(field => (field.Name, field.Choices?.Prepend(string.Empty)))], cancellationToken);

    /// <summary>Le serveur oblige le modèle à répondre par ces champs, et par ces valeurs quand elles sont limitées.</summary>
    private async Task<IReadOnlyDictionary<string, string>> AskAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<(string Name, IEnumerable<string>? Values)> fields, CancellationToken cancellationToken)
    {
        var properties = new JsonObject();
        foreach (var (name, values) in fields)
        {
            var property = new JsonObject { ["type"] = "string" };
            if (values is not null)
            {
                property["enum"] = new JsonArray([.. values.Distinct().Select(value => JsonValue.Create(value))]);
            }

            properties[name] = property;
        }

        var body = Body(server, turns);
        body["temperature"] = 0;
        body["max_tokens"] = 2000;
        body["response_format"] = new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject
            {
                ["name"] = "reponse",
                ["strict"] = true,
                ["schema"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = properties,
                    ["required"] = new JsonArray([.. fields.Select(field => JsonValue.Create(field.Name))]),
                    ["additionalProperties"] = false,
                },
            },
        };
        using var request = Post(server, body);
        var answer = AiAnswer.Content(await client.ReadAsync(request, cancellationToken));

        // Un modèle qui réfléchit écrit parfois du texte, et même des accolades, avant sa réponse.
        var start = answer.LastIndexOf('{');
        var end = answer.LastIndexOf('}');
        return start < 0 || end < start
            ? new Dictionary<string, string>()
            : AiAnswer.Read(answer[start..(end + 1)], root => fields
                .Select(field => (field.Name, Value: root.TryGetProperty(field.Name, out var value) ? value.ToString().Trim() : string.Empty))
                .Where(field => field.Value.Length > 0)
                .ToDictionary(field => field.Name, field => field.Value));
    }

    public async IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var body = Body(server, turns);
        body["temperature"] = 0.3;
        body["stream"] = true;
        using var request = Post(server, body);
        using var response = await OpenAsync(request, cancellationToken);
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(content);
        while (await ReadLineAsync(reader, cancellationToken) is { } line)
        {
            if (!line.StartsWith(LinePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var data = line[LinePrefix.Length..].Trim();
            if (data == "[DONE]")
            {
                yield break;
            }

            var part = AiAnswer.Read(data, root => root.GetProperty("choices") is { ValueKind: JsonValueKind.Array } choices
                && choices.GetArrayLength() > 0
                && choices[0].TryGetProperty("delta", out var delta)
                && delta.TryGetProperty("content", out var text)
                    ? text.GetString()
                    : null);
            if (!string.IsNullOrEmpty(part))
            {
                yield return part;
            }
        }
    }

    private async Task<HttpResponseMessage> OpenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new LookupException(LookupProblem.Unreachable, exception);
        }

        if (response.StatusCode == HttpStatusCode.OK)
        {
            return response;
        }

        response.Dispose();
        throw new LookupException(
            LookupProblem.UnexpectedAnswer, new HttpRequestException($"Réponse {(int)response.StatusCode}."));
    }

    private static async Task<string?> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadLineAsync(cancellationToken).AsTask().WaitAsync(MaxSilence, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or TimeoutException)
        {
            throw new LookupException(LookupProblem.Unreachable, exception);
        }
    }

    private static JsonObject Body(AiServer server, IReadOnlyList<ChatTurn> turns) => new()
    {
        ["model"] = server.Model,
        ["messages"] = new JsonArray([.. turns.Select(turn => new JsonObject
        {
            ["role"] = turn.Role switch
            {
                ChatTurnRole.Instructions => "system",
                ChatTurnRole.User => "user",
                _ => "assistant",
            },
            ["content"] = turn.Text,
        })]),
    };

    private static HttpRequestMessage Post(AiServer server, JsonObject body) =>
        new(HttpMethod.Post, AiAnswer.At(server.Address, "chat/completions")) { Content = JsonContent.Create(body) };
}
