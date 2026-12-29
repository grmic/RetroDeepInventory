using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Configuration;

public sealed record AuditRow(string Date, string Who, string What, string About);

/// <summary>Réglages des journaux et dernières opérations auditées.</summary>
public sealed partial class JournalsViewModel(AppSettings settings, IAuditLog audit, IJournalFiles files) : ObservableObject
{
    private const int MaxRows = 500;

    [ObservableProperty]
    private bool _logsAccess = settings.LogsAccess;

    [ObservableProperty]
    private Choice<LogDetail> _detail = Details.First(choice => choice.Value == settings.LogDetail);

    [ObservableProperty]
    private Choice<int> _duration = Durations.First(choice => choice.Value == settings.JournalMonths);

    [ObservableProperty]
    private IReadOnlyList<AuditRow> _rows = [];

    public static IReadOnlyList<Choice<LogDetail>> Details { get; } =
        [.. Enum.GetValues<LogDetail>().Select(detail => new Choice<LogDetail>(detail, JournalLabels.DetailLabel(detail)))];

    public static IReadOnlyList<Choice<int>> Durations { get; } =
        [.. AppSettings.JournalDurations.Select(months => new Choice<int>(months, JournalLabels.DurationLabel(months)))];

    public string Folder => files.Folder;

    public bool HasFailed => files.HasFailed;

    /// <summary>Un réglage a pu changer dans le navigateur, et des opérations s'ajoutent sans cesse.</summary>
    [RelayCommand]
    public void Refresh()
    {
        LogsAccess = settings.LogsAccess;
        Detail = Details.First(choice => choice.Value == settings.LogDetail);
        Duration = Durations.First(choice => choice.Value == settings.JournalMonths);
        Rows = [.. audit.Read(MaxRows).Select(entry =>
            new AuditRow(JournalLabels.DateOf(entry), JournalLabels.WhoOf(entry), JournalLabels.ActionLabel(entry.Action), JournalLabels.AboutOf(entry)))];
        OnPropertyChanged(nameof(HasFailed));
    }

    partial void OnLogsAccessChanged(bool value) => settings.LogsAccess = value;

    partial void OnDetailChanged(Choice<LogDetail> value) => settings.LogDetail = value.Value;

    partial void OnDurationChanged(Choice<int> value) => settings.JournalMonths = value.Value;
}
