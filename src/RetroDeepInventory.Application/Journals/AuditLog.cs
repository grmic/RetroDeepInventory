using System.Text.Json;
using System.Text.Json.Serialization;

namespace RetroDeepInventory.Application.Journals;

public enum AuditAction
{
    SignedIn,
    SignInRefused,
    SignedOut,
    RecordCreated,
    RecordChanged,
    RecordDeleted,
    EntryAdded,
    EntryRenamed,
    EntryChanged,
    EntryDeleted,
    RecordExported,
    TableExported,
    LabelsExported,
    TableImported,
    CollectionExported,
    CollectionReplaced,
    CollectionCreated,
    CollectionOpened,
    CollectionMoved,
    FilesMoved,
    BackupsMoved,
    BackedUp,
    AccountAdded,
    AccountDeleted,
    PasswordChanged,
    AccountRoleChanged,
    AccountDisabled,
    AccountEnabled,
    PersonalDataShown,
    PersonalDataHidden,
    RoleSaved,
    RoleDeleted,
    AccountsExported,
    AccountsReplaced,
    SettingChanged,
    ServerStarted,
    ServerStopped,
    CertificateInstalled,
    CertificateRemoved,
    QuestionAsked,
    ConversationRenamed,
    ConversationDeleted,
}

public enum AuditOrigin
{
    /// <summary>Le logiciel sur cet ordinateur, sans compte.</summary>
    Application,
    Browser,
    CommandLine,
}

/// <summary>Opération terminée.</summary>
/// <param name="At">Date et heure.</param>
/// <param name="Origin">D'où elle vient.</param>
/// <param name="Account">Compte web.</param>
/// <param name="Device">Adresse IP de l'appareil.</param>
/// <param name="Action">Opération.</param>
/// <param name="Target">Fiche, compte, liste ou réglage concerné.</param>
/// <param name="Detail">Précision : noms des champs changés, format d'un export. Jamais une donnée personnelle ni un mot de passe.</param>
public sealed record AuditEntry(
    DateTimeOffset At, AuditOrigin Origin, string? Account, string? Device, AuditAction Action, string? Target, string? Detail);

/// <summary>Auteur de l'opération en cours. Il suit la demande web jusque dans les services.</summary>
public sealed record AuditActor(AuditOrigin Origin, string? Account = null, string? Device = null)
{
    private static readonly AuditActor Local = new(AuditOrigin.Application);
    private static readonly AsyncLocal<AuditActor?> Ambient = new();

    public static AuditActor Current
    {
        get => Ambient.Value ?? Local;
        set => Ambient.Value = value;
    }
}

public interface IAuditLog
{
    void Write(AuditAction action, string? target = null, string? detail = null);

    /// <param name="count">Nombre d'opérations au plus.</param>
    /// <param name="account">Un seul compte, ou tous.</param>
    /// <returns>Opérations, la plus récente en premier.</returns>
    IReadOnlyList<AuditEntry> Read(int count, string? account = null);
}

/// <summary>Une opération par ligne, en JSON : le fichier se relit ici ou dans un autre outil.</summary>
internal sealed class AuditLog(IJournalFiles files, TimeProvider clock) : IAuditLog
{
    private const int MaxText = 300;

    private static readonly JsonSerializerOptions Format = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public void Write(AuditAction action, string? target, string? detail)
    {
        var actor = AuditActor.Current;
        files.Append(JournalKind.Audit, JsonSerializer.Serialize(
            new AuditEntry(clock.GetLocalNow(), actor.Origin, Short(actor.Account), actor.Device, action, Short(target), Short(detail)), Format));
    }

    public IReadOnlyList<AuditEntry> Read(int count, string? account) =>
        [.. files.ReadLast(JournalKind.Audit, count, line => Parse(line) is { } entry && (string.IsNullOrEmpty(account) || entry.Account == account))
            .Select(line => Parse(line)!)];

    private static string? Short(string? text) => text is { Length: > MaxText } ? text[..MaxText] + "…" : text;

    /// <summary>Une ligne abîmée, ou écrite par une version plus récente, est ignorée.</summary>
    private static AuditEntry? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<AuditEntry>(line, Format);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
