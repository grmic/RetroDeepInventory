using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using LLama;
using LLama.Common;
using LLama.Exceptions;
using LLama.Native;
using LLama.Sampling;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.EmbeddedAi;

/// <summary>
/// Fait tourner un fichier GGUF avec llama.cpp, sur la carte graphique si possible, sinon sur le processeur.
/// Le modèle occupe plusieurs gigaoctets : il quitte la mémoire après quelques minutes sans question.
/// </summary>
internal sealed partial class EmbeddedEngine : IAiEngine, IDisposable
{
    private const uint ContextSize = 16_384;
    private const int MaxAnswerTokens = 2000;

    // Quand un modèle entier ne tient pas sur la carte, malgré le calcul.
    private const int FirstTry = 16;
    private const float AnswerTemperature = 0.3f;
    private const string NoThinking = "<think>\n\n</think>\n\n";
    private static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(5);
    private static int _isLogging;

    private readonly ModelLibrary _library;
    private readonly AppSettings _settings;
    private readonly GraphicsWatch _watch;
    private readonly ILogger<EmbeddedEngine> _logger;
    private readonly SemaphoreSlim _gate = new(1);
    private readonly Timer _idle;
    private (string Path, bool UsesGraphics, ModelParams Settings, LLamaWeights Weights)? _loaded;
    private bool _isDisposed;

    public EmbeddedEngine(ModelLibrary library, IModelFiles files, AppSettings settings, ILogger<EmbeddedEngine> logger)
    {
        _library = library;
        _settings = settings;
        _watch = new GraphicsWatch(files.DefaultFolder);
        _logger = logger;
        _idle = new Timer(_ => UnloadIfFree());
    }

    public bool Runs(Uri address) => address.Scheme == AppSettings.EmbeddedAddress.Scheme;

    public Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken) =>
        Task.Run(_library.List, cancellationToken);

    // L'IA intégrée ne charge que la partie texte d'un modèle.
    public Task<bool?> CanSeeAsync(AiServer server, CancellationToken cancellationToken) => Task.FromResult<bool?>(false);

    public async Task<string> FillAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, int maxTokens, CancellationToken cancellationToken)
    {
        using var sampling = new DefaultSamplingPipeline { Temperature = 0, Grammar = new Grammar(JsonGrammar.For(fields), JsonGrammar.Root) };
        var answer = new StringBuilder();
        await foreach (var part in RunAsync(server, turns, sampling, maxTokens, cancellationToken))
        {
            answer.Append(part);
        }

        return answer.ToString();
    }

    public async IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var sampling = new DefaultSamplingPipeline { Temperature = AnswerTemperature };
        await foreach (var part in RunAsync(server, turns, sampling, MaxAnswerTokens, cancellationToken))
        {
            yield return part;
        }
    }

    public void Dispose()
    {
        _idle.Dispose();

        // À la fermeture, une réponse en cours s'arrête au mot suivant.
        if (!_isDisposed && _gate.Wait(TimeSpan.FromSeconds(10)))
        {
            _isDisposed = true;
            Unload();
            _gate.Release();
        }
    }

    /// <summary>Calcule hors du fil de l'écran, une réponse à la fois.</summary>
    private async IAsyncEnumerable<string> RunAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, ISamplingPipeline sampling, int maxTokens, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var parts = Channel.CreateUnbounded<string>();
        var work = Task.Run(() => WriteAsync(parts.Writer, server, turns, sampling, maxTokens, stop.Token), CancellationToken.None);
        try
        {
            await foreach (var part in parts.Reader.ReadAllAsync(cancellationToken))
            {
                yield return part;
            }
        }
        finally
        {
            await stop.CancelAsync();
            await work;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task WriteAsync(
        ChannelWriter<string> parts, AiServer server, IReadOnlyList<ChatTurn> turns, ISamplingPipeline sampling, int maxTokens, CancellationToken cancellationToken)
    {
        Exception? failure = null;
        try
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                _idle.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                using var mark = StartGraphics();
                var (settings, weights) = await LoadAsync(server.Model, cancellationToken);
                var prompt = ChatText.For(weights, turns);
                if (weights.Tokenize(prompt, add_bos: true, special: true, Encoding.UTF8).Length + maxTokens > ContextSize)
                {
                    throw new LookupException(LookupProblem.UnexpectedAnswer, new InvalidOperationException("La conversation est trop longue."));
                }

                var executor = new StatelessExecutor(weights, settings, _logger);
                await foreach (var part in executor.InferAsync(
                    prompt, new InferenceParams { MaxTokens = maxTokens, SamplingPipeline = sampling }, cancellationToken))
                {
                    await parts.WriteAsync(part, cancellationToken);
                }
            }
            finally
            {
                if (!_isDisposed)
                {
                    _idle.Change(IdleTime, Timeout.InfiniteTimeSpan);
                }

                _gate.Release();
            }
        }
#pragma warning disable CA1031 // L'erreur est transmise à l'appelant, qui lit les morceaux.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            failure = exception is LookupException or OperationCanceledException
                ? exception
                : new LookupException(LookupProblem.UnusableModel, exception);
        }

        parts.Complete(failure);
    }

    private async Task<(ModelParams Settings, LLamaWeights Weights)> LoadAsync(string model, CancellationToken cancellationToken)
    {
        var path = _library.Find(model) ?? throw new LookupException(LookupProblem.UnusableModel);
        var usesGraphics = _settings.UsesGraphicsCard;
        if (_loaded is { } loaded && (loaded.Path, loaded.UsesGraphics) == (path, usesGraphics))
        {
            return (loaded.Settings, loaded.Weights);
        }

        Unload();
        if (Interlocked.Exchange(ref _isLogging, 1) == 0)
        {
            NativeLibraryConfig.All.WithVulkan(usesGraphics).WithLogCallback((level, message) =>
            {
                if (level == LLamaLogLevel.Error)
                {
                    LogNative(_logger, message.Trim());
                }
            });
        }

        var layers = !usesGraphics ? 0 : OperatingSystem.IsMacOS() ? GraphicsCard.AllLayers : GraphicsCard.CountLayers(path, ContextSize);
        while (true)
        {
            var settings = new ModelParams(path)
            {
                ContextSize = ContextSize,
                GpuLayerCount = layers,
                NoKqvOffload = layers == 0,
                OpOffload = layers > 0,

                // Lire la question profite de tous les cœurs, écrire la réponse non.
                BatchThreads = Environment.ProcessorCount,
            };
            LLamaWeights? weights = null;
            try
            {
                weights = await LLamaWeights.LoadFromFileAsync(settings, cancellationToken);

                // La mémoire de la conversation est réservée ici : une carte trop pleine se voit avant la réponse.
                weights.CreateContext(settings).Dispose();
                LogLoaded(_logger, path, layers);

                // La sortie du modèle compte comme une couche de plus.
                var all = weights.NativeHandle.LayerCount + 1;
                _library.LastPlacement = new ModelPlacement(model, layers > 0 ? GraphicsCard.Name() : null, Math.Min(layers, all), all);
                _loaded = (path, usesGraphics, settings, weights);
                return (settings, weights);
            }
            catch (Exception exception) when (layers > 0 && exception is not OperationCanceledException)
            {
                weights?.Dispose();
                LogTooFull(_logger, layers, exception);
                layers = layers == GraphicsCard.AllLayers ? FirstTry : layers / 2;
            }
            catch
            {
                weights?.Dispose();
                throw;
            }
        }
    }

    /// <summary>Une carte qui a fermé le logiciel n'est plus utilisée, jusqu'à ce que l'utilisateur la choisisse de nouveau.</summary>
    private IDisposable? StartGraphics()
    {
        if (OperatingSystem.IsMacOS() || !_settings.UsesGraphicsCard)
        {
            return null;
        }

        if (_watch.TakeFailure())
        {
            _settings.UsesGraphicsCard = false;
            LogGraphicsFailed(_logger);
            return null;
        }

        return _watch.Start();
    }

    private void UnloadIfFree()
    {
        if (_gate.Wait(0))
        {
            Unload();
            _gate.Release();
        }
    }

    private void Unload()
    {
        _loaded?.Weights.Dispose();
        _loaded = null;
    }

    [LoggerMessage(LogLevel.Information, "Modèle {Path} chargé, couches sur la carte graphique : {Layers}")]
    private static partial void LogLoaded(ILogger logger, string path, int layers);

    [LoggerMessage(LogLevel.Information, "{Layers} couches ne tiennent pas sur la carte graphique")]
    private static partial void LogTooFull(ILogger logger, int layers, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Le dernier calcul sur la carte graphique a fermé le logiciel : l'IA utilise maintenant le processeur")]
    private static partial void LogGraphicsFailed(ILogger logger);

    [LoggerMessage(LogLevel.Warning, "llama.cpp : {Message}")]
    private static partial void LogNative(ILogger logger, string message);

    /// <summary>Met les messages dans la forme attendue par le modèle.</summary>
    internal static class ChatText
    {
        private const string GemmaTurn = "<|turn>";

        public static string For(LLamaWeights weights, IReadOnlyList<ChatTurn> turns)
        {
            _ = weights.Metadata.TryGetValue("tokenizer.chat_template", out var shape);
            if (shape?.Contains(GemmaTurn, StringComparison.Ordinal) == true)
            {
                return ForGemma(turns);
            }

            var template = new LLamaTemplate(weights) { AddAssistant = true };
            foreach (var turn in turns)
            {
                template.Add(
                    turn.Role switch
                    {
                        ChatTurnRole.Instructions => "system",
                        ChatTurnRole.User => "user",
                        _ => "assistant",
                    },
                    Protect(turn.Text));
            }

            // Sans cette marque, un modèle qui sait réfléchir le ferait pendant plusieurs minutes avant de répondre.
            var text = Encoding.UTF8.GetString(template.Apply());
            return shape?.Contains("enable_thinking", StringComparison.Ordinal) == true
                ? text + NoThinking
                : text;
        }

        /// <summary>llama.cpp ne sait pas encore écrire la forme de Gemma 4 sans son interpréteur de modèles de texte.</summary>
        internal static string ForGemma(IReadOnlyList<ChatTurn> turns) => string.Concat(turns.Select(turn => $"{GemmaTurn}{turn.Role switch
        {
            ChatTurnRole.Instructions => "system",
            ChatTurnRole.User => "user",
            _ => "model",
        }}\n{Protect(turn.Text).Trim()}<turn|>\n")) + $"{GemmaTurn}model\n";

        /// <summary>Un article ou une fiche ne peut pas imiter les marques qui séparent les messages.</summary>
        public static string Protect(string text) => text
            .Replace("<|", "< |", StringComparison.Ordinal)
            .Replace("|>", "| >", StringComparison.Ordinal)
            .Replace("<start_of_turn>", string.Empty, StringComparison.Ordinal)
            .Replace("<end_of_turn>", string.Empty, StringComparison.Ordinal)
            .Replace("<think>", string.Empty, StringComparison.Ordinal)
            .Replace("</think>", string.Empty, StringComparison.Ordinal);
    }
}
