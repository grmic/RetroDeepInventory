using System.Globalization;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes des journaux.</summary>
public static class JournalLabels
{
    public static string DetailLabel(LogDetail detail) => Texts.Get(detail switch
    {
        LogDetail.Errors => "Journal_Errors",
        LogDetail.Warnings => "Journal_Warnings",
        LogDetail.Information => "Journal_Information",
        _ => "Journal_Debug",
    });

    public static string DurationLabel(int months) => months == 0 ? Texts.Get("Journal_Always") : Texts.Format("Journal_Months", months);

    public static string DateOf(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.At.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
    }

    public static string WhoOf(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Origin switch
        {
            AuditOrigin.Application => Texts.Get("Journal_Application"),
            AuditOrigin.CommandLine => Texts.Get("Journal_CommandLine"),
            _ => (entry.Account ?? Texts.Get("Journal_NoAccount")) + (entry.Device is { } device ? $" ({device})" : null),
        };
    }

    /// <summary>Ce que l'opération concerne, avec sa précision.</summary>
    public static string AboutOf(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var (target, detail) = entry.Action switch
        {
            AuditAction.SettingChanged => (SettingLabel(entry.Target), ValueLabel(entry.Target, entry.Detail)),
            AuditAction.RecordChanged => (entry.Target, Join(", ", entry.Detail?.Split(',').Select(FieldLabel))),
            AuditAction.EntryAdded or AuditAction.EntryRenamed or AuditAction.EntryChanged or AuditAction.EntryDeleted => (entry.Target, ListLabels.TitleOf(entry.Detail)),
            AuditAction.RoleSaved => (entry.Target, Enum.TryParse<AccountRights>(entry.Detail, out var rights) ? RightsLabel(rights) : entry.Detail),
            AuditAction.SignInRefused => (entry.Target, entry.Detail switch
            {
                "Blocked" => Texts.Get("Journal_Blocked"),
                "Disabled" => Texts.Get("Journal_Disabled"),
                _ => null,
            }),
            _ => (entry.Target, entry.Detail),
        };
        return Join(" · ", new[] { target, detail }.OfType<string>().Where(text => text.Length > 0)) ?? string.Empty;
    }

    public static string ActionLabel(AuditAction action) => Texts.Get(action switch
    {
        AuditAction.SignedIn => "Audit_SignedIn",
        AuditAction.SignInRefused => "Audit_SignInRefused",
        AuditAction.SignedOut => "Audit_SignedOut",
        AuditAction.RecordCreated => "Audit_RecordCreated",
        AuditAction.RecordChanged => "Audit_RecordChanged",
        AuditAction.RecordDeleted => "Audit_RecordDeleted",
        AuditAction.EntryAdded => "Audit_EntryAdded",
        AuditAction.EntryRenamed => "Audit_EntryRenamed",
        AuditAction.EntryChanged => "Audit_EntryChanged",
        AuditAction.EntryDeleted => "Audit_EntryDeleted",
        AuditAction.RecordExported => "Audit_RecordExported",
        AuditAction.TableExported => "Audit_TableExported",
        AuditAction.LabelsExported => "Audit_LabelsExported",
        AuditAction.TableImported => "Audit_TableImported",
        AuditAction.CollectionExported => "Audit_CollectionExported",
        AuditAction.CollectionReplaced => "Audit_CollectionReplaced",
        AuditAction.CollectionCreated => "Audit_CollectionCreated",
        AuditAction.CollectionOpened => "Audit_CollectionOpened",
        AuditAction.CollectionMoved => "Audit_CollectionMoved",
        AuditAction.FilesMoved => "Audit_FilesMoved",
        AuditAction.BackupsMoved => "Audit_BackupsMoved",
        AuditAction.BackedUp => "Audit_BackedUp",
        AuditAction.AccountAdded => "Audit_AccountAdded",
        AuditAction.AccountDeleted => "Audit_AccountDeleted",
        AuditAction.PasswordChanged => "Audit_PasswordChanged",
        AuditAction.AccountRoleChanged => "Audit_AccountRoleChanged",
        AuditAction.AccountDisabled => "Audit_AccountDisabled",
        AuditAction.AccountEnabled => "Audit_AccountEnabled",
        AuditAction.PersonalDataShown => "Audit_PersonalDataShown",
        AuditAction.PersonalDataHidden => "Audit_PersonalDataHidden",
        AuditAction.RoleSaved => "Audit_RoleSaved",
        AuditAction.RoleDeleted => "Audit_RoleDeleted",
        AuditAction.AccountsExported => "Audit_AccountsExported",
        AuditAction.AccountsReplaced => "Audit_AccountsReplaced",
        AuditAction.SettingChanged => "Audit_SettingChanged",
        AuditAction.ServerStarted => "Audit_ServerStarted",
        AuditAction.ServerStopped => "Audit_ServerStopped",
        AuditAction.CertificateInstalled => "Audit_CertificateInstalled",
        AuditAction.CertificateRemoved => "Audit_CertificateRemoved",
        AuditAction.QuestionAsked => "Audit_QuestionAsked",
        AuditAction.ConversationRenamed => "Audit_ConversationRenamed",
        AuditAction.ConversationDeleted => "Audit_ConversationDeleted",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    });

    private static string? Join(string separator, IEnumerable<string>? texts) => texts is null ? null : string.Join(separator, texts);

    private static string RightsLabel(AccountRights rights) => rights == AccountRights.None
        ? AccountLabels.RightLabel(rights)
        : string.Join(", ", AccountRole.Choices.Where(right => rights.HasFlag(right)).Select(AccountLabels.RightLabel));

    /// <summary>Un champ inconnu garde son nom technique : le journal peut venir d'une autre version.</summary>
    private static string FieldLabel(string field) => field switch
    {
        nameof(HardwareDraft.ConditionId) => Texts.Get("Hardware_Condition"),
        nameof(HardwareDraft.BoxConditionId) => Texts.Get("Hardware_BoxCondition"),
        nameof(HardwareDraft.ManualConditionId) => Texts.Get("Hardware_ManualCondition"),
        nameof(HardwareDraft.Faults) => Texts.Get("Hardware_Faults"),
        nameof(HardwareDraft.Upkeeps) => Texts.Get("Upkeep_Title"),
        nameof(HardwareDraft.Loans) => Texts.Get("Hardware_Loans"),
        nameof(HardwareDraft.Sale) => Texts.Get("Hardware_Sale"),
        nameof(HardwareDraft.Estimates) => Texts.Get("Hardware_Estimates"),
        nameof(HardwareDraft.Attachments) => $"{Texts.Get("Hardware_Photos")} / {Texts.Get("Hardware_Documents")}",
        _ => Enum.TryParse<TableColumn>(field, out var column) && Enum.IsDefined(column) ? TableLabels.ColumnLabel(column, HardwareKind.Machine) : field,
    };

    private static string? SettingLabel(string? key) => key switch
    {
        "dates.format" => Texts.Get("Settings_DateFormat"),
        "langue" => Texts.Get("Settings_Language"),
        "internet" => Texts.Get("Settings_AllowInternet"),
        "ia.adresse" => Texts.Get("Ai_Server"),
        "ia.modele" => Texts.Get("Ai_Model"),
        "ia.photo" => Texts.Get("Ai_SendsPhoto"),
        "ia.carte" => Texts.Get("Models_UsesGraphicsCard"),
        "ia.dossier" => Texts.Get("Audit_ModelFolder"),
        "sauvegarde.active" => Texts.Get("Backup_Title"),
        "sauvegarde.frequence" => Texts.Get("Backup_Frequency"),
        "sauvegarde.versions" => Texts.Get("Backup_Count"),
        "sauvegarde.fichiers" => Texts.Get("Backup_IncludeFiles"),
        "serveur.port" => Texts.Get("Server_Port"),
        "serveur.auto" => Texts.Get("Server_StartWithApp"),
        "serveur.eveil" => Texts.Get("Server_KeepAwake"),
        "journal.acces" => Texts.Get("Journal_LogsAccess"),
        "journal.niveau" => Texts.Get("Journal_Detail"),
        "journal.mois" => Texts.Get("Journal_Keep"),
        AppSettings.WebSearchKeyName => Texts.Get("WebSearch_Key"),
        _ when PromptOf(key) is { } prompt => $"{Texts.Get("Prompts_Title")} : {SettingLabels.PromptLabel(prompt)}",
        _ => key,
    };

    private static AiPrompt? PromptOf(string? key) =>
        key?.StartsWith(AppSettings.PromptPrefix, StringComparison.Ordinal) == true && Enum.TryParse<AiPrompt>(key[AppSettings.PromptPrefix.Length..], out var prompt) ? prompt : null;

    private static string? ValueLabel(string? key, string? value) => (key, value) switch
    {
        (_, "oui") => Texts.Get("Table_Yes"),
        (_, "non") => Texts.Get("Table_No"),
        ("dates.format", _) => SettingLabels.DateFormatLabel(DateFormats.Known(value)),
        (AppSettings.WebSearchKeyName, _) => LookupLabels.SearchStatus(value == AppSettings.KeyChanged),
        (_, AppSettings.PromptChanged) when PromptOf(key) is not null => SettingLabels.PromptStatus(isOwn: true),
        (_, AppSettings.PromptRestored) when PromptOf(key) is not null => SettingLabels.PromptStatus(isOwn: false),
        ("langue", _) => SettingLabels.LanguageLabel(string.IsNullOrEmpty(value) ? null : value),
        ("ia.adresse", _) when Uri.TryCreate(value, UriKind.Absolute, out var address) => SettingLabels.ServerLabel(address),
        ("sauvegarde.frequence", _) when Enum.TryParse<Application.Storage.BackupFrequency>(value, out var frequency) => SettingLabels.FrequencyLabel(frequency),
        ("journal.niveau", _) when Enum.TryParse<LogDetail>(value, out var detail) => DetailLabel(detail),
        ("journal.mois", _) when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var months) => DurationLabel(months),
        _ => value,
    };
}
