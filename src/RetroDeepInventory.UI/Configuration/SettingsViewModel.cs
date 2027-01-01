using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;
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

    /// <summary>Dernier choix écrit ou lu ici. S'il diffère des réglages, le navigateur l'a changé.</summary>
    private (Uri Address, string? Model) _known;

    [ObservableProperty]
    private Choice<string?> _language;

    /// <summary>Demande de relancer le logiciel, écrite dans la langue choisie.</summary>
    [ObservableProperty]
    private string? _languageMessage;

    [ObservableProperty]
    private Choice<string?> _dateFormat;

    [ObservableProperty]
    private bool _allowsInternet;

    /// <summary>« Remplir avec l'IA » montre une photo de la fiche au modèle.</summary>
    [ObservableProperty]
    private bool _sendsPhoto;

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

    public SettingsViewModel(AppSettings settings, IAiLookup ai, ModelLibrary library, WebSearchKey searchKey, IPlatformServices platform, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _ai = ai;
        _logger = logger;
        _language = Languages.First(language => language.Value == settings.Language);
        _dateFormat = DateFormatChoices.First(format => format.Value == settings.DateFormat);
        _allowsInternet = settings.AllowsInternet;
        _sendsPhoto = settings.SendsPhoto;
        _server = Servers.FirstOrDefault(server => server.Value == settings.AiAddress) ?? Servers[^1];
        _otherAddress = HasOtherAddress ? settings.AiAddress.AbsoluteUri : null;
        _model = settings.AiModel;
        _known = (settings.AiAddress, settings.AiModel);
        if (_model is not null)
        {
            Models.Add(_model);
        }

        WebSearch = new WebSearchViewModel(searchKey, settings, platform, logger);
        Prompts = new PromptsViewModel(settings);
        Embedded = new ModelsViewModel(library, settings, platform, logger) { Show = (found, chosen) => ShowModels(found, chosen ?? Model) };
        if (IsEmbedded)
        {
            Embedded.Refresh();
        }
    }

    public static IReadOnlyList<Choice<Uri?>> Servers { get; } =
        [.. SettingLabels.Servers.Select(address => new Choice<Uri?>(address, SettingLabels.ServerLabel(address)))];

    public static IReadOnlyList<Choice<string?>> Languages { get; } =
        [.. new[] { null, AppLanguage.French, AppLanguage.English }.Select(language => new Choice<string?>(language, SettingLabels.LanguageLabel(language)))];

    public static IReadOnlyList<Choice<string?>> DateFormatChoices { get; } =
        [.. DateFormats.All.Prepend(null).Select(format => new Choice<string?>(format, SettingLabels.DateFormatLabel(format)))];

    public ObservableCollection<string> Models { get; } = [];

    public ModelsViewModel Embedded { get; }

    public PromptsViewModel Prompts { get; }

    public WebSearchViewModel WebSearch { get; }

    public bool IsEmbedded => Server.Value == AppSettings.EmbeddedAddress;

    public bool HasOtherAddress => Server.Value is null;

    /// <summary>Un réglage a pu changer depuis une fiche ou depuis le navigateur.</summary>
    public void Refresh()
    {
        AllowsInternet = _settings.AllowsInternet;
        SendsPhoto = _settings.SendsPhoto;
        Embedded.RefreshCard();
        Prompts.Refresh();
        WebSearch.Refresh();
        if (_settings.Language != Language.Value)
        {
            Language = Languages.First(language => language.Value == _settings.Language);
        }

        if (_settings.DateFormat != DateFormat.Value)
        {
            DateFormat = DateFormatChoices.First(format => format.Value == _settings.DateFormat);
        }

        if (_known == (_settings.AiAddress, _settings.AiModel))
        {
            return;
        }

        _known = (_settings.AiAddress, _settings.AiModel);
        _isListing = true;
        Server = Servers.FirstOrDefault(server => server.Value == _known.Address) ?? Servers[^1];
        OtherAddress = HasOtherAddress ? _known.Address.AbsoluteUri : null;
        Message = null;
        Models.Clear();
        if (_known.Model is { } model)
        {
            Models.Add(model);
        }

        Model = _known.Model;
        _isListing = false;
        if (IsEmbedded)
        {
            Embedded.Refresh();
        }
    }

    partial void OnLanguageChanged(Choice<string?> value)
    {
        _settings.Language = value.Value;
        var next = AppLanguage.Resolve(value.Value, CultureInfo.InstalledUICulture);
        LanguageMessage = next == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            ? null
            : AppLanguage.In(next, () => Texts.Get("Settings_LanguageRestart"));
    }

    partial void OnDateFormatChanged(Choice<string?> value)
    {
        _settings.DateFormat = value.Value;
        DateFormats.Use(value.Value);
    }

    partial void OnAllowsInternetChanged(bool value) => _settings.AllowsInternet = value;

    partial void OnSendsPhotoChanged(bool value) => _settings.SendsPhoto = value;

    partial void OnServerChanged(Choice<Uri?> value)
    {
        if (_isListing)
        {
            return;
        }

        ForgetModels();
        if (value.Value is { } address)
        {
            _settings.AiAddress = address;
            Remember();
        }

        if (IsEmbedded)
        {
            Embedded.Refresh();
        }
    }

    partial void OnOtherAddressChanged(string? value)
    {
        if (!_isListing)
        {
            ForgetModels();
        }
    }

    partial void OnModelChanged(string? value)
    {
        if (!_isListing)
        {
            _settings.AiModel = value;
            Remember();
        }
    }

    private void Remember() => _known = (_settings.AiAddress, _settings.AiModel);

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
        Remember();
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
            Message = LookupLabels.Describe((exception as LookupException)?.Problem, isAi: true);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec de la connexion à l'IA")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
