using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Exchange;

/// <summary>Un groupe de données personnelles et le choix de l'utilisateur.</summary>
public sealed partial class PersonalDataRow(PersonalData group, string label, string details, bool isKept = true) : ObservableObject
{
    private static readonly Choice<PersonalDataTreatment> Keep = new(PersonalDataTreatment.Keep, Texts.Get("Export_Keep"));
    private static readonly Choice<PersonalDataTreatment> Anonymize = new(PersonalDataTreatment.Anonymize, Texts.Get("Export_Anonymize"));
    private static readonly Choice<PersonalDataTreatment> Exclude = new(PersonalDataTreatment.Exclude, Texts.Get("Export_Exclude"));

    [ObservableProperty]
    private Choice<PersonalDataTreatment> _treatment = isKept ? Keep : Exclude;

    public PersonalData Group => group;

    public string Label => label;

    public string Details => details;

    public IReadOnlyList<Choice<PersonalDataTreatment>> Treatments { get; } =
        ExportOptions.CanAnonymize(group) ? [Keep, Anonymize, Exclude] : [Keep, Exclude];

    public void KeepAll() => Treatment = Keep;

    public void Protect() => Treatment = ExportOptions.CanAnonymize(group) ? Anonymize : Exclude;
}

public sealed partial class ExportViewModel(ICollectionExport export, IPlatformServices platform, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _usesPassword;

    [ObservableProperty]
    private string? _password;

    [ObservableProperty]
    private string? _repeatedPassword;

    public IReadOnlyList<PersonalDataRow> Rows { get; } =
    [
        new(PersonalData.People, Texts.Get("Export_People"), Texts.Get("Export_PeopleDetails")),
        new(PersonalData.ContactsAndPlaces, Texts.Get("Export_Contacts"), Texts.Get("Export_ContactsDetails")),
        new(PersonalData.Prices, Texts.Get("Export_Prices"), Texts.Get("Export_PricesDetails")),
        new(PersonalData.SerialNumbers, Texts.Get("Export_Serials"), Texts.Get("Export_SerialsDetails")),
        new(PersonalData.FreeTexts, Texts.Get("Export_Texts"), Texts.Get("Export_TextsDetails")),
        new(PersonalData.Files, Texts.Get("Export_Files"), Texts.Get("Export_FilesDetails")),
        new(PersonalData.Conversations, Texts.Get("Export_Conversations"), Texts.Get("Export_ConversationsDetails"), isKept: false),
        new(PersonalData.Records, Texts.Get("Export_Records"), Texts.Get("Export_RecordsDetails")),
    ];

    [RelayCommand]
    private void KeepAll()
    {
        foreach (var row in Rows)
        {
            row.KeepAll();
        }
    }

    [RelayCommand]
    private void Protect()
    {
        foreach (var row in Rows)
        {
            row.Protect();
        }
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        Message = null;
        if (UsesPassword && (Password?.Length ?? 0) < PasswordProtection.MinPasswordLength)
        {
            Message = Texts.Format("Export_PasswordTooShort", PasswordProtection.MinPasswordLength);
            return;
        }

        if (UsesPassword && Password != RepeatedPassword)
        {
            Message = Texts.Get("Export_PasswordMismatch");
            return;
        }

        try
        {
            var options = new ExportOptions(
                Rows.ToDictionary(row => row.Group, row => row.Treatment.Value), Texts.Get("Export_PersonLabel"));
            await using var destination = await platform.CreateFileAsync(
                $"RetroDeepInventory-{DateTime.Today:yyyy-MM-dd}.{(UsesPassword ? "rdi" : "zip")}");
            if (destination is null)
            {
                return;
            }

            var result = await export.WriteAsync(destination, options, UsesPassword ? Password : null);
            Password = RepeatedPassword = null;
            Message = WithLeftOut(
                result.MissingFiles == 0 ? Texts.Get("Export_Done") : Texts.Format("Export_DoneWithMissing", result.MissingFiles),
                result.ExcludedRecords);
        }
#pragma warning disable CA1031 // Un disque plein ou un dossier protégé ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Export_Failed");
        }
    }

    /// <summary>Dit combien de fiches personnelles manquent : un fichier incomplet ne doit pas surprendre.</summary>
    internal static string WithLeftOut(string message, int count) =>
        count == 0 ? message : $"{message} {Texts.Format("Export_PersonalLeftOut", count)}";

    [LoggerMessage(LogLevel.Error, "Échec de l'export")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
