using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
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
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application;

public static class ApplicationModule
{
    public static IServiceCollection AddApplicationModule(this IServiceCollection services) => services
        .AddReferenceList(name => new Manufacturer(name))
        .AddReferenceList(name => new Family(name))
        .AddReferenceList(name => new Category(name))
        .AddReferenceList(name => new PeripheralType(name))
        .AddReferenceList(name => new SoftwareType(name))
        .AddReferenceList(name => new WorkType(name))
        .AddReferenceList(name => new SoftwareGenre(name))
        .AddReferenceList(name => new Platform(name))
        .AddReferenceList(name => new SoftwareMedium(name))
        .AddReferenceList(name => new OperatingSystemName(name))
        .AddReferenceList(name => new Condition(name))
        .AddReferenceList(name => new Location(name))
        .AddSingleton<IAuditLog, AuditLog>()
        .AddSingleton<AppSettings>()
        .AddSingleton<AccountService>()
        .AddSingleton<IAccountService>(provider => provider.GetRequiredService<AccountService>())
        .AddSingleton<IAccountArchive>(provider => provider.GetRequiredService<AccountService>())
        .AddSingleton<IAiChat, AiChat>()
        .AddSingleton<IAiLookup, AiLookup>()
        .AddSingleton<ModelLibrary>()
        .AddSingleton<WebSearchKey>()
        .AddSingleton<FactFinder>()
        .AddSingleton<PhotoPreparer>()
        .AddSingleton<TemporaryChats>()
        .AddSingleton<IChatService, ChatService>()
        .AddSingleton<INaturalSearch, NaturalSearch>()
        .AddSingleton<ISavedQueries, SavedQueries>()
        .AddSingleton<ICollectionImport, CollectionImport>()
        .AddSingleton<ICollectionManager, CollectionManager>()
        .AddSingleton<IAutomaticBackup, AutomaticBackup>()
        .AddSingleton(TimeProvider.System)
        .AddSingleton<ITableExchange, TableExchange>()
        .AddSingleton<ICollectionExport, CollectionExport>()
        .AddSingleton<ICollectionReader, CollectionReader>()
        .AddSingleton<IOverviewReader, OverviewReader>()
        .AddSingleton<IHardwareService, HardwareService>();

    private static IServiceCollection AddReferenceList<T>(this IServiceCollection services, Func<string, T> create)
        where T : ReferenceEntry =>
        services.AddSingleton<IReferenceListService<T>>(provider =>
            new ReferenceListService<T>(provider.GetRequiredService<IReferenceListStore<T>>(), create, provider.GetRequiredService<IAuditLog>()));
}
