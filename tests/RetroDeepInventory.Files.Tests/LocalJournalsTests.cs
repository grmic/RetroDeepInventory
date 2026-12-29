using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files.Tests;

public sealed class LocalJournalsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("retrodeep-").FullName;
    private readonly FixedClock _clock = new();
    private readonly ServiceProvider _services;

    public LocalJournalsTests() => _services = new ServiceCollection()
        .AddApplicationModule().AddFilesModule(_root).AddSingleton<TimeProvider>(_clock)
        .BuildServiceProvider();

    private IJournalFiles Journals => _services.GetRequiredService<IJournalFiles>();

    private AppSettings Settings => _services.GetRequiredService<AppSettings>();

    public void Dispose()
    {
        _services.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Lines_are_read_back_across_days_with_the_latest_first()
    {
        Journals.Append(JournalKind.Access, "un");
        Journals.Append(JournalKind.Access, "deux");
        _clock.Now = _clock.Now.AddDays(1);
        Journals.Append(JournalKind.Access, "trois");

        Assert.Equal(["trois", "deux"], Journals.ReadLast(JournalKind.Access, 2));
        Assert.Equal(["un"], Journals.ReadLast(JournalKind.Access, 9, line => line == "un"));
        Assert.Empty(Journals.ReadLast(JournalKind.Technical, 9));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.None, File.GetUnixFileMode(Journals.Folder) & (UnixFileMode.GroupRead | UnixFileMode.OtherRead));
        }
    }

    [Fact]
    public void A_received_text_cannot_forge_a_line()
    {
        Journals.Append(JournalKind.Access, "page\nfausse ligne\r\n\u001b[2Jfin");
        var line = Assert.Single(Journals.ReadLast(JournalKind.Access, 9));
        Assert.DoesNotContain(line, char.IsControl);
    }

    [Fact]
    public void Old_files_disappear_after_the_chosen_time()
    {
        Settings.JournalMonths = 1;
        Journals.Append(JournalKind.Access, "ancien");
        _clock.Now = _clock.Now.AddDays(20);
        Journals.Append(JournalKind.Access, "récent");
        Assert.Equal(2, Journals.ReadLast(JournalKind.Access, 9).Count);
        _clock.Now = _clock.Now.AddDays(20);
        Journals.Append(JournalKind.Access, "nouveau");
        Assert.Equal(["nouveau", "récent"], Journals.ReadLast(JournalKind.Access, 9));

        Settings.JournalMonths = 0;
        _clock.Now = _clock.Now.AddYears(5);
        Journals.Append(JournalKind.Access, "dernier");
        Assert.Equal(3, Journals.ReadLast(JournalKind.Access, 9).Count);
    }

    [Fact]
    public void A_journal_that_cannot_be_written_never_stops_the_work()
    {
        File.WriteAllText(Path.Combine(_root, "journaux"), "un fichier à la place du dossier");
        Journals.Append(JournalKind.Audit, "essai");
        Assert.True(Journals.HasFailed);
        Assert.Empty(Journals.ReadLast(JournalKind.Audit, 9));
    }

    [Fact]
    public void The_detail_level_applies_at_once()
    {
        var logger = _services.GetRequiredService<ILoggerProvider>().CreateLogger("Essai");
        void Log(LogLevel level) => logger.Log(level, default, "message", null, (text, _) => text);
        int Count() => Journals.ReadLast(JournalKind.Technical, 99).Count;

        Log(LogLevel.Information);
        Assert.Equal(0, Count());
        Log(LogLevel.Warning);
        Assert.Equal(1, Count());
        Settings.LogDetail = LogDetail.Errors;
        Log(LogLevel.Warning);
        Assert.Equal(1, Count());
        Settings.LogDetail = LogDetail.Debug;
        Log(LogLevel.Debug);
        Assert.Contains("[Debug] Essai: message", Journals.ReadLast(JournalKind.Technical, 1)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void A_changed_setting_is_audited_once_and_a_damaged_line_is_skipped()
    {
        var audit = _services.GetRequiredService<IAuditLog>();
        Settings.AllowsInternet = true;
        Settings.AllowsInternet = true;
        Journals.Append(JournalKind.Audit, "{abîmé");
        Journals.Append(JournalKind.Audit, """{"At":"2026-01-01T00:00:00+00:00","Origin":"Application","Action":"OperationFuture"}""");
        var entry = Assert.Single(audit.Read(9));
        Assert.Equal((AuditAction.SettingChanged, "internet", "oui"), (entry.Action, entry.Target, entry.Detail));
    }

    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
