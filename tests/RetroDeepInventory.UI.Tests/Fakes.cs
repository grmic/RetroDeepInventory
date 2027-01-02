using System.Runtime.CompilerServices;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Overview;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Updates;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI.Tests;

internal sealed class FakeStorage(Exception? failure = null) : ICollectionManager
{
    public CollectionPaths Paths { get; } = new("/base.db", "/fichiers", "/");

    public Task StartAsync(CancellationToken cancellationToken) =>
        failure is null ? Task.CompletedTask : Task.FromException(failure);

    public Task CreateAsync(string database, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<int> OpenAsync(string database, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task MoveDatabaseAsync(string database, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<int> MoveFilesAsync(string folder, CancellationToken cancellationToken) => throw new NotSupportedException();

    public void MoveBackups(string folder) => throw new NotSupportedException();
}

internal sealed class NoWatcher : ICollectionWatcher
{
    public Task<bool> HasChangedAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}

internal sealed class NoBackup : IAutomaticBackup
{
    public DateTime? FindLast() => null;

    public Task<bool> RunIfDueAsync(bool isStartup, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task RunAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakeList<T>(params string[] names) : IReferenceListService<T>
    where T : ReferenceEntry
{
    private readonly List<ReferenceItem> _items = [.. names.Select(name => new ReferenceItem(Guid.NewGuid(), name))];

    public Exception? Failure { get; set; }

    public Task<IReadOnlyList<ReferenceItem>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReferenceItem>>([.. _items]);

    public Task<ReferenceListOutcome> AddAsync(string name, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            return Task.FromException<ReferenceListOutcome>(Failure);
        }

        if (_items.Any(item => item.Name == name))
        {
            return Task.FromResult(ReferenceListOutcome.DuplicateName);
        }

        _items.Add(new ReferenceItem(Guid.NewGuid(), name));
        return Task.FromResult(ReferenceListOutcome.Success);
    }

    public Task<ReferenceListOutcome> RenameAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        var index = _items.FindIndex(item => item.Id == id);
        _items[index] = new ReferenceItem(id, name);
        return Task.FromResult(ReferenceListOutcome.Success);
    }

    public Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_items.RemoveAll(item => item.Id == id) == 1
            ? ReferenceListOutcome.Success
            : ReferenceListOutcome.NotFound);
}

/// <summary>Collection vide, pour les tests qui ne portent pas sur les fiches.</summary>
internal sealed class EmptyHardware : IHardwareService
{
    public Task<IReadOnlyList<HardwareSummary>> SearchAsync(HardwareKind kind, string? text, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HardwareSummary>>([]);

    public Task<IReadOnlyList<HardwareSummary>> FindAsync(HardwareKind kind, HardwareFilter filter, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HardwareSummary>>([]);

    public Task<IReadOnlyList<string>> ListValuesAsync(HardwareKind kind, QueryField field, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<HardwareDraft?> GetAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<SaveResult> SaveAsync(HardwareDraft draft, bool createMissingEntries, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<HardwareSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<KnownModel>> GetKnownModelsAsync(HardwareKind kind, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<HardwareSummary>> FindCompatibleAsync(
        Guid machineId, HardwareKind kind, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<Stream> OpenNewFileAsync(AttachmentSource file, CancellationToken cancellationToken) => file.OpenAsync();

    public Task<string?> FindAttachmentPathAsync(Guid itemId, Guid attachmentId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal sealed class FakeReleases : IReleaseSource
{
    public string? Latest { get; set; }

    public Exception? Failure { get; set; }

    public Uri DownloadPage { get; } = new("https://github.com/grmic/RetroDeepInventory/releases");

    public Task<AppVersion?> FindLatestAsync(CancellationToken cancellationToken) =>
        Failure is null
            ? Task.FromResult(AppVersion.TryParse(Latest, out var version) ? version : null)
            : Task.FromException<AppVersion?>(Failure);
}

internal sealed class FakePreferences : IPreferences
{
    private readonly Dictionary<string, string> _values = [];

    public string? Find(string key) => _values.GetValueOrDefault(key);

    public void Save(string key, string value) => _values[key] = value;
}

internal sealed class FakeJournals : IJournalFiles
{
    public string Folder => "/journaux";

    public bool HasFailed => false;

    public void Append(JournalKind kind, string line)
    {
    }

    public IReadOnlyList<string> ReadLast(JournalKind kind, int count, Func<string, bool>? filter) => [];
}

internal sealed class FakeAudit : IAuditLog
{
    public List<AuditEntry> Entries { get; } = [];

    public void Write(AuditAction action, string? target, string? detail) =>
        Entries.Insert(0, new AuditEntry(DateTimeOffset.Now, AuditOrigin.Application, null, null, action, target, detail));

    public IReadOnlyList<AuditEntry> Read(int count, string? account) => [.. Entries.Take(count)];
}

internal sealed class NoOverview : IOverviewReader
{
    public Task<CollectionOverview> ReadAsync(bool seesPersonalData, CancellationToken cancellationToken) => Task.FromResult(new CollectionOverview
    {
        Counts = new Dictionary<HardwareKind, int>(),
        SoldCount = 0,
        Estimated = [],
        EstimatedCount = 0,
        Paid = [],
        PaidCount = 0,
        Loans = [],
        Faults = [],
        Upkeeps = [],
    });
}

internal sealed class NoTables : ITableExchange
{
    public Task WriteRowsAsync(
        Stream destination, IReadOnlyList<TableRow> rows, IReadOnlyList<TableColumn> columns, TableFormat format, TableTexts texts, bool withPhotos,
        CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, TableTexts texts, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TableRow>>([]);

    public Task<byte[]?> ReadPhotoAsync(TableRow row, int maxSide, CancellationToken cancellationToken) =>
        Task.FromResult<byte[]?>(null);

    public Task WriteRecordAsync(Stream destination, RecordRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<int> WriteAsync(Stream destination, TableRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<int> WriteAllAsync(
        Stream destination, string title, IReadOnlyList<TableRequest> requests, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task WriteTemplateAsync(
        Stream destination, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<TableContent> ReadAsync(
        Stream source, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ImportAsync(TableContent content, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakeWeb : IWebLookup
{
    public List<WebPage> Pages { get; } = [];

    public Dictionary<FactField, string> Facts { get; } = [];

    public LookupProblem? Problem { get; set; }

    public int Calls { get; private set; }

    public Task<IReadOnlyList<WebPage>> SearchAsync(FactQuery query, CancellationToken cancellationToken)
    {
        Calls++;
        return Problem is { } problem
            ? Task.FromException<IReadOnlyList<WebPage>>(new LookupException(problem))
            : Task.FromResult<IReadOnlyList<WebPage>>([.. Pages]);
    }

    public Task<string> ReadTextAsync(WebPage page, CancellationToken cancellationToken) => Task.FromResult("Texte de l'article");

    public Task<FactSheet> ReadAsync(WebPage page, FactQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new FactSheet(Facts));
}

internal sealed class FakeAi : IAiLookup
{
    public TaskCompletionSource<FactSheet> Answer { get; } = new();

    public string? Article { get; private set; }

    public IReadOnlyDictionary<FactField, string>? Known { get; private set; }

    public Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(["petit", "qwen"]);

    public Task<FactSheet> DescribeAsync(AiServer server, FactQuery query, string? article, CancellationToken cancellationToken)
    {
        Article = article;
        Known = query.Known;
        return Answer.Task.WaitAsync(cancellationToken);
    }

    /// <summary>Ce que l'IA lit sur une photo, ou <see langword="null"/> si elle ne voit pas.</summary>
    public FactSheet? Seen { get; set; }

    public List<byte[]> Photos { get; } = [];

    public Task<FactSheet?> ReadPhotoAsync(AiServer server, FactQuery query, ReadOnlyMemory<byte> photo, CancellationToken cancellationToken)
    {
        Photos.Add(photo.ToArray());
        return Task.FromResult(Seen);
    }
}

internal sealed class NoPhotoResizer : IPhotoResizer
{
    public ResizedPhoto? ToJpeg(string path, int maxSide) => null;

    public ResizedPhoto? ToJpeg(Stream content, int maxSide) => null;
}

internal sealed class FakeChat : IAiChat
{
    public string Topic { get; set; } = "informatique";

    public string[] Parts { get; set; } = ["Vérifie d'abord ", "l'alimentation."];

    public LookupProblem? Problem { get; set; }

    /// <summary>Bloque la réponse après son premier morceau, jusqu'à l'arrêt par l'utilisateur.</summary>
    public bool IsEndless { get; set; }

    public IReadOnlyList<ChatTurn> Turns { get; private set; } = [];

    public TaskCompletionSource<IReadOnlyDictionary<string, string>> Fields { get; set; } = new();

    public Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, CancellationToken cancellationToken) =>
        Fields.Task.WaitAsync(cancellationToken);

    public Task<string?> ChooseAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<string> choices, CancellationToken cancellationToken) =>
        Problem is { } problem ? Task.FromException<string?>(new LookupException(problem)) : Task.FromResult<string?>(Topic);

    public async IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Turns = turns;
        foreach (var part in Parts)
        {
            yield return part;
            if (IsEndless)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
        }
    }
}

internal sealed class NoChat : IChatService
{
    public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<ChatAnswer> AskAsync(ChatRequest request, Action<ChatProgress> report, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class NoSearch : INaturalSearch
{
    public Task<HardwareFilter> UnderstandAsync(
        HardwareKind kind, string sentence, AiServer server, bool usesPersonalData, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class NoSavedQueries : ISavedQueries
{
    public Task<IReadOnlyList<SavedQuery>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SavedQuery>>([]);

    public Task<SavedQueryOutcome> SaveAsync(string name, HardwareFilter filter, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakeModelFiles : IModelFiles
{
    public Exception? Failure { get; set; }

    public List<string> Names { get; } = [];

    public string DefaultFolder => "/modeles";

    public IReadOnlyList<string> List(string folder) => [.. Names];

    public string? Find(string folder, string name) => Names.Contains(name) ? name : null;

    public Task SaveAsync(string folder, CatalogModel model, IModelSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            return Task.FromException(Failure);
        }

        Names.Add(model.FileName);
        return Task.CompletedTask;
    }
}

internal sealed class NoModelSource : IModelSource
{
    public Task<Stream> OpenAsync(CatalogModel model, long offset, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class NoExport : ICollectionExport
{
    public Task<ExportResult> WriteAsync(
        Stream destination, ExportOptions options, string? password, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal sealed class NoImport : ICollectionImport
{
    public Task<VerifiedImport> VerifyAsync(Stream source, string? password, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<int> ReplaceCollectionAsync(VerifiedImport import, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal sealed class FakePlatform : IPlatformServices
{
    public IReadOnlyList<AttachmentSource> FilesToPick { get; set; } = [];

    public List<string> OpenedFiles { get; } = [];

    public List<Uri> OpenedPages { get; } = [];

    public Task<IReadOnlyList<AttachmentSource>> PickFilesAsync(AttachmentKind kind) => Task.FromResult(FilesToPick);

    public MemoryStream? CreatedFile { get; private set; }

    public AttachmentSource? ArchiveToPick { get; set; }

    public Task<AttachmentSource?> PickArchiveAsync() => Task.FromResult(ArchiveToPick);

    public string? PathToPick { get; set; }

    public Task<string?> PickDatabaseAsync() => Task.FromResult(PathToPick);

    public Task<string?> PickCertificateAsync() => Task.FromResult(PathToPick);

    public Task<AttachmentSource?> PickAccountsAsync() => Task.FromResult(ArchiveToPick);

    public Task<string?> PickNewDatabaseAsync(string suggestedName) => Task.FromResult(PathToPick);

    public Task<string?> PickFolderAsync() => Task.FromResult(PathToPick);

    public Task<AttachmentSource?> PickTableAsync() => Task.FromResult(ArchiveToPick);

    public Task<Stream?> CreateFileAsync(string suggestedName) =>
        Task.FromResult<Stream?>(CreatedFile = new MemoryStream());

    public Task OpenFileAsync(string path)
    {
        OpenedFiles.Add(path);
        return Task.CompletedTask;
    }

    public Task OpenPageAsync(Uri address)
    {
        OpenedPages.Add(address);
        return Task.CompletedTask;
    }
}

internal static class Screenshot
{
    /// <summary>Enregistre l'écran si RETRODEEPINVENTORY_SCREENSHOTS désigne un dossier.</summary>
    public static void Save(MainWindow window, string name)
    {
        var folder = Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS");
        window.SetRenderScaling(2);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (!string.IsNullOrEmpty(folder))
        {
            frame.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
        }
    }
}

internal sealed class FakeServer : IWebServer
{
    public bool IsRunning => Addresses.Count > 0;

    public IReadOnlyList<Uri> Addresses { get; private set; } = [];

    public int Starts { get; private set; }

    public WebServerProblem? Problem { get; set; }

    public Task StartAsync(int port, bool onlyThisComputer, CancellationToken cancellationToken)
    {
        if (Problem is { } problem)
        {
            throw new WebServerException(problem);
        }

        Starts++;
        Addresses = [new Uri($"https://localhost:{port}/")];
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Addresses = [];
        return Task.CompletedTask;
    }
}

internal sealed record AccountServices(IAccountService Accounts, IAccountArchive Archive);

internal sealed class FakeAccounts : IAccountStore
{
    private readonly Dictionary<Guid, Account> _accounts = [];
    private readonly Dictionary<Guid, AccountRole> _roles = AccountRole.BuiltIn.ToDictionary(role => role.Id);

    /// <summary>Vrai service, comptes en mémoire.</summary>
    public static AccountServices CreateService()
    {
        var services = new ServiceCollection()
        .AddApplicationModule().AddSingleton<IJournalFiles>(new FakeJournals()).AddSingleton<IAccountStore>(new FakeAccounts()).BuildServiceProvider();
        return new(services.GetRequiredService<IAccountService>(), services.GetRequiredService<IAccountArchive>());
    }

    public Task ReplaceAllAsync(IReadOnlyList<Account> accounts, IReadOnlyList<AccountRole> roles, CancellationToken cancellationToken)
    {
        _roles.Clear();
        foreach (var role in roles)
        {
            _roles.Add(role.Id, role);
        }

        _accounts.Clear();
        foreach (var account in accounts)
        {
            _accounts.Add(account.Id, account);
        }

        return Task.CompletedTask;
    }


    public Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Account>>([.. _accounts.Values.Select(account => account with { Role = _roles[account.Role.Id] })]);

    public Task SaveAsync(Account account, CancellationToken cancellationToken)
    {
        _accounts[account.Id] = account;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _accounts.Remove(id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AccountRole>> ListRolesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AccountRole>>([.. _roles.Values]);

    public Task SaveRoleAsync(AccountRole role, CancellationToken cancellationToken)
    {
        _roles[role.Id] = role;
        return Task.CompletedTask;
    }

    public Task DeleteRoleAsync(Guid id, CancellationToken cancellationToken)
    {
        _roles.Remove(id);
        return Task.CompletedTask;
    }
}

internal sealed class FakeCertificates : ICertificateManager
{
    private CertificateInfo? _known;

    public CertificateProblem? Problem { get; set; }

    public CertificateInfo? Find() => _known;

    public CertificateProblem? Install(string path, string? password)
    {
        if (Problem is null)
        {
            _known = new CertificateInfo(true, "collection.example", new DateOnly(2030, 1, 2));
        }

        return Problem;
    }

    public void RemovePersonal() => _known = null;
}

internal sealed class FakeSearch : IWebSearch
{
    public List<FoundPage> Pages { get; } = [];

    public LookupProblem? Problem { get; set; }

    /// <summary>Clé et mots reçus.</summary>
    public List<(string Key, string? Words)> Received { get; } = [];

    public Task<SearchResult> SearchAsync(string key, string words, bool isDeep, CancellationToken cancellationToken)
    {
        Received.Add((key, words));
        return Problem is { } problem ? throw new LookupException(problem) : Task.FromResult(new SearchResult("Résumé du service", [.. Pages]));
    }

    public Task<SearchCredits> CheckAsync(string key, CancellationToken cancellationToken)
    {
        Received.Add((key, null));
        return Problem is { } problem ? throw new LookupException(problem) : Task.FromResult(new SearchCredits(12, 1000));
    }
}
