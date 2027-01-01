using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Fait travailler LM Studio, Ollama ou un autre serveur qui parle le même langage (API de type OpenAI).</summary>
internal sealed class ServerEngine(HttpClient client) : IAiEngine
{
    private const string LinePrefix = "data:";
    private static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(5);

    public bool Runs(Uri address) => address.Scheme is "http" or "https";

    public async Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, At(address, "models"));
        return AiAnswer.Read(await client.ReadAsync(request, cancellationToken), root => root.GetProperty("data").ValueKind == JsonValueKind.Null
            ? []
            : root.GetProperty("data").EnumerateArray().Select(model => model.GetProperty("id").GetString()!)
                .Order(StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>LM Studio et Ollama le disent chacun à leur façon, hors de l'API commune.</summary>
    public async Task<bool?> CanSeeAsync(AiServer server, CancellationToken cancellationToken)
    {
        var root = server.Address.GetLeftPart(UriPartial.Authority);
        return await AskAsync(
                new HttpRequestMessage(HttpMethod.Get, new Uri($"{root}/api/v0/models")),
                answer => answer.GetProperty("data").EnumerateArray()
                    .Where(model => model.GetProperty("id").GetString() == server.Model)
                    .Select(model => (bool?)(model.GetProperty("type").GetString() == "vlm"))
                    .FirstOrDefault(),
                cancellationToken)
            ?? await AskAsync(
                new HttpRequestMessage(HttpMethod.Post, new Uri($"{root}/api/show")) { Content = JsonContent.Create(new { model = server.Model }) },
                answer => answer.TryGetProperty("capabilities", out var list)
                    ? list.EnumerateArray().Any(capability => capability.GetString() == "vision")
                    : null,
                cancellationToken);
    }

    public async Task<string> FillAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, int maxTokens, CancellationToken cancellationToken)
    {
        var properties = new JsonObject();
        foreach (var field in fields)
        {
            var property = new JsonObject { ["type"] = "string" };
            if (field.Choices is { } choices)
            {
                property["enum"] = new JsonArray([.. choices.Select(choice => JsonValue.Create(choice))]);
            }

            properties[field.Name] = property;
        }

        var body = Body(server, turns);
        body["temperature"] = 0;
        body["max_tokens"] = maxTokens;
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
        return AiAnswer.Read(
            await client.ReadAsync(request, cancellationToken),
            root => root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty);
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

    /// <returns><see langword="null"/> si ce serveur ne connaît pas la question.</returns>
    private async Task<bool?> AskAsync(HttpRequestMessage request, Func<JsonElement, bool?> read, CancellationToken cancellationToken)
    {
        using (request)
        {
            try
            {
                return AiAnswer.Read(await client.ReadAsync(request, cancellationToken), read);
            }
            catch (LookupException exception) when (exception.Problem != LookupProblem.Unreachable)
            {
                return null;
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
            ["content"] = turn.Photo is { } photo
                ? new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = turn.Text },
                    new JsonObject
                    {
                        ["type"] = "image_url",
                        ["image_url"] = new JsonObject { ["url"] = $"data:image/jpeg;base64,{Convert.ToBase64String(photo.Span)}" },
                    })
                : turn.Text,
        })]),
    };

    private static HttpRequestMessage Post(AiServer server, JsonObject body) =>
        new(HttpMethod.Post, At(server.Address, "chat/completions")) { Content = JsonContent.Create(body) };

    private static Uri At(Uri address, string path) => new($"{address.AbsoluteUri.TrimEnd('/')}/{path}");
}
