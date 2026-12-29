using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Lookup;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

/// <summary>Réglages de la page Configuration. Chaque choix est gardé aussitôt.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly IAiLookup _ai;
    private readonly ILogger _logger;
    private bool _isListing;

    [ObservableProperty]
    private Choice<string?> _language;

    /// <summary>Demande de relancer le logiciel, écrite dans la langue choisie.</summary>
    [ObservableProperty]
    private string? _languageMessage;

    [ObservableProperty]
    private bool _allowsInternet;

    /// <summary>LM Studio, Ollama, ou <see langword="null"/> pour une autre adresse.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOtherAddress), nameof(IsEmbedded))]
    private Choice<Uri?> _server;

    [ObservableProperty]
    private string? _otherAddress;

    [ObservableProperty]
    private string? _model;

    [ObservableProperty]
    private string? _message;

    public SettingsViewModel(AppSettings settings, IAiLookup ai, ModelLibrary library, IPlatformServices platform, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _ai = ai;
        _logger = logger;
        _language = Languages.First(language => language.Value == settings.Language);
        _allowsInternet = settings.AllowsInternet;
        _server = Servers.FirstOrDefault(server => server.Value == settings.AiAddress) ?? Servers[^1];
        _otherAddress = HasOtherAddress ? settings.AiAddress.AbsoluteUri : null;
        _model = settings.AiModel;
        if (_model is not null)
        {
            Models.Add(_model);
        }

        Embedded = new ModelsViewModel(library, platform, logger) { Show = (found, chosen) => ShowModels(found, chosen ?? Model) };
        if (IsEmbedded)
        {
            Embedded.Refresh();
        }
    }

    public static IReadOnlyList<Choice<Uri?>> Servers { get; } =
    [
        new(AppSettings.EmbeddedAddress, Texts.Get("Ai_Embedded")),
        new(AppSettings.LmStudioAddress, "LM Studio"),
        new(AppSettings.OllamaAddress, "Ollama"),
        new(null, Texts.Get("Ai_OtherServer")),
    ];

    /// <summary>Chaque langue garde son propre nom, pour être retrouvée par qui ne lit pas l'autre.</summary>
    public static IReadOnlyList<Choice<string?>> Languages { get; } =
    [
        new(null, Texts.Get("Settings_SystemLanguage")),
        new(AppLanguage.French, Texts.Get("Settings_French")),
        new(AppLanguage.English, Texts.Get("Settings_English")),
    ];

    public ObservableCollection<string> Models { get; } = [];

    public ModelsViewModel Embedded { get; }

    public bool IsEmbedded => Server.Value == AppSettings.EmbeddedAddress;

    public bool HasOtherAddress => Server.Value is null;

    /// <summary>Internet a pu être autorisé depuis une fiche.</summary>
    public void Refresh() => AllowsInternet = _settings.AllowsInternet;

    partial void OnLanguageChanged(Choice<string?> value)
    {
        _settings.Language = value.Value;
        var next = AppLanguage.Resolve(value.Value, CultureInfo.InstalledUICulture);
        LanguageMessage = next == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            ? null
            : AppLanguage.In(next, () => Texts.Get("Settings_LanguageRestart"));
    }

    partial void OnAllowsInternetChanged(bool value) => _settings.AllowsInternet = value;

    partial void OnServerChanged(Choice<Uri?> value)
    {
        ForgetModels();
        if (value.Value is { } address)
        {
            _settings.AiAddress = address;
        }

        if (IsEmbedded)
        {
            Embedded.Refresh();
        }
    }

    partial void OnOtherAddressChanged(string? value) => ForgetModels();

    partial void OnModelChanged(string? value)
    {
        if (!_isListing)
        {
            _settings.AiModel = value;
        }
    }

    /// <summary>Un modèle appartient à son serveur.</summary>
    private void ForgetModels()
    {
        Message = null;
        Model = null;
        Models.Clear();
    }

    private void ShowModels(IReadOnlyList<string> found, string? chosen)
    {
        _isListing = true;
        Models.Clear();
        foreach (var model in found)
        {
            Models.Add(model);
        }

        _isListing = false;
        Model = found.FirstOrDefault(model => model == chosen);
        _settings.AiModel = Model;
    }

    [RelayCommand]
    private async Task FindModelsAsync()
    {
        if ((Server.Value ?? AppSettings.ParseAddress(OtherAddress)) is not { } address)
        {
            Message = Texts.Get("Ai_InvalidAddress");
            return;
        }

        Message = Texts.Get("Ai_Connecting");
        try
        {
            var found = await _ai.ListModelsAsync(address);
            _settings.AiAddress = address;
            ShowModels(found, Model);
            Message = found.Count == 0 ? Texts.Get("Ai_NoModel") : Texts.Format("Ai_Connected", found.Count);
        }
#pragma warning disable CA1031 // Un serveur éteint ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(_logger, exception);
            Message = Texts.Get(FillViewModel.MessageFor((exception as LookupException)?.Problem, isAi: true));
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec de la connexion à l'IA")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
