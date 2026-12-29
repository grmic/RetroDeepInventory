using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Files;
using RetroDeepInventory.Pdf;

namespace RetroDeepInventory.Data.Tests;

/// <summary>Le logiciel et le navigateur travaillent en même temps, et une connexion peut se couper à tout moment.</summary>
public sealed class StabilityTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    public async ValueTask InitializeAsync() => await _database.Storage.InitializeAsync(None);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_connection_cut_right_after_saving_keeps_the_new_photo()
    {
        using var cut = new CancellationTokenSource();
        await using var services = new ServiceCollection()
            .AddApplicationModule().AddSqliteDataModule().AddFilesModule(_database.Folder).AddPdfModule()
            .AddSingleton<IHardwareStore>(provider => CuttingStore.Around(ActivatorUtilities.CreateInstance<SqliteHardwareStore>(provider), cut))
            .BuildServiceProvider();
        var service = services.GetRequiredService<IHardwareService>();
        var id = (await service.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Oric 1" }, false, None)).Id!.Value;
        var photo = new AttachmentDraft(Guid.CreateVersion7(), AttachmentKind.Photo, "a.png", true, null, new AttachmentSource(
            "a.png", () => Task.FromResult<Stream>(new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]))));

        CuttingStore.IsArmed = true;
        var result = await service.SaveAsync((await service.GetAsync(id, None))! with { Attachments = [photo] }, false, cut.Token);

        Assert.True(cut.IsCancellationRequested);
        Assert.Equal(id, result.Id);
        Assert.NotNull(await service.FindAttachmentPathAsync(id, photo.Id, None));
    }

    [Fact]
    public async Task A_change_is_noticed_once_whoever_made_it()
    {
        var watcher = _database.Get<ICollectionWatcher>();
        Assert.False(await watcher.HasChangedAsync(None));
        Assert.False(await watcher.HasChangedAsync(None));

        await _database.Families.AddAsync("Oric", None);
        Assert.True(await watcher.HasChangedAsync(None));
        Assert.False(await watcher.HasChangedAsync(None));

        // Comme une commande « server » lancée à côté du logiciel.
        await using var other = _database.CreateServices();
        await other.GetRequiredService<IHardwareService>().SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Oric 1" }, false, None);
        Assert.True(await watcher.HasChangedAsync(None));

        // Une autre base devient le nouveau repère.
        await _database.Get<ICollectionManager>().CreateAsync(Path.Combine(_database.Folder, "autre.db"), None);
        Assert.False(await watcher.HasChangedAsync(None));
        await _database.Families.AddAsync("Thomson TO", None);
        Assert.True(await watcher.HasChangedAsync(None));
    }

    /// <summary>Coupe la connexion juste après l'écriture dans la base.</summary>
    public class CuttingStore : DispatchProxy
    {
        private IHardwareStore _store = null!;
        private CancellationTokenSource _cut = null!;

        public static bool IsArmed { get; set; }

        internal static IHardwareStore Around(IHardwareStore store, CancellationTokenSource cut)
        {
            var proxy = Create<IHardwareStore, CuttingStore>();
            ((CuttingStore)(object)proxy)._store = store;
            ((CuttingStore)(object)proxy)._cut = cut;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var result = targetMethod!.Invoke(_store, args);
            return IsArmed && targetMethod.Name == nameof(IHardwareStore.SaveAsync) ? CutAfterAsync((Task)result!) : result;
        }

        private async Task CutAfterAsync(Task saving)
        {
            await saving;
            await _cut.CancelAsync();
        }
    }
}
