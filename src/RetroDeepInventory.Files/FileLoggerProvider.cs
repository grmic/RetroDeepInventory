using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files;

/// <summary>Écrit les messages techniques dans un fichier, au niveau de détail choisi. Le choix agit tout de suite.</summary>
internal sealed class FileLoggerProvider(IJournalFiles files, AppSettings settings, TimeProvider clock) : ILoggerProvider
{
    /// <summary>Cette source répète chaque adresse avec les mots cherchés. Le journal d'accès la remplace, sans eux.</summary>
    private const string RequestSource = "Microsoft.AspNetCore.Hosting.Diagnostics";

    public ILogger CreateLogger(string categoryName) =>
        categoryName == RequestSource ? NullLogger.Instance : new FileLogger(categoryName, files, settings, clock);

    public void Dispose()
    {
        // Chaque ligne est déjà écrite.
    }

    private sealed class FileLogger(string category, IJournalFiles files, AppSettings settings, TimeProvider clock) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= settings.LogDetail switch
        {
            LogDetail.Errors => LogLevel.Error,
            LogDetail.Warnings => LogLevel.Warning,
            LogDetail.Information => LogLevel.Information,
            _ => LogLevel.Debug,
        };

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                files.Append(JournalKind.Technical, string.Create(
                    CultureInfo.InvariantCulture, $"{clock.GetLocalNow():yyyy-MM-dd HH:mm:ss.fff zzz} [{logLevel}] {category}: {formatter(state, exception)}{(exception is null ? null : " | " + exception)}"));
            }
        }
    }
}
